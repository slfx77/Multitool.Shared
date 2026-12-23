// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Browsing;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class ThumbnailSizeTests
{
    [Theory]
    [InlineData(1, 208)]
    [InlineData(1.25, 260)]
    [InlineData(1.5, 312)]
    [InlineData(1.51, 315)]
    [InlineData(8, 1024)]
    [InlineData(0, 208)]
    [InlineData(double.NaN, 208)]
    public void FilePicturesUseBoundedPhysicalPixels(double scale, int expected) =>
        Assert.Equal(expected, ThumbnailSize.FileArtworkPixels(scale));

    [Fact]
    public void FileProducerExtentCoversEverySliderStep()
    {
        var maximum = ThumbnailSize.Width(ThumbnailSize.FileWidth, ThumbnailSize.MaximumStep);
        Assert.Equal(208d, maximum);
        for (var step = 1; step <= ThumbnailSize.MaximumStep; step++)
        {
            Assert.True(ThumbnailSize.Width(ThumbnailSize.FileWidth, step) <= maximum);
        }
    }

    [Theory]
    [InlineData(104)]
    [InlineData(112)]
    [InlineData(146)]
    public void DefaultPreservesLayoutAndCompactStepsFitMoreColumns(double normal)
    {
        Assert.Equal(normal, ThumbnailSize.Width(normal, 4));
        Assert.True(Math.Floor(600 / ThumbnailSize.Width(normal, 1)) > Math.Floor(600 / normal));
        for (var step = 2; step <= 8; ++step)
        {
            Assert.True(ThumbnailSize.Width(normal, step) > ThumbnailSize.Width(normal, step - 1));
        }
    }
}
