// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Decodes a raw DFF morph header or validates a complete borrowed target and its suffix.</summary>
/// <remarks>
///     A target begins with four sphere floats and two signed presence words. A nonzero positions word
///     selects a position array, followed by a normal array when its word is nonzero. Each array stores
///     the caller-supplied number of three-float vectors. Version and geometry admission remain caller policies.
/// </remarks>
public static class RenderWareGeometryMorphReader
{
    /// <summary>The size of the four-float sphere and two signed channel-presence words.</summary>
    public const int HeaderSize = 24;

    /// <summary>Decodes one complete header prefix without inspecting any following vector arrays.</summary>
    /// <param name="availableData">The caller-bounded bytes beginning at a morph-target header.</param>
    /// <param name="header">The decoded value, or its default value when fewer than twenty-four bytes are available.</param>
    /// <returns>Whether the complete header prefix is available.</returns>
    /// <remarks>
    ///     Decoding takes constant time and allocates nothing. Float values and signed presence words
    ///     remain unchanged. The caller must keep the bytes unchanged during the call; the returned
    ///     value retains no borrowed storage. Any bytes after the header remain uninterpreted.
    /// </remarks>
    public static bool TryReadHeader(ReadOnlySpan<byte> availableData, out RenderWareGeometryMorphHeader header)
    {
        header = default;
        if (availableData.Length < HeaderSize)
        {
            return false;
        }

        header = new RenderWareGeometryMorphHeader(new Vector4(
                BinaryPrimitives.ReadSingleLittleEndian(availableData),
                BinaryPrimitives.ReadSingleLittleEndian(availableData[4..]),
                BinaryPrimitives.ReadSingleLittleEndian(availableData[8..]),
                BinaryPrimitives.ReadSingleLittleEndian(availableData[12..])),
            BinaryPrimitives.ReadInt32LittleEndian(availableData[16..]),
            BinaryPrimitives.ReadInt32LittleEndian(availableData[20..]));
        return true;
    }

    /// <summary>Checks the header and every presence-selected array before publishing a borrowed target view.</summary>
    /// <param name="availableData">The caller-bounded bytes beginning at a morph-target header.</param>
    /// <param name="vertexCount">The nonnegative number of vectors in each present channel.</param>
    /// <param name="view">The validated borrowed view, or its default value on refusal or cancellation.</param>
    /// <param name="cancellationToken">Cancels before validation or publication; the view does not retain it.</param>
    /// <returns>Whether the count is nonnegative and the complete target fits the supplied bytes.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested before publication.</exception>
    /// <remarks>
    ///     Validation takes constant time and auxiliary space and allocates nothing. Zero vertices are
    ///     valid, including with nonzero presence words. No finite-value, global-flag, target-count or
    ///     exact-suffix policy is applied. The caller owns the bytes and must keep them unchanged during
    ///     validation and subsequent view access.
    /// </remarks>
    public static bool TryRead(ReadOnlySpan<byte> availableData, int vertexCount,
        out RenderWareGeometryMorphView view, CancellationToken cancellationToken = default)
    {
        view = default;
        cancellationToken.ThrowIfCancellationRequested();
        if (vertexCount < 0 || !TryReadHeader(availableData, out var header))
        {
            return false;
        }

        var bytesPerVertex = (header.PositionsPresence != 0 ? 12 : 0) + (header.NormalsPresence != 0 ? 12 : 0);
        var remaining = availableData.Length - HeaderSize;
        if (bytesPerVertex > 0 && vertexCount > remaining / bytesPerVertex)
        {
            return false;
        }

        var byteLength = HeaderSize + vertexCount * bytesPerVertex;

        cancellationToken.ThrowIfCancellationRequested();
        view = new RenderWareGeometryMorphView(availableData, header, vertexCount, byteLength);
        return true;
    }
}
