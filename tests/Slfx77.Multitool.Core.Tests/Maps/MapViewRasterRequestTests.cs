// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks view raster requests and results, the contract of top-down render providers.</summary>
public sealed class MapViewRasterRequestTests
{
    /// <summary>Requests copy their filters, validate size against the raster budget and reject blank identities.</summary>
    [Fact]
    public void RequestCopiesFiltersAndValidatesSize()
    {
        var layers = new HashSet<string> { "terrain", "water" };
        var categories = new HashSet<string> { "static" };
        var request = new MapViewRasterRequest(new MapRectangle(0, 0, 100, 50), 200, 100, layers, categories, true);
        layers.Clear();
        categories.Clear();
        Assert.True(request.VisibleLayers.SetEquals(["terrain", "water"]));
        Assert.True(request.VisibleCategories!.SetEquals(["static"]));
        Assert.True(request.IncludeDisabled);
        Assert.Null(new MapViewRasterRequest(new MapRectangle(0, 0, 1, 1), 1, 1, layers).VisibleCategories);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewRasterRequest(default, 1, 1, layers));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewRasterRequest(new MapRectangle(0, 0, 1, 1), 0, 1, layers));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewRasterRequest(new MapRectangle(0, 0, 1, 1), 8193, 8192, layers));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewRasterRequest(new MapRectangle(0, 0, 1, 1), int.MaxValue, int.MaxValue, layers));
        Assert.Equal(8192,
            new MapViewRasterRequest(new MapRectangle(0, 0, 1, 1), 8192, 8192, layers).PixelWidth);
        Assert.Throws<ArgumentException>(() =>
            new MapViewRasterRequest(new MapRectangle(0, 0, 1, 1), 1, 1, new HashSet<string> { " " }));
        var raster = new MapRaster(new DecodedImage(1, 1, new byte[4]), new MapRectangle(0, 0, 1, 1));
        Assert.Same(raster, new MapViewRaster(raster, false).Raster);
        Assert.Throws<ArgumentNullException>(() => new MapViewRaster(null!, true));
    }
}
