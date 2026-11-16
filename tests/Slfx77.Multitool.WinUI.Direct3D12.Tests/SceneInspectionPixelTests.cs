using System.Numerics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks the physical-pixel boundary and untrusted integer readback boundary used by native picking.</summary>
public sealed class SceneInspectionPixelTests
{
    /// <summary>An odd bar offset retains global derivative parity while rays use content-relative pixel centers.</summary>
    /// <param name="width">Full physical width.</param>
    /// <param name="height">Full physical height.</param>
    /// <param name="x">Normalized full-surface pointer X.</param>
    /// <param name="y">Normalized full-surface pointer Y.</param>
    /// <param name="pixelX">Original device-pixel column.</param>
    /// <param name="pixelY">Original device-pixel row.</param>
    [Theory]
    [InlineData(10u, 4u, .35f, .125f, 3, 0)]
    [InlineData(4u, 10u, .125f, .35f, 0, 3)]
    public void ContainedPixelKeepsGlobalQuadAndLocalRay(uint width, uint height, float x, float y,
        int pixelX, int pixelY)
    {
        var location = new SceneInspectionLocation(new Vector2(x, y), width, height, 1);
        Assert.Equal(pixelX, location.PixelX);
        Assert.Equal(pixelY, location.PixelY);
        Assert.Equal(pixelX & ~1, location.QuadX);
        Assert.Equal(pixelY & ~1, location.QuadY);
        Assert.Equal(new Vector2(.125f), location.Center);
        Assert.Equal(4u, location.Width);
        Assert.Equal(4u, location.Height);
        Assert.Equal(width == 10 ? 3 : 0, location.X);
        Assert.Equal(height == 10 ? 3 : 0, location.Y);
    }

