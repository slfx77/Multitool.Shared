// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the observed legacy header without assigning unsupported semantics to unknown words.</summary>
public sealed class RenderWareWorldHeaderReaderTests
{
    /// <summary>Every truncated prefix fails without publishing a partially decoded header.</summary>
    [Fact]
    public void RequiresCompleteLegacyHeader()
    {
        var bytes = new byte[52];
        for (var length = 0; length < bytes.Length; length++)
        {
            Assert.False(RenderWareWorldHeaderReader.TryReadLegacy(bytes.AsSpan(0, length), out var header));
            Assert.Equal(default, header);
        }
    }

    /// <summary>Raw signed counts, flags and otherwise unused fields survive without cross-checking or normalization.</summary>
    [Fact]
    public void RetainsAllWordsAndAllowsOpaqueSuffix()
    {
        var bytes = new byte[59];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0xFEABCDEF);
        for (var component = 0; component < 6; component++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(4 + component * 4), component + 0.25f);
        }

        for (var word = 0; word < 5; word++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28 + word * 4), -10 - word);
        }

        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(48), 0x80000084);
        Assert.True(RenderWareWorldHeaderReader.TryReadLegacy(bytes, out var header));
        Assert.Equal(0xFEABCDEFu, header.LeadingWord);
        Assert.Equal(new Vector3(0.25f, 1.25f, 2.25f), header.InverseOrigin);
        Assert.Equal(new Vector3(3.25f, 4.25f, 5.25f), header.SurfaceProperties);
        Assert.Equal(-10, header.TriangleCount);
        Assert.Equal(-11, header.VertexCount);
        Assert.Equal(-12, header.PlaneSectorCount);
        Assert.Equal(-13, header.AtomicSectorCount);
        Assert.Equal(-14, header.CollisionSectorSize);
        Assert.Equal(0x80000084u, header.FormatFlags);
    }
}
