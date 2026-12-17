// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks frame byte layout and borrowed list storage independently of hierarchy admission.</summary>
public sealed class RenderWareFrameReaderTests
{
    private static readonly byte[] ExpectedSuffix = [0xDE, 0xAD, 0x7F];

    /// <summary>The authored basis and translation become rows, with the fixed affine final column.</summary>
    [Fact]
    public void PreservesMatrixOrientationAndAffineColumn()
    {
        var record = CreateFrame(0, -9, 0xFEDCBA98);
        Assert.True(RenderWareFrameReader.TryRead(record, out var frame));
        Assert.Equal(56, RenderWareFrameReader.RecordSize);
        Assert.Equal(new Matrix4x4(1, 2, 3, 0, 4, 5, 6, 0, 7, 8, 9, 0, 10, 11, 12, 1), frame.Transform);
        Assert.Equal(new Vector3(40, 47, 54), Vector3.Transform(new Vector3(1, 2, 3), frame.Transform));
        Assert.Equal(-9, frame.ParentIndex);
        Assert.Equal(0xFEDCBA98u, frame.Flags);
    }

    /// <summary>The single-record reader accepts a complete prefix and returns a value independent of later source mutation.</summary>
    [Fact]
    public void ReadsPrefixWithoutRetainingSource()
    {
        byte[] record = [.. CreateFrame(0, -1, 7), .. ExpectedSuffix];
        Assert.True(RenderWareFrameReader.TryRead(record, out var frame));
        Array.Clear(record);
        Assert.Equal(1f, frame.Transform.M11);
        Assert.Equal(12f, frame.Transform.M43);
        Assert.Equal(-1, frame.ParentIndex);
        Assert.Equal(7u, frame.Flags);
    }

