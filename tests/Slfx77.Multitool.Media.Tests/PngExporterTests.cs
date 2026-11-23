using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks normalized PNG pixels, borrowed memory and destination commit behavior.</summary>
public sealed class PngExporterTests
{
    /// <summary>
    ///     Prepared PNG publication preserves the source bytes and requires explicit permission to replace existing
    ///     output.
    /// </summary>
    [Fact]
    public async Task EncodedPublicationPreservesBytesAndExistingOutputOnFailure()
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-png-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var token = TestContext.Current.CancellationToken;
            byte[] pixels = [9, 18, 27, 36];
            var encoded = PngExporter.Encode(new DecodedImage(1, 1, pixels), token);
            var path = Path.Combine(root, "prepared.png");
            byte[] previous = [1, 2, 3];
            await File.WriteAllBytesAsync(path, previous, token);
            await Assert.ThrowsAsync<IOException>(() => PngExporter.SaveEncodedAsync(encoded, path, false, token));
            Assert.Equal(previous, await File.ReadAllBytesAsync(path, token));
            using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
            await canceled.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                PngExporter.SaveEncodedAsync(encoded, path, true, canceled.Token));
            Assert.Equal(previous, await File.ReadAllBytesAsync(path, token));
            await PngExporter.SaveEncodedAsync(encoded, path, true, token);
            Assert.Equal(encoded, await File.ReadAllBytesAsync(path, token));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(root)));
        }
        finally
        {
            RemoveFixture(root);
        }
    }

    /// <summary>Encoding preserves row order, alpha, transparent RGB and a sliced caller-owned pixel buffer.</summary>
    [Fact]
    public void EncodingRoundTripsBorrowedPixelsWithoutChangingTheSource()
    {
        byte[] pixels = [77, 88, 11, 22, 33, 0, 44, 55, 66, 127, 99];
        var original = pixels.ToArray();
        var image = new DecodedImage(1, 2, pixels.AsMemory(2, 8));
        var png = PngExporter.Encode(image, TestContext.Current.CancellationToken);
        using var decoded = Image.Load<Rgba32>(png);
        Assert.Equal(new Rgba32(11, 22, 33, 0), decoded[0, 0]);
        Assert.Equal(new Rgba32(44, 55, 66, 127), decoded[0, 1]);
        Assert.Equal(original, pixels);
        Assert.Same(png, PngExporter.EnsurePng(png, TestContext.Current.CancellationToken));
        Assert.True(PngExporter.PngDeclaresAlpha(png));
        Assert.True(PngExporter.HasTransparentPixel(png, TestContext.Current.CancellationToken));
    }

    /// <summary>Successful encoding, replacement refusal and cancellation leave only a completed destination.</summary>
    [Fact]
    public async Task SavingCommitsOnlySuccessfulExplicitReplacement()
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-png-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "capture.png");
            byte[] original = [1, 2, 3];
            await File.WriteAllBytesAsync(path, original, TestContext.Current.CancellationToken);
            byte[] capturePixels = [21, 43, 65, 87];
            var image = new DecodedImage(1, 1, capturePixels);
            await Assert.ThrowsAsync<IOException>(() => PngExporter.SavePngAsync(image, path,
                false, TestContext.Current.CancellationToken));
            Assert.Equal(original, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                PngExporter.SavePngAsync(image, path, cancellationToken: cancellation.Token));
            Assert.Equal(original, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            await PngExporter.SavePngAsync(image, path, cancellationToken: TestContext.Current.CancellationToken);
            using var result = Image.Load<Rgba32>(path);
            Assert.Equal(new Rgba32(21, 43, 65, 87), result[0, 0]);
            Assert.Equal(path, Assert.Single(Directory.GetFiles(root)));
        }
        finally
        {
            RemoveFixture(root);
        }
    }

    /// <summary>Cancellation during native encoder writes reaches the caller without disposing its stream or pixels.</summary>
    [Fact]
    public async Task CancellationDuringEncodingRetainsCallerOwnership()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var destination = new PngCancelAfterWriteStream(cancellation);
        byte[] pixels = [17, 34, 51, 68];
        var original = pixels.ToArray();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PngExporter.WriteAsync(new DecodedImage(1, 1, pixels), destination, cancellation.Token));
        Assert.True(destination.CanWrite);
        Assert.True(destination.Length > 0);
        Assert.Equal(original, pixels);
    }

    /// <summary>
    ///     A failure or cancellation while reading borrowed pixels preserves the destination and releases the staged
    ///     file.
    /// </summary>
    /// <param name="cancel">Whether pixel access cancels encoding instead of throwing a source failure.</param>
    /// <returns>Completion after checking publication, temporary cleanup and retained pixel ownership.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PixelReadFailureDuringSavingPreservesOutputAndOwnership(bool cancel)
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-png-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var token = TestContext.Current.CancellationToken;
            var path = Path.Combine(root, "capture.png");
            byte[] previous = [1, 2, 3];
            await File.WriteAllBytesAsync(path, previous, token);
            byte[] pixels = [17, 34, 51, 68];
            var original = pixels.ToArray();
            using var memory = new RgbaMipChainTestMemory(pixels);
            var image = new DecodedImage(1, 1, memory.Memory);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            var failure = new InvalidOperationException("Synthetic borrowed-pixel failure.");
            var accessedDuringStaging = false;
            memory.WhenRead = () =>
            {
                accessedDuringStaging = Directory.GetFiles(root).Length == 2;
                if (!cancel)
                {
                    throw failure;
                }

                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            };

            if (cancel)
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    PngExporter.SavePngAsync(image, path, cancellationToken: cancellation.Token));
            }
            else
            {
                Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    PngExporter.SavePngAsync(image, path, cancellationToken: cancellation.Token)));
            }

            Assert.True(accessedDuringStaging);
            Assert.False(memory.IsDisposed);
            Assert.Equal(original, pixels);
            Assert.Equal(previous, await File.ReadAllBytesAsync(path, token));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(root)));
        }
        finally
        {
            RemoveFixture(root);
        }
    }

    /// <summary>Additive-art baking keeps its brightest channel as alpha and encodes that alpha explicitly.</summary>
    [Fact]
    public void BrightnessConversionPreservesSaturatedColorAndMakesBlackTransparent()
    {
        var source = PngExporter.WritePngToMemory(2, 1, [0, 200, 0, 255, 0, 0, 0, 255]);
        var result = PngExporter.BakeBrightnessIntoAlpha(source, TestContext.Current.CancellationToken);
        using var decoded = Image.Load<Rgba32>(result);
        Assert.Equal(new Rgba32(0, 200, 0, 200), decoded[0, 0]);
        Assert.Equal(new Rgba32(0, 0, 0, 0), decoded[1, 0]);
        Assert.True(PngExporter.PngDeclaresAlpha(result));
        Assert.False(PngExporter.HasTransparentPixel(source, TestContext.Current.CancellationToken));
    }

    /// <summary>Deletes only the unique fixture directory directly beneath this suite's temporary root.</summary>
    /// <param name="root">The test-owned directory created above.</param>
    private static void RemoveFixture(string root)
    {
        var expected = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "multitool-png-tests"));
        if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(root)), expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("PNG fixture escaped its temporary root.");
        }

        Directory.Delete(root, true);
    }
}
