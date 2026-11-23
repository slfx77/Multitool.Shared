// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks raw declarations, atomic cursor movement and strict parent boundaries independently of game salvage.</summary>
public sealed class RenderWareChunkReaderTests
{
    /// <summary>Raw reading preserves unsigned values even when the declaration exceeds the available payload.</summary>
    [Fact]
    public void HeaderRetainsRawUnsignedDeclaration()
    {
        byte[] bytes = [0xEF, 0xCD, 0xAB, 0x89, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0x18];
        Assert.True(RenderWareChunkReader.TryReadHeader(bytes, 0, bytes.Length, out var header));
        Assert.Equal(new RenderWareChunkHeader(0x89ABCDEF, uint.MaxValue, 0x18000000), header);
        var offset = 0;
        Assert.False(RenderWareChunkReader.TryReadChunk(bytes, ref offset, bytes.Length, out header, out var payload));
        Assert.Equal(0, offset);
        Assert.Equal(default, header);
        Assert.True(payload.IsEmpty);
    }

    /// <summary>Incomplete or invalid parent ranges never advance the cursor or return a partial header.</summary>
    /// <param name="offset">The proposed header offset.</param>
    /// <param name="end">The proposed exclusive parent boundary.</param>
    [Theory]
    [InlineData(-1, 12)]
    [InlineData(0, -1)]
    [InlineData(0, 11)]
    [InlineData(0, 13)]
    [InlineData(1, 12)]
    [InlineData(int.MaxValue, int.MaxValue)]
    public void InvalidRangeLeavesCursorUnchanged(int offset, int end)
    {
        var original = offset;
        Assert.False(
            RenderWareChunkReader.TryReadChunk(new byte[12], ref offset, end, out var header, out var payload));
        Assert.Equal(original, offset);
        Assert.Equal(default, header);
        Assert.True(payload.IsEmpty);
    }

    /// <summary>A parent's trailing sibling bytes cannot satisfy an overdeclared nested chunk.</summary>
    [Fact]
    public void PayloadMustFitItsParentEvenWhenSourceHasMoreBytes()
    {
        var bytes = new byte[40];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 9);
        var offset = 12;
        Assert.True(RenderWareChunkReader.TryReadHeader(bytes, offset, 32, out _));
        Assert.False(RenderWareChunkReader.TryReadChunk(bytes, ref offset, 32, out _, out _));
        Assert.Equal(12, offset);
    }

    /// <summary>Sibling traversal borrows exact payload storage and admits an empty terminal chunk.</summary>
    [Fact]
    public void SiblingsRetainRawSizeAndBorrowPayload()
    {
        var bytes = new byte[28];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 0x1300);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 3);
        var offset = 0;
        Assert.True(RenderWareChunkReader.TryReadChunk(bytes, ref offset, bytes.Length, out var first,
            out var payload));
        Assert.Equal(16, offset);
        Assert.Equal(4u, first.DeclaredSize); // No implicit PSP size correction.
        bytes[12] = 123;
        Assert.Equal(123, payload[0]);
        Assert.True(RenderWareChunkReader.TryReadChunk(bytes, ref offset, bytes.Length, out var second, out payload));
        Assert.Equal(3u, second.Type);
        Assert.True(payload.IsEmpty);
        Assert.Equal(28, offset);
        Assert.False(RenderWareChunkReader.TryReadChunk(bytes, ref offset, bytes.Length, out _, out _));
        Assert.Equal(28, offset);
    }

    /// <summary>Known header words distinguish the packed build identifier from the layout version.</summary>
    /// <param name="libraryId">The original header word.</param>
    /// <param name="expected">The decoded version.</param>
    [Theory]
    [InlineData(0x00000310u, 0x31000u)]
    [InlineData(0x00001300u, 0x130000u)]
    [InlineData(0x1003FFFFu, 0x34003u)]
    [InlineData(0x1803FFFFu, 0x36003u)]
    [InlineData(0u, 0u)]
    public void UnpacksLibraryVersionWithoutChangingRawHeader(uint libraryId, uint expected)
    {
        Assert.Equal(expected, RenderWareLibraryVersion.Decode(libraryId));
    }
}
