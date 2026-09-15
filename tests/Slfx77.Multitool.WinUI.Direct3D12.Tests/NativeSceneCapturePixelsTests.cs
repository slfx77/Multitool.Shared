using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins conversion of captured premultiplied sRGB BGRA8 to straight-alpha RGBA8.</summary>
public sealed class NativeSceneCapturePixelsTests
{
    [Fact]
    public void OpaquePixelsOnlySwapRedAndBlue()
    {
        byte[] bgra = [10, 20, 30, 255, 200, 100, 50, 255];

        var rgba = NativeSceneCapturePixels.ToStraightRgba(bgra, 2, 1);

        Assert.Equal([30, 20, 10, 255, 50, 100, 200, 255], rgba);
    }

    [Fact]
    public void FullyTransparentPixelsBecomeTransparentBlack()
    {
        // Additive effects over a transparent clear can leave color with zero accumulated alpha.
        byte[] bgra = [40, 40, 40, 0];

        Assert.Equal([0, 0, 0, 0], NativeSceneCapturePixels.ToStraightRgba(bgra, 1, 1));
    }

    [Fact]
    public void HalfCoveredWhiteIsRestoredInLinearLight()
    {
        // White blended at alpha 128/255 over a transparent clear stores linear 128/255, which sRGB
        // encodes as 188. Dividing the encoded byte instead would give 373 and clamp by accident;
        // dividing in linear light recovers white exactly.
        byte[] bgra = [188, 188, 188, 128];

        var rgba = NativeSceneCapturePixels.ToStraightRgba(bgra, 1, 1);

        Assert.InRange(rgba[0], 254, 255);
        Assert.InRange(rgba[1], 254, 255);
        Assert.InRange(rgba[2], 254, 255);
        Assert.Equal(128, rgba[3]);
    }

    [Fact]
    public void HalfCoveredMidGrayIsNotLeftDarkened()
    {
        // Straight sRGB 128 (linear ~0.2158) at alpha 128 stores linear ~0.1083, encoded 93.
        byte[] bgra = [93, 93, 93, 128];

        var rgba = NativeSceneCapturePixels.ToStraightRgba(bgra, 1, 1);

        Assert.InRange(rgba[0], 126, 130);
        Assert.Equal(128, rgba[3]);
    }

    [Fact]
    public void MismatchedDimensionsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => NativeSceneCapturePixels.ToStraightRgba(new byte[8], 3, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneCapturePixels.ToStraightRgba([], 0, 1));
    }
}
