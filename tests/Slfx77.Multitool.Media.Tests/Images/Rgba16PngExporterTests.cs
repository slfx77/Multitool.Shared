using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Checks exact PNG16 words, borrowed ownership, malformed descriptions and cancellation boundaries.</summary>
public sealed class Rgba16PngExporterTests
{
    /// <summary>
    ///     Encoding preserves low bits, byte order, row order and nonzero color at zero alpha in a sliced borrowed
    ///     buffer.
    /// </summary>
    [Fact]
    public void EncodeRetainsExactWordsAndTransparentRgb()
    {
        ushort[] values =
        [
            0x1234, 0x5678, 0x9abc, 0, 0x8000, 0x4000, 0xffff, 0x8000,
            0x8001, 0x4001, 0xfffe, 0x8001, 1, 0x0100, 0xff00, 0xffff
        ];
        var pixels = new byte[3 + values.Length * 2 + 5];
        pixels.AsSpan().Fill(0xcd);
        for (var index = 0; index < values.Length; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(pixels.AsSpan(3 + index * 2), values[index]);
        var original = pixels.ToArray();
        var borrowed = pixels.AsMemory(3, values.Length * 2);
        var image = new Rgba16Image(2, 2, borrowed);
        Assert.Equal(2, image.Width);
        Assert.Equal(2, image.Height);
        Assert.True(image.Pixels.Equals(borrowed));

        var encoded = PngExporter.Encode(image, TestContext.Current.CancellationToken);

        Assert.True(PngExporter.IsPng(encoded));
        Assert.Equal(16, encoded[24]);
        Assert.Equal(6, encoded[25]);
        using var result = Image.Load<Rgba64>(encoded);
        Assert.Equal(2, result.Width);
        Assert.Equal(2, result.Height);
        Assert.Equal(new Rgba64(0x1234, 0x5678, 0x9abc, 0), result[0, 0]);
        Assert.Equal(new Rgba64(0x8000, 0x4000, 0xffff, 0x8000), result[1, 0]);
        Assert.Equal(new Rgba64(0x8001, 0x4001, 0xfffe, 0x8001), result[0, 1]);
        Assert.Equal(new Rgba64(1, 0x0100, 0xff00, 0xffff), result[1, 1]);
        Assert.Equal(original, pixels);
    }

    /// <summary>Nonpositive dimensions cannot describe an image, independently of buffer length.</summary>
    /// <param name="width">Invalid or positive width.</param>
    /// <param name="height">Invalid or positive height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void RejectsNonpositiveDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Rgba16Image(width, height, new byte[8]));
    }

    /// <summary>The borrowed buffer must describe exactly one complete pixel without trailing or missing bytes.</summary>
    /// <param name="length">Invalid byte count for a one-pixel image.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(16)]
    public void RejectsMismatchedPixelLength(int length)
    {
        Assert.Throws<ArgumentException>(() => new Rgba16Image(1, 1, new byte[length]));
    }

