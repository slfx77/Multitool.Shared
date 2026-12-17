// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks the marker hit rule and ranking; each case has a control that a plausible wrong rule would fail.</summary>
public sealed class MapMarkerHitTestTests
{
    /// <summary>The nearer marker wins although it was drawn first.</summary>
    /// <remarks>Control: a "topmost marker wins" rule picks marker 1, drawn last.</remarks>
    [Fact]
    public void NearestMarkerWinsOverDrawingOrder()
    {
        var document = Document(Layer("a", Marker(2, 3, 0), Marker(1, 10, 0)));
        var hits = Query(document, Context(0, 0, 1, "a"));
        Assert.Equal(new ulong[] { 2, 1 }, hits.Select(static hit => hit.Marker.Id));
        Assert.Equal(3, hits[0].Distance);
        Assert.Equal("a", hits[0].LayerId);
        Assert.False(hits[0].IsFootprintHit);
    }

    /// <summary>Equal distances fall back to drawing order: the marker drawn last, then the layer drawn last, wins.</summary>
    /// <remarks>Control: a "first found" rule picks marker 1 and marker 3.</remarks>
    [Fact]
    public void EqualDistancesFallBackToTheMarkerDrawnLast()
    {
        var within = Document(Layer("a", Marker(1, 5, 0), Marker(2, -5, 0)));
        Assert.Equal(new ulong[] { 2, 1 }, Query(within, Context(0, 0, 1, "a")).Select(static hit => hit.Marker.Id));
        var across = Document(Layer("a", Marker(3, 0, 5)), Layer("b", Marker(4, 0, -5)));
        var hits = Query(across, Context(0, 0, 1, "a", "b"));
        Assert.Equal(new ulong[] { 4, 3 }, hits.Select(static hit => hit.Marker.Id));
        Assert.Equal(1, hits[0].LayerIndex);
    }

    /// <summary>A higher hit priority wins even when farther, as map markers win over placed objects on a click.</summary>
    /// <remarks>Control: nearest-first alone picks the object marker; equal priorities restore nearest-first.</remarks>
    [Fact]
    public void HigherPriorityLayerWinsEvenWhenFarther()
    {
        var objects = Layer("objects", new MapMarkerStyle { HitPriority = 1 }, Marker(1, 1, 0));
        var markers = Layer("markers", new MapMarkerStyle { HitPriority = 2 }, Marker(2, 8, 0));
        Assert.Equal(new ulong[] { 2, 1 },
            Query(Document(markers, objects), Context(0, 0, 1, "objects", "markers"))
                .Select(static hit => hit.Marker.Id));
        var equal = Layer("markers", Marker(2, 8, 0));
        Assert.Equal(new ulong[] { 1, 2 },
            Query(Document(equal, Layer("objects", Marker(1, 1, 0))), Context(0, 0, 1, "objects", "markers"))
                .Select(static hit => hit.Marker.Id));
    }

    /// <summary>A small footprint ranks before a large one under it, even when the large one's center is nearer.</summary>
    /// <remarks>Control: nearest-first picks the large marker 1 (distance 20 against 80).</remarks>
    [Fact]
    public void SmallFootprintsRankBeforeLargeOnes()
    {
        var style = new MapMarkerStyle
        {
            FootprintMinimumScale = .07, FootprintPadding = 5, SmallFootprintArea = 1_000_000
        };
        var large = Marker(1, 0, 0, new MapMarkerFootprint(-600, -600, 600, 600));
        var small = Marker(2, 100, 0, new MapMarkerFootprint(-100, -20, 100, 20));
        var hits = Query(Document(Layer("objects", style, large, small)), Context(20, 0, .1, "objects"));
        Assert.Equal(new ulong[] { 2, 1 }, hits.Select(static hit => hit.Marker.Id));
        Assert.All(hits, static hit => Assert.True(hit.IsFootprintHit));
        Assert.Equal(80, hits[0].Distance);
    }