    /// <summary>Nonfinite values and signed zero remain unmodified for caller-side admission.</summary>
    [Fact]
    public void PreservesRawFloatBits()
    {
        var record = CreateFrame(0, int.MinValue, uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(record, 0x80000000u);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(16), 0x7FC01234u);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(44), 0xFF800000u);
        Assert.True(RenderWareFrameReader.TryRead(record, out var frame));
        Assert.Equal(unchecked((int)0x80000000u), BitConverter.SingleToInt32Bits(frame.Transform.M11));
        Assert.Equal(0x7FC01234, BitConverter.SingleToInt32Bits(frame.Transform.M22));
        Assert.Equal(unchecked((int)0xFF800000u), BitConverter.SingleToInt32Bits(frame.Transform.M43));
        Assert.Equal(int.MinValue, frame.ParentIndex);
        Assert.Equal(uint.MaxValue, frame.Flags);
    }

    /// <summary>Every incomplete record prefix clears the result without decoding adjacent storage.</summary>
    [Fact]
    public void RejectsEveryTruncatedRecord()
    {
        var record = CreateFrame(0, -1, 1);
        for (var length = 0; length < record.Length; length++)
        {
            Assert.True(RenderWareFrameReader.TryRead(record, out var frame));
            Assert.False(RenderWareFrameReader.TryRead(record.AsSpan(0, length), out frame));
            Assert.Equal(default, frame);
        }
    }

    /// <summary>A complete list retains source order and cyclic parent references without semantic interpretation.</summary>
    [Fact]
    public void ListPreservesRecordsAndBorrowedSuffix()
    {
        byte[] body =
            [.. CreateList(2, CreateFrame(0, 1, 0x81234567), CreateFrame(100, 0, uint.MaxValue)), .. ExpectedSuffix];
        Assert.True(RenderWareFrameListReader.TryRead(body, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(2, view.Count);
        Assert.Equal(1, view.GetFrame(0).ParentIndex);
        Assert.Equal(0, view.GetFrame(1).ParentIndex);
        Assert.Equal(0x81234567u, view.GetFrame(0).Flags);
        Assert.Equal(uint.MaxValue, view.GetFrame(1).Flags);
        Assert.Equal(1f, view.GetFrame(0).Transform.M11);
        Assert.Equal(101f, view.GetFrame(1).Transform.M11);
        Assert.Equal(ExpectedSuffix, view.TrailingBytes.ToArray());
        Assert.True(((ReadOnlySpan<byte>)body).Overlaps(view.TrailingBytes, out var suffixOffset));
        Assert.Equal(116, suffixOffset);
    }

    /// <summary>Zero frames are valid and do not consume any following opaque bytes.</summary>
    /// <param name="withSuffix">Whether bytes follow the zero count.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllowsEmptyList(bool withSuffix)
    {
        var body = withSuffix ? [.. CreateList(0), .. ExpectedSuffix] : CreateList(0);
        Assert.True(RenderWareFrameListReader.TryRead(body, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(0, view.Count);
        Assert.Equal(withSuffix ? ExpectedSuffix.Length : 0, view.TrailingBytes.Length);
    }

    /// <summary>The count and every declared record must fit the exact supplied STRUCT span.</summary>
    /// <param name="length">The available prefix of the two-frame STRUCT.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(59)]
    [InlineData(60)]
    [InlineData(115)]
    public void RejectsTruncatedListStorage(int length)
    {
        var body = CreateList(2, CreateFrame(0, -1, 0), CreateFrame(100, 0, 1));
        Assert.False(RenderWareFrameListReader.TryRead(body.AsSpan(0, length), out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.Count);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>Large unsigned declarations fail division-based bounds before offset multiplication.</summary>
    /// <param name="count">An impossible record count for the small body.</param>
    [Theory]
    [InlineData(0x7FFFFFFFu)]
    [InlineData(0x80000000u)]
    [InlineData(uint.MaxValue)]
    public void RejectsUnrepresentableCounts(uint count)
    {
        var body = CreateList(count, CreateFrame(0, -1, 0));
        Assert.False(RenderWareFrameListReader.TryRead(body, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(0, view.Count);
    }

    /// <summary>Frame access is confined to the declared count, even when a suffix could hold more bytes.</summary>
    /// <param name="index">An invalid index in a one-frame list.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void FrameAccessIsBounded(int index)
    {
        var body = CreateList(1, CreateFrame(0, -1, 0), CreateFrame(100, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadListFrame(body, index));
    }

    /// <summary>Pre-cancellation clears a previously admitted list before throwing.</summary>
    [Fact]
    public void CancellationClearsOutput()
    {
        var body = CreateList(1, CreateFrame(0, -1, 0));
        Assert.True(RenderWareFrameListReader.TryRead(body, out var view, TestContext.Current.CancellationToken));
        var token = new CancellationToken(true);
        OperationCanceledException? canceled = null;
        try
        {
            _ = RenderWareFrameListReader.TryRead(body, out view, token);
        }
        catch (OperationCanceledException exception)
        {
            canceled = exception;
        }

        Assert.NotNull(canceled);
        Assert.Equal(token, canceled.CancellationToken);
        Assert.Equal(0, view.Count);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>List validation and individual frame decoding allocate no copies or result arrays.</summary>
    [Fact]
    public void ListReadingAndAccessAllocateNothing()
    {
        var body = CreateList(2, CreateFrame(0, -1, 3), CreateFrame(100, 0, 7));
        var expected = ReadChecksum(body);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var checksum = 0L;
        for (var iteration = 0; iteration < 32; iteration++)
        {
            checksum += ReadChecksum(body);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(expected * 32, checksum);
        Assert.Equal(0L, allocated);
    }

    /// <summary>Writes twelve distinct floats and raw parent and flag words in the documented record order.</summary>
    /// <param name="seed">The offset added to each of the twelve float markers.</param>
    /// <param name="parent">The raw signed parent reference.</param>
    /// <param name="flags">The raw unsigned flags.</param>
    /// <returns>A complete 56-byte frame.</returns>
    private static byte[] CreateFrame(int seed, int parent, uint flags)
    {
        var bytes = new byte[56];
        for (var component = 0; component < 12; component++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(component * 4), seed + component + 1);
        }

        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(48), parent);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(52), flags);
        return bytes;
    }

    /// <summary>Writes an independently declared count followed by the supplied physical records.</summary>
    /// <param name="count">The raw count word, which may deliberately disagree with storage.</param>
    /// <param name="records">Complete encoded records in source order.</param>
    /// <returns>A frame-list STRUCT body.</returns>
    private static byte[] CreateList(uint count, params byte[][] records)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(count);
        foreach (var record in records)
        {
            writer.Write(record);
        }

        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Reads a list frame without capturing a borrowed view in the assertion delegate.</summary>
    /// <param name="body">A complete frame-list STRUCT.</param>
    /// <param name="index">The frame index to read.</param>
    /// <returns>The decoded frame when the index is valid.</returns>
    private static RenderWareFrame ReadListFrame(byte[] body, int index)
    {
        if (!RenderWareFrameListReader.TryRead(body, out var view, TestContext.Current.CancellationToken))
        {
            throw new InvalidDataException("The test frame list is incomplete.");
        }

        return view.GetFrame(index);
    }

    /// <summary>Exercises borrowed access without assertions inside the allocation measurement.</summary>
    /// <param name="body">A complete frame-list STRUCT.</param>
    /// <returns>A checksum of decoded values, or minus one if the body is incomplete.</returns>
    private static long ReadChecksum(ReadOnlySpan<byte> body)
    {
        if (!RenderWareFrameListReader.TryRead(body, out var view, TestContext.Current.CancellationToken))
        {
            return -1;
        }

        var checksum = 0L;
        for (var index = 0; index < view.Count; index++)
        {
            var frame = view.GetFrame(index);
            checksum += (long)frame.Transform.M11 + (long)frame.Transform.M43 + frame.ParentIndex + frame.Flags;
        }

        return checksum;
    }
}
