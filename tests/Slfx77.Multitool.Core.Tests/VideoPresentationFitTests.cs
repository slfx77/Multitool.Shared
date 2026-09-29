using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Pins the whole-pixel fit arithmetic the native video presenter shares with the image preview.</summary>
public sealed class VideoPresentationFitTests
{
    private const long FourMebibytes = 4L * 1024 * 1024;

    /// <summary>The fit is computed in device pixels, so a scaled display fits more whole scales than its DIP size suggests.</summary>
    /// <param name="viewportWidth">The viewport width in device-independent pixels.</param>
    /// <param name="viewportHeight">The viewport height in device-independent pixels.</param>
    /// <param name="rasterizationScale">Device pixels per device-independent pixel.</param>
    /// <param name="expected">The whole scale a 320x200 canvas fits at.</param>
    [Theory]
    [InlineData(700.0, 500.0, 1.0, 2)]
    [InlineData(700.0, 500.0, 1.5, 3)]
    [InlineData(700.0, 500.0, 2.0, 4)]
    [InlineData(300.0, 300.0, 1.5, 1)]
    public void IntegerScaleUsesDevicePixelsNotDips(double viewportWidth, double viewportHeight,
        double rasterizationScale, int expected)
    {
        Assert.Equal(expected,
            VideoPresentationFit.ComputeIntegerScale(320, 200, viewportWidth, viewportHeight, rasterizationScale));
    }

    /// <summary>A canvas that overflows the viewport on either axis at one-to-one fits at no whole scale.</summary>
    [Fact]
    public void ReturnsZeroWhenNoWholeScaleFits()
    {
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, 300, 150, 1.0));
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, 319, 200, 1.0));
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, 320, 199, 1.0));
        Assert.Equal(1, VideoPresentationFit.ComputeIntegerScale(320, 200, 320, 200, 1.0));
    }

    /// <summary>An empty, sub-pixel, negative or undefined viewport fits nothing rather than dividing by it.</summary>
    [Fact]
    public void ReturnsZeroForAnEmptyViewport()
    {
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, 0, 0, 1.0));
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, 0.5, 500, 1.0));
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, 700, -500, 1.0));
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, double.NaN, 500, 1.0));
        Assert.Equal(0, VideoPresentationFit.ComputeIntegerScale(320, 200, double.PositiveInfinity, 500, 1.0));
    }

    /// <summary>The scale steps down until one enlarged frame fits the byte ceiling; a frame exactly at the ceiling fits.</summary>
    [Fact]
    public void ClampToBudgetReducesScaleUntilTheScaledFrameFits()
    {
        Assert.Equal(4, VideoPresentationFit.ClampToBudget(320, 200, 8, FourMebibytes));
        Assert.Equal(8, VideoPresentationFit.ClampToBudget(320, 200, 8, 320L * 200 * 4 * 64));
        Assert.Equal(7, VideoPresentationFit.ClampToBudget(320, 200, 8, 320L * 200 * 4 * 64 - 1));
    }

    /// <summary>A ceiling smaller than the unscaled frame still yields one-to-one.</summary>
    [Fact]
    public void ClampToBudgetNeverBelowOne()
    {
        Assert.Equal(1, VideoPresentationFit.ClampToBudget(320, 200, 3, 1));
        Assert.Equal(1, VideoPresentationFit.ClampToBudget(320, 200, 1, 1));
    }

    /// <summary>
    ///     One sample reserves the stored frame plus its scaled copy, which at scale one is the bridge's historical
    ///     double frame.
    /// </summary>
    [Fact]
    public void SampleBytesIsStoredPlusScaledCopy()
    {
        Assert.Equal(512_000L, VideoPresentationFit.SampleBytes(320, 200, 1));
        Assert.Equal(2_560_000L, VideoPresentationFit.SampleBytes(320, 200, 3));
    }

    /// <summary>
    ///     The presenter box is the scaled pixel size converted back to DIPs, so each stored pixel covers scale device
    ///     pixels.
    /// </summary>
    [Fact]
    public void PresenterSizeDipsIsScaledPixelsOverRasterizationScale()
    {
        var (width, height) = VideoPresentationFit.PresenterSizeDips(320, 200, 5, 1.5);
        Assert.Equal(1066.6666666666667, width, 9);
        Assert.Equal(666.6666666666666, height, 9);

        var (unscaledWidth, unscaledHeight) = VideoPresentationFit.PresenterSizeDips(320, 200, 2, 1.0);
        Assert.Equal(640.0, unscaledWidth);
        Assert.Equal(400.0, unscaledHeight);
    }

    /// <summary>A canvas dimension that is not positive or a rasterization scale that is not positive and finite is refused.</summary>
    [Fact]
    public void RejectsInvalidCanvasOrRasterizationScale()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VideoPresentationFit.ComputeIntegerScale(0, 200, 700, 500, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VideoPresentationFit.ComputeIntegerScale(320, 200, 700, 500, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VideoPresentationFit.ComputeIntegerScale(320, 200, 700, 500, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VideoPresentationFit.PresenterSizeDips(320, 200, 1, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VideoPresentationFit.ClampToBudget(320, 200, 0, FourMebibytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoPresentationFit.SampleBytes(320, 0, 1));
    }
}