    /// <summary>The footprint turns with the heading from map +X toward map +Y.</summary>
    /// <remarks>Control: an unrotated test hits (8, 0); a reversed rotation hits (0, -8).</remarks>
    [Fact]
    public void RotatedFootprintFollowsTheHeading()
    {
        var style = new MapMarkerStyle { FootprintMinimumScale = 0 };
        var marker = new MapMarker(1, default, "wall", heading: Math.PI / 2,
            footprint: new MapMarkerFootprint(0, -1, 10, 1));
        var document = Document(Layer("a", style, marker));
        Assert.True(Assert.Single(Query(document, Context(0, 8, 1, "a"))).IsFootprintHit);
        Assert.Empty(Query(document, Context(8, 0, 1, "a")));
        Assert.Empty(Query(document, Context(0, -8, 1, "a")));
    }

    /// <summary>Zoom gates the layer and switches between dot and footprint hit rules exactly at the style thresholds.</summary>
    /// <remarks>
    ///     Values are BMT's placed-object constants: drawn above 0.05, boxes above 0.07, 30-pixel dots, a 12-pixel
    ///     fallback and 5-pixel box padding. Controls: the edge cases one map unit outside each converted extent miss.
    /// </remarks>
    [Fact]
    public void ZoomGatesAndFootprintSwitchFollowTheStyle()
    {
        var style = new MapMarkerStyle
        {
            MinimumScale = .05, FootprintMinimumScale = .07, HitRadius = 30, MinimumHitRadius = 12,
            FootprintPadding = 5, Diameter = 4
        };
        var boxed = Marker(1, 0, 0, new MapMarkerFootprint(-100, -100, 100, 100));
        var bare = Marker(2, 1000, 0);
        var document = Document(Layer("objects", style, boxed, bare));
        Assert.Empty(Query(document, Context(150, 0, .05, "objects")));
        var dot = Assert.Single(Query(document, Context(150, 0, .06, "objects")));
        Assert.False(dot.IsFootprintHit);
        Assert.Equal(1UL, dot.Marker.Id);
        Assert.True(Assert.Single(Query(document, Context(150, 0, .1, "objects"))).IsFootprintHit);
        Assert.Empty(Query(document, Context(151, 0, .1, "objects")));
        Assert.Equal(2UL, Assert.Single(Query(document, Context(1110, 0, .1, "objects"))).Marker.Id);
        Assert.Empty(Query(document, Context(1130, 0, .1, "objects")));
        Assert.Equal(2UL, Assert.Single(Query(document, Context(1290, 0, .06, "objects"))).Marker.Id);
    }

    /// <summary>The zoom-aware hit radius follows the drawn marker, with a floor, as BMT's marker metrics do.</summary>
    [Fact]
    public void ZoomAwareHitRadiusMatchesTheMarkerMetricsRule()
    {
        var style = new MapMarkerStyle
        {
            Diameter = 16, IconScale = 1.5, FullSizeScale = .05, MinimumSizeFactor = .55, HitRadius = 20,
            MinimumHitRadius = 12
        };
        // Half way to full size: factor 0.775, scaled radius 15.5 beats the icon's half height 9.3 and the floor 12.
        Assert.Equal(15.5, style.ResolveHitRadius(.025), 12);
        Assert.Equal(12.4, style.ResolveDiameter(.025), 12);
        // At scale zero the 11-pixel scaled radius falls under the 12-pixel floor; beyond full size the factor stays one.
        Assert.Equal(12, style.ResolveHitRadius(0));
        Assert.Equal(20, style.ResolveHitRadius(1));
        // A constant-size style's radius covers its art: half of a 64-pixel icon.
        Assert.Equal(32, new MapMarkerStyle { Diameter = 64 }.ResolveHitRadius(.001));
        var document = Document(Layer("markers", style, Marker(1, 0, 0)));
        Assert.Single(Query(document, Context(15.5 / .025 - 1, 0, .025, "markers")));
        Assert.Empty(Query(document, Context(15.5 / .025 + 1, 0, .025, "markers")));
    }

