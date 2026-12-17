// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks contained physical framing and pointer mapping independently of native allocation or drawing.</summary>
public sealed class SceneViewportFramingTests
{
    /// <summary>Null retains every surface pixel and normalized input component, including signed zero and the far edge.</summary>
    [Theory]
    [InlineData(1u, 1u)]
    [InlineData(1001u, 701u)]
    [InlineData(16384u, 16384u)]
    public void NullKeepsFullSurfaceAndExactNormalizedInput(uint width, uint height)
    {
        var frame = SceneViewportFraming.Resolve(width, height);
        Assert.Equal((0, 0, (int)width, (int)height), (frame.X, frame.Y, frame.Width, frame.Height));
        Assert.Equal(width, frame.SurfaceWidth);
        Assert.Equal(height, frame.SurfaceHeight);
        Assert.Equal(width / (float)height, frame.AspectRatio);
        Assert.True(frame.IsFullSurface);
        foreach (var input in new[] { new Vector2(-0f, 1), new Vector2(.33333334f, .12345679f), Vector2.One })
        {
            Assert.True(frame.TryNormalize(input, out var output));
            Assert.Equal(BitConverter.SingleToInt32Bits(input.X), BitConverter.SingleToInt32Bits(output.X));
            Assert.Equal(BitConverter.SingleToInt32Bits(input.Y), BitConverter.SingleToInt32Bits(output.Y));
        }
    }

    /// <summary>Both bar axes, equal aspect and odd remainders retain the largest downward-rounded contained rectangle.</summary>
    [Theory]
    [InlineData(640u, 480u, 16d / 9, 0, 60, 640, 360)]
    [InlineData(640u, 480u, 1d, 80, 0, 480, 480)]
    [InlineData(640u, 480u, 4d / 3, 0, 0, 640, 480)]
    [InlineData(15u, 22u, 15d / 22, 0, 0, 15, 22)]
    [InlineData(1001u, 701u, 16d / 9, 0, 69, 1001, 563)]
    [InlineData(101u, 100u, 1d, 0, 0, 100, 100)]
    [InlineData(100u, 101u, 1d, 0, 0, 100, 100)]
    public void ResolvesContainedCenteredPixelRectangle(uint width, uint height, double ratio,
        int x, int y, int contentWidth, int contentHeight)
    {
        var frame = SceneViewportFraming.Resolve(width, height, ratio);
        Assert.Equal((x, y, contentWidth, contentHeight), (frame.X, frame.Y, frame.Width, frame.Height));
        Assert.Equal(contentWidth / (float)contentHeight, frame.AspectRatio);
        Assert.InRange((long)width - frame.Width - 2L * frame.X, 0, 1);
        Assert.InRange((long)height - frame.Height - 2L * frame.Y, 0, 1);
    }

    /// <summary>Finite double extremes and one-pixel surfaces remain bounded without overflow or a zero-area viewport.</summary>
    [Theory]
    [InlineData(16384u, 16384u, double.MaxValue, 16384, 1)]
    [InlineData(16384u, 16384u, double.Epsilon, 1, 16384)]
    [InlineData(1u, 1u, 16d / 9, 1, 1)]
    [InlineData(1u, 1u, .1d, 1, 1)]
    public void SubpixelLimitedAxisRetainsOnePixel(uint width, uint height, double ratio, int expectedWidth,
        int expectedHeight)
    {
        var frame = SceneViewportFraming.Resolve(width, height, ratio);
        Assert.Equal((expectedWidth, expectedHeight), (frame.Width, frame.Height));
        Assert.True(float.IsFinite(frame.AspectRatio));
        Assert.True(frame.Contains(frame.X + .5, frame.Y + .5));
    }

