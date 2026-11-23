// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks typed BC7 DDS metadata, bounded mip reads and caller-owned source lifetime.</summary>
public sealed class DdsBc7Tests
{
    /// <summary>Header-only admission reports storage and color space without requiring or transforming pixel bytes.</summary>
    /// <param name="format">The typed BC7 DXGI identity.</param>
    /// <param name="colorSpace">The expected explicit sRGB or unspecified interpretation.</param>
    [Theory]
    [InlineData(98u, SceneColorSpace.Unknown)]
    [InlineData(99u, SceneColorSpace.Srgb)]
    public void TypedHeadersAndPixelsRetainTheirOriginalMeaning(uint format, SceneColorSpace colorSpace)
    {
        var header = Bc7TestInputs.Header(3, 2, format: format);
        var info = DdsImageDecoder.InspectHeader(header, TestContext.Current.CancellationToken);
        Assert.Equal((3, 2, 148, 16, 16),
            (info.Width, info.Height, info.EncodedOffset, info.EncodedLength, info.RowPitch));
        Assert.Equal("BC7", info.Compression);
        Assert.Equal("RGBA", info.StoredChannels);
        Assert.Equal(colorSpace, info.ColorSpace);
        Assert.Equal(SceneAlphaMeaning.Straight, info.AlphaMode);

        byte[] bytes = [.. header, .. Convert.FromHexString(Bc7TestInputs.Ramp)];
        var original = bytes.ToArray();
        var fullInfo = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        var image = DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(info.FormatId, fullInfo.FormatId);
        Assert.Equal(colorSpace, fullInfo.ColorSpace);
        Assert.Equal(Convert.FromHexString("004080C0104880B8245280AE4462809E546A80966874808C"), image.Pixels.ToArray());
        Assert.Equal(original, bytes);
    }

    /// <summary>Lower-level decoding reads only its selected blocks, clips partial edges and restores an embedded DDS origin.</summary>
    [Fact]
    public void SelectedMipReadsOnlyItsAuthoredStorage()
    {
        const int origin = 13;
        var header = Bc7TestInputs.Header(9, 5, 3, 99);
        var block = Convert.FromHexString(Bc7TestInputs.Ramp);
        // Top level has six blocks; each of the two lower levels occupies one block.
        const int selectedOffset = origin + 148 + 6 * 16;
        using var stream = new DdsMipReadStream(origin + 148 + 8 * 16,
            (origin, header), (selectedOffset, block)) { Position = origin, MaximumRead = 7 };

        var image = DdsImageDecoder.DecodeLevel(stream, 1, 32, TestContext.Current.CancellationToken);

        Assert.Equal((4, 2), (image.Width, image.Height));
        Assert.Equal(Convert.FromHexString(Bc7TestInputs.RampPixels[..64]), image.Pixels.ToArray());
        Assert.Equal(origin, stream.Position);
        Assert.False(stream.Disposed);
        Assert.Equal(148 + 16, stream.Reads.Sum(read => read.Count));
        Assert.All(stream.Reads.Where(read => read.Offset >= origin + 148),
            read => Assert.InRange(read.Offset + read.Count, selectedOffset + 1, selectedOffset + 16));
        Assert.InRange(stream.MaximumRequest, 1, 16 * 1024);
    }

    /// <summary>Top-only decoding remains usable when declared later mips are missing, unlike strict chain admission.</summary>
    [Fact]
    public void TopLevelDecodeDoesNotRequireMalformedLaterMips()
    {
        const int origin = 5;
        byte[] bytes = [.. Bc7TestInputs.Header(4, 4, 3), .. Convert.FromHexString(Bc7TestInputs.First)];
        using var stream = new DdsMipReadStream(origin + bytes.Length, (origin, bytes))
            { Position = origin, MaximumRead = 3 };

        var image = DdsImageDecoder.Decode(stream, 64, TestContext.Current.CancellationToken);

        Assert.Equal((4, 4), (image.Width, image.Height));
        for (var pixel = 0; pixel < 16; pixel++)
        {
            Assert.Equal<byte>([10, 20, 30, 40], image.Pixels.Slice(pixel * 4, 4).ToArray());
        }

        Assert.Equal(origin, stream.Position);
        Assert.False(stream.Disposed);
        Assert.Equal(bytes.Length, stream.Reads.Sum(read => read.Count));
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.InspectMipChain(stream,
            TestContext.Current.CancellationToken));
        Assert.Equal(origin, stream.Position);
    }

    /// <summary>Known-length and unexpected early truncation fail without consuming ownership or leaving the cursor advanced.</summary>
    /// <param name="honestLength">Whether the advertised length exposes the incomplete block during admission.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TruncatedPayloadRestoresBorrowedPosition(bool honestLength)
    {
        const int origin = 17;
        var header = Bc7TestInputs.Header(4, 4);
        using var stream = new DdsMipReadStream(origin + 148 + (honestLength ? 15 : 16), (origin, header))
            { Position = origin, ReadableLength = origin + 148 + 15, MaximumRead = 5 };

        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.Decode(stream,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(origin, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Cancellation after a real payload read aborts both top-level and indexed decoding and restores the source.</summary>
    /// <param name="indexed">Whether to invoke the authored-level API rather than the tolerant top-only API.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationDuringPayloadReadRestoresBorrowedPosition(bool indexed)
    {
        const int origin = 9;
        byte[] bytes = [.. Bc7TestInputs.Header(4, 4), .. Convert.FromHexString(Bc7TestInputs.First)];
        using var stream = new DdsMipReadStream(origin + bytes.Length, (origin, bytes)) { Position = origin };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        stream.AfterRead = () =>
        {
            if (stream.Position > origin + 148)
            {
                cancellation.Cancel();
            }
        };

        var failure = Assert.Throws<OperationCanceledException>(() =>
        {
            if (indexed)
            {
                DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: cancellation.Token);
            }
            else
            {
                DdsImageDecoder.Decode(stream, cancellationToken: cancellation.Token);
            }
        });

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(origin, stream.Position);
        Assert.False(stream.Disposed);
        Assert.Contains(stream.Reads, read => read.Offset >= origin + 148);
    }

    /// <summary>A decoded-byte limit is enforced before touching encoded pixels in the new stream overload.</summary>
    [Fact]
    public void StreamBudgetRejectsBeforePixelReads()
    {
        var header = Bc7TestInputs.Header(4, 4);
        using var stream = new DdsMipReadStream(164, (0, header));

        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.Decode(stream, 63, TestContext.Current.CancellationToken));

        Assert.Equal(0, stream.Position);
        Assert.False(stream.Disposed);
        Assert.All(stream.Reads, read => Assert.True(read.Offset + read.Count <= 148));
    }

    /// <summary>BC7 support does not silently assign typeless color space or narrow BC6 floating-point samples.</summary>
    /// <param name="format">An intentionally unadmitted DXGI identity.</param>
    [Theory]
    [InlineData(97u)]
    [InlineData(95u)]
    [InlineData(96u)]
    public void TypelessAndHdrFormatsRemainExplicitlyUnsupported(uint format)
    {
        var header = Bc7TestInputs.Header(4, 4, format: format);
        byte[] content = [.. header, .. new byte[16]];
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.InspectHeader(header, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.Decode(content,
            cancellationToken: TestContext.Current.CancellationToken));
    }
}
