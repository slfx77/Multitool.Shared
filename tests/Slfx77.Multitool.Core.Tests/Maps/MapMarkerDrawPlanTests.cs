// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Checks that the marker draw plan draws exactly what the hit test can hit, with the World tab's culling margin,
///     label rules and metrics; each case has a control a plausible wrong rule would fail.
/// </summary>
public sealed class MapMarkerDrawPlanTests
{
    /// <summary>
    ///     Draw and hit share the exclusive zoom gate: at exactly 0.05 neither draws nor hits, one representable step
    ///     above both do.
    /// </summary>
    /// <remarks>Control: an inclusive gate (the World tab's hit test at exactly 0.05) draws or hits at 0.05.</remarks>
    [Fact]
    public void ZoomGateMatchesTheHitTestExactly()
    {
        var style = new MapMarkerStyle { MinimumScale = .05, HitRadius = 30 };
        var document = Document(Layer("objects", style, Marker(1, 0, 0)));
        foreach (var scale in new[] { .04, .05, Math.BitIncrement(.05), .06, 1 })
        {
            var drawn = Build(document, scale).Count;
            var hit = MapMarkerHitTest.Query(document, Context(0, 0, scale, "objects"),
                TestContext.Current.CancellationToken).Count;
            Assert.Equal(scale > .05 ? 1 : 0, drawn);
            Assert.Equal(drawn, hit);
        }
    }

    /// <summary>Footprints replace dots exactly where the hit test starts testing footprints.</summary>
    /// <remarks>Control: an inclusive footprint gate draws the outline at exactly 0.07 while hits still use radii.</remarks>
    [Fact]
    public void FootprintSwitchMatchesTheHitTest()
    {
        var style = new MapMarkerStyle { MinimumScale = .05, FootprintMinimumScale = .07, HitRadius = 30 };
        var marker = Marker(1, 0, 0, new MapMarkerFootprint(-100, -100, 100, 100));
        var document = Document(Layer("objects", style, marker));
        foreach (var scale in new[] { .06, .07, Math.BitIncrement(.07), .1 })
        {
            var item = Assert.Single(Build(document, scale));
            var hit = Assert.Single(MapMarkerHitTest.Query(document, Context(0, 0, scale, "objects"),
                TestContext.Current.CancellationToken));
            Assert.Equal(scale > .07, item.DrawsFootprint);
            Assert.Equal(item.DrawsFootprint, hit.IsFootprintHit);
        }
    }

    /// <summary>
    ///     Labels need a scale strictly above the label threshold and non-empty text, and stop at the layer's cap in
    ///     drawing order; each layer has its own cap.
    /// </summary>
    /// <remarks>
    ///     Controls: a document-wide cap leaves the second layer unlabeled; counting empty labels toward the cap labels
    ///     only 249 named markers; an inclusive threshold labels at exactly 0.05.
    /// </remarks>
    [Fact]
    public void LabelsFollowTheirThresholdTextAndPerLayerCap()
    {
        var style = new MapMarkerStyle { LabelMinimumScale = .05, MaximumLabels = 250 };
        var crowded = Enumerable.Range(0, 300)
            .Select(static index => new MapMarker((ulong)index + 1, new MapPoint(index * 10, 0),
                index == 3 ? "" : "m" + index))
            .ToArray();
        var second = Enumerable.Range(0, 10)
            .Select(static index => Marker(1000 + (ulong)index, index * 10, 50))
            .ToArray();
        var document = Document(Layer("a", style, crowded), Layer("b", style, second));
        Assert.DoesNotContain(Build(document, .05, "a", "b"), static item => item.DrawsLabel);
        var items = Build(document, .06, "a", "b");
        Assert.Equal(310, items.Count);
        var first = items.Where(static item => item.LayerIndex == 0).ToArray();
        Assert.Equal(250, first.Count(static item => item.DrawsLabel));
        Assert.False(first[3].DrawsLabel);
        Assert.True(first[250].DrawsLabel);
        Assert.False(first[251].DrawsLabel);
        Assert.Equal(10, items.Count(static item => item.LayerIndex == 1 && item.DrawsLabel));
    }

    /// <summary>
    ///     A marker is culled outside the viewport widened by max(hit radius, icon height * 2) / scale, edges included,
    ///     and by its footprint radius when the footprint is drawn.
    /// </summary>
    /// <remarks>
    ///     A constant 16-DIP marker with icon scale 1.5 and hit radius 20 has a 48-DIP margin; the 800-DIP view at scale 1
    ///     shows x from -400 to 400. Controls: a hit-radius margin culls x = 448, no margin culls x = 401.
    /// </remarks>
    [Fact]
    public void CullingUsesTheWorldTabMarginEdgesIncluded()
    {
        var style = new MapMarkerStyle
        {
            Diameter = 16, IconScale = 1.5, HitRadius = 20, MinimumHitRadius = 12, FootprintMinimumScale = 0
        };
        var wall = new MapMarkerFootprint(-700, -10, 700, 10);
        var document = Document(Layer("a", style, Marker(1, 448, 0), Marker(2, 448.5, 0), Marker(3, -448, 300),
            Marker(4, 1000, 0), Marker(5, 1000, 100, wall)));
        Assert.Equal(new ulong[] { 1, 3, 5 }, Build(document, 1).Select(static item => item.Marker.Id));
    }

