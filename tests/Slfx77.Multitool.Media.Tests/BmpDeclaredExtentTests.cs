// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks BMP file boundaries independently of the containing source's extent and ownership.</summary>
public sealed class BmpDeclaredExtentTests
{
    /// <summary>Every native BMP projection ignores a large enclosing tail without staging it or changing pixels.</summary>
    /// <param name="operation">The native normalization, pixel or alpha projection.</param>
    [Theory]
    [InlineData("normalize")]
    [InlineData("decode")]
    [InlineData("alpha")]
    public void DeclaredBmpAtNonzeroOriginIgnoresEnclosingTail(string operation)
    {
        var bitmap = Bitmap();
        byte[] bytes = [17, 34, 51, .. bitmap];
        var original = bytes.ToArray();
        using var source = new ImageFrameReadCountStream(bytes, 32 * 1024 * 1024);
        source.Position = 3;

        Read(source, operation, TestContext.Current.CancellationToken);

        Assert.InRange(source.BytesRead, bitmap.Length, 64 * 1024);
        Assert.True(source.CanRead);
        Assert.Equal(original, bytes);
        if (operation == "decode")
        {
            Assert.Equal(3, source.Position);
        }

        if (operation == "alpha")
        {
            Assert.Equal(bytes.Length, source.Position);
        }

        // Also make any tail read fail, instead of allowing the codec to treat it as harmless zero padding.
        using var bounded = new ImageFrameBoundaryTestStream([.. bytes, 0xA5, 0xA5, 0xA5], bytes.Length);
        bounded.Position = 3;
        Read(bounded, operation, TestContext.Current.CancellationToken);
        Assert.Equal(0, bounded.BlockedReadAttempts);
        Assert.Equal(0, bounded.DisposeAttempts);
    }

    /// <summary>Invalid declared extents cannot hide missing headers or pixels behind a valid enclosing stream.</summary>
    /// <param name="size">A too-small header, missing pixel array, or extent beyond the actual source.</param>
    [Theory]
    [InlineData(25)]
    [InlineData(54)]
    [InlineData(1000)]
    public void InvalidDeclaredBmpExtentStillFails(int size)
    {
        var bitmap = Bitmap();
        BinaryPrimitives.WriteUInt32LittleEndian(bitmap.AsSpan(2), (uint)size);
        foreach (var operation in new[] { "normalize", "decode", "alpha" })
        {
            using var source = new MemoryStream(bitmap, false);
            Assert.Throws<InvalidDataException>(() => Read(source, operation, TestContext.Current.CancellationToken));
            Assert.True(source.CanRead);
        }
    }

    /// <summary>A zero size retains native unknown-size handling instead of becoming an empty prefix.</summary>
    [Fact]
    public void ZeroDeclaredSizeRetainsCompleteImageHandling()
    {
        var bitmap = Bitmap();
        BinaryPrimitives.WriteUInt32LittleEndian(bitmap.AsSpan(2), 0);
        using var previous = Image.Load<Rgba32>(bitmap);
        Assert.Equal(new Rgba32(203, 29, 47, 255), previous[0, 0]);
        foreach (var operation in new[] { "normalize", "decode", "alpha" })
        {
            using var source = new MemoryStream(bitmap, false);
            Read(source, operation, TestContext.Current.CancellationToken);
            Assert.True(source.CanRead);
            using var truncated = new MemoryStream(bitmap[..^4], false);
            Assert.Throws<InvalidDataException>(() =>
                Read(truncated, operation, TestContext.Current.CancellationToken));
            Assert.True(truncated.CanRead);
        }
    }

    /// <summary>Real payload I/O failures retain exception identity through native callbacks and borrowed boundaries.</summary>
    [Fact]
    public void SourceFailureRemainsOriginalAndBorrowed()
    {
        foreach (var operation in new[] { "normalize", "decode", "alpha" })
        {
            var expected = new IOException("fixture pixel read failure");
            using var source = new ImageFrameBoundaryTestStream(Bitmap(), 54, expected);
            Assert.Same(expected, Assert.Throws<IOException>(() =>
                Read(source, operation, TestContext.Current.CancellationToken)));
            Assert.Equal(0, source.DisposeAttempts);
        }
    }

    /// <summary>A cancellation raised during the new bounded header read remains the original request's cancellation.</summary>
    [Fact]
    public void ReadCancellationRetainsTokenAndBorrowedInput()
    {
        foreach (var operation in new[] { "normalize", "decode", "alpha" })
        {
            using var cancellation =
                CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            using var source = new ImageFrameBoundaryTestStream(Bitmap(), afterRead: cancellation.Cancel);
            var error = Assert.ThrowsAny<OperationCanceledException>(() => Read(source, operation, cancellation.Token));
            Assert.Equal(cancellation.Token, error.CancellationToken);
            Assert.Equal(0, source.DisposeAttempts);
        }
    }

    /// <summary>Exercises the production image entry points and checks the two independently authored samples.</summary>
    private static void Read(Stream source, string operation, CancellationToken token)
    {
        if (operation == "alpha")
        {
            var facts = ImageAlphaAnalyzer.AnalyzeEncoded(source, token);
            Assert.False(facts.HasTransparency);
            Assert.False(facts.HasSoftAlpha);
            return;
        }

        if (operation == "decode")
        {
            var image = ImageFrameDecoder.DecodeFirstFrame(source, "BMP", true, false, token);
            Assert.Equal(2, image.Width);
            Assert.Equal(1, image.Height);
            Assert.Equal(new byte[] { 203, 29, 47, 255, 31, 71, 193, 255 }, image.Pixels.ToArray());
            return;
        }

        using var normalized = Image.Load<Rgba32>(PngExporter.EnsurePng(source, token));
        Assert.Equal(2, normalized.Width);
        Assert.Equal(1, normalized.Height);
        Assert.Equal(new Rgba32(203, 29, 47, 255), normalized[0, 0]);
        Assert.Equal(new Rgba32(31, 71, 193, 255), normalized[1, 0]);
    }

    /// <summary>Authors a complete 2x1 BGR24 bitmap with a 40-byte DIB, explicit density and row padding.</summary>
    private static byte[] Bitmap()
    {
        var bytes = new byte[62];
        "BM"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(2), (uint)bytes.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(10), 54);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), 2);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(28), 24);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(34), 8);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(38), 3780);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(42), 3780);
        new byte[] { 47, 29, 203, 193, 71, 31 }.CopyTo(bytes, 54);
        return bytes;
    }
}
