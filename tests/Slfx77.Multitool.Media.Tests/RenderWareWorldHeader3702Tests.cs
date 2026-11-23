// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the observed modern WORLD declaration without widening its revision or semantic admission.</summary>
public sealed class RenderWareWorldHeader3702Tests
{
    /// <summary>The known declaration retains signed words, native and unknown flags, and both bounds in their stored order.</summary>
    [Fact]
    public void PreservesRawDeclarationsAndBoundsOrder()
    {
        var payload = CreateHeader();
        Assert.True(RenderWareWorldHeaderReader.TryRead3702(payload, 0x1C020065, out var header));
        Assert.Equal(0x1C020065u, RenderWareWorldHeaderReader.Observed3702LibraryId);
        Assert.Equal(64, RenderWareWorldHeaderReader.Header3702Size);
        Assert.Equal(-123, header.RootIsWorldSector);
        Assert.Equal(new Vector3(0.25f, 1.25f, 2.25f), header.InverseOrigin);
        Assert.Equal(-10, header.TriangleCount);
        Assert.Equal(-11, header.VertexCount);
        Assert.Equal(-12, header.PlaneSectorCount);
        Assert.Equal(-13, header.WorldSectorCount);
        Assert.Equal(-14, header.CollisionSectorSize);
        Assert.Equal(0xC1010084u, header.Flags);
        Assert.Equal(new Vector3(5.25f, 6.25f, 7.25f), header.BoundsSup);
        Assert.Equal(new Vector3(-5.25f, -6.25f, -7.25f), header.BoundsInf);
    }

    /// <summary>Every short prefix, including the legacy 52-byte length, clears a previously populated output.</summary>
    [Fact]
    public void RejectsEveryTruncatedHeader()
    {
        var payload = CreateHeader();
        for (var length = 0; length < payload.Length; length++)
        {
            Assert.True(RenderWareWorldHeaderReader.TryRead3702(payload, 0x1C020065, out var header));
            Assert.False(RenderWareWorldHeaderReader.TryRead3702(payload.AsSpan(0, length), 0x1C020065, out header));
            Assert.Equal(default, header);
        }
    }

    /// <summary>Extra bytes are not silently accepted as another modern header variant.</summary>
    /// <param name="length">The oversized STRUCT body length.</param>
    [Theory]
    [InlineData(65)]
    [InlineData(76)]
    [InlineData(128)]
    public void RejectsOversizedHeaders(int length)
    {
        var payload = new byte[length];
        CreateHeader().CopyTo(payload, 0);
        Assert.False(RenderWareWorldHeaderReader.TryRead3702(payload, 0x1C020065, out var header));
        Assert.Equal(default, header);
    }

    /// <summary>Legacy, wrapper, decoded, neighboring revision and other build identifiers cannot select the observed layout.</summary>
    /// <param name="libraryId">An identifier outside the single observed WORLD encoding.</param>
    [Theory]
    [InlineData(0u)]
    [InlineData(0x0310u)]
    [InlineData(0x31000u)]
    [InlineData(0x37002u)]
    [InlineData(0x1802FFFFu)]
    [InlineData(0x1C010065u)]
    [InlineData(0x1C030065u)]
    [InlineData(0x1C020064u)]
    [InlineData(0x1C020066u)]
    [InlineData(uint.MaxValue)]
    public void RejectsEveryUnobservedIdentifier(uint libraryId)
    {
        var payload = CreateHeader();
        Assert.True(RenderWareWorldHeaderReader.TryRead3702(payload, 0x1C020065, out var header));
        Assert.False(RenderWareWorldHeaderReader.TryRead3702(payload, libraryId, out header));
        Assert.Equal(default, header);
    }

    /// <summary>Matching the decoded version alone does not admit a different raw build identifier.</summary>
    [Fact]
    public void VersionEqualityDoesNotWidenObservedBuildCoverage()
    {
        Assert.Equal(0x37002u, RenderWareLibraryVersion.Decode(0x1C020065));
        Assert.Equal(RenderWareLibraryVersion.Decode(0x1C020065), RenderWareLibraryVersion.Decode(0x1C020066));
        Assert.False(RenderWareWorldHeaderReader.TryRead3702(CreateHeader(), 0x1C020066, out _));
    }

    /// <summary>Nonfinite float words and signed zero remain available for the caller's admission checks.</summary>
    [Fact]
    public void DoesNotNormalizeStoredFloatBits()
    {
        var payload = CreateHeader();
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(4), 0x80000000u);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(40), 0x7F800000u);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(52), 0x7FC01234u);
        Assert.True(RenderWareWorldHeaderReader.TryRead3702(payload, 0x1C020065, out var header));
        Assert.Equal(unchecked((int)0x80000000u), BitConverter.SingleToInt32Bits(header.InverseOrigin.X));
        Assert.Equal(0x7F800000, BitConverter.SingleToInt32Bits(header.BoundsSup.X));
        Assert.Equal(0x7FC01234, BitConverter.SingleToInt32Bits(header.BoundsInf.X));
    }

    /// <summary>Writes independent field markers at the observed fixed byte offsets.</summary>
    /// <returns>Exactly one 64-byte WORLD STRUCT body.</returns>
    private static byte[] CreateHeader()
    {
        var payload = new byte[64];
        BinaryPrimitives.WriteInt32LittleEndian(payload, -123);
        for (var component = 0; component < 3; component++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(4 + component * 4), component + 0.25f);
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(40 + component * 4), component + 5.25f);
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(52 + component * 4), -component - 5.25f);
        }

        for (var word = 0; word < 5; word++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(16 + word * 4), -10 - word);
        }

        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(36), 0xC1010084u);
        return payload;
    }
}
