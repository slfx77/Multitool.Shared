// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A validated BinMesh declaration that borrows its batch storage.</summary>
/// <remarks>
///     The caller owns the underlying bytes and must keep them unchanged while using this view or
///     any derived enumerator or batch. Structural validity does not establish renderable topology.
/// </remarks>
public readonly ref struct RenderWareBinMeshView
{
    private readonly ReadOnlySpan<byte> _batches;

    /// <summary>Constructs a view after the reader has validated the complete batch storage.</summary>
    /// <param name="batches">The borrowed batch headers and index words, excluding the BinMesh header.</param>
    /// <param name="flags">The unmodified flags word.</param>
    /// <param name="batchCount">The validated number of batch records.</param>
    /// <param name="declaredTotalIndices">The unmodified total-index declaration.</param>
    /// <param name="actualTotalIndices">The sum of all validated batch index counts.</param>
    internal RenderWareBinMeshView(ReadOnlySpan<byte> batches, uint flags, int batchCount,
        uint declaredTotalIndices, long actualTotalIndices)
    {
        _batches = batches;
        Flags = flags;
        BatchCount = batchCount;
        DeclaredTotalIndices = declaredTotalIndices;
        ActualTotalIndices = actualTotalIndices;
    }

    /// <summary>Gets the unmodified source flags, including values unknown to the caller.</summary>
    public uint Flags { get; }

    /// <summary>Gets the number of validated batch records, including empty batches.</summary>
    public int BatchCount { get; }

    /// <summary>Gets the source header's total-index declaration without correcting it.</summary>
    public uint DeclaredTotalIndices { get; }

    /// <summary>Gets the sum of all physically present batch index counts.</summary>
    public long ActualTotalIndices { get; }

    /// <summary>Gets whether the declared total equals the sum of the batch counts.</summary>
    public bool TotalAgrees => DeclaredTotalIndices == ActualTotalIndices;

    /// <summary>Creates an allocation-free enumerator over the borrowed batches in source order.</summary>
    /// <returns>An enumerator positioned before the first batch.</returns>
    public RenderWareBinMeshEnumerator GetEnumerator()
    {
        return new RenderWareBinMeshEnumerator(_batches, BatchCount);
    }
}
