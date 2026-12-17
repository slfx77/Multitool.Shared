// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The host region model: sorting by start with data before gaps, lookups that hit inside a region and miss
///     outside it with no fallback, overlaps resolved to the region that starts last, span queries for minimap pixel
///     rows, exclusive ends and the empty set. Every expected region is worked from the ranges by hand.
/// </summary>
public sealed class HexRegionSetTests
{
    private static readonly ArgbColor Blue = new(0xFF, 0x43, 0x63, 0xD8);
    private static readonly ArgbColor Gray = new(0xFF, 0x32, 0x32, 0x32);
    private static readonly ArgbColor Red = new(0xFF, 0xE6, 0x19, 0x4B);

    /// <summary>A region covers [Start, End): its length is End - Start and End itself is outside.</summary>
    [Fact]
    public void ARegionCoversItsStartButNotItsEnd()
    {
        var region = new HexRegion(10, 20, "data", Blue);

        Assert.Equal(10, region.Length);
        Assert.Equal(HexRegionKind.Data, region.Kind);
        Assert.False(region.Contains(9));
        Assert.True(region.Contains(10));
        Assert.True(region.Contains(19));
        Assert.False(region.Contains(20));
    }

    /// <summary>
    ///     Regions sort by start, then data before gap and emphasis at the same start, then by end; regions equal in
    ///     all of those keep the host's order.
    /// </summary>
    [Fact]
    public void RegionsSortByStartThenDataBeforeGaps()
    {
        var late = new HexRegion(50, 60, "late", Red);
        var gapAtZero = new HexRegion(0, 10, "gap 0", Gray, HexRegionKind.Gap);
        var dataAtZero = new HexRegion(0, 10, "data 0", Blue);
        var signaturesAt20 = new HexRegion(20, 30, "signatures 20", Red, HexRegionKind.Emphasis);
        var longDataAt20 = new HexRegion(20, 40, "long data 20", Blue);
        var shortDataAt20 = new HexRegion(20, 25, "short data 20", Red);
        var gapAt20 = new HexRegion(20, 22, "gap 20", Gray, HexRegionKind.Gap);

        var set = HexRegionSet.Create(
            [late, gapAtZero, dataAtZero, signaturesAt20, longDataAt20, shortDataAt20, gapAt20], []);

        Assert.Equal(new[] { dataAtZero, gapAtZero, shortDataAt20, longDataAt20, gapAt20, signaturesAt20, late },
            set.Regions);
    }

    /// <summary>Find hits from a region's start to the byte before its end and misses between and around regions.</summary>
    [Fact]
    public void FindHitsInsideAndMissesOutside()
    {
        var first = new HexRegion(0, 10, "first", Blue);
        var second = new HexRegion(20, 30, "second", Red);
        var set = HexRegionSet.Create([second, first], []);

        Assert.Same(first, set.Find(0));
        Assert.Same(first, set.Find(9));
        Assert.Null(set.Find(10));
        Assert.Null(set.Find(19));
        Assert.Same(second, set.Find(20));
        Assert.Same(second, set.Find(29));
        Assert.Null(set.Find(30));
        Assert.Null(set.Find(-1));
        Assert.Null(set.Find(long.MaxValue));
    }

    /// <summary>
    ///     Ten thousand adjacent 16-byte regions: every boundary resolves to its own region, and an offset past them
    ///     finds nothing rather than a made-up region.
    /// </summary>
    [Fact]
    public void FindResolvesEveryBoundaryOfManyRegions()
    {
        var regions = Enumerable.Range(0, 10_000)
            .Select(index => new HexRegion(index * 16L, (index * 16L) + 16, "record " + index, Blue))
            .ToArray();
        var set = HexRegionSet.Create(Enumerable.Reverse(regions), []);

        foreach (var index in new[] { 0, 1, 4999, 5000, 9998, 9999 })
        {
            Assert.Same(regions[index], set.Find(index * 16L));
            Assert.Same(regions[index], set.Find((index * 16L) + 15));
        }

        Assert.Null(set.Find(160_000));
    }

    /// <summary>
    ///     Overlaps go to the region that starts last: [10, 20) inside [0, 100) shows inside it, the outer region
    ///     resumes after it, and [90, 150) takes over from 90.
    /// </summary>
    [Fact]
    public void OverlapsGoToTheRegionThatStartsLast()
    {
        var outer = new HexRegion(0, 100, "outer", Blue);
        var inner = new HexRegion(10, 20, "inner", Red);
        var overlapping = new HexRegion(90, 150, "overlapping", Gray);
        var set = HexRegionSet.Create([overlapping, outer, inner], []);

        Assert.Same(outer, set.Find(5));
        Assert.Same(inner, set.Find(10));
        Assert.Same(inner, set.Find(19));
        Assert.Same(outer, set.Find(20));
        Assert.Same(outer, set.Find(50));
        Assert.Same(outer, set.Find(89));
        Assert.Same(overlapping, set.Find(90));
        Assert.Same(overlapping, set.Find(120));
        Assert.Null(set.Find(150));
    }

