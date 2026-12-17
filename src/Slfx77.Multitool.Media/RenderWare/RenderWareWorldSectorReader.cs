// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Validates the observed non-native WORLD sector storage without copying or normalizing it.</summary>
/// <remarks>
///     The body begins with a 44-byte header, then positions, optional packed normals and RGBA colors,
///     complete UV arrays, and material-first eight-byte triangles. Remaining bytes stay opaque.
/// </remarks>
public static class RenderWareWorldSectorReader
{
    /// <summary>The observed header size before the first position.</summary>
    internal const int HeaderLength = 44;

    /// <summary>Checks all array extents before publishing a borrowed sector view.</summary>
    /// <param name="exactStruct">The complete STRUCT body, excluding its chunk header and sibling chunks.</param>
    /// <param name="layout">The caller's explicit optional-array layout; no version or game flags are inferred.</param>
    /// <param name="view">The validated borrowed view, or its default value on refusal or cancellation.</param>
    /// <param name="cancellationToken">Cancels before validation or publication; the view does not retain it.</param>
    /// <returns>Whether the header and every declared array fit inside the supplied body.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested before publication.</exception>
    /// <remarks>
    ///     Validation takes constant time and auxiliary space and allocates nothing. Counts must be
    ///     nonnegative; empty sectors are valid. Float values, references and trailing bytes are not
    ///     semantically validated. The caller must keep the bytes unchanged during validation and
    ///     all subsequent view access. Unsupported native or version-specific layouts belong to callers.
    /// </remarks>
    public static bool TryRead(ReadOnlySpan<byte> exactStruct, RenderWareWorldSectorLayout layout,
        out RenderWareWorldSectorView view, CancellationToken cancellationToken = default)
    {
        view = default;
        cancellationToken.ThrowIfCancellationRequested();
        if (exactStruct.Length < HeaderLength || layout.UvSetCount < 0 ||
            layout.TriangleOrder is not (RenderWareWorldTriangleOrder.MaterialFirst
                or RenderWareWorldTriangleOrder.MaterialLast))
        {
            return false;
        }

        var triangleCount = BinaryPrimitives.ReadInt32LittleEndian(exactStruct[4..]);
        var vertexCount = BinaryPrimitives.ReadInt32LittleEndian(exactStruct[8..]);
        if (triangleCount < 0 || vertexCount < 0)
        {
            return false;
        }

        var remaining = exactStruct.Length - HeaderLength;
        var baseBytesPerVertex = 12 + (layout.HasPackedNormals ? 4 : 0) + (layout.HasColors ? 4 : 0);
        if (vertexCount > remaining / baseBytesPerVertex)
        {
            return false;
        }

        remaining -= vertexCount * baseBytesPerVertex;

        // Divide first: even two arbitrary int counts must never overflow a product.
        var uvBytesPerSet = (long)vertexCount * 8;
        if (layout.UvSetCount > 0 && uvBytesPerSet > remaining / (long)layout.UvSetCount)
        {
            return false;
        }

        remaining -= (int)(uvBytesPerSet * layout.UvSetCount);
        if (triangleCount > remaining / 8)
        {
            return false;
        }

        remaining -= triangleCount * 8;

        cancellationToken.ThrowIfCancellationRequested();
        view = new RenderWareWorldSectorView(exactStruct, layout, vertexCount, triangleCount,
            exactStruct.Length - remaining);
        return true;
    }
}