    /// <summary>Invalid ratios refuse identically through standalone validation and rectangle resolution.</summary>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void RejectsInvalidAspect(double ratio)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneViewportFraming.ValidateAspectRatio(ratio));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneViewportFraming.Resolve(640, 480, ratio));
    }

    /// <summary>Native dimension bounds are validated before any arithmetic or allocation.</summary>
    [Theory]
    [InlineData(0u, 1u)]
    [InlineData(1u, 0u)]
    [InlineData(16385u, 1u)]
    [InlineData(1u, 16385u)]
    [InlineData(uint.MaxValue, uint.MaxValue)]
    public void RejectsInvalidSurfaceDimensions(uint width, uint height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneViewportFraming.Resolve(width, height));
    }

    /// <summary>Internal bar boundaries are half open while outer surface boundaries retain legacy inclusivity.</summary>
    [Fact]
    public void ContainsExcludesBarsAndTheirInnerFarEdges()
    {
        var pillar = SceneViewportFraming.Resolve(1920, 1080, 4d / 3);
        Assert.False(pillar.Contains(239.999, 540));
        Assert.True(pillar.Contains(240, 0));
        Assert.True(pillar.Contains(1679.999, 1080));
        Assert.False(pillar.Contains(1680, 540));
        var letter = SceneViewportFraming.Resolve(640, 480, 16d / 9);
        Assert.False(letter.Contains(320, 59.999));
        Assert.True(letter.Contains(0, 60));
        Assert.True(letter.Contains(640, 419.999));
        Assert.False(letter.Contains(320, 420));
    }

    /// <summary>Pointer positions are relative to the whole surface before the contained rectangle is removed.</summary>
    [Fact]
    public void NormalizesContentAndRejectsBarsWithoutClamping()
    {
        var pillar = SceneViewportFraming.Resolve(1920, 1080, 4d / 3);
        Assert.True(pillar.TryNormalize(new Vector2(.125f, 1), out var left));
        Assert.Equal(new Vector2(0, 1), left);
        Assert.True(pillar.TryNormalize(new Vector2(.5f), out var center));
        Assert.Equal(new Vector2(.5f), center);
        Assert.False(pillar.TryNormalize(new Vector2(.875f, .5f), out var bar));
        Assert.Equal(Vector2.Zero, bar);
        var letter = SceneViewportFraming.Resolve(640, 480, 16d / 9);
        Assert.True(letter.TryNormalize(new Vector2(1, .125f), out var top));
        Assert.Equal(new Vector2(1, 0), top);
        Assert.False(letter.TryNormalize(new Vector2(.5f, .875f), out _));
        var odd = SceneViewportFraming.Resolve(101, 100, 1);
        Assert.True(odd.TryNormalize(new Vector2(.5f), out var oddCenter));
        Assert.Equal(new Vector2(.505f, .5f), oddCenter);
    }

    /// <summary>Different fractional DIP scales map to the same original physical content columns.</summary>
    [Theory]
    [InlineData(20d, 8d, 6d, 0d, 3, 0)]
    [InlineData(20d, 8d, 13.999d, 8d, 6, 3)]
    [InlineData(6.25d, 2.5d, 1.875d, 0d, 3, 0)]
    [InlineData(6.25d, 2.5d, 4.374d, 2.5d, 6, 3)]
    public void DipMappingRetainsOriginalPhysicalPixels(double width, double height, double x, double y,
        int expectedColumn, int expectedRow)
    {
        var frame = SceneViewportFraming.Resolve(10, 4, 1);
        Assert.True(frame.TryGetPixel(x, y, width, height, out var column, out var row));
        Assert.Equal((expectedColumn, expectedRow), (column, row));
    }

    /// <summary>Bar rejection precedes pixel truncation, including the internal far edge and either outer bar.</summary>
    [Theory]
    [InlineData(5.999d, 4d)]
    [InlineData(14d, 4d)]
    [InlineData(0d, 4d)]
    [InlineData(20d, 4d)]
    public void DipMappingRejectsBars(double x, double y)
    {
        var frame = SceneViewportFraming.Resolve(10, 4, 1);
        Assert.False(frame.TryGetPixel(x, y, 20, 8, out var column, out var row));
        Assert.Equal((-1, -1), (column, row));
    }

    /// <summary>Odd content origins preserve the full-surface pixel and therefore the original derivative-quad parity.</summary>
    [Theory]
    [InlineData(11u, 4u, 22d, 8d, 6d, 0d, 3, 0)]
    [InlineData(11u, 4u, 22d, 8d, 13.9d, 8d, 6, 3)]
    [InlineData(4u, 11u, 8d, 22d, 0d, 6d, 0, 3)]
    [InlineData(4u, 11u, 8d, 22d, 8d, 13.9d, 3, 6)]
    public void DipMappingKeepsOddContentOffsets(uint surfaceWidth, uint surfaceHeight, double width, double height,
        double x, double y, int expectedColumn, int expectedRow)
    {
        var frame = SceneViewportFraming.Resolve(surfaceWidth, surfaceHeight, 1);
        Assert.True(frame.TryGetPixel(x, y, width, height, out var column, out var row));
        Assert.Equal((expectedColumn, expectedRow), (column, row));
    }

    /// <summary>Invalid layout never produces a pixel, even for an otherwise valid content position.</summary>
    [Theory]
    [InlineData(0d, 8d)]
    [InlineData(20d, 0d)]
    [InlineData(-1d, 8d)]
    [InlineData(20d, -1d)]
    [InlineData(double.NaN, 8d)]
    [InlineData(20d, double.NaN)]
    [InlineData(double.PositiveInfinity, 8d)]
    [InlineData(20d, double.PositiveInfinity)]
    public void DipMappingRejectsInvalidLayout(double width, double height)
    {
        var frame = SceneViewportFraming.Resolve(10, 4);
        Assert.False(frame.TryGetPixel(0, 0, width, height, out var column, out var row));
        Assert.Equal((-1, -1), (column, row));
    }

    /// <summary>Full-surface boundaries retain their last pixel while outside, nonfinite and default inputs refuse.</summary>
    [Fact]
    public void DipMappingAcceptsOnlyOuterBoundariesAndValidFraming()
    {
        var frame = SceneViewportFraming.Resolve(10, 4);
        Assert.True(frame.TryGetPixel(0, 0, 20, 8, out var column, out var row));
        Assert.Equal((0, 0), (column, row));
        Assert.True(frame.TryGetPixel(20, 8, 20, 8, out column, out row));
        Assert.Equal((9, 3), (column, row));
        Assert.True(frame.TryGetPixel(double.MaxValue, double.MaxValue, double.MaxValue, double.MaxValue,
            out column, out row));
        Assert.Equal((9, 3), (column, row));
        foreach (var point in new[]
                 {
                     (-double.Epsilon, 0d), (0d, -double.Epsilon), (20.001d, 4d), (10d, 8.001d),
                     (double.NaN, 0d), (0d, double.PositiveInfinity)
                 })
        {
            Assert.False(frame.TryGetPixel(point.Item1, point.Item2, 20, 8, out column, out row));
            Assert.Equal((-1, -1), (column, row));
        }

        Assert.False(default(SceneViewportFraming).TryGetPixel(0, 0, 20, 8, out column, out row));
        Assert.Equal((-1, -1), (column, row));
    }

    /// <summary>Default framing and invalid pointer values never become scene hits.</summary>
    [Fact]
    public void DefaultAndOutsideInputAreRefused()
    {
        var empty = default(SceneViewportFraming);
        Assert.False(empty.IsFullSurface);
        Assert.False(empty.Contains(0, 0));
        Assert.False(empty.TryNormalize(Vector2.Zero, out _));
        var full = SceneViewportFraming.Resolve(10, 10);
        foreach (var input in new[]
                 {
                     new Vector2(-.1f, .5f), new Vector2(1.1f, .5f),
                     new Vector2(.5f, -.1f), new Vector2(.5f, 1.1f), new Vector2(float.NaN, 0),
                     new Vector2(0, float.PositiveInfinity)
                 })
        {
            Assert.False(full.TryNormalize(input, out var normalized));
            Assert.Equal(Vector2.Zero, normalized);
        }

        Assert.False(full.Contains(double.NaN, 0));
        Assert.False(full.Contains(0, double.NegativeInfinity));
    }
}
