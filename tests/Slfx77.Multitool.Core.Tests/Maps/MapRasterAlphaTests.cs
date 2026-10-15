// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks the raster alpha declaration: its default, its pinned values, and that admission ignores it.</summary>
public sealed class MapRasterAlphaTests
{
    private static readonly string[] Names = ["Straight", "Premultiplied", "Opaque"];

    /// <summary>A raster declares straight alpha unless its producer says otherwise, as before the declaration existed.</summary>
    [Fact]
    public void AlphaDefaultsToStraight()
    {
        var raster = new MapRaster(new DecodedImage(1, 1, new byte[4]), new MapRectangle(0, 0, 1, 1));
        Assert.Equal(MapRasterAlpha.Straight, raster.Alpha);
        Assert.Equal(MapRasterAlpha.Opaque, Raster(MapRasterAlpha.Opaque).Alpha);
    }

    /// <summary>The values and their order are pinned: Straight 0, Premultiplied 1, Opaque 2.</summary>
    [Fact]
    public void ValuesArePinned()
    {
        Assert.Equal(0, (int)MapRasterAlpha.Straight);
        Assert.Equal(1, (int)MapRasterAlpha.Premultiplied);
        Assert.Equal(2, (int)MapRasterAlpha.Opaque);
        Assert.Equal(Names, Enum.GetNames<MapRasterAlpha>());
    }

    /// <summary>An undefined value is refused when the raster is initialized.</summary>
    [Fact]
    public void AnUndefinedValueIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Raster((MapRasterAlpha)3));
    }

    /// <summary>
    ///     Every mode is admitted under the same 256 MiB budget, charged per placement: 256 placements of a 1 MiB raster
    ///     fill one layer and its document exactly, while 257 placements, or 128 and 129 in two layers, exceed it.
    /// </summary>
    /// <param name="alpha">The declared mode.</param>
    [Theory]
    [InlineData(MapRasterAlpha.Straight)]
    [InlineData(MapRasterAlpha.Premultiplied)]
    [InlineData(MapRasterAlpha.Opaque)]
    public void AdmissionChargesTheSameBytesForEveryMode(MapRasterAlpha alpha)
    {
        var raster = Raster(alpha, 512);
        var full = Enumerable.Repeat(raster, 256).ToArray();
        var document = new MapDocument(Domain(), new MapCoordinateSpace("world", null, "pixels"),
            new MapRectangle(0, 0, 512, 512), [new MapLayer("full", "Full", full, [])]);
        Assert.Equal(256, document.Layers[0].Rasters.Count);
        Assert.Same(raster, document.Layers[0].Rasters[0]);
        Assert.Equal(alpha, document.Layers[0].Rasters[0].Alpha);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapLayer("over", "Over", Enumerable.Repeat(raster, 257).ToArray(), []));
        MapLayer[] split =
        [
            new MapLayer("a", "A", Enumerable.Repeat(raster, 128).ToArray(), []),
            new MapLayer("b", "B", Enumerable.Repeat(raster, 129).ToArray(), [])
        ];
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapDocument(Domain(),
            new MapCoordinateSpace("world", null, "pixels"), new MapRectangle(0, 0, 512, 512), split));
    }

    /// <summary>Creates a raster with a declared mode over a square image whose bytes are all zero.</summary>
    /// <param name="alpha">The declared mode.</param>
    /// <param name="size">The pixel width and height.</param>
    /// <returns>The raster.</returns>
    private static MapRaster Raster(MapRasterAlpha alpha, int size = 1)
    {
        return new MapRaster(new DecodedImage(size, size, new byte[size * size * 4]), new MapRectangle(0, 0, size, size))
            { Alpha = alpha };
    }

    /// <summary>Creates a distinct source and occurrence domain.</summary>
    /// <returns>The domain.</returns>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), 1);
    }
}
