namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Retains one size-checked native PCM sample and locked contiguous buffer across partial caller reads.</summary>
internal sealed class MfPcmPacket : IDisposable
{
    private nint _buffer;
    private nint _data;
    private bool _locked;
    private MfReadSample? _sample;

    /// <summary>Takes the sample immediately, allowing explicit retry if native buffer cleanup fails during opening.</summary>
    internal MfPcmPacket(MfReadSample sample)
    {
        _sample = sample;
    }

    internal int Frames { get; private set; }
    internal int Offset { get; private set; }

    /// <summary>Gets the owned sample's original presentation timestamp in 100-nanosecond ticks, before any read offset.</summary>
    /// <remarks>Valid only while the packet still owns its sample; disposal clears that owner.</remarks>
    internal long Timestamp => _sample!.Timestamp;

    /// <summary>Reports the owned sample's end-of-stream flag; remaining packet frames still need to be consumed.</summary>
    /// <remarks>Valid only while the packet still owns its sample.</remarks>
    internal bool EndsStream => (_sample!.Flags & 2) != 0;

    /// <summary>Unlocks and retires the buffer before its sample; a failed unlock keeps both available for explicit retry.</summary>
    public void Dispose()
    {
        if (_locked)
        {
            MfNative.Unlock(_buffer);
            _locked = false;
        }

        if (_buffer != 0)
        {
            MfNative.Release(_buffer);
            _buffer = 0;
        }

        _sample?.Dispose();
        _sample = null;
        _data = 0;
    }

    /// <summary>Validates native allocation size before requesting a contiguous representation and locking it.</summary>
    internal void Open(int channels, uint maximumBytes)
    {
        var length = MfNative.SampleLength(_sample!.Sample);
        if (length == 0 || length > maximumBytes || length % checked(channels * sizeof(float)) != 0)
        {
            throw new InvalidDataException(
                "Native PCM sample size is empty, unaligned, or exceeds the retained-sample limit.");
        }

        _buffer = MfNative.SampleBuffer(_sample.Sample);
        MfNative.Lock(_buffer, out _data, out var currentLength);
        _locked = true;
        if (currentLength != length || _data == 0)
        {
            throw new InvalidDataException("Native PCM buffer length changed during sample preparation.");
        }

        Frames = checked((int)length / (channels * sizeof(float)));
    }

    /// <summary>Copies complete frames directly from the one retained native buffer without allocating another packet.</summary>
    internal unsafe int CopyTo(Memory<float> destination, int channels)
    {
        var frames = Math.Min(Frames - Offset, destination.Length / channels);
        new ReadOnlySpan<float>((float*)_data + Offset * channels, frames * channels).CopyTo(destination.Span);
        Offset += frames;
        return frames;
    }
}