    /// <summary>Large declared dimensions cannot wrap the payload count or appear to match an empty buffer.</summary>
    [Fact]
    public void RejectsUnrepresentableDimensionProducts()
    {
        Assert.Throws<ArgumentException>(() => new Rgba16Image(int.MaxValue, 1, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<OverflowException>(() => new Rgba16Image(int.MaxValue, int.MaxValue, ReadOnlyMemory<byte>.Empty));
    }

    /// <summary>The stream overload preserves exact samples and leaves both the destination and borrowed memory owner alive.</summary>
    /// <returns>Completion after independent sixteen-bit readback.</returns>
    [Fact]
    public async Task WriteAsyncPreservesDestinationAndSourceOwnership()
    {
        byte[] source = [0x34, 0x12, 0x78, 0x56, 0xbc, 0x9a, 0, 0];
        var original = source.ToArray();
        using var memory = new RgbaMipChainTestMemory(source);
        var image = new Rgba16Image(1, 1, memory.Memory);
        using var destination = new MemoryStream();

        await PngExporter.WriteAsync(image, destination, TestContext.Current.CancellationToken);

        Assert.True(destination.CanWrite);
        Assert.False(memory.IsDisposed);
        Assert.Equal(original, source);
        using var decoded = Image.Load<Rgba64>(destination.ToArray());
        Assert.Equal(new Rgba64(0x1234, 0x5678, 0x9abc, 0), decoded[0, 0]);
    }

    /// <summary>Invalid encoder arguments are rejected without reading any caller-owned samples.</summary>
    /// <returns>Completion after both public encoding entry points have rejected invalid arguments.</returns>
    [Fact]
    public async Task RejectsMissingImageOrUnwritableDestinationBeforeReadingPixels()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => PngExporter.Encode((Rgba16Image)null!, token));
        using var memory = new RgbaMipChainTestMemory(new byte[8]);
        var image = new Rgba16Image(1, 1, memory.Memory);
        var reads = memory.ReadCount;
        using var unwritable = new MemoryStream(new byte[8], false);
        await Assert.ThrowsAsync<ArgumentException>(() => PngExporter.WriteAsync(image, unwritable, token));
        await Assert.ThrowsAsync<ArgumentNullException>(() => PngExporter.WriteAsync(image, null!, token));
        using var writable = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            PngExporter.WriteAsync((Rgba16Image)null!, writable, token));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
        Assert.True(writable.CanWrite);
        Assert.Equal(0, writable.Length);
    }

    /// <summary>Cancellation before encoding prevents pixel reads and destination writes without releasing caller resources.</summary>
    /// <returns>Completion after synchronous and stream entry points report cancellation.</returns>
    [Fact]
    public async Task PreCancellationDoesNotReadOrDisposeBorrowedPixels()
    {
        using var memory = new RgbaMipChainTestMemory(new byte[8]);
        var image = new Rgba16Image(1, 1, memory.Memory);
        var reads = memory.ReadCount;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        using var destination = new MemoryStream();
        Assert.ThrowsAny<OperationCanceledException>(() => PngExporter.Encode(image, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PngExporter.WriteAsync(image, destination, cancellation.Token));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
        Assert.True(destination.CanWrite);
        Assert.Equal(0, destination.Length);
    }

    /// <summary>
    ///     Cancellation during real encoder writes retains source ownership and leaves only the documented partial
    ///     destination.
    /// </summary>
    /// <returns>Completion after cancellation propagates from an actual physical write.</returns>
    [Fact]
    public async Task CancellationDuringWritingPreservesCallerOwnership()
    {
        byte[] source = [0x34, 0x12, 0x78, 0x56, 0xbc, 0x9a, 1, 0x80];
        var original = source.ToArray();
        using var memory = new RgbaMipChainTestMemory(source);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var destination = new PngCancelAfterWriteStream(cancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PngExporter.WriteAsync(new Rgba16Image(1, 1, memory.Memory), destination, cancellation.Token));
        Assert.True(destination.CanWrite);
        Assert.True(destination.Length > 0);
        Assert.False(memory.IsDisposed);
        Assert.Equal(original, source);
    }

    /// <summary>
    ///     Source access failures and cancellation during the sample copy cannot escape as a completed PNG or dispose the
    ///     source.
    /// </summary>
    /// <param name="cancel">Whether the borrowed memory access cancels rather than throwing its own exception.</param>
    /// <returns>Completion after the original failure is observed.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PixelReadFailureLeavesDestinationAndOwnerIntact(bool cancel)
    {
        using var memory = new RgbaMipChainTestMemory(new byte[8]);
        var image = new Rgba16Image(1, 1, memory.Memory);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var destination = new MemoryStream();
        var failure = new InvalidOperationException("Synthetic borrowed RGBA16 read failure.");
        memory.WhenRead = () =>
        {
            if (!cancel) throw failure;
            cancellation.Cancel();
        };
        if (cancel)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                PngExporter.WriteAsync(image, destination, cancellation.Token));
        else
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
                PngExporter.WriteAsync(image, destination, cancellation.Token)));
        Assert.False(memory.IsDisposed);
        Assert.True(destination.CanWrite);
        Assert.Equal(0, destination.Length);
    }
}
