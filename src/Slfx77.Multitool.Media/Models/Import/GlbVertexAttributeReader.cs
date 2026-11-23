// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Restores declared auxiliary vertex streams from their actual accessor bytes without numeric conversion.</summary>
internal static class GlbVertexAttributeReader
{
    /// <summary>Reads only known identity metadata, charging its parser storage before constructing descriptors.</summary>
    /// <param name="primitive">The original primitive JSON, including optional extras.</param>
    /// <param name="context">The borrowed source, cancellation and aggregate allocation budget.</param>
    /// <returns>Bounded declarations in their original array order, or an empty list when none are declared.</returns>
    /// <exception cref="InvalidDataException">Known metadata is malformed or exceeds the admitted budget.</exception>
    internal static IReadOnlyList<SceneGltfVertexAttributeDescriptor> ReadDescriptors(JsonElement primitive,
        GlbImportContext context)
    {
        context.Check();
        if (!primitive.TryGetProperty("extras", out var extras) || extras.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var declared = false;
        var memberIndex = 0;
        foreach (var member in extras.EnumerateObject())
        {
            context.Check(memberIndex++);
            if (member.NameEquals(SceneGltfVertexAttributes.MetadataKey) ||
                (member.NameEquals("glTFExtras") && member.Value.ValueKind == JsonValueKind.Object &&
                 member.Value.TryGetProperty(SceneGltfVertexAttributes.MetadataKey, out _)))
            {
                declared = true;
            }
        }

        if (!declared)
        {
            return [];
        }

        // The initial JSON allowance covers GetRawText's temporary string. This charge covers the additional
        // descriptor strings and both possible direct/wrapped parses before the common parser allocates them.
        context.Budget.Add(checked(8L * extras.GetRawText().Length + 512L));
        if (!SceneGltfVertexAttributes.TryGetMetadata(extras, out var metadata, context.CancellationToken))
        {
            return [];
        }

        if (metadata.ValueKind == JsonValueKind.Object && metadata.TryGetProperty("attributes", out var items) &&
            items.ValueKind == JsonValueKind.Array)
        {
            if (items.GetArrayLength() > context.Limits.MaximumCollectionCount)
            {
                throw new InvalidDataException("Typed vertex attributes exceed the collection limit.");
            }

            context.Budget.Add(checked(items.GetArrayLength() * 512L));
        }

        return SceneGltfVertexAttributes.ReadMetadata(metadata, context.CancellationToken);
    }

    /// <summary>Tests exact generated attribute identity without admitting arbitrary custom semantics.</summary>
    /// <param name="descriptors">Already validated declarations.</param>
    /// <param name="attribute">The actual glTF attribute key.</param>
    /// <returns>Whether that exact key has a descriptor.</returns>
    internal static bool IsDeclared(IReadOnlyList<SceneGltfVertexAttributeDescriptor> descriptors, string attribute)
    {
        foreach (var descriptor in descriptors)
        {
            if (descriptor.Attribute == attribute)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Validates every mapping and full padded source extent before allocating any restored tuple payload.</summary>
    /// <param name="primitive">The validated glTF primitive and borrowed accessors.</param>
    /// <param name="descriptors">Complete ordered identity declarations, whose ordinals are never allocation indices.</param>
    /// <param name="vertexCount">The exact POSITION domain.</param>
    /// <param name="context">Cancellation and aggregate allocation admission.</param>
    /// <returns>Owned vertex streams, retaining every component and original tuple-padding byte.</returns>
    /// <exception cref="InvalidDataException">A descriptor disagrees with an accessor, storage extent or admitted budget.</exception>
    /// <exception cref="OperationCanceledException">The supplied import token is canceled.</exception>
    internal static IReadOnlyList<SceneAttributeStream> Read(MeshPrimitive primitive,
        IReadOnlyList<SceneGltfVertexAttributeDescriptor> descriptors, int vertexCount, GlbImportContext context)
    {
        context.Check();
        if (descriptors.Count == 0)
        {
            return [];
        }

        context.Budget.Add(checked(descriptors.Count * 128L));
        foreach (var descriptor in descriptors)
        {
            context.Check();
            ValidateAccessor(primitive, descriptor, vertexCount);
            var length = checked((long)descriptor.Count * descriptor.SourceByteStride);
            if (descriptor.Count > SceneAttributeStream.DefaultMaximumCount ||
                length > SceneAttributeStream.DefaultMaximumBytes)
            {
                throw new InvalidDataException("Typed vertex attribute storage exceeds its retained-stream limit.");
            }

            context.Budget.Add(checked(length * 2L));
        }

        var result = new SceneAttributeStream[descriptors.Count];
        for (var index = 0; index < result.Length; index++)
        {
            context.Check();
            var descriptor = descriptors[index];
            var accessor = primitive.GetVertexAccessor(descriptor.Attribute)!;
            var source = accessor.SourceBufferView.Content.AsSpan();
            var bytes = new byte[checked(descriptor.Count * descriptor.SourceByteStride)];
            for (var vertex = 0; vertex < descriptor.Count; vertex++)
            {
                context.Check(vertex);
                source.Slice(checked(accessor.ByteOffset + vertex * descriptor.ByteStride), descriptor.SourceByteStride)
                    .CopyTo(bytes.AsSpan(vertex * descriptor.SourceByteStride, descriptor.SourceByteStride));
            }

            context.Check();
            var stream = new SceneAttributeStream(descriptor.Name, descriptor.Semantic, SceneAttributeDomain.Vertex,
                descriptor.ComponentType, descriptor.Components, descriptor.Count, bytes, descriptor.Normalized,
                descriptor.ColorSpace, descriptor.ColorSpaceProvenance, descriptor.ColorSpaceEvidence,
                descriptor.SourceByteStride);
            SceneGltfVertexAttributes.ValidateDescriptor(descriptor, stream, vertexCount, context.CancellationToken);
            result[index] = stream;
        }

        context.Check();
        return result;
    }

    /// <summary>Checks an accessor's actual format and complete last-tuple prefix without allocating or decoding samples.</summary>
    /// <param name="primitive">The actual primitive binding.</param>
    /// <param name="descriptor">The validated version-one declaration.</param>
    /// <param name="vertexCount">The POSITION count every restored stream must match.</param>
    /// <exception cref="InvalidDataException">The binding, shape, normalization, stride, sparse state or extent disagrees.</exception>
    private static void ValidateAccessor(MeshPrimitive primitive, SceneGltfVertexAttributeDescriptor descriptor,
        int vertexCount)
    {
        var accessor = primitive.GetVertexAccessor(descriptor.Attribute) ??
                       throw new InvalidDataException("A declared typed vertex attribute has no accessor.");
        var dimensions = descriptor.Components switch
        {
            1 => DimensionType.SCALAR, 2 => DimensionType.VEC2, 3 => DimensionType.VEC3, 4 => DimensionType.VEC4,
            _ => throw new InvalidDataException("A typed vertex attribute has an invalid vector width.")
        };
        var encoding = descriptor.ComponentType switch
        {
            SceneAttributeComponentType.Int8 => EncodingType.BYTE,
            SceneAttributeComponentType.UInt8 => EncodingType.UNSIGNED_BYTE,
            SceneAttributeComponentType.Int16 => EncodingType.SHORT,
            SceneAttributeComponentType.UInt16 => EncodingType.UNSIGNED_SHORT,
            SceneAttributeComponentType.Float32 => EncodingType.FLOAT,
            _ => throw new InvalidDataException("A typed vertex attribute has an unsupported component encoding.")
        };
        if (descriptor.Count != vertexCount || accessor.Count != vertexCount || accessor.Dimensions != dimensions ||
            accessor.Encoding != encoding || accessor.Normalized != descriptor.Normalized || accessor.IsSparse)
        {
            throw new InvalidDataException("A typed vertex attribute descriptor disagrees with its dense accessor.");
        }

        var view = accessor.SourceBufferView;
        if (view is null || view.IsIndexBuffer)
        {
            throw new InvalidDataException("A typed vertex attribute requires a dense non-index buffer view.");
        }

        var componentBytes = descriptor.ComponentType switch
        {
            SceneAttributeComponentType.Int8 or SceneAttributeComponentType.UInt8 => 1,
            SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16 => 2,
            _ => 4
        };
        var stride = view.ByteStride == 0 ? descriptor.Components * componentBytes : view.ByteStride;
        var content = view.Content;
        var end = checked(accessor.ByteOffset + (vertexCount - 1L) * stride + descriptor.SourceByteStride);
        if (stride != descriptor.ByteStride || accessor.ByteOffset < 0 || (accessor.ByteOffset & 3) != 0 ||
            (content.Offset & 3) != 0 || end > content.Count)
        {
            throw new InvalidDataException(
                "A typed vertex attribute view omits declared stride or tuple-padding bytes.");
        }
    }
}
