// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks cancellation-aware PNG normalization against the established complete-image conversion policy.</summary>
public sealed class PngNormalizationTests
{
    /// <summary>The PNG signature retains the exact caller array, including unsupported trailing bytes, without re-encoding.</summary>
    [Fact]
    public void PngPassthroughRetainsTheExactArrayAndBytes()
    {
        byte[] encoded = [137, 80, 78, 71, 13, 10, 26, 10, 17, 34, 51, 68];
        var original = encoded.ToArray();

        // Keep explicit coverage of the original one-argument compatibility entry point.
        Func<byte[], byte[]> legacyNormalize = PngExporter.EnsurePng;
        Assert.Same(encoded, legacyNormalize(encoded));
        Assert.Same(encoded, PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken));
        Assert.Equal(original, encoded);
        Assert.ThrowsAny<OperationCanceledException>(() => PngExporter.EnsurePng(encoded, new CancellationToken(true)));
        Assert.Equal(original, encoded);
    }

    /// <summary>
    ///     Animation conversion preserves original displayed frames, authored timing and plays independently of encoder
    ///     bytes.
    /// </summary>
    [Fact]
    public void AnimatedNormalizationMatchesThePriorCompleteImagePath()
    {
        var encoded = GifWithTiming();
        var original = encoded.ToArray();
        // NETSCAPE stores repeats after the first play. Inspect the authored bytes independently
        // of either decoder's metadata API: three wire repeats require four APNG total plays.
        var loopExtension = encoded.AsSpan().IndexOf("NETSCAPE2.0"u8);
        Assert.True(loopExtension >= 3);
        Assert.Equal(0x21, encoded[loopExtension - 3]);
        Assert.Equal(0xff, encoded[loopExtension - 2]);
        Assert.Equal(11, encoded[loopExtension - 1]);
        Assert.Equal(3, encoded[loopExtension + 11]);
        Assert.Equal(1, encoded[loopExtension + 12]);
        Assert.Equal((ushort)3, BinaryPrimitives.ReadUInt16LittleEndian(encoded.AsSpan(loopExtension + 13, 2)));
        Assert.Equal(0, encoded[loopExtension + 15]);
        using (var legacy = Image.Load(encoded))
        {
            Assert.Equal(2, legacy.Frames.Count);
            Assert.Equal(7, legacy.Frames[0].Metadata.GetGifMetadata().FrameDelay);
            Assert.Equal(13, legacy.Frames[1].Metadata.GetGifMetadata().FrameDelay);
            // Retain the original API observation; its value is the GIF wire repeat count here.
            Assert.Equal(3, legacy.Metadata.GetGifMetadata().RepeatCount);
        }

        var actual = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);

        Assert.NotSame(encoded, actual);
        Assert.Equal(original, encoded);
        using var readback = Image.Load<Rgba32>(actual);
        Assert.Equal(2, readback.Frames.Count);
        Assert.Equal(new Rgba32(255, 0, 0, 255), readback.Frames[0][0, 0]);
        Assert.Equal(new Rgba32(0, 0, 255, 255), readback.Frames[1][0, 0]);
        Assert.Equal(4u, readback.Metadata.GetPngMetadata().RepeatCount);
        var firstDelay = readback.Frames[0].Metadata.GetPngMetadata().FrameDelay;
        var secondDelay = readback.Frames[1].Metadata.GetPngMetadata().FrameDelay;
        Assert.Equal(7u * firstDelay.Denominator, 100u * firstDelay.Numerator);
        Assert.Equal(13u * secondDelay.Denominator, 100u * secondDelay.Numerator);
    }

    /// <summary>
    ///     Normalization still validates later frames rather than replacing complete image conversion with a thumbnail
    ///     recipe.
    /// </summary>
    [Fact]
    public void MalformedLaterFrameCannotBeNormalizedAsTheFirstFrame()
    {
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        encoded[39] = 0;
        var original = encoded.ToArray();

        Assert.Throws<InvalidDataException>(() =>
            PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken));
        Assert.Equal(original, encoded);
    }

    /// <summary>Cancellation during actual source reads stops normalization while both borrowed streams remain usable.</summary>
    /// <returns>Completion after the encoded read has canceled and ownership is checked.</returns>
    [Fact]
    public async Task CancellationDuringDecodeRetainsBorrowedStreams()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        var original = encoded.ToArray();
        using var source = new ThumbnailCancelAfterReadStream(encoded, cancellation);
        using var destination = new MemoryStream();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PngExporter.NormalizeAsync(source, destination, cancellation.Token));

        Assert.True(source.ReadCount > 0);
        Assert.True(source.CanRead);
        Assert.True(destination.CanWrite);
        Assert.Equal(original, encoded);
    }

    /// <summary>Cancellation at an actual PNG write stops normalization without closing source or destination.</summary>
    /// <returns>Completion after a partial write cancels encoding and ownership is checked.</returns>
    [Fact]
    public async Task CancellationDuringEncodeRetainsBorrowedStreams()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        var original = encoded.ToArray();
        using var source = new MemoryStream(encoded, false);
        using var destination = new PngCancelAfterWriteStream(cancellation);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PngExporter.NormalizeAsync(source, destination, cancellation.Token));

        Assert.True(source.CanRead);
        Assert.True(destination.CanWrite);
        Assert.True(destination.Length > 0);
        Assert.Equal(original, encoded);
    }

    /// <summary>
    ///     Authors explicit GIF frame delays and repeat count to detect accidental metadata stripping during
    ///     normalization.
    /// </summary>
    /// <returns>An owned two-frame GIF with distinct colors and timing metadata.</returns>
    private static byte[] GifWithTiming()
    {
        using var image = Image.Load<Rgba32>(ImageNormalizationFixture.TwoFrameGif());
        image.Metadata.GetGifMetadata().RepeatCount = 3;
        image.Frames[0].Metadata.GetGifMetadata().FrameDelay = 7;
        image.Frames[1].Metadata.GetGifMetadata().FrameDelay = 13;
        using var output = new MemoryStream();
        image.SaveAsGif(output);
        return output.ToArray();
    }
}
