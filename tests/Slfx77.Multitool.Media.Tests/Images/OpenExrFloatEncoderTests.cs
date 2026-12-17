// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Constrains FLOAT storage using an independent attribute and scanline reader.</summary>
public sealed class OpenExrFloatEncoderTests
{
    /// <summary>Signed endpoints, subnormals, signed zero and non-HALF fractions retain their exact words.</summary>
    [Fact]
    public void FloatWordsSurviveIndependentScanlineReadback()
    {
        uint[] words =
        [
            0xbf800000, 0x3f800000, 0, 0x3f800000,
            0x80000000, 1, 0x3eaaaaab, 0x3f800000,
            0x7f7fffff, 0xff7fffff, 0x00800000, 0x3f800000,
            0x3f012345, 0xbf012345, 0x80000001, 0x3f800000
        ];
        var pixels = new byte[words.Length * 4];
        for (var i = 0; i < words.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(i * 4), words[i]);
        }

        var before = pixels.ToArray();
        var encoded = OpenExrFloatEncoder.EncodeRgbaFloat(2, 2, pixels, 427, TestContext.Current.CancellationToken);
        Assert.Equal(427, encoded.Length);
        Assert.Equal(427, OpenExrFloatEncoder.GetEncodedLength(2, 2));
        using var stream = new MemoryStream(encoded, false);
        using var reader = new BinaryReader(stream, Encoding.ASCII, true);
        Assert.Equal(20000630u, reader.ReadUInt32());
        Assert.Equal(2u, reader.ReadUInt32());
        var foundChannels = false;
        while (true)
        {
            var name = CString(reader);
            if (name.Length == 0)
            {
                break;
            }

            var type = CString(reader);
            var size = reader.ReadInt32();
            var bytes = reader.ReadBytes(size);
            Assert.Equal(size, bytes.Length);
            if (name != "channels")
            {
                continue;
            }

            Assert.Equal("chlist", type);
            Assert.Equal(73, size);
            for (var channel = 0; channel < 4; channel++)
            {
                Assert.Equal((byte)"ABGR"[channel], bytes[channel * 18]);
                Assert.Equal(2, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(channel * 18 + 2)));
                Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(channel * 18 + 10)));
                Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(channel * 18 + 14)));
            }

            foundChannels = true;
        }

        Assert.True(foundChannels);
        long[] offsets = [reader.ReadInt64(), reader.ReadInt64()];
        for (var y = 0; y < 2; y++)
        {
            stream.Position = offsets[y];
            Assert.Equal(y, reader.ReadInt32());
            Assert.Equal(32, reader.ReadInt32());
            foreach (var channel in new[] { 3, 2, 1, 0 })
            {
                for (var x = 0; x < 2; x++)
                {
                    Assert.Equal(words[(y * 2 + x) * 4 + channel], reader.ReadUInt32());
                }
            }
        }

        Assert.Equal(encoded.Length, stream.Position);
        Assert.Equal(before, pixels);
    }

    /// <summary>Nonfinite words fail without sanitizing signed or payload-carrying NaNs.</summary>
    [Theory]
    [InlineData(0x7f800000u)]
    [InlineData(0xff800000u)]
    [InlineData(0x7fc00001u)]
    [InlineData(0xffa00001u)]
    public void NonfiniteWordsAreRefused(uint word)
    {
        var pixels = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(pixels, word);
        Assert.Throws<NotSupportedException>(() => OpenExrFloatEncoder.EncodeRgbaFloat(1, 1, pixels,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Exact source/output bounds and cancellation precede a published payload.</summary>
    [Fact]
    public void BoundsAndCancellationAreEnforced()
    {
        Assert.Throws<ArgumentException>(() => OpenExrFloatEncoder.EncodeRgbaFloat(1, 1, new byte[15],
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => OpenExrFloatEncoder.EncodeRgbaFloat(1, 1, new byte[16], 362,
            TestContext.Current.CancellationToken));
        Assert.Equal(363, OpenExrFloatEncoder.EncodeRgbaFloat(1, 1, new byte[16], 363,
            TestContext.Current.CancellationToken).Length);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => OpenExrFloatEncoder.EncodeRgbaFloat(1, 1,
            new byte[16], cancellationToken: cancelled.Token));
        Assert.Throws<OverflowException>(() => OpenExrFloatEncoder.GetEncodedLength(int.MaxValue, int.MaxValue));
    }

    /// <summary>Reads one bounded ASCII attribute token in the independently parsed small fixture.</summary>
    private static string CString(BinaryReader reader)
    {
        var bytes = new List<byte>();
        while (reader.ReadByte() is var value && value != 0)
        {
            Assert.True(bytes.Count < 64);
            bytes.Add(value);
        }

        return Encoding.ASCII.GetString(bytes.ToArray());
    }
}
