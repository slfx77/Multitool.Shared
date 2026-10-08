// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Pins that the marker, legend, grid and streaming additions leave existing map callers unchanged.</summary>
/// <remarks>Map documents have no serialized form, so compatibility is pinned on construction, validation and signatures.</remarks>
public sealed class MapDocumentCompatibilityTests
{
    /// <summary>Documents, layers and contexts built through the existing constructors carry empty, inert additions.</summary>
    [Fact]
    public void LegacyConstructorsKeepTheirMeaning()
    {
        var shape = new MapShape(MapShapeKind.Polyline, [default, new MapPoint(1, 1)], Vector4.One);
        var layer = new MapLayer("base", "Base", [], [shape], false, "Map.Base");
        var document = new MapDocument(Domain(), new MapCoordinateSpace("world", null, "pixels"),
            new MapRectangle(0, 0, 1, 1), [layer]);

        Assert.Same(MapLegend.Empty, document.Legend);
        Assert.Null(document.Grid);
        Assert.Same(layer, Assert.Single(document.Layers));
        Assert.Same(shape, Assert.Single(layer.Shapes));
        Assert.False(layer.Visible);
        Assert.Equal("Map.Base", layer.LabelResourceKey);
        Assert.Empty(layer.Markers);
        Assert.Same(MapMarkerStyle.Default, layer.MarkerStyle);
        Assert.Null(layer.MarkerSource);
        Assert.Null(layer.ShapeSource);
        Assert.Null(layer.TileSource);
        Assert.Null(layer.ViewRasterSource);
        Assert.Null(layer.ExclusiveGroupId);
        Assert.Empty(layer.SupersedesLayerIds);
        var context = new MapInspectionContext(new MapPoint(1, 2), .5, new HashSet<string> { "base" });
        Assert.Null(context.VisibleCategories);
        Assert.Null(context.Scale);
        Assert.False(context.IncludeDisabled);
    }

    /// <summary>Invalid legacy inputs fail with the same exception types and parameter names as before.</summary>
    [Fact]
    public void LegacyValidationFailuresAreUnchanged()
    {
        var coordinates = new MapCoordinateSpace("world", null, "pixels");
        var layer = new MapLayer("base", "Base", [], []);
        var bounds = new MapRectangle(0, 0, 1, 1);
        Assert.Equal("domain", Assert.Throws<ArgumentNullException>(() =>
            new MapDocument(null!, coordinates, bounds, [])).ParamName);
        Assert.Equal("coordinates", Assert.Throws<ArgumentNullException>(() =>
            new MapDocument(Domain(), null!, bounds, [])).ParamName);
        Assert.Equal("bounds", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapDocument(Domain(), coordinates, default, [])).ParamName);
        Assert.Equal("layers", Assert.Throws<ArgumentException>(() =>
            new MapDocument(Domain(), coordinates, bounds, [layer, layer])).ParamName);
        Assert.Equal("layers", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapDocument(Domain(), coordinates, bounds,
                Enumerable.Repeat(layer, MapLimits.MaximumLayers + 1).ToArray())).ParamName);
        Assert.Throws<ArgumentException>(() => new MapLayer("base", "Base", [null!], []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapInspectionContext(default, -1, new HashSet<string>()));
    }

    /// <summary>Existing public constructors keep their exact signatures and existing limits keep their values.</summary>
    /// <remarks>Binary compatibility for AWE: these members must resolve by their original parameter lists.</remarks>
    [Fact]
    public void ExistingSignaturesAndLimitsAreUnchanged()
    {
        Assert.NotNull(typeof(MapDocument).GetConstructor([
            typeof(InspectionDomain), typeof(MapCoordinateSpace), typeof(MapRectangle), typeof(IReadOnlyList<MapLayer>)
        ]));
        Assert.NotNull(typeof(MapLayer).GetConstructor([
            typeof(string), typeof(string), typeof(IReadOnlyList<MapRaster>), typeof(IReadOnlyList<MapShape>),
            typeof(bool), typeof(string)
        ]));
        Assert.NotNull(typeof(MapInspectionContext).GetConstructor([
            typeof(MapPoint), typeof(double), typeof(IReadOnlySet<string>)
        ]));
        Assert.Single(typeof(MapLayer).GetConstructors());
        Assert.Single(typeof(MapInspectionContext).GetConstructors());
        Assert.Equal(128, MapLimits.MaximumLayers);
        Assert.Equal(65_536, MapLimits.MaximumRasters);
        Assert.Equal(100_000, MapLimits.MaximumShapes);
        Assert.Equal(1_000_000, MapLimits.MaximumPoints);
        Assert.Equal(256L * 1024 * 1024, MapLimits.MaximumRasterBytes);
        Assert.Equal(4096, MapLimits.MaximumProperties);
    }

    /// <summary>Creates a distinct inspection domain.</summary>
    /// <returns>A new domain.</returns>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), 1);
    }
}