    /// <summary>
    ///     Hidden layers and categories, disabled markers and unselectable layers are skipped; uncategorized markers are
    ///     never filtered by category.
    /// </summary>
    [Fact]
    public void HiddenLayersCategoriesAndDisabledMarkersAreSkipped()
    {
        var disabled = new MapMarker(3, default, "off", flags: MapMarkerStates.Disabled);
        var document = Document(Layer("a", Marker(1, 0, 0, category: 1), Marker(2, 0, 0), disabled));
        Assert.Empty(Query(document, Context(0, 0, 1)));
        var all = Query(document, Context(0, 0, 1, "a"));
        Assert.Equal(new ulong[] { 2, 1 }, all.Select(static hit => hit.Marker.Id));
        var filtered = new MapInspectionContext(default, 0, new HashSet<string> { "a" })
        {
            Scale = 1, VisibleCategories = new HashSet<string> { "actor" }, IncludeDisabled = true
        };
        Assert.Equal(new ulong[] { 3, 2 }, Query(document, filtered).Select(static hit => hit.Marker.Id));
        var contextOnly = Document(Layer("a", new MapMarkerStyle { Selectable = false }, Marker(1, 0, 0)));
        Assert.Empty(Query(contextOnly, Context(0, 0, 1, "a")));
    }

    /// <summary>A visible superseding layer removes the layers it replaces from hit testing.</summary>
    [Fact]
    public void SupersededLayersAreNotHit()
    {
        var objects = Layer("objects", Marker(1, 0, 0));
        var rendered = new MapLayer("rendered", "Rendered", [], []) { SupersedesLayerIds = ["objects"] };
        var document = Document(objects, rendered);
        Assert.Empty(Query(document, Context(0, 0, 1, "objects", "rendered")));
        Assert.Single(Query(document, Context(0, 0, 1, "objects")));
    }

    /// <summary>Sources are queried around the point, widened by their footprint reach, and their markers validated.</summary>
    [Fact]
    public void MarkerSourcesAreQueriedAroundThePointAndValidated()
    {
        var source = new TestMarkerSource(250, Marker(9, 3, 0));
        var layer = new MapLayer("objects", "Objects", [], []) { Markers = [Marker(8, -3, 0)], MarkerSource = source };
        var hits = Query(Document(layer), Context(0, 0, 1, "objects"));
        // Equal distance: the source marker is drawn after the materialized one, so it ranks first.
        Assert.Equal(new ulong[] { 9, 8 }, hits.Select(static hit => hit.Marker.Id));
        var area = Assert.Single(source.Areas);
        Assert.Equal(new MapPoint(0, 0), area.Center);
        Assert.Equal(500, area.Width, 9);
        Assert.Throws<InvalidDataException>(() => QuerySource(new TestMarkerSource(0, default(MapMarker))));
        Assert.Throws<InvalidDataException>(() => QuerySource(new TestMarkerSource(0, Marker(1, 0, 0, category: 7))));
        Assert.Throws<InvalidDataException>(() => QuerySource(new TestMarkerSource(double.NaN)));
    }

