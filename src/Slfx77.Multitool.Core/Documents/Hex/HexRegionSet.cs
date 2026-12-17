// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>The colored regions and the legend a host supplies for one byte source, indexed for binary search.</summary>
/// <remarks>
///     <see cref="Regions" /> are sorted by start, then Data before Gap and Emphasis at the same start, then by end,
///     keeping the host's order otherwise. Where regions overlap, a byte belongs to the covering region that starts
///     last; among regions with the same start, the one sorted first wins. So data wins over a gap at the same start,
///     and a smaller region nested in a larger one shows inside it. <see cref="Create" /> resolves the overlaps once
///     into disjoint spans, so <see cref="Find" /> and <see cref="FirstIntersecting" /> are binary searches that never
///     scan the regions. A set is immutable and may be read from any thread.
/// </remarks>
public sealed class HexRegionSet
{
    private readonly long[] _spanEnds;
    private readonly HexRegion[] _spanRegions;
    private readonly long[] _spanStarts;

    /// <summary>Keeps sorted, checked regions and resolves their overlaps.</summary>
    /// <param name="sorted">The regions in their final order.</param>
    /// <param name="legend">The legend entries in the host's order.</param>
    private HexRegionSet(HexRegion[] sorted, HexLegendEntry[] legend)
    {
        Regions = Array.AsReadOnly(sorted);
        Legend = Array.AsReadOnly(legend);
        (_spanStarts, _spanEnds, _spanRegions) = Resolve(sorted);
    }

    /// <summary>No regions and no legend: bytes take the plain byte color and the minimap is one track band.</summary>
    public static HexRegionSet Empty { get; } = new([], []);

    /// <summary>The regions in sorted order, including empty ones, which own no byte.</summary>
    public IReadOnlyList<HexRegion> Regions { get; }

    /// <summary>The legend entries in the host's order.</summary>
    public IReadOnlyList<HexLegendEntry> Legend { get; }

    /// <summary>Whether the set has no regions.</summary>
    public bool IsEmpty => Regions.Count == 0;

    /// <summary>Checks, sorts and indexes a host's regions and keeps a copy of its legend.</summary>
    /// <param name="regions">The regions, in any order; they may overlap.</param>
    /// <param name="legend">The legend entries, in the order the legend bar shows them.</param>
    /// <returns>An immutable set.</returns>
    /// <exception cref="ArgumentNullException">A collection is null.</exception>
    /// <exception cref="ArgumentException">A region or legend entry, or its label, is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A region starts below zero or ends before it starts.</exception>
    public static HexRegionSet Create(IEnumerable<HexRegion> regions, IReadOnlyList<HexLegendEntry> legend)
    {
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(legend);
        var given = regions.ToArray();
        foreach (var region in given)
        {
            if (region?.Label is null)
            {
                throw new ArgumentException("Every region must be present and have a label.", nameof(regions));
            }

            if (region.Start < 0 || region.End < region.Start)
            {
                throw new ArgumentOutOfRangeException(nameof(regions), region,
                    "A region must start at zero or later and end no earlier than it starts.");
            }
        }

        var entries = legend.ToArray();
        if (Array.Exists(entries, static entry => entry?.Label is null))
        {
            throw new ArgumentException("Every legend entry needs a label.", nameof(legend));
        }

        // OrderBy is stable, so regions equal in every key keep the host's order.
        var sorted = given
            .OrderBy(static region => region.Start)
            .ThenBy(static region => region.Kind == HexRegionKind.Data ? 0 : 1)
            .ThenBy(static region => region.End)
            .ToArray();
        return new HexRegionSet(sorted, entries);
    }

    /// <summary>The region that owns a byte, by binary search only.</summary>
    /// <param name="offset">The byte's offset.</param>
    /// <returns>The owning region, or null when no region covers the byte.</returns>
    public HexRegion? Find(long offset)
    {
        var found = Array.BinarySearch(_spanStarts, offset);
        var index = found >= 0 ? found : ~found - 1;
        return index >= 0 && offset < _spanEnds[index] ? _spanRegions[index] : null;
    }

    /// <summary>The owner of the first byte in [start, end) that any region covers, as a minimap pixel row needs.</summary>
    /// <param name="start">The first offset of the span.</param>
    /// <param name="end">The offset after the span (exclusive).</param>
    /// <returns>
    ///     That region, or null when no region covers any byte of the span or the span is empty. A one-byte region
    ///     inside a wide span is found, where sampling one offset per span would miss it.
    /// </returns>
    public HexRegion? FirstIntersecting(long start, long end)
    {
        if (end <= start)
        {
            return null;
        }

        // Span ends rise strictly, so this is the first span that ends after start.
        var found = Array.BinarySearch(_spanEnds, start);
        var index = found >= 0 ? found + 1 : ~found;
        return index < _spanEnds.Length && _spanStarts[index] < end ? _spanRegions[index] : null;
    }

    /// <summary>
    ///     Splits the sorted regions into disjoint spans, each owned by the covering region that starts last (the one
    ///     sorted first at the same start), and joins neighboring spans of the same owner.
    /// </summary>
    /// <param name="sorted">The regions in their final order.</param>
    /// <returns>Span starts and ends, both rising strictly, and each span's owner.</returns>
    private static (long[] Starts, long[] Ends, HexRegion[] Owners) Resolve(HexRegion[] sorted)
    {
        if (sorted.Length == 0)
        {
            return (Array.Empty<long>(), Array.Empty<long>(), Array.Empty<HexRegion>());
        }

        var points = new long[sorted.Length * 2];
        for (var index = 0; index < sorted.Length; index++)
        {
            points[2 * index] = sorted[index].Start;
            points[(2 * index) + 1] = sorted[index].End;
        }

        Array.Sort(points);
        var starts = new List<long>();
        var ends = new List<long>();
        var owners = new List<int>();

        // The best owner is the latest start, then the lowest sorted index. Regions that ended stay in the queue
        // until they reach its top, where they are dropped.
        var covering = new PriorityQueue<int, (long NegativeStart, int Order)>();
        var next = 0;
        for (var point = 0; point < points.Length - 1; point++)
        {
            var position = points[point];
            var following = points[point + 1];
            if (following == position)
            {
                continue;
            }

            while (next < sorted.Length && sorted[next].Start <= position)
            {
                if (sorted[next].End > sorted[next].Start)
                {
                    covering.Enqueue(next, (-sorted[next].Start, next));
                }

                next++;
            }

            while (covering.TryPeek(out var top, out _) && sorted[top].End <= position)
            {
                covering.Dequeue();
            }

            if (!covering.TryPeek(out var owner, out _))
            {
                continue;
            }

            // No region starts or ends inside [position, following), so one owner holds the whole interval.
            if (owners.Count > 0 && owners[^1] == owner && ends[^1] == position)
            {
                ends[^1] = following;
            }
            else
            {
                starts.Add(position);
                ends.Add(following);
                owners.Add(owner);
            }
        }

        var regions = new HexRegion[owners.Count];
        for (var index = 0; index < regions.Length; index++)
        {
            regions[index] = sorted[owners[index]];
        }

        return (starts.ToArray(), ends.ToArray(), regions);
    }
}
