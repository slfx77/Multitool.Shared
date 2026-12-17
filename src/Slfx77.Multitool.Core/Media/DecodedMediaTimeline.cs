namespace Slfx77.Multitool.Core.Media;

/// <summary>Owns immutable per-track EOF evidence without changing the original media description.</summary>
public sealed class DecodedMediaTimeline
{
    /// <summary>Snapshots unique track extents and computes duration only when every occurrence is complete.</summary>
    /// <param name="timelineOrigin">The unchanged source timestamp corresponding to elapsed time zero.</param>
    /// <param name="extents">Every original source occurrence, including unsupported and empty tracks.</param>
    /// <exception cref="ArgumentException">An extent is null or has a blank or repeated occurrence identity.</exception>
    /// <exception cref="OverflowException">The verified source-wide span cannot be represented by TimeSpan.</exception>
    public DecodedMediaTimeline(TimeSpan timelineOrigin, IEnumerable<DecodedMediaTrackExtent> extents)
    {
        ArgumentNullException.ThrowIfNull(extents);
        var snapshot = extents.ToArray();
        var identities = new HashSet<string>(StringComparer.Ordinal);
        var complete = true;
        var latest = timelineOrigin.Ticks;
        foreach (var extent in snapshot)
        {
            if (extent is null || string.IsNullOrWhiteSpace(extent.TrackId) || !identities.Add(extent.TrackId))
            {
                throw new ArgumentException("Timeline extents require unique nonblank occurrence identities.",
                    nameof(extents));
            }

            complete &= extent.IsComplete;
            if (extent.EndExclusive is { } end)
            {
                latest = Math.Max(latest, end.Ticks);
            }
        }

        TimelineOrigin = timelineOrigin;
        Extents = Array.AsReadOnly(snapshot);
        if (complete)
        {
            Duration = TimeSpan.FromTicks(checked((long)((Int128)latest - timelineOrigin.Ticks)));
        }
    }

    /// <summary>The original source origin, retained even when the first nonempty track starts later.</summary>
    public TimeSpan TimelineOrigin { get; }

    /// <summary>Owned occurrence extents in the supplied source order.</summary>
    public IReadOnlyList<DecodedMediaTrackExtent> Extents { get; }

    /// <summary>The verified maximum sample end minus origin, or null while any source track is incomplete.</summary>
    /// <remarks>Empty complete tracks contribute zero span; an entirely empty complete source has duration zero.</remarks>
    public TimeSpan? Duration { get; }
}
