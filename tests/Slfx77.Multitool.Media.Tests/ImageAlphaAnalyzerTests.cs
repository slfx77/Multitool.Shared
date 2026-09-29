// SPDX-License-Identifier: 0BSD

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks measured straight-alpha facts, root-frame semantics and cancellation without mutating borrowed pixels.</summary>
public sealed class ImageAlphaAnalyzerTests
{
    /// <summary>Opaque, cutout and fractional alpha produce distinct facts for both encoded and already decoded input.</summary>
    /// <param name="alpha">The authored alpha of the second pixel.</param>
    /// <param name="any">Whether the alpha represents nonopaque pixels.</param>
    /// <param name="soft">Whether the alpha requires fractional blending.</param>
    [Theory]
    [InlineData(255, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, true, true)]
    [InlineData(128, true, true)]
    [InlineData(254, true, true)]
    public void EncodedAndDecodedPixelsHaveTheSameMeasuredFacts(byte alpha, bool any, bool soft)
    {
        byte[] rgba = [10, 20, 30, 255, 200, 100, 50, alpha];
        var original = rgba.ToArray();
        using var image = Image.LoadPixelData<Rgba32>(rgba, 2, 1);
        using var output = new MemoryStream();
        image.SaveAsPng(output);
        var encoded = output.ToArray();
        var encodedOriginal = encoded.ToArray();
        var expected = new ImageAlphaFacts(any, soft);
        var token = TestContext.Current.CancellationToken;

        Assert.Equal(expected, ImageAlphaAnalyzer.Analyze(rgba, token));
        Assert.Equal(expected, ImageAlphaAnalyzer.AnalyzeEncoded(encoded, token));
        Assert.Equal(any, PngExporter.HasTransparentPixel(encoded, token));
        // Keep explicit coverage of the original one-argument compatibility entry point.
        Func<byte[], bool> legacyTransparency = PngExporter.HasTransparentPixel;
        Assert.Equal(any, legacyTransparency(encoded));
        Assert.Equal(original, rgba);
        Assert.Equal(encodedOriginal, encoded);
    }

    /// <summary>A cutout pixel does not stop a later fractional alpha from being reported.</summary>
    [Fact]
    public void CutoutBeforeFractionalPixelRetainsBothFacts()
    {
        byte[] rgba = [255, 0, 255, 0, 0, 255, 0, 255, 17, 34, 51, 128];

        Assert.Equal(new ImageAlphaFacts(true, true),
            ImageAlphaAnalyzer.Analyze(rgba, TestContext.Current.CancellationToken));
        Assert.Equal(new ImageAlphaFacts(false, false),
            ImageAlphaAnalyzer.Analyze([], TestContext.Current.CancellationToken));
    }

    /// <summary>Later-frame transparency remains excluded from facts even though the complete image is decoded.</summary>
    [Fact]
    public void EncodedFactsDescribeTheRootFrameOnly()
    {
        using var image = new Image<Rgba32>(1, 1, new Rgba32(255, 0, 0, 255));
        using var later = new Image<Rgba32>(1, 1, new Rgba32(0, 0, 255, 128));
        image.Frames.AddFrame(later.Frames.RootFrame);
        using var output = new MemoryStream();
        image.SaveAsPng(output);
        var encoded = output.ToArray();
        using var readback = Image.Load<Rgba32>(encoded);
        Assert.Equal(2, readback.Frames.Count);
        Assert.Equal(128, readback.Frames[1][0, 0].A);

        var result = ImageAlphaAnalyzer.AnalyzeEncoded(encoded, TestContext.Current.CancellationToken);

        Assert.Equal(new ImageAlphaFacts(false, false), result);
        Assert.False(PngExporter.HasTransparentPixel(encoded, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Full-image alpha analysis preserves malformed later-frame rejection rather than silently selecting only the
    ///     root.
    /// </summary>
    [Fact]
    public void MalformedLaterFrameKeepsTheExistingFailure()
    {
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        encoded[39] = 0;

        Assert.ThrowsAny<ImageFormatException>(() =>
            ImageAlphaAnalyzer.AnalyzeEncoded(encoded, TestContext.Current.CancellationToken));
        Assert.ThrowsAny<ImageFormatException>(() =>
            PngExporter.HasTransparentPixel(encoded, TestContext.Current.CancellationToken));
    }

    /// <summary>A decoder read can cancel alpha preparation without closing the borrowed source.</summary>
    [Fact]
    public void CancellationDuringEncodedReadPreservesSourceOwnership()
    {
        using var cancellation = new CancellationTokenSource();
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        var original = encoded.ToArray();
        using var source = new ThumbnailCancelAfterReadStream(encoded, cancellation);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            ImageAlphaAnalyzer.AnalyzeEncoded(source, cancellation.Token));

        Assert.True(source.ReadCount > 0);
        Assert.True(source.CanRead);
        Assert.Equal(original, encoded);
    }

    /// <summary>Pre-cancellation suppresses even empty scans and does not mutate encoded or decoded arrays.</summary>
    [Fact]
    public void PreCancellationPreservesBorrowedInput()
    {
        byte[] rgba = [17, 34, 51, 128];
        var original = rgba.ToArray();
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        var encodedOriginal = encoded.ToArray();
        var canceled = new CancellationToken(true);

        Assert.ThrowsAny<OperationCanceledException>(() => ImageAlphaAnalyzer.Analyze(rgba, canceled));
        Assert.ThrowsAny<OperationCanceledException>(() => ImageAlphaAnalyzer.Analyze([], canceled));
        Assert.ThrowsAny<OperationCanceledException>(() => ImageAlphaAnalyzer.AnalyzeEncoded(encoded, canceled));
        Assert.Equal(original, rgba);
        Assert.Equal(encodedOriginal, encoded);
    }

    /// <summary>Incomplete RGBA pixels are rejected instead of silently ignoring trailing bytes.</summary>
    [Fact]
    public void IncompletePixelsCannotProduceFacts()
    {
        Assert.Throws<ArgumentException>(() =>
            ImageAlphaAnalyzer.Analyze(new byte[3], TestContext.Current.CancellationToken));
    }
}
