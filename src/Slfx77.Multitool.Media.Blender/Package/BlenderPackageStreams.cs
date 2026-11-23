// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Writes document buffers as tightly packed little-endian streams in fixed chunks, without conversion.</summary>
/// <remarks>
///     Every value is written with its stored bits: float32 components keep NaN payloads and signed zero, and
///     int32 values keep their sign. Nothing is welded, reindexed, normalized or reordered. The numpy dtypes that read
///     these streams back are <c>'&lt;f4'</c> and <c>'&lt;i4'</c>.
/// </remarks>
public static class BlenderPackageStreams
{
    /// <summary>The number of bytes written per destination call; larger buffers cross this boundary exactly.</summary>
    public const int ChunkBytes = 64 * 1024;

    /// <summary>Writes vertex positions as float32 ×3.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="vertices">Vertices in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WritePositionsAsync(Stream destination, IReadOnlyList<SceneVertex> vertices,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, vertices, 12, static (span, vertex) => EncodeVector3(span, vertex.Position),
            cancellationToken);
    }

    /// <summary>Writes vertex normals as float32 ×3.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="vertices">Vertices in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteNormalsAsync(Stream destination, IReadOnlyList<SceneVertex> vertices,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, vertices, 12, static (span, vertex) => EncodeVector3(span, vertex.Normal),
            cancellationToken);
    }

    /// <summary>Writes raw vertex colors as float32 ×4, whatever encoding the primitive requested.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="vertices">Vertices in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteColorsAsync(Stream destination, IReadOnlyList<SceneVertex> vertices,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, vertices, 16, static (span, vertex) => EncodeVector4(span, vertex.Color),
            cancellationToken);
    }

    /// <summary>Writes the vertex texture-coordinate set (UV set 0) as float32 ×2.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="vertices">Vertices in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteTextureCoordinatesAsync(Stream destination, IReadOnlyList<SceneVertex> vertices,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, vertices, 8, static (span, vertex) => EncodeVector2(span, vertex.TexCoord),
            cancellationToken);
    }

    /// <summary>Writes two-component values as float32 ×2, such as an additional UV set.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="values">Values in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteVector2Async(Stream destination, IReadOnlyList<Vector2> values,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, values, 8, static (span, value) => EncodeVector2(span, value),
            cancellationToken);
    }

    /// <summary>Writes three-component values as float32 ×3, such as morph deltas or absolute positions.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="values">Values in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteVector3Async(Stream destination, IReadOnlyList<Vector3> values,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, values, 12, static (span, value) => EncodeVector3(span, value),
            cancellationToken);
    }

    /// <summary>Writes four-component values as float32 ×4, such as tangents with handedness.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="values">Values in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteVector4Async(Stream destination, IReadOnlyList<Vector4> values,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, values, 16, static (span, value) => EncodeVector4(span, value),
            cancellationToken);
    }

    /// <summary>Writes signed 32-bit integers, such as triangle indices, face sizes, corners, point indices or joint indices.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="values">Values in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteInt32Async(Stream destination, IReadOnlyList<int> values,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, values, 4,
            static (span, value) => BinaryPrimitives.WriteInt32LittleEndian(span, value), cancellationToken);
    }

    /// <summary>Writes float32 scalars, such as skin weights.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="values">Values in source order.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write.</returns>
    public static ValueTask WriteSingleAsync(Stream destination, IReadOnlyList<float> values,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, values, 4,
            static (span, value) => BinaryPrimitives.WriteSingleLittleEndian(span, value), cancellationToken);
    }

    /// <summary>Writes original unsigned bytes without interpreting or normalizing them.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="values">Original bytes in source order.</param>
    /// <param name="cancellationToken">Cancels before each bounded chunk.</param>
    /// <returns>Completion of the write; destination failures propagate unchanged.</returns>
    public static ValueTask WriteByteAsync(Stream destination, IReadOnlyList<byte> values,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(destination, values, 1, static (span, value) => span[0] = value, cancellationToken);
    }

    /// <summary>Encodes elements chunk by chunk and writes each chunk once.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="values">Elements in source order.</param>
    /// <param name="elementBytes">The fixed encoded size of one element.</param>
    /// <param name="encode">The little-endian element encoder.</param>
    /// <param name="cancellationToken">Cancels before each chunk.</param>
    /// <returns>Completion of the write; destination failures propagate unchanged.</returns>
    /// <exception cref="ArgumentNullException">The destination or values are null.</exception>
    private static async ValueTask WriteAsync<T>(Stream destination, IReadOnlyList<T> values, int elementBytes,
        SpanAction<byte, T> encode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(values);
        cancellationToken.ThrowIfCancellationRequested();
        if (values.Count == 0)
        {
            return;
        }

        var perChunk = Math.Max(1, ChunkBytes / elementBytes);
        var buffer = new byte[Math.Min(perChunk, values.Count) * elementBytes];
        var index = 0;
        while (index < values.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(perChunk, values.Count - index);
            Fill(buffer, values, index, count, elementBytes, encode);
            await destination.WriteAsync(buffer.AsMemory(0, count * elementBytes), cancellationToken)
                .ConfigureAwait(false);
            index += count;
        }
    }

    /// <summary>Encodes one chunk of consecutive elements into the buffer's leading bytes.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="buffer">The chunk buffer.</param>
    /// <param name="values">Elements in source order.</param>
    /// <param name="start">The first element index of the chunk.</param>
    /// <param name="count">The number of elements in the chunk.</param>
    /// <param name="elementBytes">The fixed encoded size of one element.</param>
    /// <param name="encode">The little-endian element encoder.</param>
    private static void Fill<T>(byte[] buffer, IReadOnlyList<T> values, int start, int count, int elementBytes,
        SpanAction<byte, T> encode)
    {
        for (var offset = 0; offset < count; offset++)
        {
            encode(buffer.AsSpan(offset * elementBytes, elementBytes), values[start + offset]);
        }
    }

    /// <summary>Encodes a two-component vector as two little-endian float32 values.</summary>
    /// <param name="destination">Eight bytes.</param>
    /// <param name="value">The vector.</param>
    private static void EncodeVector2(Span<byte> destination, Vector2 value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(destination, value.X);
        BinaryPrimitives.WriteSingleLittleEndian(destination[4..], value.Y);
    }

    /// <summary>Encodes a three-component vector as three little-endian float32 values.</summary>
    /// <param name="destination">Twelve bytes.</param>
    /// <param name="value">The vector.</param>
    private static void EncodeVector3(Span<byte> destination, Vector3 value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(destination, value.X);
        BinaryPrimitives.WriteSingleLittleEndian(destination[4..], value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(destination[8..], value.Z);
    }

    /// <summary>Encodes a four-component vector as four little-endian float32 values.</summary>
    /// <param name="destination">Sixteen bytes.</param>
    /// <param name="value">The vector.</param>
    private static void EncodeVector4(Span<byte> destination, Vector4 value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(destination, value.X);
        BinaryPrimitives.WriteSingleLittleEndian(destination[4..], value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(destination[8..], value.Z);
        BinaryPrimitives.WriteSingleLittleEndian(destination[12..], value.W);
    }
}
