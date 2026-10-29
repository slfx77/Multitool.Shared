// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Png.Chunks;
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
    /// <summary>Explicit decoding receives the exact options, avoids identification and returns independent alpha pixels.</summary>
    [Fact]
    public void ExplicitDecoderRetainsCallerOptionsPixelsAndBorrowedOrigin()
    {
        byte[] expected = [25, 50, 75, 255, 200, 100, 50, 128, 0, 0, 0, 255];
        using var input = new MemoryStream();
        input.Write(new byte[19]);
        using (var image = Image.LoadPixelData<Rgba32>(expected, 3, 1)) image.SaveAsPng(input);
        input.Position = 19;
        var configuration = Configuration.Default.Clone();
        var options = new DecoderOptions { Configuration = configuration, SkipMetadata = false };
        var decoder = new ObservedExplicitDecoder(PngDecoder.Instance);

        var frame = ImageFrameDecoder.DecodeFirstFrame(input, decoder, options,
            TestContext.Current.CancellationToken);

        Assert.Equal(1, decoder.DecodeCalls);
        Assert.Same(options, decoder.ReceivedOptions);
        Assert.Same(configuration, options.Configuration);
        Assert.False(options.SkipMetadata);
        Assert.Equal(19, input.Position);
        Assert.True(input.CanRead);
        Assert.Equal((3, 1), (frame.Width, frame.Height));
        Assert.Equal(expected, frame.Pixels.ToArray());
        input.Dispose();
        Assert.Equal(expected, frame.Pixels.ToArray());
    }

    /// <summary>Default explicit PNG options decode both real APNG frames before returning the original root pixels.</summary>
    [Fact]
    public void ExplicitPngDecoderRetainsDefaultApngTraversal()
    {
        using var image = new Image<Rgba32>(2, 1, new Rgba32(255, 0, 0, 255));
        using var second = new Image<Rgba32>(2, 1);
        second[0, 0] = new Rgba32(255, 0, 0, 255);
        second[1, 0] = new Rgba32(0, 0, 255, 255);
        image.Frames.AddFrame(second.Frames.RootFrame);
        image.Metadata.GetPngMetadata().AnimateRootFrame = true;
        foreach (var sourceFrame in image.Frames)
            sourceFrame.Metadata.GetPngMetadata().BlendMethod = PngBlendMethod.Source;
        using var input = new MemoryStream();
        image.SaveAsPng(input);
        input.Position = 0;
        var options = new DecoderOptions();
        var decoder = new ObservedExplicitDecoder(PngDecoder.Instance);

        var frame = ImageFrameDecoder.DecodeFirstFrame(input, decoder, options,
            TestContext.Current.CancellationToken);

        Assert.Same(options, decoder.ReceivedOptions);
        Assert.Equal(2, decoder.DecodedFrames);
        Assert.Equal((2, 1), (frame.Width, frame.Height));
        Assert.Equal(new byte[] { 255, 0, 0, 255, 255, 0, 0, 255 }, frame.Pixels.ToArray());
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>The exact metadata option controls real PNG text retention in the supplied decoder's image.</summary>
    /// <param name="skipMetadata">Whether the caller requests metadata omission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitPngDecoderRetainsCallerMetadataPolicy(bool skipMetadata)
    {
        using var image = new Image<Rgba32>(1, 1, new Rgba32(255, 0, 0, 255));
        image.Metadata.GetPngMetadata().TextData.Add(
            new PngTextData("Comment", "Original PNG metadata.", string.Empty, string.Empty));
        using var input = new MemoryStream();
        image.SaveAsPng(input);
        input.Position = 0;
        var options = new DecoderOptions { SkipMetadata = skipMetadata };
        var decoder = new ObservedExplicitDecoder(PngDecoder.Instance);

        var frame = ImageFrameDecoder.DecodeFirstFrame(input, decoder, options,
            TestContext.Current.CancellationToken);

        Assert.Same(options, decoder.ReceivedOptions);
        Assert.Equal(skipMetadata, options.SkipMetadata);
        if (skipMetadata) Assert.Empty(decoder.PngTextValues);
        else Assert.Equal("Original PNG metadata.", Assert.Single(decoder.PngTextValues));
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, frame.Pixels.ToArray());
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>The explicit API retains the caller's all-frame or single-frame decoder work before copying frame zero.</summary>
    /// <param name="maximumFrames">The exact caller frame limit.</param>
    /// <param name="decodedFrames">The independent two-frame GIF's expected decode count.</param>
    [Theory]
    [InlineData(1U, 1)]
    [InlineData(uint.MaxValue, 2)]
    public void ExplicitDecoderRetainsCallerFrameLimit(uint maximumFrames, int decodedFrames)
    {
        using var image = new Image<Rgba32>(1, 1, new Rgba32(255, 0, 0, 255));
        using var second = new Image<Rgba32>(1, 1, new Rgba32(0, 255, 0, 255));
        image.Frames.AddFrame(second.Frames.RootFrame);
        using var input = new MemoryStream();
        image.SaveAsGif(input);
        input.Position = 0;
        var options = new DecoderOptions { MaxFrames = maximumFrames };
        var decoder = new ObservedExplicitDecoder(GifDecoder.Instance);

        var frame = ImageFrameDecoder.DecodeFirstFrame(input, decoder, options,
            TestContext.Current.CancellationToken);

        Assert.Same(options, decoder.ReceivedOptions);
        Assert.Equal(decodedFrames, decoder.DecodedFrames);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, frame.Pixels.ToArray());
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>A supplied BMP decoder rejects real PNG bytes with the same codec diagnostic as a direct decode.</summary>
    [Fact]
    public void ExplicitDecoderDoesNotAcceptAnotherFormatByAutomaticDetection()
    {
        var data = PngBytes();
        var options = new DecoderOptions();
        using var direct = new MemoryStream(data, writable: false);
        var expected = Record.Exception(() =>
        {
            // Compare the synchronous codec API used in production; it has no cancellation-token overload.
#pragma warning disable xUnit1051
            using var image = BmpDecoder.Instance.Decode<Rgba32>(options, direct);
#pragma warning restore xUnit1051
        });
        using var input = new MemoryStream(data, writable: false);

        var actual = Record.Exception(() => ImageFrameDecoder.DecodeFirstFrame(input, BmpDecoder.Instance,
            options, TestContext.Current.CancellationToken));

        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Equal(expected.GetType(), actual.GetType());
        Assert.Equal(expected.Message, actual.Message);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Actual malformed and truncated format inputs retain direct MemoryStream decoder outcomes and diagnostics.</summary>
    /// <param name="format">The real PNG, JPEG or GIF encoder and explicit decoder used for comparison.</param>
    [Theory]
    [InlineData("png")]
    [InlineData("jpeg")]
    [InlineData("gif")]
    public void ExplicitDecoderRetainsBoundedMalformedInputDiagnostics(string format)
    {
        using var authored = new Image<Rgba32>(2, 1, new Rgba32(255, 0, 0, 255));
        using var encoded = new MemoryStream();
        IImageDecoder decoder;
        var options = format == "gif" ? new DecoderOptions { MaxFrames = 1 } : new DecoderOptions();
        switch (format)
        {
            case "png": authored.SaveAsPng(encoded); decoder = PngDecoder.Instance; break;
            case "jpeg": authored.SaveAsJpeg(encoded); decoder = JpegDecoder.Instance; break;
            case "gif": authored.SaveAsGif(encoded); decoder = GifDecoder.Instance; break;
            default: throw new ArgumentOutOfRangeException(nameof(format));
        }
        var bytes = encoded.ToArray();
        var cases = new[] { 0, 1, 8, bytes.Length / 2, bytes.Length - 1, bytes.Length }.Distinct()
            .Select(length => (Label: "prefix-" + length, Bytes: bytes[..length])).ToList();
        cases.Add(("declared-skip-past-end", WithBoundedSkippedPayload(format, bytes)));
        foreach (var item in cases)
        {
            byte[]? expectedPixels = null;
            var expectedSize = (Width: 0, Height: 0);
            using var direct = new MemoryStream(item.Bytes, writable: false);
            var expectedFailure = Record.Exception(() =>
            {
                using var image = decoder.Decode<Rgba32>(options, direct);
                expectedSize = (image.Width, image.Height);
                expectedPixels = new byte[checked(image.Width * image.Height * 4)];
                image.CopyPixelDataTo(expectedPixels);
            });
            using var input = new MemoryStream(item.Bytes, writable: false);
            var actualSize = (Width: 0, Height: 0);
            byte[]? actualPixels = null;
            var actualFailure = Record.Exception(() =>
            {
                var frame = ImageFrameDecoder.DecodeFirstFrame(input, decoder, options,
                    TestContext.Current.CancellationToken);
                actualSize = (frame.Width, frame.Height);
                actualPixels = frame.Pixels.ToArray();
            });

            Assert.True((expectedFailure is null) == (actualFailure is null),
                $"{format}/{item.Label}: direct and borrowed decoder outcomes differ.");
            if (expectedFailure is not null)
            {
                Assert.NotNull(actualFailure);
                Assert.Equal(expectedFailure.GetType(), actualFailure.GetType());
                Assert.Equal(expectedFailure.Message, actualFailure.Message);
            }
            else
            {
                Assert.Equal(expectedSize, actualSize);
                Assert.Equal(expectedPixels, actualPixels);
            }
            Assert.Equal(0, input.Position);
            Assert.True(input.CanRead);
        }
    }

    /// <summary>An original decoder exception after a read keeps its identity while the caller's cursor is restored.</summary>
    [Fact]
    public void ExplicitDecoderFailureRetainsOriginalExceptionAndBorrowedCursor()
    {
        using var input = new MemoryStream(new byte[32], writable: false);
        input.Position = 7;
        var expected = new InvalidImageContentException("Original supplied decoder failure.");
        var decoder = new ObservedExplicitDecoder(PngDecoder.Instance) { DecodeFailure = expected };

        var actual = Assert.Throws<InvalidImageContentException>(() => ImageFrameDecoder.DecodeFirstFrame(
            input, decoder, new DecoderOptions(), TestContext.Current.CancellationToken));

        Assert.Same(expected, actual);
        Assert.Equal(1, decoder.DecodeCalls);
        Assert.Equal(7, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Explicit real PNG decoding observes source-read cancellation and restores rather than closes the input.</summary>
    [Fact]
    public void ExplicitDecoderRetainsReadCancellationAndBorrowedCursor()
    {
        using var cancellation = new CancellationTokenSource();
        using var input = new ThumbnailCancelAfterReadStream(PngBytes(), cancellation);

        var actual = Assert.ThrowsAny<OperationCanceledException>(() => ImageFrameDecoder.DecodeFirstFrame(
            input, PngDecoder.Instance, new DecoderOptions(), cancellation.Token));

        Assert.Equal(cancellation.Token, actual.CancellationToken);
        Assert.True(input.ReadCount > 0);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Pre-cancellation reaches neither source reads nor the supplied decoder.</summary>
    [Fact]
    public void ExplicitDecoderPreCancellationLeavesSourceAndDecoderUntouched()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var input = new ThumbnailCancelAfterReadStream(PngBytes(), cancellation);
        var decoder = new ObservedExplicitDecoder(PngDecoder.Instance);

        var actual = Assert.ThrowsAny<OperationCanceledException>(() => ImageFrameDecoder.DecodeFirstFrame(
            input, decoder, new DecoderOptions(), cancellation.Token));

        Assert.Equal(cancellation.Token, actual.CancellationToken);
        Assert.Equal(0, decoder.DecodeCalls);
        Assert.Equal(0, input.ReadCount);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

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
        using (var image = Image.LoadPixelData<Rgba32>(expected, 3, 1)) image.SaveAsPng(input);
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
            Assert.ThrowsAny<OperationCanceledException>(() => ImageFrameDecoder.Fits(input, 1, 1, cancellation.Token));
        else
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ImageFrameDecoder.Decode(input, 1, 1, cancellation.Token));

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

    /// <summary>Inserts a small malformed ancillary segment whose declared skip exceeds the actual encoded extent.</summary>
    /// <param name="format">The existing PNG, JPEG or GIF fixture format.</param>
    /// <param name="encoded">A real two-pixel image from the selected encoder.</param>
    /// <returns>Independent malformed bytes with all declared offsets bounded below 8 KiB.</returns>
    private static byte[] WithBoundedSkippedPayload(string format, byte[] encoded)
    {
        Assert.InRange(encoded.Length, 33, 4096);
        byte[] segment;
        int offset;
        switch (format)
        {
            case "png":
                offset = 33; // The complete PNG signature and mandatory IHDR chunk.
                segment = new byte[12];
                BinaryPrimitives.WriteUInt32BigEndian(segment, (uint)(encoded.Length + 64));
                "vpAg"u8.CopyTo(segment.AsSpan(4));
                break;
            case "jpeg":
                offset = 2; // SOI is followed by an unknown application marker.
                segment = [0xff, 0xef, 0, 0];
                BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), checked((ushort)(encoded.Length + 64)));
                break;
            case "gif":
                offset = 13 + ((encoded[10] & 0x80) != 0 ? 3 * (1 << ((encoded[10] & 7) + 1)) : 0);
                segment = [0x21, 0xfe, 0xff]; // A comment declares 255 bytes absent from this short fixture.
                Assert.True(encoded.Length - offset < 255);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(format));
        }
        return encoded[..offset].Concat(segment).Concat(encoded[offset..]).ToArray();
    }

    /// <summary>Delegates real pixel decoding while rejecting any added metadata preflight or asynchronous staging.</summary>
    /// <param name="decoder">The exact existing format decoder used by the behavior test.</param>
    private sealed class ObservedExplicitDecoder(IImageDecoder decoder) : IImageDecoder
    {
        /// <summary>The number of supplied generic pixel-decode calls.</summary>
        internal int DecodeCalls { get; private set; }
        /// <summary>The exact options instance received from the caller.</summary>
        internal DecoderOptions? ReceivedOptions { get; private set; }
        /// <summary>The actual frame count returned by the real decoder before its image is disposed.</summary>
        internal int DecodedFrames { get; private set; }
        /// <summary>The actual text metadata observed in a real PNG decode before its image is disposed.</summary>
        internal string[] PngTextValues { get; private set; } = [];
        /// <summary>An optional original codec failure raised after consuming one borrowed source byte.</summary>
        internal Exception? DecodeFailure { get; init; }

        /// <inheritdoc />
        /// <summary>Records the exact options and generic decode call, then delegates pixel decoding or injects the original failure after one byte read.</summary>
        /// <typeparam name="TPixel">The pixel type requested from the real format decoder.</typeparam>
        /// <param name="options">The unchanged caller options, retained by reference for assertions.</param>
        /// <param name="stream">The borrowed encoded input; this fixture neither restores its cursor nor closes it.</param>
        /// <returns>The real decoder's image, owned by the caller; frame count and PNG text observations are captured before return.</returns>
        public Image<TPixel> Decode<TPixel>(DecoderOptions options, Stream stream)
            where TPixel : unmanaged, IPixel<TPixel>
        {
            DecodeCalls++;
            ReceivedOptions = options;
            if (DecodeFailure is { } failure)
            {
                stream.ReadByte();
                throw failure;
            }

            var image = decoder.Decode<TPixel>(options, stream);
            DecodedFrames = image.Frames.Count;
            if (ReferenceEquals(decoder, PngDecoder.Instance))
                PngTextValues = image.Metadata.GetPngMetadata().TextData.Select(text => text.Value).ToArray();
            return image;
        }

        /// <inheritdoc />
        /// <summary>Rejects nongeneric decoding to require the tested path to request its pixel type explicitly.</summary>
        /// <param name="options">Unused options; no decoder is invoked.</param>
        /// <param name="stream">Unused borrowed input; no bytes are read.</param>
        /// <exception cref="InvalidOperationException">Every nongeneric decode request fails immediately.</exception>
        public Image Decode(DecoderOptions options, Stream stream) =>
            throw new InvalidOperationException("Explicit decoding must request RGBA pixels directly.");
        /// <inheritdoc />
        /// <summary>Rejects metadata identification so explicit decoding cannot acquire a hidden preflight step.</summary>
        /// <param name="options">Unused identification options.</param>
        /// <param name="stream">Unused borrowed input; no bytes are read.</param>
        /// <exception cref="InvalidOperationException">Every identification request fails immediately.</exception>
        public ImageInfo Identify(DecoderOptions options, Stream stream) =>
            throw new InvalidOperationException("Explicit decoding must not add image identification.");
        /// <inheritdoc />
        /// <summary>Rejects asynchronous identification synchronously, before returning any task or reading input.</summary>
        /// <param name="options">Unused identification options.</param>
        /// <param name="stream">Unused borrowed input.</param>
        /// <param name="cancellationToken">Unused; cancellation cannot replace the forbidden-operation failure.</param>
        /// <exception cref="InvalidOperationException">The explicit route must not perform asynchronous identification.</exception>
        public Task<ImageInfo> IdentifyAsync(DecoderOptions options, Stream stream,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Explicit decoding must not add asynchronous identification.");
        /// <inheritdoc />
        /// <summary>Rejects asynchronous generic decoding synchronously to detect an added input-staging path.</summary>
        /// <typeparam name="TPixel">The requested pixel type; no image is created.</typeparam>
        /// <param name="options">Unused decoder options.</param>
        /// <param name="stream">Unused borrowed input; no bytes are read.</param>
        /// <param name="cancellationToken">Unused; the forbidden-operation failure is unconditional.</param>
        /// <exception cref="InvalidOperationException">No asynchronous decode task is returned.</exception>
        public Task<Image<TPixel>> DecodeAsync<TPixel>(DecoderOptions options, Stream stream,
            CancellationToken cancellationToken = default) where TPixel : unmanaged, IPixel<TPixel> =>
            throw new InvalidOperationException("Explicit decoding must not add asynchronous input staging.");
        /// <inheritdoc />
        /// <summary>Rejects asynchronous nongeneric decoding synchronously without staging or decoding input.</summary>
        /// <param name="options">Unused decoder options.</param>
        /// <param name="stream">Unused borrowed input; no bytes are read.</param>
        /// <param name="cancellationToken">Unused; the forbidden-operation failure is unconditional.</param>
        /// <exception cref="InvalidOperationException">No asynchronous decode task is returned.</exception>
        public Task<Image> DecodeAsync(DecoderOptions options, Stream stream,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Explicit decoding must not add asynchronous input staging.");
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
