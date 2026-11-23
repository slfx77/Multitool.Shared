// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks exact wide DDS samples, selected-only bounded reads and borrowed source ownership.</summary>
public sealed class DdsRgba16DecodeTests
{
    /// <summary>Span and stream outputs preserve adjacent low bits, little-endian words, hidden RGB and stored opaque alpha.</summary>
    /// <param name="alphaMode">An admitted source alpha declaration that must not rewrite its samples.</param>
    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(3u)]
    public void ExactSamplesRemainOwnedAndUnchanged(uint alphaMode)
    {
        byte[] pixels =
        [
            0x00, 0x12, 0x01, 0x12, 0xff, 0xff, 0x00, 0x00,
            0x00, 0x80, 0x01, 0x80, 0x01, 0x00, 0x34, 0x12
        ];
        var header = Header(2, 1, 1);
        Write(header, 144, alphaMode);
        byte[] encoded = [.. header, .. pixels];
        var original = encoded.ToArray();
        var token = TestContext.Current.CancellationToken;
        var spanImage = DdsImageDecoder.DecodeRgba16(encoded, 16, token);
        using var stream = new DdsMipReadStream(7 + encoded.Length, (7, encoded)) { Position = 7, MaximumRead = 3 };
        var streamImage = DdsImageDecoder.DecodeRgba16(stream, 16, token);

        Assert.Equal(2, spanImage.Width);
        Assert.Equal(1, spanImage.Height);
        Assert.Equal(pixels, spanImage.Pixels.ToArray());
        Assert.Equal(pixels, streamImage.Pixels.ToArray());
        Assert.Equal(original, encoded);
        Assert.Equal(7, stream.Position);
        Assert.False(stream.Disposed);
        encoded.AsSpan(148).Clear();
        Assert.Equal(pixels, spanImage.Pixels.ToArray());
        Assert.Equal(pixels, streamImage.Pixels.ToArray());
    }

    /// <summary>Top-only APIs tolerate absent tails while authored-level decoding requires every declared extent.</summary>
    [Fact]
    public void TopOnlyAndPartialAuthoredChainsKeepSeparateAdmissionRules()
    {
        byte[] top = [.. Header(4, 2, 3), .. new byte[64]];
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(64, DdsImageDecoder.DecodeRgba16(top, 64, token).Pixels.Length);
        using var source = new DdsMipReadStream(top.Length + 5, (5, top)) { Position = 5 };
        Assert.Equal(64, DdsImageDecoder.DecodeRgba16(source, 64, token).Pixels.Length);
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgba16Level(source, 0, 64, token));
        Assert.Equal(5, source.Position);
        Assert.False(source.Disposed);

        byte[] selected = [1, 0, 0xff, 0xff, 0x00, 0x12, 0, 0, 0x01, 0x12, 0, 0, 0, 0x80, 0xff, 0xff];
        using var partial = new DdsMipReadStream(148 + 64 + 16, (0, Header(4, 2, 2)), (148 + 64, selected));
        var image = DdsImageDecoder.DecodeRgba16Level(partial, 1, 16, token);
        Assert.Equal(2, image.Width);
        Assert.Equal(1, image.Height);
        Assert.Equal(selected, image.Pixels.ToArray());
        Assert.Equal(148 + selected.Length, partial.Reads.Sum(read => read.Count));
        Assert.All(partial.Reads.Where(read => read.Offset >= 148), read => Assert.InRange(read.Offset, 212, 227));
        Assert.Throws<ArgumentOutOfRangeException>(() => DdsImageDecoder.DecodeRgba16Level(partial, 2, 16, token));
        Assert.Equal(0, partial.Position);
        Assert.False(partial.Disposed);
    }

    /// <summary>Span row padding is removed, and a large stream pitch is skipped without reading or buffering padding.</summary>
    [Fact]
    public void RowPaddingIsSkippedWithoutChangingSamples()
    {
        byte[] first = [0x01, 0x12, 0x03, 0x45, 0x67, 0x89, 0, 0];
        byte[] second = [0xff, 0xff, 0x01, 0x80, 0x00, 0x80, 1, 0];
        var header = Header(1, 2, 1);
        Write(header, 8, 0x100f);
        Write(header, 20, 16);
        byte[] padded = [.. header, .. first, .. new byte[8], .. second, .. new byte[8]];
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(first.Concat(second), DdsImageDecoder.DecodeRgba16(padded, 16, token).Pixels.ToArray());

        const uint pitch = 16 * 1024 * 1024;
        Write(header, 20, pitch);
        using var stream = new DdsMipReadStream(148 + 2L * pitch, (0, header), (148, first), (148L + pitch, second));
        var image = DdsImageDecoder.DecodeRgba16Level(stream, 0, 16, token);
        Assert.Equal(first.Concat(second), image.Pixels.ToArray());
        Assert.Equal(164, stream.Reads.Sum(read => read.Count));
        Assert.Equal(0, stream.Position);
        Write(header, 28, 2);
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.DecodeRgba16Level(stream, 0, 16, token));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>A tiny authored level beyond four gigabytes is copied without reading preceding levels or allocating the base.</summary>
    [Fact]
    public void SelectedLevelUsesLongOffsetsAndOnlyItsOwnBudget()
    {
        const int width = 1 << 29;
        const long payloadLength = ((1L << 30) - 1) * 8;
        byte[] pixel = [0x01, 0x12, 0x01, 0x80, 0xff, 0xff, 0, 0];
        using var stream = new DdsMipReadStream(148 + payloadLength,
            (0, Header(width, 1, 30)), (148 + payloadLength - 8, pixel));
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgba16(stream, long.MaxValue, token));
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        stream.Reads.Clear();

        var image = DdsImageDecoder.DecodeRgba16Level(stream, 29, 8, token);

        Assert.Equal(1, image.Width);
        Assert.Equal(1, image.Height);
        Assert.Equal(pixel, image.Pixels.ToArray());
        Assert.Equal(156, stream.Reads.Sum(read => read.Count));
        Assert.Equal(148 + payloadLength - 8, stream.Reads[^1].Offset);
        Assert.Equal(0, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Wide rows use requests no larger than sixteen KiB and tolerate short reads across channel-word boundaries.</summary>
    [Fact]
    public void WideRowsUseBoundedRequests()
    {
        const int width = 4097;
        var pixels = new byte[width * 8 * 2];
        for (var index = 0; index < pixels.Length; index++)
        {
            pixels[index] = (byte)(index % 251);
        }

        byte[] encoded = [.. Header(width, 2, 1), .. pixels];
        using var stream = new DdsMipReadStream(encoded.Length, (0, encoded)) { MaximumRead = 7919 };
        var token = TestContext.Current.CancellationToken;

        var image = DdsImageDecoder.DecodeRgba16(stream, pixels.Length, token);

        Assert.Equal(pixels, image.Pixels.ToArray());
        Assert.Equal(pixels, DdsImageDecoder.DecodeRgba16(encoded, pixels.Length, token).Pixels.ToArray());
        Assert.Equal(16 * 1024, stream.MaximumRequest);
        Assert.Equal(encoded.Length, stream.Reads.Sum(read => read.Count));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>
    ///     Exact budgets admit output while insufficient budgets, truncated reads and read failures retain source
    ///     ownership.
    /// </summary>
    [Fact]
    public void FailurePathsRestorePositionAndRetainSource()
    {
        byte[] encoded = [.. Header(1, 1, 1), .. new byte[8]];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgba16(encoded, 7, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => DdsImageDecoder.DecodeRgba16(encoded, 0, token));
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.DecodeRgba16(encoded.AsSpan(0, encoded.Length - 1), 8, token));
        using var stream = new DdsMipReadStream(5 + encoded.Length, (5, encoded)) { Position = 5 };
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgba16Level(stream, 0, 7, token));
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() => DdsImageDecoder.DecodeRgba16Level(stream, -1, 8, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => DdsImageDecoder.DecodeRgba16(stream, 0, token));
        stream.ReadableLength = 5 + encoded.Length - 1;
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgba16(stream, 8, token));
        Assert.Equal(5, stream.Position);
        stream.AfterRead = () => throw new IOException("Fixture source read failure.");
        Assert.Throws<IOException>(() => DdsImageDecoder.DecodeRgba16Level(stream, 0, 8, token));
        Assert.Equal(5, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>
    ///     Cancellation before any access and immediately after header or sample reads leaves no borrowed source
    ///     ownership.
    /// </summary>
    /// <param name="when">Zero cancels before access; one after a header read; two after the first sample read.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CancellationRestoresBorrowedPosition(int when)
    {
        byte[] encoded = [.. Header(1, 1, 1), .. new byte[8]];
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new DdsMipReadStream(9 + encoded.Length, (9, encoded)) { Position = 9, MaximumRead = 5 };
        if (when == 0)
        {
            cancellation.Cancel();
        }

        stream.AfterRead = () =>
        {
            if (when == 1 || stream.Reads[^1].Offset >= 157)
            {
                cancellation.Cancel();
            }
        };

        Assert.Throws<OperationCanceledException>(() =>
            DdsImageDecoder.DecodeRgba16Level(stream, 0, 8, cancellation.Token));

        Assert.Equal(9, stream.Position);
        Assert.False(stream.Disposed);
        if (when == 0)
        {
            Assert.Empty(stream.Reads);
        }

        Assert.Throws<OperationCanceledException>(() => DdsImageDecoder.DecodeRgba16(encoded, 8, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => DdsImageDecoder.DecodeRgba16(stream, 8, cancellation.Token));
        Assert.Equal(9, stream.Position);
    }

    /// <summary>Premultiplied/custom alpha and neighboring or eight-bit formats cannot enter the exact UNORM sixteen-bit path.</summary>
    /// <param name="format">The DXGI format declaration.</param>
    /// <param name="alphaMode">The DX10 alpha interpretation.</param>
    [Theory]
    [InlineData(11u, 2u)]
    [InlineData(11u, 4u)]
    [InlineData(9u, 1u)]
    [InlineData(10u, 1u)]
    [InlineData(12u, 1u)]
    [InlineData(13u, 1u)]
    [InlineData(14u, 1u)]
    [InlineData(28u, 1u)]
    public void UnsupportedInterpretationsRemainExplicit(uint format, uint alphaMode)
    {
        var header = Header(1, 1, 1);
        Write(header, 128, format);
        Write(header, 144, alphaMode);
        byte[] encoded = [.. header, .. new byte[8]];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.DecodeRgba16(encoded, 8, token));
        using var stream = new DdsMipReadStream(encoded.Length, (0, encoded));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.DecodeRgba16(stream, 8, token));
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        Assert.Equal(0, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Authors only the independent DX10 RGBA16 header, allowing very large logical payloads without allocating them.</summary>
    /// <param name="width">The declared base width.</param>
    /// <param name="height">The declared base height.</param>
    /// <param name="levels">The exact authored level count.</param>
    /// <returns>A straight-alpha UNORM header whose tight pitch is derived from dimensions.</returns>
    private static byte[] Header(int width, int height, uint levels)
    {
        var bytes = new byte[148];
        "DDS "u8.CopyTo(bytes);
        Write(bytes, 4, 124);
        Write(bytes, 8, levels > 1 ? 0x21007u : 0x1007u);
        Write(bytes, 12, (uint)height);
        Write(bytes, 16, (uint)width);
        Write(bytes, 28, levels);
        Write(bytes, 76, 32);
        Write(bytes, 80, 4);
        "DX10"u8.CopyTo(bytes.AsSpan(84));
        Write(bytes, 108, levels > 1 ? 0x401008u : 0x1000u);
        Write(bytes, 128, 11);
        Write(bytes, 132, 3);
        Write(bytes, 140, 1);
        Write(bytes, 144, 1);
        return bytes;
    }

    /// <summary>Writes one fixture field without invoking a production serializer.</summary>
    /// <param name="bytes">Mutable fixture header storage.</param>
    /// <param name="offset">The documented field offset.</param>
    /// <param name="value">The exact little-endian field value.</param>
    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset, 4), value);
    }
}
