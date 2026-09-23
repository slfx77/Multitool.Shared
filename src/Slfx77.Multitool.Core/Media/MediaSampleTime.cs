namespace Slfx77.Multitool.Core.Media;

/// <summary>Converts complete sample-frame positions and presentation ticks without accumulated floating-point drift.</summary>
public static class MediaSampleTime
{
    /// <summary>Rounds an absolute sample-frame boundary down to the nearest presentation tick.</summary>
    /// <param name="frameIndex">The nonnegative complete-frame position.</param>
    /// <param name="sampleRate">The positive frames per second.</param>
    /// <returns>The elapsed time from frame zero, independent of earlier buffer sizes.</returns>
    /// <exception cref="OverflowException">The position exceeds the representable presentation timeline.</exception>
    public static TimeSpan FromFrames(long frameIndex, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        return TimeSpan.FromTicks(checked((long)((Int128)frameIndex * TimeSpan.TicksPerSecond / sampleRate)));
    }

    /// <summary>Finds the complete sample-frame boundary at or immediately before an elapsed presentation time.</summary>
    /// <param name="elapsed">The nonnegative time since frame zero.</param>
    /// <param name="sampleRate">The positive frames per second.</param>
    /// <returns>The frame index using exact integer arithmetic.</returns>
    /// <exception cref="OverflowException">The requested position exceeds the representable frame count.</exception>
    public static long ToFrame(TimeSpan elapsed, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        return checked((long)((Int128)elapsed.Ticks * sampleRate / TimeSpan.TicksPerSecond));
    }
}
