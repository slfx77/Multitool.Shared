using System.Numerics;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Preserves exact source origins and distinguishes a presentation span from ambiguous container end times.</summary>
internal static class FfmpegMediaTimeline
{
    /// <summary>
    ///     Uses an actual first packet before exact source metadata, reserving decimal/container starts for missing
    ///     timestamps.
    /// </summary>
    /// <param name="track">The verified occurrence, including an optional actual first packet.</param>
    /// <param name="containerStart">Fallback metadata for a valid empty track without its own start.</param>
    /// <returns>The known source start, or null when no first packet or start metadata exists.</returns>
    internal static TimeSpan? Start(FfmpegAdmittedTrack track, TimeSpan? containerStart)
    {
        if (track.FirstTimestamp is { } first)
        {
            return first;
        }

        if (track.Source.StartTimestamp is { } timestamp && track.Source.TimeBase is { } clock)
        {
            return ConvertTimestamp(timestamp, clock);
        }

        return track.Source.StartTime ?? containerStart;
    }

    /// <summary>
    ///     Computes elapsed extent from complete per-track endpoints; offset container durations remain explicitly
    ///     unknown.
    /// </summary>
    /// <param name="probe">Original container timing, which some demuxers report as an end timestamp rather than a span.</param>
    /// <param name="tracks">All detected occurrences with actual admission results.</param>
    /// <param name="origin">The immutable earliest admitted source timestamp.</param>
    /// <returns>The known presentation span, or null when trustworthy complete extents are unavailable.</returns>
    /// <remarks>
    ///     No media scan is performed. An actual zero source origin without a conflicting container start
    ///     permits the existing container duration because an elapsed duration and an end timestamp then agree.
    /// </remarks>
    internal static TimeSpan? Duration(FfmpegMediaProbeResult probe, IEnumerable<FfmpegAdmittedTrack> tracks,
        TimeSpan origin)
    {
        TimeSpan? maximumEnd = null;
        var complete = true;
        foreach (var track in tracks.Where(static track => track.Header is not null))
        {
            if (track.Source.StartTimestamp is not { } start || track.Source.DurationTimestamp is not { } duration ||
                track.Source.TimeBase is not { } clock)
            {
                complete = false;
                break;
            }

            var end = ConvertTimestamp((BigInteger)start + duration, clock);
            if (end < origin || (track.FirstTimestamp is { } first && end < first))
            {
                complete = false;
                break;
            }

            if (maximumEnd is null || end > maximumEnd)
            {
                maximumEnd = end;
            }
        }

        if (complete && maximumEnd is { } verifiedEnd)
        {
            return verifiedEnd - origin;
        }

        return origin == TimeSpan.Zero && (probe.StartTime is null || probe.StartTime == TimeSpan.Zero)
            ? probe.Duration
            : null;
    }

    /// <summary>Converts an exact potentially summed 64-bit timestamp once without intermediate multiplication overflow.</summary>
    /// <param name="timestamp">The original timestamp or mathematical start-plus-duration endpoint.</param>
    /// <param name="clock">The positive source time base.</param>
    /// <returns>Time truncated toward zero only at the TimeSpan boundary.</returns>
    /// <exception cref="InvalidDataException">The time base or final timestamp is outside the supported domain.</exception>
    private static TimeSpan ConvertTimestamp(BigInteger timestamp, FfmpegMediaProbeRational clock)
    {
        if (clock.Numerator <= 0 || clock.Denominator <= 0)
        {
            throw new InvalidDataException("FFmpeg source time base is not positive.");
        }

        var ticks = timestamp * clock.Numerator * TimeSpan.TicksPerSecond / clock.Denominator;
        if (ticks < long.MinValue || ticks > long.MaxValue)
        {
            throw new InvalidDataException("FFmpeg source time exceeds the presentation clock range.");
        }

        return TimeSpan.FromTicks((long)ticks);
    }
}
