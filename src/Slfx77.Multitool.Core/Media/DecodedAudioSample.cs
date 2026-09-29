using System.Buffers;

namespace Slfx77.Multitool.Core.Media;

/// <summary>Owns a bounded interleaved PCM segment and its exact integer frame position.</summary>
public sealed class DecodedAudioSample : IAsyncDisposable
{
    private IMemoryOwner<float>? _owner;

    /// <summary>Takes memory ownership only after validating complete interleaved frames.</summary>
    /// <param name="owner">PCM memory retained until disposal.</param>
    /// <param name="startFrame">Nonnegative first frame within the selected track.</param>
    /// <param name="frameCount">Positive complete frames.</param>
    /// <param name="sampleRate">Positive sample frames per second.</param>
    /// <param name="channels">Positive interleaved channels.</param>
    /// <param name="timestamp">First frame's common timeline timestamp.</param>
    /// <param name="generation">Producing session generation.</param>
    public DecodedAudioSample(IMemoryOwner<float> owner, long startFrame, int frameCount,
        int sampleRate, int channels, TimeSpan timestamp, long generation)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentOutOfRangeException.ThrowIfNegative(startFrame);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        Samples = owner.Memory[..checked(frameCount * channels)];
        StartFrame = startFrame;
        FrameCount = frameCount;
        SampleRate = sampleRate;
        Channels = channels;
        Timestamp = timestamp;
        Duration = MediaSampleTime.FromFrames(checked(startFrame + frameCount), sampleRate) -
                   MediaSampleTime.FromFrames(startFrame, sampleRate);
        Generation = generation;
        _owner = owner;
    }

    /// <summary>Interleaved samples borrowed until this sample is disposed.</summary>
    public ReadOnlyMemory<float> Samples { get; }

    /// <summary>Integer first-frame position within the audio track.</summary>
    public long StartFrame { get; }

    /// <summary>Complete interleaved frames retained.</summary>
    public int FrameCount { get; }

    /// <summary>Sample frames per second.</summary>
    public int SampleRate { get; }

    /// <summary>Samples in each interleaved frame.</summary>
    public int Channels { get; }

    /// <summary>First frame's presentation timestamp.</summary>
    public TimeSpan Timestamp { get; }

    /// <summary>Duration computed from integer endpoint frame positions without cumulative rounding.</summary>
    public TimeSpan Duration { get; }

    /// <summary>Producing session generation.</summary>
    public long Generation { get; }

    /// <summary>Returns retained memory and buffer capacity exactly once.</summary>
    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _owner, null)?.Dispose();
        return ValueTask.CompletedTask;
    }
}
