// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Reads the attribute stream a primitive names as its primary color through
///     <see cref="ScenePrimitive.PrimaryColorAttributeIndex" />.
/// </summary>
/// <remarks>
///     Samples are the stream's normalized source-space values with no transfer function applied: the importer's
///     shading graph applies the declared color space, as it does for legacy vertex colors. Integers follow the glTF and
///     Direct3D normalization (unsigned <c>v / max</c>, signed <c>max(v / max, -1)</c>). Core validation has already
///     limited
///     the stream to a vertex or mapped point domain with three or four Float32 or normalized integer components.
/// </remarks>
internal static class BlendPrimaryColor
{
    /// <summary>The worst relative rounding when a 32- or 64-bit normalized integer becomes float32.</summary>
    public static readonly double Float32Rounding = Math.ScaleB(1, -24);

    /// <summary>The selected stream, or null when the primitive keeps its legacy vertex colors.</summary>
    /// <param name="primitive">The validated primitive.</param>
    /// <returns>The primary color stream, or null.</returns>
    public static SceneAttributeStream? Stream(ScenePrimitive primitive)
    {
        return primitive.PrimaryColorAttributeIndex is { } index ? primitive.Attributes[index] : null;
    }

    /// <summary>The package color encoding: eight-bit streams keep their bytes as BYTE_COLOR; every other stream is float.</summary>
    /// <param name="stream">The primary color stream.</param>
    /// <returns>The encoding named in the primitive manifest.</returns>
    public static SceneColorEncoding Encoding(SceneAttributeStream stream)
    {
        return stream.ComponentType switch
        {
            SceneAttributeComponentType.UInt8 => SceneColorEncoding.UnsignedByteNormalized,
            SceneAttributeComponentType.UInt16 => SceneColorEncoding.UnsignedShortNormalized,
            _ => SceneColorEncoding.FloatingPoint
        };
    }

    /// <summary>Whether float32 recovers every stored value of the component type after normalization.</summary>
    /// <param name="type">The stream's component type.</param>
    /// <returns>True for Float32 and for eight- and sixteen-bit integers.</returns>
    public static bool RoundTrips(SceneAttributeComponentType type)
    {
        return type is SceneAttributeComponentType.Float32
            or SceneAttributeComponentType.UInt8 or SceneAttributeComponentType.Int8
            or SceneAttributeComponentType.UInt16 or SceneAttributeComponentType.Int16;
    }

    /// <summary>One vertex's normalized RGBA sample; a three-component stream reads alpha as one.</summary>
    /// <param name="primitive">The primitive, whose point indices map a point-domain stream to vertices.</param>
    /// <param name="stream">The primary color stream.</param>
    /// <param name="vertex">The vertex index.</param>
    /// <returns>The source-space sample.</returns>
    public static Vector4 Read(ScenePrimitive primitive, SceneAttributeStream stream, int vertex)
    {
        var tuple = stream.Domain == SceneAttributeDomain.Point ? primitive.PointIndices!.Values[vertex] : vertex;
        var bytes = stream.GetTupleBytes(tuple);
        var size = stream.ComponentByteSize;
        var type = stream.ComponentType;
        return new Vector4(Component(bytes, type), Component(bytes[size..], type), Component(bytes[(size * 2)..], type),
            stream.Components == 4 ? Component(bytes[(size * 3)..], type) : 1f);
    }

    /// <summary>Normalizes one little-endian component.</summary>
    /// <param name="bytes">The bytes starting at the component.</param>
    /// <param name="type">The admitted component type.</param>
    /// <returns>The normalized float32 value; signed negatives stay negative.</returns>
    /// <exception cref="InvalidDataException">The type is not an admitted primary color type.</exception>
    private static float Component(ReadOnlySpan<byte> bytes, SceneAttributeComponentType type)
    {
        return type switch
        {
            SceneAttributeComponentType.Float32 => BinaryPrimitives.ReadSingleLittleEndian(bytes),
            SceneAttributeComponentType.UInt8 => bytes[0] / 255f,
            SceneAttributeComponentType.Int8 => (float)Math.Max(unchecked((sbyte)bytes[0]) / 127d, -1),
            SceneAttributeComponentType.UInt16 => BinaryPrimitives.ReadUInt16LittleEndian(bytes) / 65535f,
            SceneAttributeComponentType.Int16 => (float)Math.Max(BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32767d,
                -1),
            SceneAttributeComponentType.UInt32 => (float)(BinaryPrimitives.ReadUInt32LittleEndian(bytes) /
                                                          (double)uint.MaxValue),
            SceneAttributeComponentType.Int32 => (float)Math.Max(
                BinaryPrimitives.ReadInt32LittleEndian(bytes) / (double)int.MaxValue, -1),
            SceneAttributeComponentType.UInt64 => (float)(BinaryPrimitives.ReadUInt64LittleEndian(bytes) /
                                                          (double)ulong.MaxValue),
            SceneAttributeComponentType.Int64 => (float)Math.Max(
                BinaryPrimitives.ReadInt64LittleEndian(bytes) / (double)long.MaxValue, -1),
            _ => throw new InvalidDataException("The primary color component type " + type + " is not admitted.")
        };
    }
}
