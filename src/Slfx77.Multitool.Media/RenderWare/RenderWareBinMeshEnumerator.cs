// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Enumerates validated BinMesh batches without allocations or retained ownership.</summary>
/// <remarks>The caller must keep the underlying payload bytes unchanged throughout enumeration.</remarks>
public ref struct RenderWareBinMeshEnumerator
{
    private ReadOnlySpan<byte> _remainingBytes;
    private int _remainingBatches;

    /// <summary>Constructs an enumerator over batch storage validated by the reader.</summary>
    /// <param name="batches">The borrowed batch headers and index words.</param>
    /// <param name="batchCount">The number of complete records in the storage.</param>
    internal RenderWareBinMeshEnumerator(ReadOnlySpan<byte> batches, int batchCount)
    {
        _remainingBytes = batches;
        _remainingBatches = batchCount;
        Current = default;
    }

    /// <summary>Gets the current batch, or its default value before or after enumeration.</summary>
    public RenderWareBinMeshBatchView Current { get; private set; }

    /// <summary>Advances to the next source-ordered batch.</summary>
    /// <returns>Whether a batch is available through <see cref="Current" />.</returns>
    public bool MoveNext()
    {
        if (_remainingBatches == 0)
        {
            Current = default;
            return false;
        }

        var indexCount = (int)BinaryPrimitives.ReadUInt32LittleEndian(_remainingBytes);
        var materialIndex = BinaryPrimitives.ReadUInt32LittleEndian(_remainingBytes[4..]);
        var indexBytes = indexCount * sizeof(uint);
        Current = new RenderWareBinMeshBatchView(materialIndex, _remainingBytes.Slice(8, indexBytes));
        _remainingBytes = _remainingBytes[(8 + indexBytes)..];
        _remainingBatches--;
        return true;
    }
}
