// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Checks fixed independent DDS header bytes and borrowed packed-pixel output semantics.</summary>
public sealed class DdsExporterTests
{
    private const string Argb1555Header =
        "444453207c0000000f10000002000000" +
        "03000000060000000000000000000000" +
        "00000000000000000000000000000000" +
        "00000000000000000000000000000000" +
        "00000000000000000000000020000000" +
        "410000000000000010000000007c0000" +
        "e00300001f0000000080000000100000" +
        "00000000000000000000000000000000";

    private const string Rgb565Header =
        "444453207c0000000f10000005000000" +
        "070000000e0000000000000000000000" +
        "00000000000000000000000000000000" +
        "00000000000000000000000000000000" +
        "00000000000000000000000020000000" +
        "40000000000000001000000000f80000" +
        "e00700001f0000000000000000100000" +
        "00000000000000000000000000000000";

    private const string Argb4444Header =
        "444453207c0000000f10020003000000" +
        "04000000080000000000000003000000" +
        "00000000000000000000000000000000" +
        "00000000000000000000000000000000" +
        "00000000000000000000000020000000" +
        "410000000000000010000000000f0000" +
        "f00000000f00000000f0000008104000" +
        "00000000000000000000000000000000";

    private static readonly byte[] Prefix = [0xCA, 0xFE];
    private static readonly int[] ExpectedWriteSizes = [2, 64 * 1024, 6];

    /// <summary>All three packed masks and zero/one/multiple mip conventions match independent complete 128-byte goldens.</summary>
    /// <param name="format">The exact packed mask family.</param>
    /// <param name="width">The authored width.</param>
    /// <param name="height">The authored height.</param>
    /// <param name="mipMapCount">The caller's literal mip declaration.</param>
    /// <param name="goldenHex">Independent literal DDS bytes, including every reserved field.</param>
    [Theory]
    [InlineData(DdsPacked16Format.Argb1555, 3, 2, 0, Argb1555Header)]
    [InlineData(DdsPacked16Format.Rgb565, 7, 5, 1, Rgb565Header)]
    [InlineData(DdsPacked16Format.Argb4444, 4, 3, 3, Argb4444Header)]
    public void PackedHeadersMatchIndependentGoldens(DdsPacked16Format format, int width, int height,
        int mipMapCount, string goldenHex)
    {
        using var output = new DdsExportTestStream();
        output.Write(Prefix);

        DdsExporter.WritePacked16Header(output, width, height, format, mipMapCount);

        var bytes = output.Bytes;
        Assert.Equal(130, bytes.Length);
        Assert.True(bytes.AsSpan(0, Prefix.Length).SequenceEqual(Prefix));
        Assert.Equal(Convert.FromHexString(goldenHex), bytes.AsSpan(Prefix.Length).ToArray());
        Assert.Equal(128, output.WriteSizes[1]);
        AssertBorrowed(output);
    }

