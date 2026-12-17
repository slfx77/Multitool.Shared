// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks width-based scaling independently of a viewport's height.</summary>
public sealed class PixelWidthFitTests
{
    [Theory]
    [InlineData(320, 700, 1, 2)]
    [InlineData(320, 700, 1.5, 3)]
    [InlineData(320, 700, 2, 4)]
    [InlineData(320, 319.9, 1, 0.5)]
    [InlineData(640, 350, 1, 0.5)]
    [InlineData(640, 220, 1, 1.0 / 3)]
    [InlineData(512, 256, 2, 1)]
    [InlineData(320, 0, 1, 1)]
    public void IntegerFitUsesPhysicalWidth(int width, double viewport, double raster, double expected)
    {
        Assert.Equal(expected, PixelWidthFit.Scale(width, viewport, raster, false), 10);
    }

    [Fact]
    public void FilteredFitUsesAvailableDevicePixels()
    {
        Assert.Equal(525.0 / 320, PixelWidthFit.Scale(320, 350.25, 1.5, true));
        Assert.Equal(0.625, PixelWidthFit.Scale(512, 320, 1, true));
    }

    [Fact]
    public void ReductionSamplesOneCompletePixelAndPreservesTheOriginal()
    {
        var pixels = Enumerable.Range(0, 60).Select(i => (byte)i).ToArray();
        byte[] original = [.. pixels];
        byte[] expected = [24, 25, 26, 27, 32, 33, 34, 35];
        Assert.Equal(expected, PixelWidthFit.Reduce(pixels, 5, 3, 2, 1));
        Assert.Equal(original, pixels);
    }

    [Fact]
    public void InvalidInputsAreRejectedBeforeResampling()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PixelWidthFit.Scale(0, 400, 1, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => PixelWidthFit.Scale(16, 400, double.NaN, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => PixelWidthFit.Reduce(new byte[4], 1, 1, 2, 1));
        Assert.Throws<ArgumentException>(() => PixelWidthFit.Reduce(new byte[3], 1, 1, 1, 1));
    }
}
