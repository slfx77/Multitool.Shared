// SPDX-License-Identifier: 0BSD

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks direct streamed image conversion, byte-exact PNG retention and borrowed-input lifetime.</summary>
public sealed class PngStreamNormalizationTests
{
    /// <summary>PNG passthrough starts at the caller's origin and retains bytes after the signature without interpretation.</summary>
    [Fact]
    public void PngPassthroughRetainsRemainingBytesAndBorrowedOwnership()
    {
        byte[] encoded = [137, 80, 78, 71, 13, 10, 26, 10, 17, 34, 51, 68];
        byte[] container = [11, 22, 33, .. encoded];
        var original = container.ToArray();
        using var source = new SourceReadBoundedTestStream(container, 3);
        source.Position = 3;

        var actual = PngExporter.EnsurePng(source, TestContext.Current.CancellationToken);

        Assert.Equal(encoded, actual);
        Assert.Equal(container.Length, source.Position);
        Assert.False(source.IsDisposed);
        Assert.Equal(original, container);
    }

    /// <summary>Stream conversion preserves the complete animation and metadata policy of the existing array entry point.</summary>
    [Fact]
    public void AnimatedInputAtNonzeroOriginMatchesArrayConversion()
    {
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        var expected = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);
        using var source = new MemoryStream([5, 6, 7, .. encoded], false);
        source.Position = 3;

        var actual = PngExporter.EnsurePng(source, TestContext.Current.CancellationToken);

        Assert.Equal(expected, actual);
        Assert.True(source.CanRead);
        using var image = Image.Load<Rgba32>(actual);
        Assert.Equal(2, image.Frames.Count);
        Assert.Equal(new Rgba32(255, 0, 0, 255), image.Frames[0][0, 0]);
        Assert.Equal(new Rgba32(0, 0, 255, 255), image.Frames[1][0, 0]);
    }

    /// <summary>BigTIFF offsets remain image-relative through short reads from a borrowed stream at a nonzero origin.</summary>
    /// <param name="bigEndian">Whether the independent fixture uses big-endian fields and samples.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BigTiffAtNonzeroOriginRetainsBorrowedInput(bool bigEndian)
    {
        var encoded = PngNativeColorTransformTests.GrayBigTiff([[0x1234, 0x89ab]], bigEndian);
        byte[] container = [11, 22, 33, .. encoded];
        var original = container.ToArray();
        using var source = new SourceReadBoundedTestStream(container, 7);
        source.Position = 3;

        var actual = PngExporter.EnsurePng(source, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba64>(actual);
        Assert.Equal(2, decoded.Width);
        Assert.Equal(1, decoded.Height);
        Assert.Equal(new Rgba64(0x1234, 0x1234, 0x1234, 65535), decoded[0, 0]);
        Assert.Equal(new Rgba64(0x89ab, 0x89ab, 0x89ab, 65535), decoded[1, 0]);
        Assert.False(source.IsDisposed);
        Assert.Equal(original, container);
    }

    /// <summary>A valid first BigTIFF page cannot hide a truncated later directory during complete normalization.</summary>
    /// <param name="bigEndian">Whether the independent fixture uses big-endian directory fields.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TruncatedLaterBigTiffPageRetainsImageFailureAndBorrowedInput(bool bigEndian)
    {
        var encoded = PngNativeColorTransformTests.GrayBigTiff([[0x1234], [0x5678]], bigEndian);
        // The first page points to byte 304; retain its eight-byte entry count but none of its entries.
        using var source = new MemoryStream(encoded[..312], false);

        Assert.Throws<InvalidDataException>(() =>
            PngExporter.EnsurePng(source, TestContext.Current.CancellationToken));

        Assert.True(source.CanRead);
    }

    /// <summary>Direct decode does not consume an unrelated large tail that ImageSharp's asynchronous staging reads in full.</summary>
    /// <returns>Completion after comparing independently observed source IO for the two decoder paths.</returns>
    [Fact]
    public async Task NormalizationAvoidsWholeInputStaging()
    {
        const int tailBytes = 8 * 1024 * 1024;
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        using var previous = new ImageFrameReadCountStream(encoded, tailBytes);
        using (var image = await Image.LoadAsync(previous, TestContext.Current.CancellationToken))
        {
            Assert.Equal(2, image.Frames.Count);
        }

        Assert.True(previous.BytesRead >= tailBytes);

        using var source = new ImageFrameReadCountStream(encoded, tailBytes);
        var actual = PngExporter.EnsurePng(source, TestContext.Current.CancellationToken);

        Assert.InRange(source.BytesRead, encoded.Length, 128 * 1024);
        Assert.True(source.CanRead);
        using var readback = Image.Load<Rgba32>(actual);
        Assert.Equal(2, readback.Frames.Count);
        Assert.Equal(new Rgba32(0, 0, 255, 255), readback.Frames[1][0, 0]);
    }

    /// <summary>Cancellation before admission leaves the original cursor and source lifetime untouched.</summary>
    [Fact]
    public void PreCancellationDoesNotReadOrCloseInput()
    {
        using var source = new SourceReadBoundedTestStream(ImageNormalizationFixture.TwoFrameGif());
        var token = new CancellationToken(true);

        var error = Assert.ThrowsAny<OperationCanceledException>(() => PngExporter.EnsurePng(source, token));

        Assert.Equal(token, error.CancellationToken);
        Assert.Empty(source.ReadRequests);
        Assert.Equal(0, source.Position);
        Assert.False(source.IsDisposed);
    }

    /// <summary>A cancellation signaled by a real source read prevents publication and leaves the input borrowed.</summary>
    [Fact]
    public void ReadCancellationDoesNotCloseInput()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var source = new ThumbnailCancelAfterReadStream(ImageNormalizationFixture.TwoFrameGif(), cancellation);

        Assert.ThrowsAny<OperationCanceledException>(() => PngExporter.EnsurePng(source, cancellation.Token));

        Assert.True(source.ReadCount > 0);
        Assert.True(source.CanRead);
    }

    /// <summary>Malformed later animation data still rejects full conversion rather than silently keeping its first frame.</summary>
    [Fact]
    public void MalformedLaterFrameLeavesInputOpen()
    {
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        encoded[39] = 0;
        using var source = new MemoryStream(encoded, false);

        Assert.Throws<InvalidDataException>(() =>
            PngExporter.EnsurePng(source, TestContext.Current.CancellationToken));

        Assert.True(source.CanRead);
    }
}
