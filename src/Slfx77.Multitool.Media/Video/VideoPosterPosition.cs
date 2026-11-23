namespace Slfx77.Multitool.Media.Video;

/// <summary>Calculates the default presentation position without reading or changing a decoder.</summary>
public static class VideoPosterPosition
{
    /// <summary>Chooses one tenth of a known positive duration, capped at one second, when seeking is supported.</summary>
    /// <param name="duration">The source duration, or null when unavailable; zero uses the first-frame branch.</param>
    /// <param name="canSeek">Whether the source can actually seek to a requested presentation position.</param>
    /// <returns>The nonnegative target, rounded down to whole ticks, or zero for the first-frame branch.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The duration is negative, including for a nonseekable source.</exception>
    /// <remarks>
    ///     A positive duration shorter than ten ticks rounds to zero but still belongs to the seekable branch.
    ///     The caller must use the source's capability and duration to distinguish that case from a first-frame fallback.
    /// </remarks>
    public static TimeSpan GetDefaultPosition(TimeSpan? duration, bool canSeek)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Video duration cannot be negative.");
        }

        if (!canSeek || duration is null || duration == TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return TimeSpan.FromTicks(Math.Min(duration.Value.Ticks / 10, TimeSpan.TicksPerSecond));
    }
}
