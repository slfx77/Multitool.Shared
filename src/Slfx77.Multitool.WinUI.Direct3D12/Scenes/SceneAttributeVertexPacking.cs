// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Copies exact auxiliary tuples into the existing indexed primitive's vertex domain without interpreting values.</summary>
/// <remarks>
///     Point streams use only their explicit vertex-to-point map. Authored face and corner domains have no
///     implicit correspondence to rendering triangles and are rejected. Complete source stride padding is preserved.
/// </remarks>
internal static class SceneAttributeVertexPacking
{
    /// <summary>The native input assembler's maximum byte distance between consecutive vertex tuples.</summary>
    internal const int MaximumStrideBytes = 2048;

    /// <summary>Validates the selected source domain and computes its checked vertex-major upload length.</summary>
    /// <param name="primitive">Immutable source geometry whose rendering indices address its vertex table.</param>
    /// <param name="attributeIndex">The original attribute-list ordinal; duplicate labels remain independent.</param>
    /// <returns>The complete vertex-major byte count, including every tuple's trailing padding.</returns>
    /// <exception cref="ArgumentNullException">The primitive is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The attribute ordinal is invalid.</exception>
    /// <exception cref="InvalidDataException">The declared source cardinality differs from its explicit domain.</exception>
    /// <exception cref="NotSupportedException">The source requires a face/corner mapping or exceeds native stride support.</exception>
    /// <exception cref="OverflowException">The gathered vertex-major byte length exceeds Int32.</exception>
    internal static int GetByteLength(ScenePrimitive primitive, int attributeIndex)
    {
        var stream = GetStream(primitive, attributeIndex);
        return checked(primitive.Vertices.Count * stream.ByteStride);
    }

    /// <summary>Copies a complete bounded vertex range only after validating its entire destination extent.</summary>
    /// <param name="primitive">Immutable source retaining its exact auxiliary tuples and point map.</param>
    /// <param name="attributeIndex">The exact source attribute-list ordinal.</param>
    /// <param name="firstVertex">The first primitive vertex, or the final vertex count for an empty destination.</param>
    /// <param name="destination">Borrowed packed output containing a whole number of complete source strides.</param>
    /// <param name="cancellationToken">Checked before writes and between gathered point tuples.</param>
    /// <exception cref="ArgumentException">The destination does not contain a whole number of tuples.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The complete requested vertex range is invalid.</exception>
    /// <exception cref="InvalidDataException">The source cardinality differs from its explicitly declared domain.</exception>
    /// <exception cref="NotSupportedException">The selected domain or stride has no admitted native vertex binding.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents or interrupts the unpublished chunk.</exception>
    internal static void CopyVertices(ScenePrimitive primitive, int attributeIndex, int firstVertex,
        Span<byte> destination, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var stream = GetStream(primitive, attributeIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(firstVertex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstVertex, primitive.Vertices.Count);
        if (destination.Length % stream.ByteStride != 0)
        {
            throw new ArgumentException("Attribute output must contain complete source strides.", nameof(destination));
        }

        var count = destination.Length / stream.ByteStride;
        if (count > primitive.Vertices.Count - firstVertex)
        {
            throw new ArgumentOutOfRangeException(nameof(destination), "Attribute output exceeds the vertex domain.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (stream.Domain == SceneAttributeDomain.Vertex)
        {
            stream.CopyContentTo(checked(firstVertex * stream.ByteStride), destination);
            return;
        }

        var points = primitive.PointIndices!;
        for (var vertex = 0; vertex < count; vertex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stream.CopyContentTo(checked(points.Values[firstVertex + vertex] * stream.ByteStride),
                destination.Slice(vertex * stream.ByteStride, stream.ByteStride));
        }
    }

    /// <summary>Resolves only an original ordinal and validates the explicit mapping without scanning or copying payloads.</summary>
    /// <param name="primitive">The exact immutable source primitive.</param>
    /// <param name="attributeIndex">Original source attribute-list index.</param>
    /// <returns>The unmodified source stream with an admitted input-assembler domain and stride.</returns>
    /// <exception cref="ArgumentNullException">The primitive is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The attribute index is invalid.</exception>
    /// <exception cref="InvalidDataException">The source stream or point-map cardinality is inconsistent.</exception>
    /// <exception cref="NotSupportedException">The source needs an explicit corner mapping or unsupported native stride.</exception>
    private static SceneAttributeStream GetStream(ScenePrimitive primitive, int attributeIndex)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        if ((uint)attributeIndex >= (uint)primitive.Attributes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(attributeIndex));
        }

        var stream = primitive.Attributes[attributeIndex];
        if (stream.Domain is not (SceneAttributeDomain.Vertex or SceneAttributeDomain.Point))
        {
            throw new NotSupportedException(
                "Native attribute binding requires a vertex or explicitly mapped point domain.");
        }

        if (stream.ByteStride > MaximumStrideBytes)
        {
            throw new NotSupportedException("The source attribute stride exceeds native vertex-input support.");
        }

        if (stream.Domain == SceneAttributeDomain.Vertex)
        {
            if (stream.Count != primitive.Vertices.Count)
            {
                throw new InvalidDataException("The source attribute does not cover the primitive vertex domain.");
            }
        }
        else if (primitive.PointIndices is not { } points || points.Values.Count != primitive.Vertices.Count ||
                 stream.Count != points.PointCount)
        {
            throw new InvalidDataException("The source attribute requires its complete explicit point domain.");
        }

        return stream;
    }
}
