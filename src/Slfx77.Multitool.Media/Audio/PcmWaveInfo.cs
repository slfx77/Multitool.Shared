namespace Slfx77.Multitool.Media.Audio;

/// <summary>Describes one validated standard PCM or IEEE-float RIFF/WAVE sample range.</summary>
/// <remarks>Offsets are absolute in the borrowed stream. Metadata inspection does not decode sample contents.</remarks>
public sealed class PcmWaveInfo
{
    /// <summary>Retains validated container metadata and computes duration using complete interleaved frames.</summary>
    /// <param name="sampleRate">Positive frames per second.</param>
    /// <param name="channels">One to 32 interleaved channels.</param>
    /// <param name="encoding">The supported tightly packed sample representation.</param>
    /// <param name="dataOffset">The absolute stream position of the first sample.</param>
    /// <param name="dataLength">The nonnegative length of the sample range, excluding padding.</param>
    /// <param name="frameCount">The exact number of complete frames in that range.</param>
    internal PcmWaveInfo(int sampleRate, int channels, PcmSampleEncoding encoding,
        long dataOffset, long dataLength, long frameCount)
    {
        SampleRate = sampleRate;
        Channels = channels;
        Encoding = encoding;
        DataOffset = dataOffset;
        DataLength = dataLength;
        FrameCount = frameCount;
        Duration = TimeSpan.FromTicks(frameCount * TimeSpan.TicksPerSecond / sampleRate);
    }

    /// <summary>The declared number of frames per second.</summary>
    public int SampleRate { get; }

    /// <summary>The original interleaved channel count; channel layout is not inferred.</summary>
    public int Channels { get; }

    /// <summary>The exact supported sample-container interpretation.</summary>
    public PcmSampleEncoding Encoding { get; }

    /// <summary>The absolute stream offset of the first sample byte.</summary>
    public long DataOffset { get; }

    /// <summary>The declared sample bytes, excluding any chunk padding or following chunks.</summary>
    public long DataLength { get; }

    /// <summary>The exact complete interleaved frame count, including zero for an empty range.</summary>
    public long FrameCount { get; }

    /// <summary>The frame-derived duration, rounded down to whole TimeSpan ticks.</summary>
    public TimeSpan Duration { get; }
}
