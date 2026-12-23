// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class ThumbnailArtworkLayoutTests
{
    [Theory]
    [InlineData(16, 68, 1, 4)]
    [InlineData(16, 68, 1.5, 6)]
    [InlineData(32, 96, 1, 3)]
    [InlineData(32, 96, 1.5, 4)]
    [InlineData(32, 196, 1, 6)]
    [InlineData(32, 196, 1.5, 9)]
    [InlineData(256, 96, 1, 1)]
    [InlineData(8, 1025, 2, 1)]
    public void PixelArtReceivesAnExactBoundedPhysicalBitmap(int side, double height, double dpi, int expected)
    {
        var slot = ThumbnailArtworkLayout.Fit(ThumbnailArtworkMode.PixelArt, side, side, height + 8, height, dpi);
        Assert.Equal(expected, ThumbnailArtworkLayout.DisplayFactor(side, side, slot.Width, slot.Height, dpi));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(1.25, 4)]
    [InlineData(1.5, 4)]
    [InlineData(2, 6)]
    public void SmallTextureUsesWholeDevicePixelsAndCentersOnThePixelGrid(double scale, int factor)
    {
        var (x, y, width, height) = ThumbnailArtworkLayout.Fit(ThumbnailArtworkMode.PixelArt, 32, 16, 104, 93, scale);
        Assert.Equal(factor * 32, width * scale, 6);
        Assert.Equal(factor * 16, height * scale, 6);
        Assert.Equal(Math.Floor((Math.Round(104 * scale) - factor * 32) / 2), x * scale, 6);
        Assert.Equal(Math.Floor((Math.Round(93 * scale) - factor * 16) / 2), y * scale, 6);
    }

    [Fact]
    public void TallTextureIsLimitedByHeight()
    {
        Assert.Equal((34d, 1d, 32d, 96d),
            ThumbnailArtworkLayout.Fit(ThumbnailArtworkMode.PixelArt, 16, 48, 100, 98, 1));
    }

    [Theory]
    [InlineData(ThumbnailArtworkMode.Default, 16)]
    [InlineData(ThumbnailArtworkMode.Model, 32)]
    [InlineData(ThumbnailArtworkMode.PixelArt, 256)]
    [InlineData(ThumbnailArtworkMode.PixelArt, 0)]
    public void UniformFitKeepsTheFullWellForOtherModesLargeAndUnloadedImages(ThumbnailArtworkMode mode, int size)
    {
        Assert.Equal((0d, 0d, 100d, 75d), ThumbnailArtworkLayout.Fit(mode, size, size, 100, 75, 1.5));
    }
}
