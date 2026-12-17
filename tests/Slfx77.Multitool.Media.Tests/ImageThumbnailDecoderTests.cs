// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises actual ordinary-image bytes, first-frame limits and borrowed stream lifetimes.</summary>
public sealed class ImageThumbnailDecoderTests
{
    /// <summary>Header admission and straight-alpha decoding preserve a nonzero borrowed source position.</summary>
    /// <param name="prefixLength">Unrelated bytes preceding the borrowed image.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void PngPixelsAndIncomingPositionArePreserved(int prefixLength)
    {
        using var pixels = new Image<Rgba32>(2, 1);
        pixels[0, 0] = new Rgba32(0, 255, 0, 255);
        pixels[1, 0] = new Rgba32(200, 40, 80, 128);
        using var input = new MemoryStream();
        input.Write(new byte[prefixLength]);
        pixels.SaveAsPng(input);
        input.Position = prefixLength;
        var token = TestContext.Current.CancellationToken;

        Assert.True(ImageThumbnailDecoder.Fits(input, 2, 2, token));
        Assert.Equal(prefixLength, input.Position);
        var image = ImageThumbnailDecoder.Decode(input, 2, 2, token);

        Assert.Equal(prefixLength, input.Position);
        Assert.True(input.CanRead);
        Assert.Equal((2, 1), (image.Width, image.Height));
        Assert.Equal(new byte[] { 0, 255, 0, 255, 200, 40, 80, 128 }, image.Pixels.ToArray());
        input.Dispose();
        Assert.Equal(200, image.Pixels.Span[4]);
    }

    /// <summary>An invalid later animation frame cannot consume decode work or invalidate the first-frame artwork.</summary>
    /// <param name="breakLaterFrame">Whether the second frame has an invalid zero-width descriptor.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GifDecodesOnlyTheFirstFrame(bool breakLaterFrame)
    {
        byte[] encoded =
        [
            71, 73, 70, 56, 57, 97, 1, 0, 1, 0, 128, 0, 0, 255, 0, 0, 0, 0, 255,
            44, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 68, 1, 0,
            44, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 76, 1, 0, 59
        ];
        if (breakLaterFrame)
        {
            encoded[39] = 0;
        }

        using var input = new MemoryStream(encoded, false);

        Assert.True(ImageThumbnailDecoder.Fits(input, 1, 1, TestContext.Current.CancellationToken));
        var image = ImageThumbnailDecoder.Decode(input, 1, 1, TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 255, 0, 0, 255 }, image.Pixels.ToArray());
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Oversized declarations are rejected from metadata before the deliberately missing pixel body is decoded.</summary>
    /// <param name="width">The declared bitmap width.</param>
    /// <param name="height">The declared bitmap height.</param>
    /// <param name="maximumPixels">The thumbnail's inclusive pixel limit.</param>
    /// <param name="maximumEdge">The thumbnail's inclusive edge limit.</param>
    [Theory]
    [InlineData(8193, 1, 16 * 1024 * 1024, 8192)]
    [InlineData(4097, 4096, 16 * 1024 * 1024, 8192)]
    [InlineData(65536, 65536, int.MaxValue, int.MaxValue)]
    public void OversizedHeaderNeverReachesPixelDecoding(int width, int height, int maximumPixels, int maximumEdge)
    {
        using var input = new MemoryStream(BitmapHeader(width, height), false);
        var token = TestContext.Current.CancellationToken;

        Assert.False(ImageThumbnailDecoder.Fits(input, maximumPixels, maximumEdge, token));
        Assert.Equal(0, input.Position);
        Assert.Throws<NotSupportedException>(() =>
            ImageThumbnailDecoder.Decode(input, maximumPixels, maximumEdge, token));
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>A genuinely truncated admitted frame retains its original ImageSharp failure and borrowed cursor.</summary>
    [Fact]
    public void TruncatedAdmittedFrameKeepsItsDecoderFailure()
    {
        using var input = new MemoryStream(BitmapHeader(2, 2), false);

        Assert.True(ImageThumbnailDecoder.Fits(input, 4, 2, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            ImageThumbnailDecoder.Decode(input, 4, 2, TestContext.Current.CancellationToken));
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Cancellation signaled by an actual encoded read propagates without closing or advancing the borrowed input.</summary>
    /// <param name="identifyOnly">Whether the metadata-only entry point is being exercised.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationDuringReadRestoresBorrowedInput(bool identifyOnly)
    {
        using var cancellation = new CancellationTokenSource();
        using var input = new ThumbnailCancelAfterReadStream(BitmapHeader(2, 2), cancellation);

        if (identifyOnly)
        {
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ImageThumbnailDecoder.Fits(input, 4, 2, cancellation.Token));
        }
        else
        {
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ImageThumbnailDecoder.Decode(input, 4, 2, cancellation.Token));
        }

        Assert.True(input.ReadCount > 0);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Pre-cancellation does not admit any read or transfer source ownership.</summary>
    [Fact]
    public void PreCancellationDoesNotReadSource()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var input = new ThumbnailCancelAfterReadStream(BitmapHeader(2, 2), cancellation);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            ImageThumbnailDecoder.Decode(input, 4, 2, cancellation.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => ImageThumbnailDecoder.Fits(input, 4, 2, cancellation.Token));
        Assert.Equal(0, input.ReadCount);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Invalid policy values are rejected before malformed input can reach a codec.</summary>
    /// <param name="maximumPixels">The requested pixel limit.</param>
    /// <param name="maximumEdge">The requested dimension limit.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void InvalidPolicyDoesNotReadInput(int maximumPixels, int maximumEdge)
    {
        using var input = new MemoryStream("not an image"u8.ToArray());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ImageThumbnailDecoder.Fits(input, maximumPixels, maximumEdge, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ImageThumbnailDecoder.Decode(input, maximumPixels, maximumEdge, TestContext.Current.CancellationToken));
        Assert.Equal(0, input.Position);
    }

    /// <summary>Checks inclusive admission and rejects nonpositive or unrepresentable externally supplied dimensions.</summary>
    [Fact]
    public void ExternalDimensionPolicyUsesInclusiveBounds()
    {
        Assert.True(ImageThumbnailDecoder.FitsDimensions(4096, 4096, 16 * 1024 * 1024, 4096));
        Assert.False(ImageThumbnailDecoder.FitsDimensions(0, 1, 1, 1));
        Assert.False(ImageThumbnailDecoder.FitsDimensions(1, -1, 1, 1));
        Assert.False(ImageThumbnailDecoder.FitsDimensions(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue));
    }

    /// <summary>Writes independently controlled dimensions with an intentionally absent bitmap pixel body.</summary>
    /// <param name="width">The declared first-frame width.</param>
    /// <param name="height">The declared first-frame height.</param>
    /// <returns>A standard 24-bit BMP header ending exactly where its pixel data would start.</returns>
    private static byte[] BitmapHeader(int width, int height)
    {
        var bytes = new byte[54];
        "BM"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), height);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28), 24);
        return bytes;
    }
}
