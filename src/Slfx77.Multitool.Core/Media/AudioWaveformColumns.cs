namespace Slfx77.Multitool.Core.Media;

/// <summary>Reduces an immutable envelope to bounded display columns without mixing source channels.</summary>
public sealed class AudioWaveformColumns
{
    /// <summary>The maximum horizontal display resolution, independent of source duration and window size.</summary>
    public const int MaximumColumns = 2048;

    private readonly AudioWaveformEnvelope _envelope;
    private readonly AudioWaveformPeak[] _peaks;

    /// <summary>Combines adjacent bins while retaining their signed extrema and exact source-frame intervals.</summary>
    /// <param name="envelope">The independently owned current snapshot.</param>
    /// <param name="maximumColumns">A positive display bound no greater than MaximumColumns.</param>
    /// <exception cref="ArgumentOutOfRangeException">The display bound is invalid.</exception>
    public AudioWaveformColumns(AudioWaveformEnvelope envelope, int maximumColumns)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumColumns, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumColumns, MaximumColumns);
        _envelope = envelope;
        Count = Math.Min(envelope.BinCount, maximumColumns);
        _peaks = new AudioWaveformPeak[Count * envelope.Channels];
        for (var column = 0; column < Count; column++)
        {
            var start = BinBoundary(column);
            var end = BinBoundary(column + 1);
            for (var channel = 0; channel < Channels; channel++)
            {
                var peak = envelope.GetPeak(start, channel);
                for (var bin = start + 1; bin < end; bin++)
                {
                    var next = envelope.GetPeak(bin, channel);
                    peak = new AudioWaveformPeak(Math.Min(peak.Minimum, next.Minimum),
                        Math.Max(peak.Maximum, next.Maximum));
                }

                _peaks[column * Channels + channel] = peak;
            }
        }
    }

    /// <summary>The actual number of occupied horizontal columns.</summary>
    public int Count { get; }

    /// <summary>The original independent channel count.</summary>
    public int Channels => _envelope.Channels;

    /// <summary>Returns a display column's signed extrema without exposing mutable storage.</summary>
    public AudioWaveformPeak GetPeak(int column, int channel)
    {
        CheckColumn(column);
        ArgumentOutOfRangeException.ThrowIfNegative(channel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(channel, Channels);
        return _peaks[column * Channels + channel];
    }

    /// <summary>Returns the inclusive source-frame start of a display column.</summary>
    public long GetStartFrame(int column)
    {
        CheckColumn(column);
        return BinBoundary(column) * _envelope.FramesPerBin;
    }

    /// <summary>Returns the exclusive end, preserving a partial final bin without multiplication overflow.</summary>
    public long GetEndFrame(int column)
    {
        CheckColumn(column);
        return column == Count - 1 ? _envelope.ProcessedFrames : BinBoundary(column + 1) * _envelope.FramesPerBin;
    }

    /// <summary>Partitions source bins into nonempty, adjacent column intervals.</summary>
    private int BinBoundary(int boundary)
    {
        return (int)((long)boundary * _envelope.BinCount / Count);
    }

    /// <summary>Rejects access outside the occupied display range.</summary>
    private void CheckColumn(int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Count);
    }
}
