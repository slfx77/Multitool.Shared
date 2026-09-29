using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises portable map ownership, source identity, and bounded presentation admission.</summary>
public sealed class MapDocumentTests
{
    /// <summary>Source lists cannot replace retained layer, placement, shape, or point entries after admission.</summary>
    [Fact]
    public void DocumentCopiesCollectionsButRetainsLeasedPixels()
    {
        var pixels = new byte[] { 255, 0, 0, 255 };
        var image = new DecodedImage(1, 1, pixels);
        var bounds = new MapRectangle(-10, -20, 10, 20);
        var points = new List<MapPoint> { new(-10, -20), new(0, 0) };
        var shape = new MapShape(MapShapeKind.Rectangle, points, Vector4.One);
        var rasters = new List<MapRaster> { new(image, bounds) };
        var shapes = new List<MapShape> { shape };
        var layer = new MapLayer("terrain", "Terrain", rasters, shapes);
        var layers = new List<MapLayer> { layer };
        var document = new MapDocument(Domain(), new MapCoordinateSpace("world", null, "pixels"), bounds, layers);
        points[0] = new MapPoint(99, 99);
        rasters.Clear();
        shapes.Clear();
        layers.Clear();
        Assert.Same(layer, Assert.Single(document.Layers));
        Assert.Equal(new MapPoint(-10, -20), shape.Points[0]);
        Assert.Same(image, Assert.Single(layer.Rasters).Image);
        Assert.Same(shape, Assert.Single(layer.Shapes));
        Assert.Throws<NotSupportedException>(() => ((IList<MapPoint>)shape.Points)[0] = default);
        // Borrowing remains explicit: pixel memory is retained by the existing workflow lease.
        pixels[0] = 17;
        Assert.Equal(17, layer.Rasters[0].Image.Pixels.Span[0]);
    }

    /// <summary>Hidden layers remain in the document without contributing fabricated selection identities.</summary>
    [Fact]
    public void LayerOrderAndInitialVisibilityAreRetained()
    {
        var document = new MapDocument(Domain(), new MapCoordinateSpace("world", null, "pixels"),
            new MapRectangle(0, 0, 10, 10),
            [new MapLayer("base", "Base", [], []), new MapLayer("collision", "Collision", [], [], false)]);
        Assert.Equal("base", document.Layers[0].Id);
        Assert.False(document.Layers[1].Visible);
        Assert.Empty(document.Layers[1].Shapes);
    }

    /// <summary>Visible layer sets and displayed properties are snapshots independent of subsequent adapter edits.</summary>
    [Fact]
    public void InspectionMetadataIsCopied()
    {
        var visible = new HashSet<string> { "base" };
        var context = new MapInspectionContext(new MapPoint(-4, 8), .5, visible);
        visible.Clear();
        Assert.True(context.VisibleLayers.SetEquals(new[] { "base" }));
        Assert.False(context.VisibleLayers.Contains("BASE"));
        var properties = new List<KeyValuePair<string, string>> { new("Row", "3") };
        var details = new MapInspectionDetails("Tile", properties, new MapRectangle(0, 0, 1, 1));
        properties[0] = new KeyValuePair<string, string>("Row", "99");
        Assert.Equal("3", Assert.Single(details.Properties).Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapInspectionContext(default, -1, context.VisibleLayers));
        Assert.Throws<ArgumentException>(() =>
            new MapInspectionDetails("Tile", [new KeyValuePair<string, string>(null!, "value")]));
    }

    /// <summary>Focus from a replaced source or another coordinate frame cannot be reused despite matching labels.</summary>
    [Fact]
    public void FocusRejectsStaleDomainsAndDifferentFrames()
    {
        var domain = Domain();
        var coordinates = new MapCoordinateSpace("world", "room", "tiles", Vector3.Zero, Vector3.UnitX, Vector3.UnitY);
        var focus = new MapFocus(domain, coordinates, new MapPoint(-3, 4), new InspectionTarget(domain, 0));
        var bounds = new MapRectangle(-10, -10, 20, 20);
        Assert.True(focus.IsCompatibleWith(new MapDocument(domain,
            new MapCoordinateSpace("world", "room", "tiles", Vector3.Zero, Vector3.UnitX, Vector3.UnitY), bounds, [])));
        Assert.False(focus.IsCompatibleWith(new MapDocument(Domain(), coordinates, bounds, [])));
        Assert.False(focus.IsCompatibleWith(new MapDocument(domain, new MapCoordinateSpace("world", "other", "tiles"),
            bounds, [])));
        Assert.False(focus.IsCompatibleWith(new MapDocument(domain,
            new MapCoordinateSpace("world", "room", "tiles", Vector3.Zero, Vector3.UnitX * 2, Vector3.UnitY), bounds,
            [])));
        Assert.Throws<ArgumentException>(() =>
            new MapFocus(domain, coordinates, default, new InspectionTarget(Domain(), 0)));
    }

