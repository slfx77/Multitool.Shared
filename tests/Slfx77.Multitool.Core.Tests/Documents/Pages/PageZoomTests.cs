// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Pages;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Pages;

public sealed class PageZoomTests
{
    [Fact]
    public void FitWidthFollowsTheViewAndFitPageStaysWithinItsLimits()
    {
        Assert.Equal(1.5, PageZoom.FitWidth.ScaleFor(400, 600, 600, 100), 6);
        Assert.Equal(1.5, PageZoom.FitPage.ScaleFor(400, 600, 1200, 900), 6);
        Assert.Equal(0.5, PageZoom.FitPage.ScaleFor(400, 600, 40, 60), 6);
        Assert.Equal(3, PageZoom.FitPage.ScaleFor(10, 10, 900, 900), 6);
        Assert.Equal(2, PageZoom.At(2).ScaleFor(400, 600, 100, 100), 6);
    }

    [Fact]
    public void AnUnknownSizeIsShownAtItsOwnScale()
    {
        Assert.Equal(1, PageZoom.FitWidth.ScaleFor(0, 0, 600, 600), 6);
        Assert.Equal(1, PageZoom.FitPage.ScaleFor(400, 600, 0, 0), 6);
    }

    [Fact]
    public void StepsGoToTheNearestFixedScaleBeyondTheOneShown()
    {
        Assert.Equal(PageZoom.At(1.5), PageZoom.Next(1.07, larger: true));
        Assert.Equal(PageZoom.At(1), PageZoom.Next(1.07, larger: false));
        Assert.Equal(PageZoom.At(2), PageZoom.Next(1.5, larger: true));
        Assert.Null(PageZoom.Next(3, larger: true));
        Assert.Null(PageZoom.Next(0.5, larger: false));
    }

    [Fact]
    public void AScaleIsAboveZero() => Assert.Throws<ArgumentOutOfRangeException>(() => PageZoom.At(0));
}