    /// <summary>Hidden categories and disabled markers leave both the drawing and the hits, alike.</summary>
    /// <remarks>
    ///     Control: filtering only one of the two paths makes the identity sets differ; without a category filter all
    ///     three enabled markers are drawn.
    /// </remarks>
    [Fact]
    public void LegendAndDisabledFiltersApplyToDrawingAndHits()
    {
        var style = new MapMarkerStyle { HitRadius = 100, DisabledOpacity = .4 };
        var document = Document(Layer("a", style, Marker(1, 0, 0, category: 0), Marker(2, 1, 0, category: 1),
            Marker(3, 2, 0), new MapMarker(4, new MapPoint(3, 0), "off", flags: MapMarkerStates.Disabled)));
        var categories = new HashSet<string> { "static" };
        foreach (var includeDisabled in new[] { false, true })
        {
            var drawn = new List<MapMarkerDrawItem>();
            MapMarkerDrawPlan.Build(document, View(1), new HashSet<string> { "a" }, categories, includeDisabled,
                drawn, TestContext.Current.CancellationToken);
            var context = new MapInspectionContext(default, 0, new HashSet<string> { "a" })
            {
                Scale = 1, VisibleCategories = categories, IncludeDisabled = includeDisabled
            };
            var hit = MapMarkerHitTest.Query(document, context, TestContext.Current.CancellationToken);
            var expected = includeDisabled ? new ulong[] { 2, 3, 4 } : new ulong[] { 2, 3 };
            Assert.Equal(expected, drawn.Select(static item => item.Marker.Id));
            Assert.Equal(expected, hit.Select(static item => item.Marker.Id).Order());
            if (includeDisabled)
            {
                Assert.Equal(.4, drawn[^1].Opacity);
            }
        }

        Assert.Equal(3, Build(document, 1).Count);
    }