    /// <summary>Area-filtered sources retain hits near every rotated padded corner, matching materialized markers.</summary>
    /// <param name="x">The horizontal query position.</param>
    /// <param name="y">The vertical query position.</param>
    /// <param name="useTolerance">Whether the context tolerance supplies the padding instead of the style.</param>
    [Theory]
    [InlineData(28, 0, false)]
    [InlineData(0, 28, false)]
    [InlineData(-28, 0, true)]
    [InlineData(0, -28, true)]
    public void StreamedRotatedPaddingMatchesMaterializedFootprint(double x, double y, bool useTolerance)
    {
        var footprint = new MapMarkerFootprint(-10, -10, 10, 10);
        var marker = new MapMarker(1, default, "rotated", heading: Math.PI / 4, footprint: footprint);
        var style = new MapMarkerStyle { FootprintMinimumScale = 0, FootprintPadding = useTolerance ? 0 : 10 };
        var source = new AreaFilteredMarkerSource(marker, footprint.Radius);
        var materialized = Document(Layer("objects", style, marker));
        var streamed = Document(new MapLayer("objects", "Objects", [], [])
        {
            MarkerStyle = style, MarkerSource = source
        });
        var context = new MapInspectionContext(new MapPoint(x, y), useTolerance ? 10 : 0,
            new HashSet<string> { "objects" }) { Scale = 1 };
        var expected = Assert.Single(Query(materialized, context));
        var actual = Assert.Single(Query(streamed, context));
        Assert.True(expected.IsFootprintHit);
        Assert.Equal(expected, actual);
        Assert.True(Assert.Single(source.Areas).Contains(marker.Position));

        // The diagonal query expansion must not expand the final footprint hit rule itself.
        var outside = new MapInspectionContext(new MapPoint(x * 29 / 28, y * 29 / 28), context.Tolerance,
            context.VisibleLayers) { Scale = 1 };
        Assert.Empty(Query(materialized, outside));
        Assert.Empty(Query(streamed, outside));
    }

    /// <summary>Hit-tests the origin of a document whose only layer is backed by a marker source.</summary>
    /// <param name="source">The marker source.</param>
    /// <returns>The hits.</returns>
    private static IReadOnlyList<MapMarkerHit> QuerySource(IMapMarkerSource source)
    {
        return Query(Document(new MapLayer("o", "O", [], []) { MarkerSource = source }), Context(0, 0, 1, "o"));
    }

