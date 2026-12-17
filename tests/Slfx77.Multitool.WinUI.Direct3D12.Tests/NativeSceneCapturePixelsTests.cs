using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins conversion of captured premultiplied sRGB BGRA8 to straight-alpha RGBA8.</summary>
public sealed class NativeSceneCapturePixelsTests
{
    /// <summary>Native swap-chain capture preserves displayed RGB regardless of ignored alpha and reuses its owned allocation.</summary>
    [Fact]
    public void PresentedPixelsBecomeOpaqueWithoutUnpremultiplicationOrAnotherArray()
    {
        byte[] bgra = [10, 20, 30, 0, 90, 80, 70, 128, 200, 100, 50, 255];
        var rgba = NativeSceneCapturePixels.ToOpaqueRgbaInPlace(bgra, 3, 1, TestContext.Current.CancellationToken);
        Assert.Same(bgra, rgba);
        Assert.Equal([30, 20, 10, 255, 70, 80, 90, 255, 50, 100, 200, 255], rgba);
    }

    /// <summary>Physical rows retain their top-down order while every output alpha becomes opaque.</summary>
    [Fact]
    public void PresentedRowsRetainPhysicalOrder()
    {
        byte[] bgra = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        var rgba = NativeSceneCapturePixels.ToOpaqueRgbaInPlace(bgra, 2, 2, TestContext.Current.CancellationToken);
        Assert.Equal([3, 2, 1, 255, 7, 6, 5, 255, 11, 10, 9, 255, 15, 14, 13, 255], rgba);
    }

    /// <summary>Cancellation before conversion leaves the unpublished input unchanged and produces no image.</summary>
    [Fact]
    public void PresentedConversionHonorsCancellationBeforeMutation()
    {
        byte[] bgra = [1, 2, 3, 4];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            NativeSceneCapturePixels.ToOpaqueRgbaInPlace(bgra, 1, 1, cancellation.Token));
        Assert.Equal([1, 2, 3, 4], bgra);
    }

    /// <summary>Invalid physical dimensions cannot reinterpret or modify an owned capture buffer.</summary>
    [Fact]
    public void PresentedConversionRejectsInvalidShape()
    {
        byte[] bgra = [1, 2, 3, 4];
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeSceneCapturePixels.ToOpaqueRgbaInPlace(bgra, 0, 1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            NativeSceneCapturePixels.ToOpaqueRgbaInPlace(bgra, 2, 1, TestContext.Current.CancellationToken));
        Assert.Equal([1, 2, 3, 4], bgra);
    }

    /// <summary>Converting opaque BGRA pixels to straight RGBA swaps red and blue without changing channel values.</summary>
    [Fact]
    public void OpaquePixelsOnlySwapRedAndBlue()
    {
        byte[] bgra = [10, 20, 30, 255, 200, 100, 50, 255];

        var rgba = NativeSceneCapturePixels.ToStraightRgba(bgra, 2, 1);

        Assert.Equal([30, 20, 10, 255, 50, 100, 200, 255], rgba);
    }

    /// <summary>Zero-alpha captured color converts to transparent black.</summary>
    [Fact]
    public void FullyTransparentPixelsBecomeTransparentBlack()
    {
        // Additive effects over a transparent clear can leave color with zero accumulated alpha.
        byte[] bgra = [40, 40, 40, 0];

        Assert.Equal([0, 0, 0, 0], NativeSceneCapturePixels.ToStraightRgba(bgra, 1, 1));
    }

    /// <summary>Unpremultiplying half-covered sRGB white recovers near-white RGB and preserves its alpha.</summary>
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

    /// <summary>Unpremultiplying half-covered midgray restores its straight red channel within the asserted tolerance.</summary>
    [Fact]
    public void HalfCoveredMidGrayIsNotLeftDarkened()
    {
        // Straight sRGB 128 (linear ~0.2158) at alpha 128 stores linear ~0.1083, encoded 93.
        byte[] bgra = [93, 93, 93, 128];

        var rgba = NativeSceneCapturePixels.ToStraightRgba(bgra, 1, 1);

        Assert.InRange(rgba[0], 126, 130);
        Assert.Equal(128, rgba[3]);
    }

    /// <summary>Capture conversion rejects a buffer-size mismatch and a zero physical dimension.</summary>
    [Fact]
    public void MismatchedDimensionsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => NativeSceneCapturePixels.ToStraightRgba(new byte[8], 3, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneCapturePixels.ToStraightRgba([], 0, 1));
    }
}
