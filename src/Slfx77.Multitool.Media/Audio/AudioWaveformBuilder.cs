using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Accumulates independent channel peaks without retaining PCM or depending on a player.</summary>
/// <remarks>
///     Use one producer thread. Append can reuse PCM already supplied to conversion. Cancellation
///     leaves a valid accumulated prefix; source publication and lifetime remain the caller's responsibility.
/// </remarks>
public sealed class AudioWaveformBuilder
{
    private readonly int _maximumBins;
    private readonly AudioWaveformPeak[] _peaks;
    private int _binCount;
    private long _clippedSamples;
    private bool _completed;
    private long _framesInLastBin;
    private long _nonFiniteSamples;

    /// <summary>Creates a bounded accumulator using declared length when available, otherwise approximately 10 ms bins.</summary>
    /// <param name="sampleRate">Positive PCM frames per second.</param>
    /// <param name="channels">Independent interleaved channels, between one and 32.</param>
    /// <param name="declaredFrameCount">Optional nonnegative initial duration, retained as provenance.</param>
    /// <param name="options">Resolution limits, or defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">The PCM metadata is invalid or unsupported.</exception>
    public AudioWaveformBuilder(int sampleRate, int channels, long? declaredFrameCount = null,
        AudioWaveformOptions? options = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channels, AudioWaveformEnvelope.MaximumChannels);
        if (declaredFrameCount is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(declaredFrameCount));
        }

        options ??= new AudioWaveformOptions();
        SampleRate = sampleRate;
        Channels = channels;
        DeclaredFrameCount = declaredFrameCount;
        _maximumBins = options.MaximumBins;
        FramesPerBin = declaredFrameCount is > 0
            ? declaredFrameCount.Value / _maximumBins + (declaredFrameCount.Value % _maximumBins == 0 ? 0 : 1)
            : Math.Max(1, sampleRate / 100);
        _peaks = new AudioWaveformPeak[_maximumBins * channels];
    }

    /// <summary>The source frame rate, independent of playback speed or position.</summary>
    public int SampleRate { get; }

    /// <summary>The original number of independent PCM channels.</summary>
    public int Channels { get; }

    /// <summary>The initial decoder declaration, including zero or unknown values.</summary>
    public long? DeclaredFrameCount { get; }

    /// <summary>The source frames incorporated so far.</summary>
    public long ProcessedFrames { get; private set; }

    /// <summary>The current uniform bin width, doubled only when the fixed capacity fills.</summary>
    public long FramesPerBin { get; private set; }

    /// <summary>The number of pairwise compactions, for algorithm and performance verification.</summary>
    public int Compactions { get; private set; }

    /// <summary>Consumes complete interleaved frames, preserving channel peaks and clipping like the PCM exporter.</summary>
    /// <param name="samples">Borrowed PCM consumed synchronously without retaining its memory.</param>
    /// <param name="cancellationToken">Cancels between bounded groups of at most 1,024 frames.</param>
    /// <exception cref="ArgumentException">Samples contain an incomplete interleaved frame.</exception>
    /// <exception cref="InvalidOperationException">The accumulator has completed.</exception>
    /// <exception cref="OverflowException">The total frame or sanitation counter exceeds Int64 capacity.</exception>
    public void Append(ReadOnlySpan<float> samples, CancellationToken cancellationToken = default)
    {
        if (_completed)
        {
            throw new InvalidOperationException("A completed waveform cannot receive more PCM.");
        }

        if (samples.Length % Channels != 0)
        {
            throw new ArgumentException("Waveform input requires complete interleaved frames.", nameof(samples));
        }

        cancellationToken.ThrowIfCancellationRequested();
        _ = checked(ProcessedFrames + samples.Length / Channels);
        for (var offset = 0; offset < samples.Length; offset += Channels)
        {
            if (((offset / Channels) & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (_binCount == 0 || _framesInLastBin == FramesPerBin)
            {
                if (_binCount == _maximumBins)
                {
                    Compact();
                }

                _binCount++;
                _framesInLastBin = 0;
            }

            var first = (_binCount - 1) * Channels;
            for (var channel = 0; channel < Channels; channel++)
            {
                var sample = Normalize(samples[offset + channel]);
                var previous = _peaks[first + channel];
                _peaks[first + channel] = _framesInLastBin == 0
                    ? new AudioWaveformPeak(sample, sample)
                    : new AudioWaveformPeak(Math.Min(previous.Minimum, sample), Math.Max(previous.Maximum, sample));
            }

            _framesInLastBin++;
            ProcessedFrames++;
        }
    }

    /// <summary>Copies the current bounded envelope without advancing or completing the accumulator.</summary>
    /// <returns>An independent snapshot whose earlier peaks cannot change during later appends or compactions.</returns>
    public AudioWaveformEnvelope Snapshot()
    {
        return new AudioWaveformEnvelope(SampleRate, Channels, DeclaredFrameCount, ProcessedFrames,
            FramesPerBin, _completed, _nonFiniteSamples, _clippedSamples, _peaks.AsSpan(0, _binCount * Channels));
    }

    /// <summary>Marks successful end of stream and returns its actual duration, retaining any declaration mismatch.</summary>
    /// <returns>An independent final snapshot; repeated completion does not change the accumulated samples.</returns>
    public AudioWaveformEnvelope Complete()
    {
        _completed = true;
        return Snapshot();
    }

    /// <summary>Clips finite samples and substitutes silence for nonfinite samples, matching PCM16 export policy.</summary>
    private float Normalize(float sample)
    {
        if (!float.IsFinite(sample))
        {
            _nonFiniteSamples = checked(_nonFiniteSamples + 1);
            return 0;
        }

        if (sample is < -1 or > 1)
        {
            _clippedSamples = checked(_clippedSamples + 1);
        }

        return Math.Clamp(sample, -1f, 1f);
    }

    /// <summary>Merges adjacent complete bins independently per channel, preserving every minimum and maximum.</summary>
    private void Compact()
    {
        for (var bin = 0; bin < _binCount / 2; bin++)
        for (var channel = 0; channel < Channels; channel++)
        {
            var first = _peaks[2 * bin * Channels + channel];
            var second = _peaks[(2 * bin + 1) * Channels + channel];
            _peaks[bin * Channels + channel] = new AudioWaveformPeak(
                Math.Min(first.Minimum, second.Minimum), Math.Max(first.Maximum, second.Maximum));
        }

        _binCount /= 2;
        FramesPerBin = checked(FramesPerBin * 2);
        _framesInLastBin = FramesPerBin;
        Compactions++;
    }
}