    /// <summary>
    ///     Caller-owned dimension admission preserves raw signed words, overflowed pitch and count-below-one zero
    ///     convention.
    /// </summary>
    [Fact]
    public void HeaderPreservesUncheckedDimensionsPitchAndNonMipCount()
    {
        using var output = new DdsExportTestStream();

        DdsExporter.WritePacked16Header(output, int.MaxValue, -2, DdsPacked16Format.Rgb565, -7);

        var bytes = output.Bytes;
        Assert.Equal(128, bytes.Length);
        Assert.Equal(0x100Fu, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8, 4)));
        Assert.Equal(uint.MaxValue - 1, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12, 4)));
        Assert.Equal((uint)int.MaxValue, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4)));
        Assert.Equal(uint.MaxValue - 1, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(20, 4)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(28, 4)));
        Assert.Equal(0x1000u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(108, 4)));
        AssertBorrowed(output);
    }

    /// <summary>An unknown mask rejects before touching a destination that would itself fail on its first write.</summary>
    [Fact]
    public void UnknownFormatRejectsBeforeDestinationWrite()
    {
        var original = new IOException("The destination must not be reached.");
        using var output = new DdsExportTestStream { WriteFailure = original };

        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsExporter.WritePacked16Header(output, 1, 1, (DdsPacked16Format)99));

        Assert.Equal("format", error.ParamName);
        Assert.Empty(output.WriteSizes);
        Assert.Empty(output.Bytes);
        AssertBorrowed(output);
    }

    /// <summary>
    ///     More than one output window appends exact little-endian values without mutating input or seeking/flushing
    ///     output.
    /// </summary>
    [Fact]
    public void PackedPixelsAppendExactLittleEndianWordsInBoundedWindows()
    {
        var pixels = CreatePixels();
        using var output = new DdsExportTestStream();
        output.Write(Prefix);

        DdsExporter.WritePacked16Pixels(output, pixels, TestContext.Current.CancellationToken);

        var bytes = output.Bytes;
        Assert.Equal(Prefix.Length + pixels.Length * sizeof(ushort), bytes.Length);
        Assert.Equal(ExpectedWriteSizes, output.WriteSizes);
        Assert.True(bytes.AsSpan(0, Prefix.Length).SequenceEqual(Prefix));
        for (var index = 0; index < pixels.Length; index++)
        {
            var expected = unchecked((ushort)(0xABCD + index * 73));
            Assert.Equal(expected, pixels[index]);
            Assert.Equal((byte)expected, bytes[Prefix.Length + index * 2]);
            Assert.Equal((byte)(expected >> 8), bytes[Prefix.Length + index * 2 + 1]);
        }

        AssertBorrowed(output);
    }

    /// <summary>Header/payload write failures preserve the original exception, accepted prefix and borrowed output lifetime.</summary>
    /// <param name="header">Whether the single fixed header write is the failing operation.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DestinationFailurePreservesOriginalErrorAndPartialBytes(bool header)
    {
        var original = new IOException("Original DDS destination failed.");
        using var output = new DdsExportTestStream { WriteFailure = original, FailOnWrite = header ? 1 : 2 };
        var pixels = CreatePixels();

        var actual = Assert.Throws<IOException>(() =>
        {
            if (header)
            {
                DdsExporter.WritePacked16Header(output, 1, 1, DdsPacked16Format.Argb1555);
            }
            else
            {
                DdsExporter.WritePacked16Pixels(output, pixels, TestContext.Current.CancellationToken);
            }
        });

        Assert.Same(original, actual);
        Assert.Equal(header ? 0 : 64 * 1024, output.Bytes.Length);
        Assert.InRange(output.WriteSizes.Max(), 1, 64 * 1024);
        AssertBorrowed(output);
    }

    /// <summary>
    ///     Cancellation is checked for an empty pre-canceled payload and immediately after the first accepted output
    ///     window.
    /// </summary>
    /// <param name="beforeWrite">Whether cancellation already exists before the empty-input admission.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PixelCancellationPreservesOriginalTokenAndAcceptedBytes(bool beforeWrite)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var output = new DdsExportTestStream();
        var pixels = beforeWrite ? Array.Empty<ushort>() : CreatePixels();
        if (beforeWrite)
        {
            cancellation.Cancel();
        }
        else
        {
            output.AfterWrite = cancellation.Cancel;
        }

        var actual = Assert.Throws<OperationCanceledException>(() =>
            DdsExporter.WritePacked16Pixels(output, pixels, cancellation.Token));

        Assert.Equal(cancellation.Token, actual.CancellationToken);
        Assert.Equal(beforeWrite ? 0 : 64 * 1024, output.Bytes.Length);
        Assert.Equal(beforeWrite ? 0 : 1, output.WriteSizes.Count);
        AssertBorrowed(output);
    }

    /// <summary>Creates one output window and three additional independently patterned packed words.</summary>
    /// <returns>The small borrowed pixel fixture.</returns>
    private static ushort[] CreatePixels()
    {
        var pixels = new ushort[64 * 1024 / sizeof(ushort) + 3];
        for (var index = 0; index < pixels.Length; index++)
        {
            pixels[index] = unchecked((ushort)(0xABCD + index * 73));
        }

        return pixels;
    }

    /// <summary>Checks that export did not close or flush the caller's sequential output.</summary>
    /// <param name="output">The actual borrowed destination used by the exporter.</param>
    private static void AssertBorrowed(DdsExportTestStream output)
    {
        Assert.False(output.Closed);
        Assert.True(output.CanWrite);
        Assert.Equal(0, output.FlushCount);
    }
}
