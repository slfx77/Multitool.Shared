// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Maps;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins how each declared alpha mode reaches the GPU: converted, uploaded from the producer's array, or copied
///     once.
/// </summary>
/// <remarks>
///     The premultiplied value of the near miss is worked by hand with the conversion the native image controls share
///     (each color byte times alpha over 255, truncated): (200, 100, 50, 128) becomes (100, 50, 25, 128).
/// </remarks>
public sealed class MapRasterUploadPlanTests
{
    private static readonly byte[] StraightPixel = [200, 100, 50, 128];
    private static readonly byte[] PremultipliedPixel = [100, 50, 25, 128];

    /// <summary>A straight raster keeps today's premultiply-and-swizzle to B8G8R8A8; the plan holds no bytes of its own.</summary>
    [Fact]
    public void StraightKeepsThePremultiplyAndSwizzle()
    {
        var plan = MapRasterUploadPlan.Create(1, 1, MapRasterAlpha.Straight, StraightPixel.ToArray());
        Assert.Equal(MapRasterUploadPlan.UploadRoute.PremultiplyAndSwizzle, plan.Route);
        Assert.Null(plan.Bytes);
        Assert.False(plan.RedFirst);
    }

    /// <summary>
    ///     Near miss: uploading straight pixels directly would hand the GPU (200, 100, 50, 128) where the premultiplied
    ///     bitmap needs (100, 50, 25, 128), a color brighter than its own alpha.
    /// </summary>
    [Fact]
    public void UploadingStraightPixelsDirectlyWouldBeWrong()
    {
        var pixels = StraightPixel.ToArray();
        var plan = MapRasterUploadPlan.Create(1, 1, MapRasterAlpha.Straight, pixels);
        Assert.NotEqual(MapRasterUploadPlan.UploadRoute.Direct, plan.Route);
        Assert.NotEqual(PremultipliedPixel, pixels);
        Assert.Equal(PremultipliedPixel, pixels.Select(channel => (byte)(channel * pixels[3] / 255)).Take(3)
            .Append(pixels[3]).ToArray());
    }

    /// <summary>A premultiplied raster over a whole array uploads that very array as R8G8B8A8: no copy, no conversion.</summary>
    [Fact]
    public void PremultipliedWholeArrayUploadsDirectly()
    {
        var pixels = PremultipliedPixel.Concat(PremultipliedPixel).ToArray();
        var plan = MapRasterUploadPlan.Create(2, 1, MapRasterAlpha.Premultiplied, pixels);
        Assert.Equal(MapRasterUploadPlan.UploadRoute.Direct, plan.Route);
        Assert.Same(pixels, plan.Bytes);
        Assert.True(plan.RedFirst);
    }

    /// <summary>A premultiplied raster over an offset slice is copied once, byte for byte.</summary>
    [Fact]
    public void PremultipliedSliceIsCopiedOnce()
    {
        var backing = new byte[12];
        PremultipliedPixel.CopyTo(backing, 4);
        PremultipliedPixel.CopyTo(backing, 8);
        var plan = MapRasterUploadPlan.Create(2, 1, MapRasterAlpha.Premultiplied, backing.AsMemory(4, 8));
        Assert.Equal(MapRasterUploadPlan.UploadRoute.Copy, plan.Route);
        Assert.NotSame(backing, plan.Bytes);
        Assert.Equal(backing[4..], plan.Bytes);
        Assert.True(plan.RedFirst);
    }

    /// <summary>A prefix of a larger array is not the whole array either, so it is copied too.</summary>
    [Fact]
    public void PremultipliedPrefixIsCopiedOnce()
    {
        var backing = new byte[8];
        PremultipliedPixel.CopyTo(backing, 0);
        var plan = MapRasterUploadPlan.Create(1, 1, MapRasterAlpha.Premultiplied, backing.AsMemory(0, 4));
        Assert.Equal(MapRasterUploadPlan.UploadRoute.Copy, plan.Route);
        Assert.Equal(PremultipliedPixel, plan.Bytes);
    }

    /// <summary>An opaque raster over a whole array uploads that very array as R8G8B8A8.</summary>
    [Fact]
    public void OpaqueWholeArrayUploadsDirectly()
    {
        byte[] pixels = [10, 20, 30, 255];
        var plan = MapRasterUploadPlan.Create(1, 1, MapRasterAlpha.Opaque, pixels);
        Assert.Equal(MapRasterUploadPlan.UploadRoute.Direct, plan.Route);
        Assert.Same(pixels, plan.Bytes);
        Assert.True(plan.RedFirst);
    }

    /// <summary>Nonpositive sizes, an undefined mode and pixel memory of the wrong length are refused.</summary>
    [Fact]
    public void InvalidInputsAreRefused()
    {
        var pixel = PremultipliedPixel.ToArray();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterUploadPlan.Create(0, 1, MapRasterAlpha.Premultiplied, pixel));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterUploadPlan.Create(1, -1, MapRasterAlpha.Premultiplied, pixel));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapRasterUploadPlan.Create(1, 1, (MapRasterAlpha)3, pixel));
        Assert.Throws<ArgumentException>(() => MapRasterUploadPlan.Create(2, 1, MapRasterAlpha.Opaque, pixel));
    }
}
