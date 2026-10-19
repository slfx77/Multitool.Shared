// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>Pins the screen background image limits, its key semantics and the row layout sources write into.</summary>
public sealed class ScreenBackgroundImageTests
{
    /// <summary>Sizes from 1 to 4,096 a side are admitted and kept with their key; <c>default</c> is not a valid image.</summary>
    [Fact]
    public void ImageKeepsSizeAndKey()
    {
        var smallest = new ScreenBackgroundImage(1, 1, 0);
        var largest = new ScreenBackgroundImage(4096, 4096, ulong.MaxValue);
        Assert.Equal(1, smallest.Width);
        Assert.Equal(1, smallest.Height);
        Assert.Equal(4096, largest.Width);
        Assert.Equal(4096, largest.Height);
        Assert.Equal(ulong.MaxValue, largest.ContentKey);
        Assert.True(largest.IsValid);
        Assert.False(default(ScreenBackgroundImage).IsValid);
        Assert.Equal(4096, ScreenBackgroundImage.MaximumDimension);
    }

    /// <summary>Two descriptions are the same image exactly when size and key agree: then a renderer skips the fill.</summary>
    [Fact]
    public void EqualityIsSizeAndKey()
    {
        var image = new ScreenBackgroundImage(426, 400, 0x1234);
        Assert.Equal(image, new ScreenBackgroundImage(426, 400, 0x1234));
        Assert.NotEqual(image, new ScreenBackgroundImage(426, 400, 0x1235));
        Assert.NotEqual(image, new ScreenBackgroundImage(427, 400, 0x1234));
        Assert.NotEqual(image, new ScreenBackgroundImage(426, 401, 0x1234));
    }

    /// <summary>Sizes outside 1 to 4,096 are refused on either axis.</summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(4097, 1)]
    [InlineData(1, 4097)]
    public void SizesOutsideTheLimitAreRefused(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundImage(width, height, 0));
    }

    /// <summary>Packed rows are lent one after another; each row has exactly the image's width.</summary>
    [Fact]
    public void PackedRowsFollowEachOther()
    {
        var buffer = new uint[6];
        var pixels = new ScreenBackgroundPixels(buffer, 3, 2);
        Assert.Equal(3, pixels.RowStride);
        pixels.Row(0).Fill(1);
        pixels.Row(1).Fill(2);
        uint[] expected = [1, 1, 1, 2, 2, 2];
        Assert.Equal(expected, buffer);
        Assert.Equal(3, pixels.Row(1).Length);
    }

    /// <summary>
    ///     Strided rows start a stride apart and never touch the pixels between rows, which the renderer never draws; the
    ///     last row needs no padding after it.
    /// </summary>
    [Fact]
    public void StridedRowsLeaveTheGapsAlone()
    {
        var buffer = new uint[2 * 64 + 3];
        Array.Fill(buffer, 0xDEADBEEFu);
        var pixels = new ScreenBackgroundPixels(buffer, 3, 3, 64);
        for (var y = 0; y < pixels.Height; y++)
        {
            pixels.Row(y).Fill((uint)y);
        }

        Assert.Equal(0u, buffer[0]);
        Assert.Equal(0u, buffer[2]);
        Assert.Equal(0xDEADBEEFu, buffer[3]);
        Assert.Equal(0xDEADBEEFu, buffer[63]);
        Assert.Equal(1u, buffer[64]);
        Assert.Equal(2u, buffer[128]);
        Assert.Equal(2u, buffer[130]);
    }

    /// <summary>Rows outside the image, short spans and strides narrower than a row are refused.</summary>
    [Fact]
    public void InvalidRowsAndSpansAreRefused()
    {
        var buffer = new uint[12];
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundPixels(buffer, 4, 3).Row(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundPixels(buffer, 4, 3).Row(-1));
        Assert.Throws<ArgumentException>(() => new ScreenBackgroundPixels(buffer, 4, 4));
        Assert.Throws<ArgumentException>(() => new ScreenBackgroundPixels(buffer, 4, 3, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundPixels(buffer, 4, 3, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundPixels(buffer, 0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundPixels(buffer, 4, 4097));
    }

    /// <summary>A packed pixel holds red, green and blue in its low three bytes and an opaque alpha in the high byte.</summary>
    /// <remarks>Its bytes in memory are therefore R, G, B, A, the order of the renderer's RGBA8 texture.</remarks>
    [Fact]
    public void PackPutsRedInTheLowestByte()
    {
        var pixel = ScreenBackgroundPixels.Pack(0x12, 0x34, 0x56);
        Assert.Equal(0xFF563412u, pixel);
        byte[] expected = [0x12, 0x34, 0x56, 0xFF];
        Assert.Equal(expected, BitConverter.GetBytes(pixel));
    }
}
