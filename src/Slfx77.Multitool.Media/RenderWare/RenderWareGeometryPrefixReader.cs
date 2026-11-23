// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Validates and borrows the complete channel prefix before DFF geometry morph data.</summary>
/// <remarks>
///     The prefix contains a sixteen-byte header, optional twelve-byte surface properties, optional
///     RGBA colors, complete UV arrays, and eight-byte triangles. The suffix remains uninterpreted.
/// </remarks>
public static class RenderWareGeometryPrefixReader
{
    /// <summary>The size of the flags, triangle-count, vertex-count and morph-count header.</summary>
    internal const int HeaderLength = 16;

    /// <summary>Checks every prefix channel extent before publishing a borrowed view.</summary>
    /// <param name="availableBody">The caller-bounded bytes beginning at the geometry STRUCT body.</param>
    /// <param name="layout">The explicit surface-property, color and UV layout to read.</param>
    /// <param name="view">The validated view, or its default value on refusal or cancellation.</param>
    /// <param name="cancellationToken">Cancels before validation or publication; the view does not retain it.</param>
    /// <returns>Whether the complete selected prefix fits and its vertex and triangle counts fit signed integers.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested before publication.</exception>
    /// <remarks>
    ///     Validation takes constant time and auxiliary space and allocates nothing. Zero counts are
    ///     valid. Flags, morph counts, float values, references and suffix bytes receive no semantic
    ///     validation. Version selection and native-format admission remain caller policies. The caller
    ///     owns the bytes and must keep them unchanged during validation and subsequent view access.
    /// </remarks>
    public static bool TryRead(ReadOnlySpan<byte> availableBody, RenderWareGeometryPrefixLayout layout,
        out RenderWareGeometryPrefixView view, CancellationToken cancellationToken = default)
    {
        view = default;
        cancellationToken.ThrowIfCancellationRequested();
        if (availableBody.Length < HeaderLength || layout.UvSetCount < 0)
        {
            return false;
        }

        var rawTriangleCount = BinaryPrimitives.ReadUInt32LittleEndian(availableBody[4..]);
        var rawVertexCount = BinaryPrimitives.ReadUInt32LittleEndian(availableBody[8..]);
        if (rawTriangleCount > int.MaxValue || rawVertexCount > int.MaxValue)
        {
            return false;
        }

        var triangleCount = (int)rawTriangleCount;
        var vertexCount = (int)rawVertexCount;
        var remaining = availableBody.Length - HeaderLength;
        if (layout.HasSurfaceProperties)
        {
            if (remaining < 12)
            {
                return false;
            }

            remaining -= 12;
        }

        if (layout.HasColors)
        {
            if (vertexCount > remaining / 4)
            {
                return false;
            }

            remaining -= vertexCount * 4;
        }

        // Divide before multiplying two caller-controlled counts; the accepted product fits the span.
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
        view = new RenderWareGeometryPrefixView(availableBody, layout, vertexCount, triangleCount,
            availableBody.Length - remaining);
        return true;
    }
}