    /// <summary>
    ///     At the same start, data wins over a gap whatever the host's order; where the data ends, the longer gap
    ///     shows.
    /// </summary>
    [Fact]
    public void DataWinsOverAGapAtTheSameStart()
    {
        var gap = new HexRegion(0, 20, "gap", Gray, HexRegionKind.Gap);
        var data = new HexRegion(0, 10, "data", Blue);
        var set = HexRegionSet.Create([gap, data], []);

        Assert.Same(data, set.Find(0));
        Assert.Same(data, set.Find(9));
        Assert.Same(gap, set.Find(10));
        Assert.Same(gap, set.Find(19));
        Assert.Null(set.Find(20));
    }

    /// <summary>A span finds the owner of the first covered byte in it; spans that touch only an end find nothing.</summary>
    [Fact]
    public void FirstIntersectingFindsTheFirstCoveredByteOfASpan()
    {
        var first = new HexRegion(0, 10, "first", Blue);
        var second = new HexRegion(20, 30, "second", Red);
        var set = HexRegionSet.Create([first, second], []);

        Assert.Same(first, set.FirstIntersecting(5, 25));
        Assert.Same(second, set.FirstIntersecting(10, 25));
        Assert.Null(set.FirstIntersecting(10, 20));
        Assert.Same(second, set.FirstIntersecting(25, 26));
        Assert.Same(second, set.FirstIntersecting(15, 21));
        Assert.Null(set.FirstIntersecting(30, 40));
        Assert.Null(set.FirstIntersecting(5, 5));
        Assert.Null(set.FirstIntersecting(8, 3));
    }

    /// <summary>
    ///     The minimap fix: a one-byte region inside a 10 MiB pixel span is found by the span, though sampling the
    ///     span's first or last byte would miss it.
    /// </summary>
    [Fact]
    public void AOneByteRegionInsideAWideSpanIsFound()
    {
        var tiny = new HexRegion(5_000_123, 5_000_124, "tiny", Red);
        var set = HexRegionSet.Create([tiny], []);

        Assert.Same(tiny, set.FirstIntersecting(0, 10_485_760));
        Assert.Null(set.Find(0));
        Assert.Null(set.Find(10_485_759));
        Assert.Null(set.FirstIntersecting(5_000_124, 10_485_760));
    }

    /// <summary>Adjacent regions meet without overlap: the end of one is the start of the next.</summary>
    [Fact]
    public void EndIsExclusive()
    {
        var first = new HexRegion(0, 10, "first", Blue);
        var second = new HexRegion(10, 20, "second", Red);
        var set = HexRegionSet.Create([first, second], []);

        Assert.Same(first, set.Find(9));
        Assert.Same(second, set.Find(10));
        Assert.Same(first, set.FirstIntersecting(9, 10));
        Assert.Same(second, set.FirstIntersecting(10, 11));
        Assert.Null(set.Find(20));
    }

    /// <summary>An empty region is kept in the list but owns no byte.</summary>
    [Fact]
    public void AnEmptyRegionOwnsNoByte()
    {
        var empty = new HexRegion(5, 5, "empty", Red);
        var data = new HexRegion(0, 10, "data", Blue);
        var set = HexRegionSet.Create([empty, data], []);

        Assert.Equal(2, set.Regions.Count);
        Assert.Same(data, set.Find(5));
        Assert.Same(data, set.FirstIntersecting(5, 6));
    }

    /// <summary>The empty set has no regions or legend and finds nothing; an empty Create is empty too.</summary>
    [Fact]
    public void TheEmptySetFindsNothing()
    {
        var empty = HexRegionSet.Empty;

        Assert.Same(empty, HexRegionSet.Empty);
        Assert.True(empty.IsEmpty);
        Assert.Empty(empty.Regions);
        Assert.Empty(empty.Legend);
        Assert.Null(empty.Find(0));
        Assert.Null(empty.FirstIntersecting(0, long.MaxValue));
        Assert.True(HexRegionSet.Create([], []).IsEmpty);
        Assert.False(HexRegionSet.Create([new HexRegion(0, 1, "one", Blue)], []).IsEmpty);
    }

    /// <summary>The legend keeps the host's order and does not follow later changes to the host's list.</summary>
    [Fact]
    public void TheLegendKeepsTheHostsOrder()
    {
        var gap = new HexLegendEntry("Gap", Gray, HexRegionKind.Gap);
        var texture = new HexLegendEntry("Texture", Blue);
        List<HexLegendEntry> legend = [gap, texture];

        var set = HexRegionSet.Create([], legend);
        legend.Add(new HexLegendEntry("Audio", Red));

        Assert.Equal(new[] { gap, texture }, set.Legend);
    }

    /// <summary>Negative starts, ends before starts, null regions, labels and collections are refused.</summary>
    [Fact]
    public void CreateRefusesInvalidRegions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexRegionSet.Create([new HexRegion(-1, 5, "negative", Blue)], []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexRegionSet.Create([new HexRegion(10, 9, "backward", Blue)], []));
        Assert.Throws<ArgumentException>(() => HexRegionSet.Create([null!], []));
        Assert.Throws<ArgumentException>(() => HexRegionSet.Create([new HexRegion(0, 1, null!, Blue)], []));
        Assert.Throws<ArgumentException>(() => HexRegionSet.Create([], [new HexLegendEntry(null!, Blue)]));
        Assert.Throws<ArgumentNullException>(() => HexRegionSet.Create(null!, []));
        Assert.Throws<ArgumentNullException>(() => HexRegionSet.Create([], null!));
    }
}
