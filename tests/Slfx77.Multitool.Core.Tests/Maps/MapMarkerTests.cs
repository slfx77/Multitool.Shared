// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks marker, footprint and style admission, and marker-bearing layer and document validation.</summary>
public sealed class MapMarkerTests
{
    private static readonly string[] SupersededObjects = ["objects"];

    /// <summary>Every marker field is validated, and the default value is never admitted as a marker.</summary>
    [Fact]
    public void MarkerRejectsInvalidValues()
    {
        var position = new MapPoint(1, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarker(1, new MapPoint(double.NaN, 0), "a"));
        Assert.Throws<ArgumentNullException>(() => new MapMarker(1, position, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarker(1, position, "a", -2));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapMarker(1, position, "a", heading: double.PositiveInfinity));
        Assert.Throws<ArgumentException>(() => new MapMarker(1, position, "a", iconKey: " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarker(1, position, "a", flags: (MapMarkerStates)8));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapMarker(1, position, "a", footprint: default(MapMarkerFootprint)));
        var marker = new MapMarker(ulong.MaxValue, position, string.Empty, 3, -1.5,
            new MapMarkerFootprint(-1, -2, 3, 4), "icon",
            MapMarkerStates.Disabled | MapMarkerStates.ApproximateFootprint);
        Assert.Equal(ulong.MaxValue, marker.Id);
        Assert.Equal(-1.5, marker.Heading);
        Assert.Equal(24, marker.Footprint!.Value.Area);
        Assert.True(marker.IsInitialized);
        Assert.False(default(MapMarker).IsInitialized);
    }

    /// <summary>Footprints keep their true offset, admit one zero extent and reject reversed or empty extents.</summary>
    [Fact]
    public void FootprintRejectsReversedOrEmptyExtentsButAdmitsAFlatWall()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerFootprint(0, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerFootprint(1, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerFootprint(0, 1, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerFootprint(double.NaN, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerFootprint(0, 0, double.PositiveInfinity, 1));
        var wall = new MapMarkerFootprint(0, -2, 0, 5);
        Assert.Equal(0, wall.Area);
        Assert.Equal(5, wall.Radius);
        // The farthest corner of an off-center box is (-3, -4): radius five, not the half diagonal.
        Assert.Equal(5, new MapMarkerFootprint(-3, -4, 1, 2).Radius);
    }

    /// <summary>Layers copy markers, reject defaults and repeated identities, and default every new member.</summary>
    [Fact]
    public void LayerCopiesMarkersAndRejectsDefaultsAndRepeats()
    {
        var markers = new List<MapMarker> { new(1, new MapPoint(0, 0), "a"), new(2, new MapPoint(1, 0), "b") };
        var layer = new MapLayer("markers", "Markers", [], []) { Markers = markers };
        markers.Clear();
        Assert.Equal(new ulong[] { 1, 2 }, layer.Markers.Select(static marker => marker.Id));
        Assert.Throws<NotSupportedException>(() => ((IList<MapMarker>)layer.Markers)[0] = default);
        Assert.Throws<ArgumentException>(() => new MapLayer("m", "M", [], []) { Markers = [default] });
        Assert.Throws<ArgumentException>(() => new MapLayer("m", "M", [], [])
        {
            Markers = [new MapMarker(5, default, "a"), new MapMarker(5, new MapPoint(9, 9), "b")]
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapLayer("m", "M", [], [])
        {
            Markers = Enumerable.Repeat(new MapMarker(1, default, "a"), MapLimits.MaximumMarkers + 1).ToArray()
        });
        Assert.Throws<ArgumentNullException>(() => new MapLayer("m", "M", [], []) { MarkerStyle = null! });
        Assert.Throws<ArgumentException>(() => new MapLayer("m", "M", [], []) { ExclusiveGroupId = " " });
        Assert.Throws<ArgumentException>(() => new MapLayer("m", "M", [], []) { SupersedesLayerIds = ["m"] });
        Assert.Throws<ArgumentException>(() => new MapLayer("m", "M", [], []) { SupersedesLayerIds = ["a", "a"] });
    }

    /// <summary>Documents check marker identities across layers and every categorized marker against the legend.</summary>
    /// <remarks>Control: the same markers pass with distinct identities and a legend that covers the category.</remarks>
    [Fact]
    public void DocumentChecksMarkerIdentitiesAndCategoriesAcrossLayers()
    {
        var bounds = new MapRectangle(0, 0, 10, 10);
        var legend = new MapLegend([new MapCategory("static", "Static", Vector4.One)]);
        var first = new MapLayer("a", "A", [], []) { Markers = [new MapMarker(7, default, "a", 0)] };
        var repeated = new MapLayer("b", "B", [], []) { Markers = [new MapMarker(7, default, "b")] };
        var distinct = new MapLayer("b", "B", [], []) { Markers = [new MapMarker(8, default, "b")] };
        var outside = new MapLayer("b", "B", [], []) { Markers = [new MapMarker(8, default, "b", 1)] };

        Assert.Throws<ArgumentException>(() =>
            new MapDocument(Domain(), Coordinates(), bounds, [first, repeated], legend));
        Assert.Throws<ArgumentException>(() =>
            new MapDocument(Domain(), Coordinates(), bounds, [first, outside], legend));
        // The legacy constructor has the empty legend, so a categorized marker cannot be admitted through it.
        Assert.Throws<ArgumentException>(() => new MapDocument(Domain(), Coordinates(), bounds, [first]));
        var document = new MapDocument(Domain(), Coordinates(), bounds, [first, distinct], legend,
            new MapGrid(default, 4096, 4096, true));
        Assert.Same(legend, document.Legend);
        Assert.True(document.Grid!.InvertRows);
        Assert.Single(new MapDocument(Domain(), Coordinates(), bounds, [distinct]).Layers);
    }

    /// <summary>The marker budget is aggregate across layers, as the raster and vector budgets are.</summary>
    [Fact]
    public void DocumentEnforcesTheAggregateMarkerBudget()
    {
        var half = MapLimits.MaximumMarkers / 2 + 1;
        var markers = Enumerable.Range(0, half).Select(static index => new MapMarker((ulong)index, default, "m"))
            .ToArray();
        var layers = new[]
        {
            new MapLayer("a", "A", [], []) { Markers = markers }, new MapLayer("b", "B", [], []) { Markers = markers }
        };
        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapDocument(Domain(), Coordinates(), new MapRectangle(0, 0, 1, 1), layers, MapLegend.Empty));
        Assert.Equal("layers", error.ParamName);
    }

    /// <summary>A superseded layer must exist in the document; a visible superseding layer is resolved by identity.</summary>
    [Fact]
    public void SupersededLayersMustExist()
    {
        var bounds = new MapRectangle(0, 0, 1, 1);
        var rendered = new MapLayer("rendered", "Rendered", [], []) { SupersedesLayerIds = ["objects"] };
        Assert.Throws<ArgumentException>(() => new MapDocument(Domain(), Coordinates(), bounds, [rendered]));
        var document = new MapDocument(Domain(), Coordinates(), bounds,
            [new MapLayer("objects", "Objects", [], []), rendered]);
        Assert.Equal(SupersededObjects, document.Layers[1].SupersedesLayerIds);
    }

    /// <summary>Style init values are validated, infinities disable thresholds, and defaults are as documented.</summary>
    [Fact]
    public void StyleValidatesItsInitValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerStyle { Diameter = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerStyle { MinimumSizeFactor = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerStyle { DisabledOpacity = 1.5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerStyle { FullSizeScale = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerStyle { MinimumScale = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerStyle { MaximumLabels = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapMarkerStyle { HitRadius = double.PositiveInfinity });
        var never = new MapMarkerStyle { LabelMinimumScale = double.PositiveInfinity };
        Assert.True(double.IsPositiveInfinity(never.LabelMinimumScale));
        var defaults = MapMarkerStyle.Default;
        Assert.True(double.IsPositiveInfinity(defaults.FootprintMinimumScale));
        Assert.True(double.IsPositiveInfinity(defaults.SmallFootprintArea));
        Assert.Equal(8, defaults.Diameter);
        Assert.Equal(12, defaults.ResolveHitRadius(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => defaults.ResolveHitRadius(-1));
    }

    /// <summary>Creates a distinct inspection domain.</summary>
    /// <returns>A new domain.</returns>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), 1);
    }

    /// <summary>Creates an unmapped coordinate space.</summary>
    /// <returns>A coordinate space.</returns>
    private static MapCoordinateSpace Coordinates()
    {
        return new MapCoordinateSpace("world", null, "units");
    }
}