    /// <summary>Repeated layer identifiers, excessive layer counts, and uninitialized bounds fail admission.</summary>
    [Fact]
    public void DocumentRejectsInvalidIdentityAndBounds()
    {
        var coordinates = new MapCoordinateSpace("world", null, "pixels");
        var layer = new MapLayer("base", "Base", [], []);
        var bounds = new MapRectangle(0, 0, 1, 1);
        Assert.Throws<ArgumentException>(() => new MapDocument(Domain(), coordinates, bounds, [layer, layer]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapDocument(Domain(), coordinates, bounds,
            Enumerable.Repeat(layer, MapLimits.MaximumLayers + 1).ToArray()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapDocument(Domain(), coordinates, default, []));
        Assert.Throws<ArgumentException>(() => new MapLayer("base", "Base", [null!], []));
    }

    /// <summary>
    ///     Aggregate raster admission counts every placement across layers without allocating the full budget in the
    ///     test.
    /// </summary>
    [Fact]
    public void DocumentEnforcesAggregateRasterBudget()
    {
        var bounds = new MapRectangle(0, 0, 512, 512);
        var raster = new MapRaster(new DecodedImage(512, 512, new byte[512 * 512 * 4]), bounds);
        var placements = Enumerable.Repeat(raster, 129).ToArray();
        var layers = new[] { new MapLayer("a", "A", placements, []), new MapLayer("b", "B", placements, []) };
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapDocument(Domain(),
            new MapCoordinateSpace("world", null, "pixels"), bounds, layers));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapLayer("large", "Large",
            Enumerable.Repeat(raster, 257).ToArray(), []));
    }

    /// <summary>Vector point budgets accumulate across repeated placements and layers as their presentation costs do.</summary>
    [Fact]
    public void DocumentEnforcesAggregateVectorBudget()
    {
        var shape = new MapShape(MapShapeKind.Polyline,
            Enumerable.Range(0, 1001).Select(index => new MapPoint(index, index % 2)).ToArray(), Vector4.One);
        var shapes = Enumerable.Repeat(shape, 500).ToArray();
        var layers = new[] { new MapLayer("a", "A", [], shapes), new MapLayer("b", "B", [], shapes) };
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapDocument(Domain(),
            new MapCoordinateSpace("world", null, "pixels"), new MapRectangle(0, 0, 1001, 1), layers));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapLayer("large", "Large", [],
            Enumerable.Repeat(shape, 1000).ToArray()));
    }

    /// <summary>Primitive admission rejects unsupported shapes, non-finite coordinates, invalid colors, and missing extents.</summary>
    [Fact]
    public void ShapesRejectMalformedGeometryAndAppearance()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapShape((MapShapeKind)99, [], Vector4.One));
        Assert.Throws<ArgumentException>(() =>
            new MapShape(MapShapeKind.Polygon, [default, new MapPoint(1, 1)], Vector4.One));
        Assert.Throws<ArgumentException>(() =>
            new MapShape(MapShapeKind.Rectangle, [default, new MapPoint(0, 1)], Vector4.One));
        Assert.Throws<ArgumentException>(() =>
            new MapShape(MapShapeKind.Ellipse, [default, new MapPoint(1, 0)], Vector4.One));
        Assert.Throws<ArgumentException>(() =>
            new MapShape(MapShapeKind.Polyline, [default, new MapPoint(1, 1)], Vector4.One, Vector4.One));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapShape(MapShapeKind.Polyline, [default, new MapPoint(double.NaN, 1)], Vector4.One));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapShape(MapShapeKind.Polyline, [default, new MapPoint(1, 1)], new Vector4(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapShape(MapShapeKind.Polyline, [default, new MapPoint(1, 1)], Vector4.One, strokeWidth: float.NaN));
    }

    /// <summary>Creates a distinct source and occurrence domain for identity-sensitive map tests.</summary>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), 1);
    }
}
