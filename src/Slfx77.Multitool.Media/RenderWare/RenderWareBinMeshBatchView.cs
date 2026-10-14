// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>One source-ordered BinMesh batch with borrowed little-endian index words.</summary>
/// <remarks>The caller must keep the underlying payload bytes unchanged throughout use.</remarks>
public readonly ref struct RenderWareBinMeshBatchView
{
    private readonly ReadOnlySpan<byte> _indices;

    /// <summary>Constructs a batch from its validated index storage.</summary>
    /// <param name="materialIndex">The unmodified unsigned material index.</param>
    /// <param name="indices">The exact borrowed index bytes, containing complete four-byte words.</param>
    internal RenderWareBinMeshBatchView(uint materialIndex, ReadOnlySpan<byte> indices)
    {
        MaterialIndex = materialIndex;
        _indices = indices;
    }

    /// <summary>Gets the unmodified unsigned material index.</summary>
    public uint MaterialIndex { get; }

    /// <summary>Gets the number of indices in this batch.</summary>
    public int IndexCount => _indices.Length / sizeof(uint);

    /// <summary>Reads one unsigned index without copying or changing its authored value.</summary>
    /// <param name="index">The zero-based index position within this batch.</param>
    /// <returns>The source's little-endian unsigned index word.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The position is outside this batch.</exception>
    public uint GetIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, IndexCount);
        return BinaryPrimitives.ReadUInt32LittleEndian(_indices[(index * sizeof(uint))..]);
    }
}