    /// <summary>
    ///     Hidden and superseded layers are not drawn; a layer that cannot be selected is still drawn, though never hit.
    /// </summary>
    [Fact]
    public void HiddenAndSupersededLayersAreNotDrawnButContextLayersAre()
    {
        var objects = Layer("objects", MapMarkerStyle.Default, Marker(1, 0, 0));
        var overlay = Layer("overlay", new MapMarkerStyle { Selectable = false }, Marker(2, 0, 0));
        var rendered = new MapLayer("rendered", "Rendered", [], []) { SupersedesLayerIds = ["objects"] };
        var document = Document(objects, overlay, rendered);
        Assert.Equal(new ulong[] { 1, 2 },
            Build(document, 1, "objects", "overlay").Select(static item => item.Marker.Id));
        Assert.Equal(new ulong[] { 2 },
            Build(document, 1, "objects", "overlay", "rendered").Select(static item => item.Marker.Id));
        Assert.Equal(new ulong[] { 2 }, Build(document, 1, "overlay").Select(static item => item.Marker.Id));
        Assert.Empty(MapMarkerHitTest.Query(document, Context(0, 0, 1, "overlay"),
            TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Resolved sizes follow the zoom-aware marker metrics with Oblivion's icon scale 1.5 and minimum size factor
    ///     0.55: at scale 0.02 the factor is 0.73, at 0.05 and beyond it is one.
    /// </summary>
    [Fact]
    public void MetricsFollowTheZoomAwareStyleAtOblivionScales()
    {
        var style = new MapMarkerStyle
        {
            Diameter = 16, IconScale = 1.5, FullSizeScale = .05, MinimumSizeFactor = .55, HitRadius = 20,
            MinimumHitRadius = 12
        };
        var document = Document(Layer("markers", style, Marker(1, 0, 0)));
        var small = Assert.Single(Build(document, .02, "markers"));
        Assert.Equal(11.68, small.Diameter, 9);
        Assert.Equal(5.84, small.Radius, 9);
        Assert.Equal(17.52, small.IconHeight, 9);
        Assert.Equal(14.6, small.HitRadius, 9);
        foreach (var scale in new[] { .05, .5 })
        {
            var full = Assert.Single(Build(document, scale, "markers"));
            Assert.Equal(16, full.Diameter, 9);
            Assert.Equal(24, full.IconHeight, 9);
            Assert.Equal(20, full.HitRadius, 9);
        }
    }

    /// <summary>
    ///     Items come in drawing order with viewport positions and category colors; footprint corners turn with the
    ///     heading from map +X toward map +Y, the same rotation the hit test uses.
    /// </summary>
    /// <remarks>Control: a reversed rotation puts the far end of the wall at negative Y, where the hit test misses.</remarks>
    [Fact]
    public void ItemsKeepDrawingOrderPositionsColorsAndRotation()
    {
        var wall = new MapMarker(3, new MapPoint(10, 20), "wall", 1, Math.PI / 2,
            new MapMarkerFootprint(0, -1, 10, 1));
        var document = Document(Layer("a", Marker(2, 5, 5, category: 0), Marker(1, 0, 0)),
            Layer("b", new MapMarkerStyle { FootprintMinimumScale = 0 }, wall));
        var view = View(2);
        var items = new List<MapMarkerDrawItem>();
        MapMarkerDrawPlan.Build(document, view, new HashSet<string> { "a", "b" }, null, false, items,
            TestContext.Current.CancellationToken);
        Assert.Equal(new ulong[] { 2, 1, 3 }, items.Select(static item => item.Marker.Id));
        Assert.Equal(view.ToScreen(new MapPoint(5, 5)), items[0].Center);
        Assert.Equal(new Vector4(1, 0, 0, 1), items[0].Color);
        Assert.Equal(Vector4.One, items[1].Color);
        Assert.Equal(new Vector4(0, 1, 0, 1), items[2].Color);
        Assert.True(items[2].DrawsFootprint);
        Span<MapPoint> corners = stackalloc MapPoint[4];
        Assert.True(items[2].TryGetFootprintCorners(corners));
        var center = items[2].Center;
        Assert.Equal(center.X + 2, corners[0].X, 9);
        Assert.Equal(center.Y, corners[0].Y, 9);
        Assert.Equal(center.X + 2, corners[1].X, 9);
        Assert.Equal(center.Y + 20, corners[1].Y, 9);
        Assert.False(items[0].TryGetFootprintCorners(corners));
        var token = TestContext.Current.CancellationToken;
        Assert.Single(MapMarkerHitTest.Query(document, Context(10, 28, 2, "b"), token));
        Assert.Empty(MapMarkerHitTest.Query(document, Context(10, 12, 2, "b"), token));
    }

    /// <summary>Outline items ignore visibility filters and culling, and keep the style's outline shape rule.</summary>
    [Fact]
    public void TryCreateItemResolvesOutlinesWithoutFilters()
    {
        var objects = new MapMarkerStyle { MinimumScale = 10, FootprintMinimumScale = .07 };
        var far = Marker(1, 1e6, 0, category: 0);
        var document = Document(Layer("objects", objects, far), Layer("markers", Marker(2, 0, 0)));
        Assert.True(MapMarkerDrawPlan.TryCreateItem(document, 0, far, View(1), out var item));
        Assert.True(item.UsesFootprints);
        Assert.False(item.DrawsLabel);
        Assert.Equal(1e6 + 400, item.Center.X);
        Assert.True(MapMarkerDrawPlan.TryCreateItem(document, 1, Marker(2, 0, 0), View(1), out var marker));
        Assert.False(marker.UsesFootprints);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapMarkerDrawPlan.TryCreateItem(document, 2, far, View(1), out _));
        Assert.Throws<ArgumentException>(() =>
            MapMarkerDrawPlan.TryCreateItem(document, 0, default, View(1), out _));
    }

    /// <summary>Builds the plan over every listed layer with no category filter and disabled markers hidden.</summary>
    /// <param name="document">The document.</param>
    /// <param name="scale">The view scale.</param>
    /// <param name="visible">The visible layers; empty means every layer.</param>
    /// <returns>The planned items.</returns>
    private static List<MapMarkerDrawItem> Build(MapDocument document, double scale, params string[] visible)
    {
        var layers = visible.Length == 0 ? document.Layers.Select(static layer => layer.Id).ToArray() : visible;
        var items = new List<MapMarkerDrawItem>();
        var count = MapMarkerDrawPlan.Build(document, View(scale), new HashSet<string>(layers), null, false, items,
            TestContext.Current.CancellationToken);
        Assert.Equal(count, items.Count);
        return items;
    }

    /// <summary>Creates an 800 by 600 DIP view centered on the map origin.</summary>
    /// <param name="scale">The scale.</param>
    /// <returns>The view.</returns>
    private static MapViewportState View(double scale)
    {
        return new MapViewportState(default, scale, 800, 600);
    }

    /// <summary>Creates a hit context with a known scale and zero tolerance.</summary>
    /// <param name="x">The point's X.</param>
    /// <param name="y">The point's Y.</param>
    /// <param name="scale">The view scale.</param>
    /// <param name="visible">The visible layers.</param>
    /// <returns>A context.</returns>
    private static MapInspectionContext Context(double x, double y, double scale, params string[] visible)
    {
        return new MapInspectionContext(new MapPoint(x, y), 0, new HashSet<string>(visible)) { Scale = scale };
    }

    /// <summary>Creates a document with a red "actor" and a green "static" category.</summary>
    /// <param name="layers">The layers.</param>
    /// <returns>A document.</returns>
    private static MapDocument Document(params MapLayer[] layers)
    {
        var legend = new MapLegend([
            new MapCategory("actor", "Actor", new Vector4(1, 0, 0, 1)),
            new MapCategory("static", "Static", new Vector4(0, 1, 0, 1))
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

    /// <summary>Creates a labeled marker.</summary>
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
}
