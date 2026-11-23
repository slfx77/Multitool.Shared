namespace Slfx77.Multitool.Core.Media;

/// <summary>An independently owned progressive PCM envelope with explicit time coverage and channel identity.</summary>
/// <remarks>
///     Bins use source frames, never a playback clock. All bins except the last cover FramesPerBin frames.
///     Consumers replace earlier snapshots rather than retaining an unbounded history.
/// </remarks>
public sealed class AudioWaveformEnvelope
{
    /// <summary>The maximum supported channel count, matching the portable PCM exporter.</summary>
    public const int MaximumChannels = 32;

    /// <summary>The maximum number of time bins accepted from processing or future persistent storage.</summary>
    public const int MaximumBins = 16384;

    private readonly AudioWaveformPeak[] _peaks;

    /// <summary>Validates and copies one bounded snapshot, including dimensions before allocating storage.</summary>
    /// <param name="sampleRate">Positive PCM frames per second.</param>
    /// <param name="channels">Interleaved channels, between one and 32.</param>
    /// <param name="declaredFrameCount">The initially declared duration, or null when unavailable.</param>
    /// <param name="processedFrames">The actual complete frames represented by these bins.</param>
    /// <param name="framesPerBin">The positive uniform bin width; the final bin may be shorter.</param>
    /// <param name="isFinal">Whether the decoder reached end of stream successfully.</param>
    /// <param name="nonFiniteSamples">Samples replaced with silence because they were NaN or infinite.</param>
    /// <param name="clippedSamples">Finite samples clipped into the normalized amplitude range.</param>
    /// <param name="peaks">Bin-major, channel-minor amplitudes, copied before return.</param>
    /// <exception cref="ArgumentException">Metadata, coverage or amplitudes are invalid or exceed their bounds.</exception>
    public AudioWaveformEnvelope(int sampleRate, int channels, long? declaredFrameCount, long processedFrames,
        long framesPerBin, bool isFinal, long nonFiniteSamples, long clippedSamples,
        ReadOnlySpan<AudioWaveformPeak> peaks)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channels, MaximumChannels);
        ArgumentOutOfRangeException.ThrowIfNegative(processedFrames);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(framesPerBin);
        ArgumentOutOfRangeException.ThrowIfNegative(nonFiniteSamples);
        ArgumentOutOfRangeException.ThrowIfNegative(clippedSamples);
        if (declaredFrameCount is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(declaredFrameCount));
        }

        var maximumSamples = processedFrames > long.MaxValue / channels ? long.MaxValue : processedFrames * channels;
        if (nonFiniteSamples > maximumSamples || clippedSamples > maximumSamples - nonFiniteSamples)
        {
            throw new ArgumentException("Waveform sanitation counts exceed the processed sample count.");
        }

        var bins = processedFrames / framesPerBin + (processedFrames % framesPerBin == 0 ? 0 : 1);
        if (bins > MaximumBins || peaks.Length != bins * channels)
        {
            throw new ArgumentException("Waveform peaks do not match the bounded frame coverage.", nameof(peaks));
        }

        foreach (var peak in peaks)
        {
            if (!float.IsFinite(peak.Minimum) || !float.IsFinite(peak.Maximum) ||
                peak.Minimum < -1 || peak.Maximum > 1 || peak.Minimum > peak.Maximum)
            {
                throw new ArgumentException("Waveform amplitudes must be ordered finite values between -1 and 1.",
                    nameof(peaks));
            }
        }

        SampleRate = sampleRate;
        Channels = channels;
        DeclaredFrameCount = declaredFrameCount;
        ProcessedFrames = processedFrames;
        FramesPerBin = framesPerBin;
        IsFinal = isFinal;
        NonFiniteSamples = nonFiniteSamples;
        ClippedSamples = clippedSamples;
        _peaks = peaks.ToArray();
    }

    /// <summary>The PCM sample rate in source frames per second.</summary>
    public int SampleRate { get; }

    /// <summary>The preserved channel count.</summary>
    public int Channels { get; }

    /// <summary>The initial decoder declaration, retained even when the final length differs.</summary>
    public long? DeclaredFrameCount { get; }

    /// <summary>The complete frames actually inspected so far.</summary>
    public long ProcessedFrames { get; }

    /// <summary>The uniform bin width before truncating the final bin to its actual coverage.</summary>
    public long FramesPerBin { get; }

    /// <summary>Whether end of stream was reached successfully; cancellation does not create a final envelope.</summary>
    public bool IsFinal { get; }

    /// <summary>The actual final duration, or a declaration not yet disproven by observed frames; otherwise unknown.</summary>
    public long? TotalFrames => IsFinal ? ProcessedFrames
        : DeclaredFrameCount is { } expected && expected >= ProcessedFrames ? expected : null;

    /// <summary>Whether observed frames disprove the declaration, or completed decoding has a different length.</summary>
    public bool HasFrameCountMismatch => DeclaredFrameCount is { } expected &&
                                         (ProcessedFrames > expected || (IsFinal && ProcessedFrames != expected));

    /// <summary>The number of nonfinite samples replaced by silence.</summary>
    public long NonFiniteSamples { get; }

    /// <summary>The number of finite out-of-range samples clipped to normalized amplitudes.</summary>
    public long ClippedSamples { get; }

    /// <summary>The number of occupied time bins; silence still occupies bins and an empty source does not.</summary>
    public int BinCount => _peaks.Length / Channels;

    /// <summary>Returns one channel's value without exposing mutable snapshot storage.</summary>
    /// <param name="bin">A zero-based occupied time bin.</param>
    /// <param name="channel">A zero-based source channel.</param>
    /// <returns>The independent channel's minimum and maximum amplitude.</returns>
    public AudioWaveformPeak GetPeak(int bin, int channel)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bin, BinCount);
        ArgumentOutOfRangeException.ThrowIfNegative(channel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(channel, Channels);
        return _peaks[bin * Channels + channel];
    }

    /// <summary>Returns the actual source-frame coverage of a bin, including the incomplete last bin.</summary>
    /// <param name="bin">A zero-based occupied time bin.</param>
    /// <returns>The positive covered frames, at most FramesPerBin.</returns>
    public long GetBinFrameCount(int bin)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bin, BinCount);
        return Math.Min(FramesPerBin, ProcessedFrames - bin * FramesPerBin);
    }
}
