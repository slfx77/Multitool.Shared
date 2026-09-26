// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks raster visibility against explicit source alpha, placement order and stable occurrence identities.</summary>
public sealed class MapRasterInspectionTests
{
    /// <summary>Transparent holes reveal the back occurrence while opaque foreground pixels hide it.</summary>
    [Fact]
    public void TransparentHolesAndOpaqueOcclusionFollowSourcePixels()
    {
        var domain = Domain(2);
        var bounds = new MapRectangle(0, 0, 2, 1);
        var provider = new MapRasterInspection(domain, bounds,
        [
            Placement(domain, 0, bounds, Coverage(255, 255)),
            Placement(domain, 1, bounds, Coverage(0, 255))
        ], cancellationToken: TestContext.Current.CancellationToken);
        var hole = Assert.Single(provider.Query(Context(.25, .5), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, hole.Target.OccurrenceIndex);
        Assert.Equal(InspectionHitKind.RasterPixel, hole.Kind);
        Assert.Null(hole.PrimitiveIndex);
        var foreground = Assert.Single(provider.Query(Context(1.25, .5), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, foreground.Target.OccurrenceIndex);
        Assert.Equal(InspectionHitKind.RasterPixel, foreground.Kind);
    }

    /// <summary>Every partial-alpha contributor remains selectable before the first fully opaque pixel.</summary>
    [Fact]
    public void TranslucentPixelsRetainVisibleContributorsInPainterOrder()
    {
        var domain = Domain(4);
        var bounds = new MapRectangle(0, 0, 1, 1);
        var provider = new MapRasterInspection(domain, bounds,
        [
            Placement(domain, 0, bounds, Coverage(255)),
            Placement(domain, 1, bounds, Coverage(255)),
            Placement(domain, 2, bounds, Coverage(1)),
            Placement(domain, 3, bounds, Coverage(254))
        ], cancellationToken: TestContext.Current.CancellationToken);
        var hits = provider.Query(Context(.5, .5), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([3, 2, 1], hits.Select(hit => hit.Target.OccurrenceIndex));
        Assert.All(hits, hit => Assert.Equal(InspectionHitKind.RasterPixel, hit.Kind));
    }

    /// <summary>Missing coverage stays a qualified fallback, never an invented opaque blocker.</summary>
    [Fact]
    public void UnknownCoverageDoesNotHideKnownPixels()
    {
        var domain = Domain(2);
        var bounds = new MapRectangle(0, 0, 1, 1);
        var provider = new MapRasterInspection(domain, bounds,
            [Placement(domain, 0, bounds, Coverage(255)), Placement(domain, 1, bounds, null)], cancellationToken: TestContext.Current.CancellationToken);
        var hits = provider.Query(Context(.5, .5), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0], hits.Select(hit => hit.Target.OccurrenceIndex));
        Assert.Equal(InspectionHitKind.Bounds, hits[0].Kind);
        Assert.Equal(InspectionHitKind.RasterPixel, hits[1].Kind);
    }

    /// <summary>Clipping and scaling preserve original pixel coordinates instead of stretching the remaining mask.</summary>
    [Fact]
    public void ClippingDoesNotRemapOverhangingSourcePixels()
    {
        var domain = Domain(1);
        var provider = new MapRasterInspection(domain, new MapRectangle(0, 0, 4, 2),
            [Placement(domain, 0, new MapRectangle(-2, 0, 4, 2), Coverage(255, 0))], cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(provider.Query(Context(.5, 1), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(provider.Query(Context(-.01, 1, 10), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(provider.Query(Context(4, 1, 10), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(provider.Query(Context(1, 2, 10), cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Padding is explicitly a fallback, does not occlude, and never searches inside a transparent hole.</summary>
    [Fact]
    public void ToleranceUsesQualifiedEdgeEvidenceWithoutClosingHoles()
    {
        var domain = Domain(2);
        var clip = new MapRectangle(0, 0, 5, 5);
        var provider = new MapRasterInspection(domain, clip,
        [
            Placement(domain, 0, clip, Coverage(255)),
            Placement(domain, 1, new MapRectangle(1, 1, 2, 2), Coverage(0, 255))
        ], cancellationToken: TestContext.Current.CancellationToken);
        var padded = provider.Query(Context(3.1, 2, .2), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0], padded.Select(hit => hit.Target.OccurrenceIndex));
        Assert.Equal(InspectionHitKind.Bounds, padded[0].Kind);
        Assert.Equal(InspectionHitKind.RasterPixel, padded[1].Kind);
        Assert.Equal(0, Assert.Single(provider.Query(Context(.9, 2, .2), cancellationToken: TestContext.Current.CancellationToken)).Target.OccurrenceIndex);
        Assert.Equal(0, Assert.Single(provider.Query(Context(1.9, 2, 10), cancellationToken: TestContext.Current.CancellationToken)).Target.OccurrenceIndex);
    }

    /// <summary>Hidden layers and fully clipped art cannot occlude visible occurrences.</summary>
    [Fact]
    public void LayerVisibilityAndRoomClippingExcludeOccluders()
    {
        var domain = Domain(3);
        var bounds = new MapRectangle(0, 0, 2, 2);
        var provider = new MapRasterInspection(domain, bounds,
        [
            Placement(domain, 0, bounds, Coverage(255)),
            new(new InspectionTarget(domain, 1), "hidden", bounds, Coverage(255)),
            Placement(domain, 2, new MapRectangle(10, 10, 2, 2), Coverage(255))
        ], cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, Assert.Single(provider.Query(Context(.5, .5, 100), cancellationToken: TestContext.Current.CancellationToken)).Target.OccurrenceIndex);
        Assert.Empty(provider.Query(new MapInspectionContext(new MapPoint(.5, .5), 0, new HashSet<string>()), cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Repeated art shares masks but not target identity; repeated fragments of one target return once.</summary>
    [Fact]
    public void SharedArtworkRetainsOccurrencesAndDeduplicatesFragments()
    {
        var domain = Domain(2);
        var bounds = new MapRectangle(0, 0, 1, 1);
        var shared = Coverage(128);
        var placements = new[]
        {
            Placement(domain, 0, bounds, shared), Placement(domain, 1, bounds, shared),
            Placement(domain, 1, bounds, shared)
        };
        var provider = new MapRasterInspection(domain, bounds, placements, cancellationToken: TestContext.Current.CancellationToken);
        placements[2] = Placement(domain, 0, bounds, Coverage(255));
        var hits = provider.Query(Context(.5, .5), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Same(domain, provider.Domain);
        Assert.Equal([1, 0], hits.Select(hit => hit.Target.OccurrenceIndex));
        Assert.All(hits, hit => Assert.Same(domain, hit.Target.Domain));
    }

    /// <summary>A later exact fragment upgrades earlier fallback evidence for the same original target.</summary>
    [Fact]
    public void ExactFragmentUpgradesPreviouslySelectedBounds()
    {
        var domain = Domain(2);
        var bounds = new MapRectangle(0, 0, 4, 4);
        var provider = new MapRasterInspection(domain, bounds,
        [
            Placement(domain, 0, bounds, Coverage(255)),
            Placement(domain, 1, bounds, Coverage(255)),
            Placement(domain, 1, new MapRectangle(2, 0, 2, 4), Coverage(255))
        ], cancellationToken: TestContext.Current.CancellationToken);
        var hit = Assert.Single(provider.Query(Context(1.9, 1, .2), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, hit.Target.OccurrenceIndex);
        Assert.Equal(InspectionHitKind.RasterPixel, hit.Kind);
    }

    /// <summary>The hit cap remains bounded even when every placement is only a conservative fallback.</summary>
    [Fact]
    public void OverlapResultsAreBoundedWithoutRenumberingTargets()
    {
        var domain = Domain(100);
        var bounds = new MapRectangle(0, 0, 1, 1);
        var placements = Enumerable.Range(0, 100).Select(index => Placement(domain, index, bounds, null)).ToArray();
        var hits = new MapRasterInspection(domain, bounds, placements, cancellationToken: TestContext.Current.CancellationToken).Query(Context(.5, .5), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(MapRasterInspection.MaximumResults, hits.Count);
        Assert.Equal(99, hits[0].Target.OccurrenceIndex);
        Assert.Equal(36, hits[^1].Target.OccurrenceIndex);
    }

    /// <summary>Replacement domains, uninitialized clips and canceled work cannot produce retained stale evidence.</summary>
    [Fact]
    public void AdmissionAndQueriesRejectInvalidOrCanceledOwnership()
    {
        var domain = Domain(1);
        var bounds = new MapRectangle(0, 0, 1, 1);
        var placement = Placement(domain, 0, bounds, Coverage(255));
        Assert.Throws<ArgumentException>(() => new MapRasterInspection(Domain(1), bounds, [placement], cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterInspection(domain, default, [placement], cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterInspectionPlacement(placement.Target, "visible", default));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => new MapRasterInspection(domain, bounds, [placement], cancellationToken: canceled.Token));
        var provider = new MapRasterInspection(domain, bounds, [placement], cancellationToken: TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => provider.Query(Context(.5, .5), canceled.Token));
    }

    /// <summary>Repeated artwork costs one retained mask while distinct masks must fit the complete provider budget.</summary>
    [Fact]
    public void UniqueCoverageBudgetCountsSharedMasksOnce()
    {
        var domain = Domain(2);
        var bounds = new MapRectangle(0, 0, 5, 1);
        var mask = Coverage(128, 128, 128, 128, 128);
        Assert.Equal(2, mask.StorageBytes);
        var first = Placement(domain, 0, bounds, mask);
        var shared = Placement(domain, 1, bounds, mask);
        var provider = new MapRasterInspection(domain, bounds, [first, shared], maximumCoverageBytes: 2, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, provider.Query(Context(.5, .5), cancellationToken: TestContext.Current.CancellationToken).Count);
        var separate = Placement(domain, 1, bounds, Coverage(128, 128, 128, 128, 128));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapRasterInspection(domain, bounds, [first, separate], maximumCoverageBytes: 3, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterInspection(domain, bounds, [first], maximumCoverageBytes: 0, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterInspection(domain, bounds, [], maximumCoverageBytes: -1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterInspection(domain, bounds, [],
            maximumCoverageBytes: MapRasterInspection.MaximumCoverageBytes + 1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Single(new MapRasterInspection(domain, bounds,
            [Placement(domain, 0, bounds, null)], maximumCoverageBytes: 0, cancellationToken: TestContext.Current.CancellationToken).Query(Context(.5, .5), cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Builds exact, independent RGBA alpha fixtures with irrelevant color values.</summary>
    /// <param name="alpha">The ordered single-row source alpha bytes.</param>
    /// <returns>The production mask packed from those original bytes.</returns>
    private static MapRasterCoverage Coverage(params byte[] alpha)
    {
        var rgba = new byte[alpha.Length * 4];
        for (var index = 0; index < alpha.Length; index++) rgba[index * 4 + 3] = alpha[index];
        return MapRasterCoverage.Create(new DecodedImage(alpha.Length, 1, rgba), cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a distinct source mapping with original occurrence ordinals.</summary>
    /// <param name="count">The target count.</param><returns>A fresh source identity.</returns>
    private static InspectionDomain Domain(int count) => new(new object(), 1, new object(), new object(), new object(), count);

    /// <summary>Builds one visible source occurrence without assigning identity from artwork.</summary>
    /// <param name="domain">The original source mapping.</param><param name="index">The source ordinal.</param>
    /// <param name="bounds">The full image footprint.</param><param name="coverage">Optional source alpha.</param>
    /// <returns>The immutable placement.</returns>
    private static MapRasterInspectionPlacement Placement(InspectionDomain domain, int index, MapRectangle bounds,
        MapRasterCoverage? coverage) => new(new InspectionTarget(domain, index), "visible", bounds, coverage);

    /// <summary>Creates a query with one visible application-supplied layer.</summary>
    /// <param name="x">Map X.</param><param name="y">Map Y.</param><param name="tolerance">Fallback padding.</param>
    /// <returns>The copied query context.</returns>
    private static MapInspectionContext Context(double x, double y, double tolerance = 0) =>
        new(new MapPoint(x, y), tolerance, new HashSet<string> { "visible" });
}
