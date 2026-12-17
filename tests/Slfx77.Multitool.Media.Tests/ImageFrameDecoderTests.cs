// SPDX-License-Identifier: 0BSD

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks full-size first-frame decoding, caller policy and borrowed source behavior without allocating large
///     frames.
/// </summary>
public sealed class ImageFrameDecoderTests
{
    /// <summary>
    ///     The general API and thumbnail facade produce identical, unresized straight-alpha pixels and preserve source
    ///     ownership.
    /// </summary>
    [Fact]
    public void GeneralAndThumbnailDecodersPreserveExactPixelsAndBorrowedOrigin()
    {
        using var input = new MemoryStream();
        input.Write(new byte[19]);
        byte[] expected = [25, 50, 75, 255, 200, 100, 50, 128, 0, 0, 0, 255];
        using (var image = Image.LoadPixelData<Rgba32>(expected, 3, 1))
        {
            image.SaveAsPng(input);
        }

        input.Position = 19;
        var token = TestContext.Current.CancellationToken;

        Assert.True(ImageFrameDecoder.Fits(input, 3, 3, token));
        Assert.Equal(19, input.Position);
        var frame = ImageFrameDecoder.Decode(input, int.MaxValue, int.MaxValue, token);
        var thumbnailFrame = ImageThumbnailDecoder.Decode(input, 3, 3, token);

        Assert.Equal(19, input.Position);
        Assert.True(input.CanRead);
        Assert.Equal((3, 1), (frame.Width, frame.Height));
        Assert.Equal(expected, frame.Pixels.ToArray());
        Assert.Equal(expected, thumbnailFrame.Pixels.ToArray());
        input.Dispose();
        Assert.Equal(expected, frame.Pixels.ToArray());
    }

    /// <summary>
    ///     Decoder allocation policy grows from actual RGBA dimensions at exact MiB boundaries, retaining the old
    ///     small-frame minimum.
    /// </summary>
    /// <param name="width">An admitted frame width; no corresponding pixels are allocated.</param>
    /// <param name="height">An admitted frame height; no corresponding pixels are allocated.</param>
    /// <param name="expectedMegabytes">The inclusive allocation-group limit in whole MiB.</param>
    [Theory]
    [InlineData(1, 1, 128)]
    [InlineData(4096, 8192, 128)]
    [InlineData(4096, 8193, 129)]
    [InlineData(8192, 8192, 256)]
    public void AllocationGroupLimitFollowsAdmittedFrame(int width, int height, int expectedMegabytes)
    {
        Assert.Equal(expectedMegabytes, ImageFrameDecoder.AllocationLimitMegabytes(width, height));
        Assert.True(ImageFrameDecoder.FitsDimensions(width, height, int.MaxValue, int.MaxValue));
    }

    /// <summary>
    ///     The largest representable RGBA array has a bounded rounded allocator limit; one more pixel cannot enter
    ///     decoding.
    /// </summary>
    [Fact]
    public void ManagedArrayBoundaryLimitsFrameAndAllocatorAdmission()
    {
        var largestPixelCount = Array.MaxLength / 4;

        Assert.True(ImageFrameDecoder.FitsDimensions(largestPixelCount, 1, int.MaxValue, int.MaxValue));
        Assert.Equal(2048, ImageFrameDecoder.AllocationLimitMegabytes(largestPixelCount, 1));
        Assert.False(ImageFrameDecoder.FitsDimensions(largestPixelCount + 1, 1, int.MaxValue, int.MaxValue));
        Assert.Throws<NotSupportedException>(() =>
            ImageFrameDecoder.AllocationLimitMegabytes(largestPixelCount + 1, 1));
        Assert.Throws<NotSupportedException>(() =>
            ImageFrameDecoder.AllocationLimitMegabytes(int.MaxValue, int.MaxValue));
    }

    /// <summary>A full-image caller can admit dimensions beyond gallery policy without an implicit thumbnail-size restriction.</summary>
    [Fact]
    public void CallerPolicySeparatesFullImageAndThumbnailAdmission()
    {
        const int width = 8192;
        const int height = 8192;

        Assert.False(ImageThumbnailDecoder.FitsDimensions(width, height, 16 * 1024 * 1024, 8192));
        Assert.True(ImageFrameDecoder.FitsDimensions(width, height, 64 * 1024 * 1024, 8192));
        Assert.False(ImageFrameDecoder.FitsDimensions(width, height, 64 * 1024 * 1024, 8191));
        Assert.Equal(256, ImageFrameDecoder.AllocationLimitMegabytes(width, height));
    }

    /// <summary>Cancellation after a physical read retires general frame preparation without closing or advancing the input.</summary>
    /// <param name="identifyOnly">Whether only the metadata admission entry point is called.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GeneralApiRetainsCancellationAndBorrowedCursor(bool identifyOnly)
    {
        using var cancellation = new CancellationTokenSource();
        using var input = new ThumbnailCancelAfterReadStream(PngBytes(), cancellation);

        if (identifyOnly)
        {
            Assert.ThrowsAny<OperationCanceledException>(() => ImageFrameDecoder.Fits(input, 1, 1, cancellation.Token));
        }
        else
        {
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ImageFrameDecoder.Decode(input, 1, 1, cancellation.Token));
        }

        Assert.True(input.ReadCount > 0);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Pre-cancellation rejects both entry points without even reading a valid header.</summary>
    [Fact]
    public void GeneralApiPreCancellationLeavesInputUnread()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var input = new ThumbnailCancelAfterReadStream(PngBytes(), cancellation);

        Assert.ThrowsAny<OperationCanceledException>(() => ImageFrameDecoder.Fits(input, 1, 1, cancellation.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => ImageFrameDecoder.Decode(input, 1, 1, cancellation.Token));
        Assert.Equal(0, input.ReadCount);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Allocation settings reject nonpositive frame dimensions before creating an allocator.</summary>
    /// <param name="width">The candidate frame width.</param>
    /// <param name="height">The candidate frame height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    public void InvalidFrameCannotChooseAllocator(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageFrameDecoder.AllocationLimitMegabytes(width, height));
    }

    /// <summary>Creates one real PNG frame for cancellation tests without calling the decoder under test.</summary>
    /// <returns>Owned bytes encoding one opaque red pixel.</returns>
    private static byte[] PngBytes()
    {
        using var image = new Image<Rgba32>(1, 1, new Rgba32(255, 0, 0, 255));
        using var output = new MemoryStream();
        image.SaveAsPng(output);
        return output.ToArray();
    }
}
