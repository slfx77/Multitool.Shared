using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Generates independently owned stereo PCM with bursts, silence and opposite channel phase.</summary>
internal sealed class WaveformGallerySource(bool silence, bool progressive, bool unknownDuration) : IAudioSource
{
    private long _position;
    private bool _disposed;
    /// <summary>The shared sample rate used for both native WAVE and waveform generation.</summary>
    public int SampleRate => 8000;
    /// <summary>Both source channels remain independent in the envelope.</summary>
    public int Channels => 2;
    /// <summary>The optional declaration; the native WAVE still has its actual finite duration.</summary>
    public long? FrameCount => unknownDuration ? null : SampleRate * 30L;

    /// <summary>Fills one bounded request from the same formula used to prepare native playback.</summary>
    public async ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (progressive) await Task.Delay(32, cancellationToken).ConfigureAwait(false);
        var frames = (int)Math.Min(samples.Length / Channels, SampleRate * 30L - _position);
        for (var frame = 0; frame < frames; frame++)
        {
            var time = (_position + frame) / (double)SampleRate;
            var amplitude = silence || (int)time % 7 == 0 ? 0 : 0.15 + 0.65 * Math.Abs(Math.Sin(time * 0.7));
            var value = (float)(amplitude * Math.Sin(time * 2 * Math.PI * 220));
            samples.Span[frame * 2] = value;
            samples.Span[frame * 2 + 1] = -value;
        }
        _position += frames;
        return frames * Channels;
    }

    /// <summary>Retires only this independent sequential generator.</summary>
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }
}