    /// <summary>Without a scale the tolerance is the radius and style zoom gates do not apply.</summary>
    [Fact]
    public void WithoutAScaleTheToleranceIsTheRadius()
    {
        var document = Document(Layer("a", new MapMarkerStyle { MinimumScale = 10 }, Marker(1, 2, 0)));
        Assert.Single(Query(document, new MapInspectionContext(default, 2, new HashSet<string> { "a" })));
        Assert.Empty(Query(document, new MapInspectionContext(default, 1.5, new HashSet<string> { "a" })));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapInspectionContext(default, 0, new HashSet<string>()) { Scale = 0 });
    }

    /// <summary>At most 64 hits are returned, best first, so a repeated click can cycle through them.</summary>
    [Fact]
    public void ResultsAreCappedAtSixtyFourBestFirst()
    {
        var markers = Enumerable.Range(1, 70).Select(static index => Marker((ulong)index, index, 0)).ToArray();
        var hits = Query(Document(Layer("a", new MapMarkerStyle { HitRadius = 100 }, markers)), Context(0, 0, 1, "a"));
        Assert.Equal(MapMarkerHitTest.MaximumResults, hits.Count);
        Assert.Equal(1UL, hits[0].Marker.Id);
        Assert.Equal(64UL, hits[^1].Marker.Id);
    }

    /// <summary>Runs a query with the test cancellation token.</summary>
    /// <param name="document">The document.</param>
    /// <param name="context">The context.</param>
    /// <returns>The hits.</returns>
    private static IReadOnlyList<MapMarkerHit> Query(MapDocument document, MapInspectionContext context)
    {
        return MapMarkerHitTest.Query(document, context, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a context with a known scale and zero tolerance.</summary>
    /// <param name="x">The point's X.</param>
    /// <param name="y">The point's Y.</param>
    /// <param name="scale">The view scale.</param>
    /// <param name="visible">The visible layer identities.</param>
    /// <returns>A context.</returns>
    private static MapInspectionContext Context(double x, double y, double scale, params string[] visible)
    {
        return new MapInspectionContext(new MapPoint(x, y), 0, new HashSet<string>(visible)) { Scale = scale };
    }

    /// <summary>Creates a document with a two-category legend.</summary>
    /// <param name="layers">The layers.</param>
    /// <returns>A document.</returns>
    private static MapDocument Document(params MapLayer[] layers)
    {
        var legend = new MapLegend([
            new MapCategory("actor", "Actor", Vector4.One), new MapCategory("static", "Static", Vector4.One)
        ]);
        return new MapDocument(new InspectionDomain(new object(), 1, new object(), new object(), new object(), 1),
            new MapCoordinateSpace("world", null, "units"), new MapRectangle(-1000, -1000, 4000, 2000), layers, legend);
    }

    /// <summary>Creates a layer with the default style.</summary>
    /// <param name="id">The layer identity.</param>
    /// <param name="markers">The markers.</param>
    /// <returns>A layer.</returns>
    private static MapLayer Layer(string id, params MapMarker[] markers)
    {
        return Layer(id, MapMarkerStyle.Default, markers);
    }

    /// <summary>Creates a layer with a style.</summary>
    /// <param name="id">The layer identity.</param>
    /// <param name="style">The style.</param>
    /// <param name="markers">The markers.</param>
    /// <returns>A layer.</returns>
    private static MapLayer Layer(string id, MapMarkerStyle style, params MapMarker[] markers)
    {
        return new MapLayer(id, id, [], []) { Markers = markers, MarkerStyle = style };
    }

    /// <summary>Creates a marker.</summary>
    /// <param name="id">The identity.</param>
    /// <param name="x">The X position.</param>
    /// <param name="y">The Y position.</param>
    /// <param name="footprint">The optional footprint.</param>
    /// <param name="category">The legend ordinal.</param>
    /// <returns>A marker.</returns>
    private static MapMarker Marker(ulong id, double x, double y, MapMarkerFootprint? footprint = null,
        int category = -1)
    {
        return new MapMarker(id, new MapPoint(x, y), "m", category, footprint: footprint);
    }

    /// <summary>A marker source returning fixed markers and recording the areas it was asked for.</summary>
    /// <param name="maximumFootprintRadius">The reported footprint reach.</param>
    /// <param name="markers">The markers every query returns.</param>
    private sealed class TestMarkerSource(double maximumFootprintRadius, params MapMarker[] markers) : IMapMarkerSource
    {
        /// <summary>Gets the queried areas in call order.</summary>
        internal List<MapRectangle> Areas { get; } = [];

        /// <summary>Gets the fixed generation.</summary>
        public long Generation => 1;

        /// <summary>Gets the reported footprint reach.</summary>
        public double MaximumFootprintRadius => maximumFootprintRadius;

        /// <summary>Records the area and appends every marker.</summary>
        /// <param name="area">The queried area.</param>
        /// <param name="results">The caller's collection.</param>
        /// <param name="cancellationToken">The query cancellation.</param>
        void IMapMarkerSource.Query(MapRectangle area, ICollection<MapMarker> results,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Areas.Add(area);
            foreach (var marker in markers)
            {
                results.Add(marker);
            }
        }
    }

    /// <summary>An indexed-source stand-in that returns a marker only when its position intersects the query area.</summary>
    /// <param name="marker">The original marker.</param>
    /// <param name="maximumFootprintRadius">The unpadded footprint radius reported by the source.</param>
    private sealed class AreaFilteredMarkerSource(MapMarker marker, double maximumFootprintRadius) : IMapMarkerSource
    {
        /// <summary>Gets the areas supplied to the index in call order.</summary>
        internal List<MapRectangle> Areas { get; } = [];

        /// <summary>Gets the immutable source generation.</summary>
        public long Generation => 1;

        /// <summary>Gets the unpadded radius used to expand the spatial query.</summary>
        public double MaximumFootprintRadius => maximumFootprintRadius;

        /// <summary>Appends the original marker only when its center is inside the requested inclusive area.</summary>
        /// <param name="area">The candidate area.</param>
        /// <param name="results">The caller's collection.</param>
        /// <param name="cancellationToken">Cancels the query before publication.</param>
        void IMapMarkerSource.Query(MapRectangle area, ICollection<MapMarker> results,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Areas.Add(area);
            if (area.Contains(marker.Position))
            {
                results.Add(marker);
            }
        }
    }
}