    /// <summary>Bars cannot manufacture an inspection ray, including a resize that moves the content edge.</summary>
    [Fact]
    public void BarClicksAreRejectedAtInspectionBoundary()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneInspectionLocation(new Vector2(.1f, .5f), 10, 4, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneInspectionLocation(new Vector2(.8f, .5f), 10, 4, 1));
        _ = new SceneInspectionLocation(new Vector2(.2f, .5f), 4, 4, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneInspectionLocation(new Vector2(.2f, .5f), 12, 4, 1));
    }

    /// <summary>Inclusive panel edges and odd surface sizes retain the containing pixel and original quad parity.</summary>
    /// <param name="x">Normalized pointer column.</param>
    /// <param name="y">Normalized pointer row.</param>
    /// <param name="pixelX">Expected physical column.</param>
    /// <param name="pixelY">Expected physical row.</param>
    [Theory]
    [InlineData(0f, 0f, 0, 0)]
    [InlineData(1f, 1f, 100, 98)]
    [InlineData(.5f, .5f, 50, 49)]
    public void PhysicalPixelPreservesOriginalQuad(float x, float y, int pixelX, int pixelY)
    {
        var location = new SceneInspectionLocation(new Vector2(x, y), 101, 99);
        Assert.Equal(pixelX, location.PixelX);
        Assert.Equal(pixelY, location.PixelY);
        Assert.Equal(pixelX & ~1, location.QuadX);
        Assert.Equal(pixelY & ~1, location.QuadY);
        Assert.Equal(new Vector2((pixelX + .5f) / 101, (pixelY + .5f) / 99), location.Center);
    }

    /// <summary>Invalid pointer and target domains cannot become default or wrapped GPU coordinates.</summary>
    [Fact]
    public void InvalidViewportAndPointerFailBeforeRecording()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneInspectionLocation(Vector2.Zero, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneInspectionLocation(Vector2.Zero, 1, 16385));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneInspectionLocation(new Vector2(float.NaN, 0), 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneInspectionLocation(new Vector2(1.01f, 0), 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneInspectionLocation(new Vector2(0, -.01f), 1, 1));
    }

    /// <summary>Readback retains full integer identities and exact depth bits within its charged result size.</summary>
    [Fact]
    public void ReadbackPreservesIdsAndDepthWithoutFloatIdentityConversion()
    {
        var pixel = SceneInspectionPixel.Decode(uint.MaxValue, 16777217, 0x3f000001, 0);
        Assert.Equal(uint.MaxValue, pixel.InstancePlusOne);
        Assert.Equal(16777217u, pixel.TrianglePlusOne);
        Assert.Equal(0x3f000001u, BitConverter.SingleToUInt32Bits(pixel.Depth));
        Assert.Equal(0x3f000001u, BitConverter.SingleToUInt32Bits(pixel.RasterDepth));
        Assert.Equal(SceneInspectionPixel.ByteLength, Marshal.SizeOf<SceneInspectionPixel>());
        Assert.Equal(default, SceneInspectionPixel.Decode(0, 0, 0, 0));
    }

    /// <summary>The revised protocol retains distinct depth bits and charges the complete sixteen-byte result payload.</summary>
    [Fact]
    public void DepthPairPreservesBothChannelsAndCompleteResultBudget()
    {
        var pixel = SceneInspectionPixel.DecodeDepthPair(uint.MaxValue, 16777217, 0x3f000001, 0x3e800001);
        Assert.Equal(uint.MaxValue, pixel.InstancePlusOne);
        Assert.Equal(16777217u, pixel.TrianglePlusOne);
        Assert.Equal(0x3f000001u, BitConverter.SingleToUInt32Bits(pixel.Depth));
        Assert.Equal(0x3e800001u, BitConverter.SingleToUInt32Bits(pixel.RasterDepth));
        Assert.Equal(16, SceneInspectionPixel.ByteLength);
        Assert.Equal(SceneInspectionPixel.ByteLength, Marshal.SizeOf<SceneInspectionPixel>());
        Assert.Equal(default, SceneInspectionPixel.DecodeDepthPair(0, 0, 0, 0));
        Assert.Equal(new SceneInspectionPixel(1, 2, .5f, .5f), new SceneInspectionPixel(1, 2, .5f));
        Assert.Throws<InvalidDataException>(() => SceneInspectionPixel.Decode(1, 2, 0x3f000001, 0x3e800001));
    }

    /// <summary>Neither depth channel nor any partial clear may bypass validation in the revised protocol.</summary>
    /// <param name="instance">Original draw identity or a clear sentinel.</param>
    /// <param name="triangle">Original triangle identity or a clear sentinel.</param>
    /// <param name="depth">Original projected depth bits.</param>
    /// <param name="rasterDepth">Actual tested depth bits.</param>
    [Theory]
    [InlineData(0u, 1u, 0u, 0u)]
    [InlineData(1u, 0u, 0u, 0u)]
    [InlineData(0u, 0u, 0u, 0x80000000u)]
    [InlineData(0u, 0u, 0x3f000000u, 0u)]
    [InlineData(0u, 0u, 0u, 0x3f000000u)]
    [InlineData(1u, 1u, 0x7fc00000u, 0u)]
    [InlineData(1u, 1u, 0u, 0x7fc00000u)]
    [InlineData(1u, 1u, 0u, 0x7f800000u)]
    [InlineData(1u, 1u, 0xbf000000u, 0u)]
    [InlineData(1u, 1u, 0u, 0xbf000000u)]
    [InlineData(1u, 1u, 0x3f800001u, 0u)]
    [InlineData(1u, 1u, 0u, 0x3f800001u)]
    public void InvalidDepthPairsAreRejected(uint instance, uint triangle, uint depth, uint rasterDepth)
    {
        Assert.Throws<InvalidDataException>(() =>
            SceneInspectionPixel.DecodeDepthPair(instance, triangle, depth, rasterDepth));
    }

    /// <summary>Malformed GPU pixels fail explicitly instead of selecting a foreign object or inventing a miss.</summary>
    /// <param name="instance">Raw draw identity.</param>
    /// <param name="triangle">Raw primitive triangle identity.</param>
    /// <param name="depth">Raw hardware-depth bits.</param>
    /// <param name="reserved">Reserved format channel.</param>
    [Theory]
    [InlineData(0u, 1u, 0u, 0u)]
    [InlineData(1u, 0u, 0u, 0u)]
    [InlineData(0u, 0u, 0x80000000u, 0u)]
    [InlineData(1u, 1u, 0x7fc00000u, 0u)]
    [InlineData(1u, 1u, 0x7f800000u, 0u)]
    [InlineData(1u, 1u, 0xbf000000u, 0u)]
    [InlineData(1u, 1u, 0x3f800001u, 0u)]
    [InlineData(1u, 1u, 0u, 1u)]
    public void InvalidPixelsAreRejected(uint instance, uint triangle, uint depth, uint reserved)
    {
        Assert.Throws<InvalidDataException>(() => SceneInspectionPixel.Decode(instance, triangle, depth, reserved));
    }
}
