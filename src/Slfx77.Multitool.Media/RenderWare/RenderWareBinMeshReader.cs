// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Validates the storage of a RenderWare BinMesh payload without copying its bytes.</summary>
/// <remarks>
///     The payload excludes its chunk header. Flags, materials, indices and the declared total remain
///     unsigned source values. Topology admission and index-reference validation belong to callers.
/// </remarks>
public static class RenderWareBinMeshReader
{
    /// <summary>Validates every batch and the exact payload end before publishing a borrowed view.</summary>
    /// <param name="payload">The exact plugin body, including its three-word BinMesh header.</param>
    /// <param name="view">The validated borrowed view, or its default value on refusal or cancellation.</param>
    /// <param name="cancellationToken">Cancels validation; the returned view does not retain the token.</param>
    /// <returns>Whether all declared batches tile the complete payload.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested during validation.</exception>
    /// <remarks>
    ///     This method allocates nothing. The caller must keep the underlying bytes unchanged during
    ///     validation and every use of the view, its enumerators and its batches. An empty batch list is
    ///     valid. Unknown flags and disagreeing declared totals are preserved rather than rejected.
    /// </remarks>
    public static bool TryRead(ReadOnlySpan<byte> payload, out RenderWareBinMeshView view,
        CancellationToken cancellationToken = default)
    {
        view = default;
        cancellationToken.ThrowIfCancellationRequested();
        if (payload.Length < 12)
        {
            return false;
        }

        var flags = BinaryPrimitives.ReadUInt32LittleEndian(payload);
        var batchCount = BinaryPrimitives.ReadUInt32LittleEndian(payload[4..]);
        var declaredTotal = BinaryPrimitives.ReadUInt32LittleEndian(payload[8..]);
        if (batchCount > (payload.Length - 12) / 8)
        {
            return false;
        }

        var offset = 12;
        long actualTotal = 0;
        for (var batch = 0u; batch < batchCount; batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (payload.Length - offset < 8)
            {
                return false;
            }

            var indexCount = BinaryPrimitives.ReadUInt32LittleEndian(payload[offset..]);
            offset += 8;
            if (indexCount > (payload.Length - offset) / sizeof(uint))
            {
                return false;
            }

            offset += (int)indexCount * sizeof(uint);
            actualTotal += indexCount;
        }

        if (offset != payload.Length)
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        view = new RenderWareBinMeshView(payload[12..], flags, (int)batchCount, declaredTotal, actualTotal);
        return true;
    }
}
