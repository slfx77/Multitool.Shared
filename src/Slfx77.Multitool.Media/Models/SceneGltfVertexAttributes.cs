// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Preserves supported typed vertex streams as real GLB custom accessors with exact source identity and padding.</summary>
internal static class SceneGltfVertexAttributes
{
    internal const string MetadataKey = "multitoolVertexAttributes";
    private const string Prefix = "_MULTITOOL_ATTRIBUTE_";
    private const int MaximumAttributes = 256;
    private const int MaximumStride = 252;

    /// <summary>Checks representation only; names, color declarations and semantic labels select no shader or conversion.</summary>
    /// <param name="stream">The immutable source stream.</param>
    /// <param name="vertexCount">The exact primitive vertex domain.</param>
    /// <returns>
    ///     Whether original tuples fit one finite scalar/vector custom-accessor representation without converting its
    ///     source storage.
    /// </returns>
    internal static bool CanEncode(SceneAttributeStream stream, int vertexCount)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return stream.Domain == SceneAttributeDomain.Vertex && stream.Count == vertexCount &&
               stream.Components is >= 1 and <= 4 &&
               stream.ComponentType is SceneAttributeComponentType.Int8 or SceneAttributeComponentType.UInt8 or
                   SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16
                   or SceneAttributeComponentType.Float32 &&
               stream.ByteStride <= MaximumStride;
    }

    /// <summary>
    ///     Validates complete direct-builder attributes without relaxing any unrelated source geometry or primary-color
    ///     policy.
    /// </summary>
    /// <param name="primitive">The strict ordinary primitive and its auxiliary vertex streams.</param>
    /// <param name="token">Cancels stream and metadata checks.</param>
    /// <exception cref="NotSupportedException">A source channel has no exact supported custom-accessor representation.</exception>
    /// <exception cref="InvalidDataException">A retained descriptor disagrees with its actual immutable stream.</exception>
    internal static void Validate(ScenePrimitive primitive, CancellationToken token)
    {
        _ = Describe(primitive, token);
    }

    /// <summary>Validates retained source identity without creating derived payload storage or changing admission.</summary>
    /// <param name="primitive">The complete source with optional known identity metadata.</param>
    /// <param name="token">Cancellation through metadata and finite-value checks.</param>
    /// <exception cref="InvalidDataException">Known identity is inconsistent with actual immutable streams.</exception>
    internal static void ValidateIdentity(ScenePrimitive primitive, CancellationToken token)
    {
        _ = Previous(primitive, token);
        ValidateBudget(primitive, true, token);
    }

    /// <summary>Writes real custom accessors with four-byte row alignment while retaining every original tuple padding byte.</summary>
    /// <param name="model">The graph owning the new buffers.</param>
    /// <param name="output">The exact original output primitive.</param>
    /// <param name="primitive">The immutable ordinary source with its complete supported auxiliary streams.</param>
    /// <param name="token">Cancels metadata, allocation admission and row copying.</param>
    /// <exception cref="InvalidDataException">Source identity is inconsistent or collides with an existing accessor.</exception>
    /// <exception cref="NotSupportedException">A source channel is not directly representable.</exception>
    internal static void Write(ModelRoot model, MeshPrimitive output, ScenePrimitive primitive, CancellationToken token)
    {
        var descriptors = Describe(primitive, token);
        for (var index = 0; index < descriptors.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var descriptor = descriptors[index];
            if (output.VertexAccessors.ContainsKey(descriptor.Attribute))
            {
                throw new InvalidDataException(
                    "A generated source attribute collides with an existing vertex accessor.");
            }

            var source = primitive.Attributes[index];
            var bytes = new byte[checked(descriptor.Count * descriptor.ByteStride)];
            for (var vertex = 0; vertex < descriptor.Count; vertex++)
            {
                if ((vertex & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                source.CopyContentTo(vertex * descriptor.SourceByteStride,
                    bytes.AsSpan(vertex * descriptor.ByteStride, descriptor.SourceByteStride));
            }

            var view = model.UseBufferView(bytes, byteStride: descriptor.ByteStride, target: BufferMode.ARRAY_BUFFER);
            var accessor = model.CreateAccessor();
            // SetVertexData requires the logical tuple size to be a multiple of four;
            // the explicit aligned buffer stride supplies that GPU alignment for smaller tuples.
            accessor.SetData(view, 0, descriptor.Count,
                new AttributeFormat(Dimensions(descriptor.Components), Encoding(descriptor.ComponentType),
                    descriptor.Normalized));
            output.SetVertexAccessor(descriptor.Attribute, accessor);
        }

        if (descriptors.Count != 0)
        {
            var extras = output.Extras as JsonObject ?? new JsonObject();
            extras[MetadataKey] = Metadata(descriptors);
            output.Extras = extras;
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Retains representable non-primary streams by immutable reference and seeds original ordinals before filtering.</summary>
    /// <param name="source">The original structurally validated primitive.</param>
    /// <param name="extrasJson">Only the validated attribute descriptor, or null when no stream remains.</param>
    /// <param name="token">Cancels source checks and descriptor preparation.</param>
    /// <returns>
    ///     Original immutable streams in original order, excluding explicit primary colors and unsupported source
    ///     domains.
    /// </returns>
    /// <exception cref="InvalidDataException">A retained wire identity conflicts with the actual source streams.</exception>
    internal static IReadOnlyList<SceneAttributeStream> Prepare(ScenePrimitive source, out string? extrasJson,
        CancellationToken token)
    {
        var previous = Previous(source, token);
        ValidateBudget(source, true, token);
        if (source.Attributes.Count > MaximumAttributes)
        {
            throw new InvalidDataException("Too many typed vertex attributes.");
        }

        var streams = new List<SceneAttributeStream>();
        var descriptors = new List<SceneGltfVertexAttributeDescriptor>();
        for (var index = 0; index < source.Attributes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var stream = source.Attributes[index];
            if (source.PrimaryColorAttributeIndex == index || !CanEncode(stream, source.Vertices.Count))
            {
                continue;
            }

            stream.ValidateFiniteValues(token);
            descriptors.Add(Descriptor(stream, descriptors.Count, previous?[index].Ordinal ?? index));
            streams.Add(stream);
        }

        extrasJson = descriptors.Count == 0
            ? null
            : SceneJson.Serialize(new JsonObject { [MetadataKey] = Metadata(descriptors) });
        return streams.AsReadOnly();
    }

    /// <summary>Distinguishes retained validated attribute declarations from still-unmapped arbitrary primitive extras.</summary>
    /// <param name="extrasJson">Original optional object-shaped metadata.</param>
    /// <param name="token">Cancellation before parsing.</param>
    /// <returns>False only for an object containing the known attribute descriptor alone.</returns>
    internal static bool HasUnmappedExtras(string? extrasJson, CancellationToken token)
    {
        if (extrasJson is null)
        {
            return false;
        }

        token.ThrowIfCancellationRequested();
        using var json = JsonDocument.Parse(extrasJson);
        return !json.RootElement.TryGetProperty(MetadataKey, out _) || json.RootElement.EnumerateObject().Count() != 1;
    }

    /// <summary>Reads a direct descriptor or the existing importer envelope without interpreting arbitrary source metadata.</summary>
    /// <param name="extras">An object-shaped primitive metadata value.</param>
    /// <param name="metadata">The borrowed descriptor when present.</param>
    /// <param name="token">Cancels map enumeration and descriptor conflict checks.</param>
    /// <returns>Whether a known descriptor key is present.</returns>
    /// <exception cref="InvalidDataException">Direct and wrapped declarations conflict.</exception>
    internal static bool TryGetMetadata(JsonElement extras, out JsonElement metadata, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        metadata = default;
        if (extras.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var direct = TryUniqueProperty(extras, MetadataKey, out var first, token);
        var wrapped = TryUniqueProperty(extras, "glTFExtras", out var envelope, token) &&
                      envelope.ValueKind == JsonValueKind.Object &&
                      TryUniqueProperty(envelope, MetadataKey, out metadata, token);
        if (direct && wrapped && !ReadMetadata(first, token).SequenceEqual(ReadMetadata(metadata, token)))
        {
            throw new InvalidDataException("Direct and wrapped vertex attribute descriptors disagree.");
        }

        if (direct)
        {
            metadata = first;
        }

        return direct || wrapped;
    }

    /// <summary>Reads bounded version-one descriptors with canonical output keys and independent unique source ordinals.</summary>
    /// <param name="metadata">The exact metadata-key object, not the containing primitive extras.</param>
    /// <param name="token">Cancels every descriptor before allocating or accepting it.</param>
    /// <returns>Owned declarations in their exact array order; ordinal holes and nonmonotonic order remain intact.</returns>
    /// <exception cref="InvalidDataException">The version, descriptor shape, identity or exact storage is invalid.</exception>
    internal static IReadOnlyList<SceneGltfVertexAttributeDescriptor> ReadMetadata(JsonElement metadata,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ValidateObject(metadata, ["version", "attributes"]);
        if (Integer(metadata, "version") != 1)
        {
            throw new InvalidDataException("Unsupported typed vertex attribute descriptor version.");
        }

        var attributes = Required(metadata, "attributes", JsonValueKind.Array);
        if (attributes.GetArrayLength() > MaximumAttributes)
        {
            throw new InvalidDataException("Too many typed vertex attributes.");
        }

        var result = new List<SceneGltfVertexAttributeDescriptor>(attributes.GetArrayLength());
        var ordinals = new HashSet<int>();
        long bytes = 0;
        foreach (var item in attributes.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            ValidateObject(item, [
                "attribute", "ordinal", "name", "semantic", "componentType", "components", "count",
                "normalized", "sourceByteStride", "byteStride", "colorSpace", "colorSpaceProvenance",
                "colorSpaceEvidence"
            ]);
            var evidence = Required(item, "colorSpaceEvidence");
            if (evidence.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            {
                throw new InvalidDataException("Attribute color evidence must be a string or null.");
            }

            var descriptor = new SceneGltfVertexAttributeDescriptor(Text(item, "attribute"), Integer(item, "ordinal"),
                Text(item, "name"), Text(item, "semantic"),
                EnumValue<SceneAttributeComponentType>(item, "componentType"),
                Integer(item, "components"), Integer(item, "count"), Required(item, "normalized").ValueKind switch
                {
                    JsonValueKind.True => true, JsonValueKind.False => false,
                    _ => throw new InvalidDataException("Attribute normalization must be Boolean.")
                }, Integer(item, "sourceByteStride"), Integer(item, "byteStride"),
                EnumValue<SceneColorSpace>(item, "colorSpace"),
                EnumValue<SceneValueProvenance>(item, "colorSpaceProvenance"), evidence.GetString());
            if (descriptor.Attribute != AttributeName(result.Count) || descriptor.Ordinal < 0 ||
                !ordinals.Add(descriptor.Ordinal))
            {
                throw new InvalidDataException("Typed vertex attribute names or source ordinals are invalid.");
            }

            ValidateShape(descriptor);
            bytes = AddStorageBytes(bytes, descriptor.Count, descriptor.ByteStride);
            result.Add(descriptor);
        }

        return result.AsReadOnly();
    }

    /// <summary>
    ///     Checks a known declaration against its complete immutable stream before encoding or accepting imported
    ///     identity.
    /// </summary>
    /// <param name="descriptor">The validated wire declaration.</param>
    /// <param name="stream">The actual owned source bytes and declarations.</param>
    /// <param name="vertexCount">The exact complete primitive vertex domain.</param>
    /// <param name="token">Cancels finite-component checks.</param>
    /// <exception cref="InvalidDataException">Any identity, storage or color declaration differs from the actual stream.</exception>
    internal static void ValidateDescriptor(SceneGltfVertexAttributeDescriptor descriptor, SceneAttributeStream stream,
        int vertexCount, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ValidateShape(descriptor);
        if (!CanEncode(stream, vertexCount) || descriptor.Name != stream.Name ||
            descriptor.Semantic != stream.Semantic ||
            descriptor.ComponentType != stream.ComponentType || descriptor.Components != stream.Components ||
            descriptor.Count != stream.Count ||
            descriptor.Normalized != stream.Normalized || descriptor.SourceByteStride != stream.ByteStride ||
            descriptor.ByteStride != AlignedStride(stream.ByteStride) ||
            descriptor.ColorSpace != stream.ColorSpace ||
            descriptor.ColorSpaceProvenance != stream.ColorSpaceProvenance ||
            descriptor.ColorSpaceEvidence != stream.ColorSpaceEvidence)
        {
            throw new InvalidDataException("A typed vertex attribute descriptor does not match its source stream.");
        }

        stream.ValidateFiniteValues(token);
    }

    /// <summary>Validates or creates exact descriptors for a complete direct-builder primitive without discarding channels.</summary>
    /// <param name="primitive">The complete ordinary primitive.</param>
    /// <param name="token">Cancels all source checks.</param>
    /// <returns>Descriptors matching every stream in the same order.</returns>
    private static ReadOnlyCollection<SceneGltfVertexAttributeDescriptor> Describe(ScenePrimitive primitive,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var previous = Previous(primitive, token);
        ValidateBudget(primitive, false, token);
        if (primitive.Attributes.Count > MaximumAttributes)
        {
            throw new InvalidDataException("Too many typed vertex attributes.");
        }

        var descriptors = new List<SceneGltfVertexAttributeDescriptor>(primitive.Attributes.Count);
        for (var index = 0; index < primitive.Attributes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var stream = primitive.Attributes[index];
            if (!CanEncode(stream, primitive.Vertices.Count))
            {
                throw new NotSupportedException(
                    "The source attribute requires explicit lowering before a typed GLB vertex accessor can preserve it.");
            }

            stream.ValidateFiniteValues(token);
            descriptors.Add(Descriptor(stream, index, previous?[index].Ordinal ?? index));
        }

        return descriptors.AsReadOnly();
    }

    /// <summary>Consumes only existing known-version identity after matching every declaration to actual source streams.</summary>
    /// <param name="primitive">The source whose optional metadata may retain earlier ordinal identities.</param>
    /// <param name="token">Cancellation while validating identity.</param>
    /// <returns>The complete previous declaration list or null when no known key exists.</returns>
    private static IReadOnlyList<SceneGltfVertexAttributeDescriptor>? Previous(ScenePrimitive primitive,
        CancellationToken token)
    {
        if (primitive.ExtrasJson is null)
        {
            return null;
        }

        token.ThrowIfCancellationRequested();
        using var json = JsonDocument.Parse(primitive.ExtrasJson);
        if (!TryGetMetadata(json.RootElement, out var metadata, token))
        {
            return null;
        }

        var descriptors = ReadMetadata(metadata, token);
        if (descriptors.Count != primitive.Attributes.Count)
        {
            throw new InvalidDataException(
                "Typed vertex attribute declarations must match the complete retained stream list.");
        }

        for (var index = 0; index < descriptors.Count; index++)
        {
            ValidateDescriptor(descriptors[index], primitive.Attributes[index], primitive.Vertices.Count, token);
        }

        return descriptors;
    }

    /// <summary>Creates one source-bound descriptor with an output-order key and independent original source identity.</summary>
    /// <param name="stream">The already admitted immutable stream.</param>
    /// <param name="outputIndex">The exact remaining output order.</param>
    /// <param name="ordinal">The original source identity retained through filtering.</param>
    /// <returns>The exact declaration without payload bytes.</returns>
    private static SceneGltfVertexAttributeDescriptor Descriptor(SceneAttributeStream stream, int outputIndex,
        int ordinal)
    {
        return new SceneGltfVertexAttributeDescriptor(AttributeName(outputIndex), ordinal, stream.Name, stream.Semantic,
            stream.ComponentType,
            stream.Components, stream.Count,
            stream.Normalized, stream.ByteStride, AlignedStride(stream.ByteStride), stream.ColorSpace,
            stream.ColorSpaceProvenance, stream.ColorSpaceEvidence);
    }

    /// <summary>Creates the versioned descriptor object without copying binary source data into JSON.</summary>
    /// <param name="descriptors">Validated declarations in exact retained order.</param>
    /// <returns>The independently owned metadata object.</returns>
    private static JsonObject Metadata(IReadOnlyList<SceneGltfVertexAttributeDescriptor> descriptors)
    {
        var attributes = new JsonArray();
        foreach (var descriptor in descriptors)
        {
            attributes.Add((JsonNode)new JsonObject
            {
                ["attribute"] = descriptor.Attribute, ["ordinal"] = descriptor.Ordinal, ["name"] = descriptor.Name,
                ["semantic"] = descriptor.Semantic, ["componentType"] = descriptor.ComponentType.ToString(),
                ["components"] = descriptor.Components, ["count"] = descriptor.Count,
                ["normalized"] = descriptor.Normalized,
                ["sourceByteStride"] = descriptor.SourceByteStride, ["byteStride"] = descriptor.ByteStride,
                ["colorSpace"] = descriptor.ColorSpace.ToString(),
                ["colorSpaceProvenance"] = descriptor.ColorSpaceProvenance.ToString(),
                ["colorSpaceEvidence"] = descriptor.ColorSpaceEvidence
            });
        }

        return new JsonObject { ["version"] = 1, ["attributes"] = attributes };
    }

    /// <summary>Admits the aggregate aligned output before any proportional graph buffers are created.</summary>
    /// <param name="primitive">The exact complete source domain.</param>
    /// <param name="lowering">Whether explicit primary and unrepresentable channels are separately handled by lowering.</param>
    /// <param name="token">Cancels every source-channel budget contribution.</param>
    /// <exception cref="InvalidDataException">Supported output storage exceeds the existing per-primitive attribute budget.</exception>
    private static void ValidateBudget(ScenePrimitive primitive, bool lowering, CancellationToken token)
    {
        long bytes = 0;
        for (var index = 0; index < primitive.Attributes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var stream = primitive.Attributes[index];
            if ((lowering && primitive.PrimaryColorAttributeIndex == index) ||
                !CanEncode(stream, primitive.Vertices.Count))
            {
                continue;
            }

            bytes = AddStorageBytes(bytes, stream.Count, AlignedStride(stream.ByteStride));
        }
    }

    /// <summary>Charges exact aligned storage under the existing 512 MiB primitive budget without allocating payloads.</summary>
    /// <param name="bytes">Previously admitted nonnegative bytes.</param>
    /// <param name="count">The nonnegative tuple count.</param>
    /// <param name="stride">The positive aligned output stride.</param>
    /// <returns>The bounded aggregate total.</returns>
    /// <exception cref="InvalidDataException">The checked total or contribution exceeds the primitive budget.</exception>
    internal static long AddStorageBytes(long bytes, int count, int stride)
    {
        if (bytes < 0 || count < 0 || stride <= 0 || bytes > SceneAttributeStream.DefaultMaximumBytes)
        {
            throw new InvalidDataException("Invalid typed vertex attribute storage budget contribution.");
        }

        var total = bytes + (long)count * stride;
        if (total > SceneAttributeStream.DefaultMaximumBytes)
        {
            throw new InvalidDataException("Aligned typed vertex attribute storage exceeds the primitive byte budget.");
        }

        return total;
    }

    /// <summary>Rejects unsupported descriptor storage before proportional buffer allocation.</summary>
    /// <param name="descriptor">The wire or generated declaration.</param>
    /// <exception cref="InvalidDataException">The representation or declared budget is invalid.</exception>
    private static void ValidateShape(SceneGltfVertexAttributeDescriptor descriptor)
    {
        var size = descriptor.ComponentType switch
        {
            SceneAttributeComponentType.Int8 or SceneAttributeComponentType.UInt8 => 1,
            SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16 => 2,
            SceneAttributeComponentType.Float32 => 4,
            _ => throw new InvalidDataException("Unsupported typed GLB vertex attribute component type.")
        };
        if (string.IsNullOrWhiteSpace(descriptor.Name) || string.IsNullOrWhiteSpace(descriptor.Semantic) ||
            descriptor.Ordinal < 0 ||
            descriptor.Components is < 1 or > 4 || descriptor.Count < 0 ||
            descriptor.Count > SceneAttributeStream.DefaultMaximumCount ||
            descriptor.SourceByteStride < size * descriptor.Components || descriptor.SourceByteStride > MaximumStride ||
            descriptor.ByteStride != AlignedStride(descriptor.SourceByteStride) ||
            descriptor.ByteStride > MaximumStride ||
            (long)descriptor.Count * descriptor.ByteStride > SceneAttributeStream.DefaultMaximumBytes ||
            (descriptor.Normalized && descriptor.ComponentType == SceneAttributeComponentType.Float32) ||
            !Enum.IsDefined(descriptor.ColorSpace) || !Enum.IsDefined(descriptor.ColorSpaceProvenance))
        {
            throw new InvalidDataException("Invalid typed vertex attribute storage declaration.");
        }
    }

    /// <summary>Rejects repeated or unknown fields in the closed known-version descriptor schema.</summary>
    /// <param name="owner">The exact descriptor object.</param>
    /// <param name="allowed">The bounded permitted member names.</param>
    /// <exception cref="InvalidDataException">The value is not an object, or a member is repeated or unknown.</exception>
    private static void ValidateObject(JsonElement owner, string[] allowed)
    {
        if (owner.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("A typed vertex attribute declaration must be an object.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in owner.EnumerateObject())
        {
            if (seen.Add(member.Name) && allowed.Contains(member.Name, StringComparer.Ordinal))
            {
                continue;
            }

            throw new InvalidDataException("Duplicate or unknown typed vertex attribute field: " + member.Name);
        }
    }

    /// <summary>Finds one selected map field without allowing JSON last-member precedence to hide conflicts.</summary>
    /// <param name="owner">An arbitrary source metadata object.</param>
    /// <param name="name">The selected exact member name.</param>
    /// <param name="value">The borrowed unique value when found.</param>
    /// <param name="token">Cancels arbitrary metadata traversal.</param>
    /// <returns>Whether the member is present.</returns>
    /// <exception cref="InvalidDataException">The selected member occurs more than once.</exception>
    private static bool TryUniqueProperty(JsonElement owner, string name, out JsonElement value,
        CancellationToken token)
    {
        value = default;
        var found = false;
        foreach (var member in owner.EnumerateObject())
        {
            token.ThrowIfCancellationRequested();
            if (!member.NameEquals(name))
            {
                continue;
            }

            if (found)
            {
                throw new InvalidDataException("Duplicate typed vertex attribute metadata map: " + name);
            }

            value = member.Value;
            found = true;
        }

        return found;
    }

    /// <summary>Reads one required metadata property without coercion or inferred defaults.</summary>
    /// <param name="owner">The containing object.</param>
    /// <param name="name">The exact required field.</param>
    /// <param name="kind">An optional exact JSON kind.</param>
    /// <returns>The borrowed source value.</returns>
    private static JsonElement Required(JsonElement owner, string name, JsonValueKind? kind = null)
    {
        if (owner.ValueKind != JsonValueKind.Object || !owner.TryGetProperty(name, out var value) ||
            (kind is { } expected && value.ValueKind != expected))
        {
            throw new InvalidDataException("Invalid typed vertex attribute metadata field: " + name);
        }

        return value;
    }

    /// <summary>Reads an exact nonblank source string.</summary>
    /// <param name="owner">The containing descriptor.</param>
    /// <param name="name">The required string field.</param>
    /// <returns>The unchanged source string.</returns>
    private static string Text(JsonElement owner, string name)
    {
        var value = Required(owner, name, JsonValueKind.String).GetString();
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidDataException("An attribute identity cannot be blank.")
            : value;
    }

    /// <summary>Reads an exact Int32 metadata value without floating-point or string coercion.</summary>
    /// <param name="owner">The containing descriptor.</param>
    /// <param name="name">The required numeric field.</param>
    /// <returns>The exact source integer.</returns>
    private static int Integer(JsonElement owner, string name)
    {
        var value = Required(owner, name, JsonValueKind.Number);
        return value.TryGetInt32(out var result)
            ? result
            : throw new InvalidDataException("An attribute integer is outside its exact Int32 domain.");
    }

    /// <summary>Reads one exact named enum without accepting numeric strings, unknown values or case-folded identities.</summary>
    /// <typeparam name="T">The declared metadata enum.</typeparam>
    /// <param name="owner">The containing descriptor.</param>
    /// <param name="name">The required field.</param>
    /// <returns>The exact named enum value.</returns>
    private static T EnumValue<T>(JsonElement owner, string name) where T : struct, Enum
    {
        var value = Text(owner, name);
        return Enum.TryParse<T>(value, out var result) && Enum.IsDefined(result) && result.ToString() == value
            ? result
            : throw new InvalidDataException("Invalid attribute enum value: " + name);
    }

    /// <summary>Generates a reserved custom semantic from output order without using source names as machine identifiers.</summary>
    /// <param name="index">The nonnegative output stream ordinal.</param>
    /// <returns>The canonical custom-accessor semantic.</returns>
    private static string AttributeName(int index)
    {
        return Prefix + index.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Rounds a positive source tuple stride to glTF's four-byte vertex alignment.</summary>
    /// <param name="sourceStride">The bounded original tuple extent.</param>
    /// <returns>The complete aligned row stride.</returns>
    private static int AlignedStride(int sourceStride)
    {
        return checked((sourceStride + 3) & ~3);
    }

    /// <summary>Maps supported source encodings exactly, without converting component values.</summary>
    /// <param name="type">The admitted source scalar encoding.</param>
    /// <returns>The identical GLB component encoding.</returns>
    private static EncodingType Encoding(SceneAttributeComponentType type)
    {
        return type switch
        {
            SceneAttributeComponentType.Int8 => EncodingType.BYTE,
            SceneAttributeComponentType.UInt8 => EncodingType.UNSIGNED_BYTE,
            SceneAttributeComponentType.Int16 => EncodingType.SHORT,
            SceneAttributeComponentType.UInt16 => EncodingType.UNSIGNED_SHORT,
            SceneAttributeComponentType.Float32 => EncodingType.FLOAT,
            _ => throw new NotSupportedException("Unsupported typed GLB vertex attribute component type.")
        };
    }

    /// <summary>Maps scalar and vector tuple shapes without interpreting their semantics.</summary>
    /// <param name="components">The admitted source component count.</param>
    /// <returns>The exact GLB accessor shape.</returns>
    private static DimensionType Dimensions(int components)
    {
        return components switch
        {
            1 => DimensionType.SCALAR, 2 => DimensionType.VEC2, 3 => DimensionType.VEC3, 4 => DimensionType.VEC4,
            _ => throw new NotSupportedException("Unsupported typed GLB vertex attribute tuple size.")
        };
    }
}
