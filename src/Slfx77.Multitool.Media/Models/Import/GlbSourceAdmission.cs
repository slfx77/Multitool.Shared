using System.Buffers.Binary;
using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Checks self-contained GLB framing, resource access, allocation sizes and unsupported behavior.</summary>
internal static class GlbSourceAdmission
{
    /// <summary>Returns the admitted JSON chunk without allocating another binary payload.</summary>
    internal static ReadOnlyMemory<byte> JsonChunk(ReadOnlyMemory<byte> bytes, SceneGlbImportLimits limits)
    {
        var data = bytes.Span;
        if (data.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(data) != 0x46546c67 ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != 2 ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[8..]) != (uint)data.Length)
        {
            throw new InvalidDataException("Expected a complete glTF 2.0 GLB with an exact declared byte length.");
        }

        var length = BinaryPrimitives.ReadUInt32LittleEndian(data[12..]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(data[16..]) != 0x4e4f534a || length > data.Length - 20 ||
            length > limits.MaximumJsonBytes || (length & 3) != 0)
        {
            throw new InvalidDataException("The GLB JSON chunk is missing, truncated, unaligned or over budget.");
        }

        var offset = checked(20 + (int)length);
        if (offset < data.Length)
        {
            if (data.Length - offset < 8 || BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 4)..]) != 0x004e4942)
            {
                throw new NotSupportedException("Only the standard JSON and BIN GLB chunks are supported.");
            }

            var binaryLength = BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
            if ((binaryLength & 3) != 0 || binaryLength != data.Length - offset - 8)
            {
                throw new InvalidDataException(
                    "The GLB BIN chunk is truncated, unaligned, or followed by additional chunks.");
            }
        }

        return bytes.Slice(20, (int)length);
    }

    /// <summary>Rejects unrepresentable behavior and hostile declared arrays before the schema reader touches buffers.</summary>
    internal static void Validate(JsonElement root, SceneGlbImportLimits limits, CancellationToken cancellationToken)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("GLB JSON must be an object.");
        }

        Walk(root, "$", limits, GlbSourceLocation.Root, cancellationToken);
        var asset = root.GetProperty("asset");
        if (asset.GetProperty("version").GetString() != "2.0" ||
            (asset.TryGetProperty("minVersion", out var minimum) && minimum.GetString() != "2.0"))
        {
            throw new NotSupportedException("Only glTF 2.0 is supported.");
        }

        if (GlbJson.Count(root, "scenes") == 0)
        {
            throw new NotSupportedException("The GLB has no authored scene to present.");
        }

        foreach (var list in new[] { "extensionsUsed", "extensionsRequired" })
        foreach (var extension in GlbJson.Array(root, list))
        {
            RequireExtension(extension.GetString(), "$.");
        }

        long accessorBytes = 0;
        foreach (var accessor in GlbJson.Array(root, "accessors"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = accessor.GetProperty("count").GetInt32();
            if (count <= 0)
            {
                throw new InvalidDataException("GLB accessor counts must be positive.");
            }

            var components = accessor.GetProperty("type").GetString() switch
            {
                "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" or "MAT2" => 4,
                "MAT3" => 9, "MAT4" => 16, _ => throw new InvalidDataException("Unknown GLB accessor shape.")
            };
            accessorBytes = checked(accessorBytes + (long)count * components * sizeof(float));
            if (accessorBytes > limits.MaximumDecodedBytes)
            {
                throw new InvalidDataException("Declared GLB accessors exceed the decoded-payload limit.");
            }
        }

        GlbMeshQuantizationAdmission.Validate(root, cancellationToken);
        long bufferBytes = 0;
        foreach (var buffer in GlbJson.Array(root, "buffers"))
        {
            var length = buffer.GetProperty("byteLength").GetInt64();
            if (length < 0)
            {
                throw new InvalidDataException("GLB buffers cannot have negative lengths.");
            }

            bufferBytes = checked(bufferBytes + length);
            if (bufferBytes > limits.MaximumInputBytes)
            {
                throw new InvalidDataException("GLB buffers exceed the input limit.");
            }

            RequireEmbeddedUri(buffer, false);
        }

        foreach (var image in GlbJson.Array(root, "images"))
        {
            RequireEmbeddedUri(image, true);
        }
    }

    /// <summary>Examines semantic objects without interpreting arbitrary application-owned extras.</summary>
    private static void Walk(JsonElement value, string path, SceneGlbImportLimits limits, GlbSourceLocation location,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (value.ValueKind == JsonValueKind.Array)
        {
            if (value.GetArrayLength() > limits.MaximumCollectionCount)
            {
                throw new InvalidDataException($"GLB collection {path} exceeds its entry limit.");
            }

            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                Walk(item, path + "[" + index++ + "]", limits,
                    location switch
                    {
                        GlbSourceLocation.Materials => GlbSourceLocation.Material,
                        GlbSourceLocation.Nodes => GlbSourceLocation.Node,
                        GlbSourceLocation.Animations => GlbSourceLocation.Animation,
                        GlbSourceLocation.Channels => GlbSourceLocation.Channel,
                        _ => GlbSourceLocation.Other
                    }, cancellationToken);
            }

            return;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in value.EnumerateObject())
        {
            if (!names.Add(member.Name))
            {
                throw new InvalidDataException($"Duplicate GLB member {path}.{member.Name}.");
            }

            if (member.NameEquals("extras"))
            {
                GlbNativeMetadata.ValidatePlacement(member.Value, path, cancellationToken);
                continue;
            }

            if (member.NameEquals("extensions"))
            {
                foreach (var extension in member.Value.EnumerateObject())
                {
                    RequireExtension(extension.Name, path);
                    if (extension.Name == GlbMeshQuantizationAdmission.ExtensionName)
                    {
                        throw new InvalidDataException(
                            "KHR_mesh_quantization is declared in extension lists and has no extension object payload.");
                    }

                    if (extension.Name == "KHR_animation_pointer")
                    {
                        if (location != GlbSourceLocation.AnimationTarget)
                        {
                            throw new NotSupportedException(
                                "KHR_animation_pointer is only represented on animation channel targets.");
                        }

                        if (value.TryGetProperty("node", out _) ||
                            !value.TryGetProperty("path", out var pointerPath) ||
                            pointerPath.ValueKind != JsonValueKind.String || pointerPath.GetString() != "pointer" ||
                            extension.Value.ValueKind != JsonValueKind.Object ||
                            !extension.Value.TryGetProperty("pointer", out var pointer) ||
                            pointer.ValueKind != JsonValueKind.String)
                        {
                            throw new InvalidDataException(
                                "An animation pointer requires path 'pointer', no node, and a string pointer.");
                        }

                        continue;
                    }

                    if (extension.Name == GlbNodeVisibilityReader.ExtensionName)
                    {
                        if (location != GlbSourceLocation.Node)
                        {
                            throw new NotSupportedException("KHR_node_visibility is only represented on nodes.");
                        }

                        GlbNodeVisibilityReader.Read(value);
                        continue;
                    }

                    if (extension.Name == GlbTextureTransformReader.ExtensionName)
                    {
                        if (location != GlbSourceLocation.TextureInfo)
                        {
                            throw new NotSupportedException(
                                "KHR_texture_transform is only represented on material texture-info objects.");
                        }

                        GlbTextureTransformReader.Read(extension.Value);
                        continue;
                    }

                    if (extension.Name == GlbMaterialIorReader.ExtensionName)
                    {
                        if (location != GlbSourceLocation.Material)
                        {
                            throw new NotSupportedException(
                                "KHR_materials_ior is only represented on material objects.");
                        }

                        GlbMaterialIorReader.Read(member.Value);
                        continue;
                    }

                    if (extension.Name == GlbMaterialTransmissionReader.ExtensionName)
                    {
                        if (location != GlbSourceLocation.Material)
                        {
                            throw new NotSupportedException(
                                "KHR_materials_transmission is only represented on material objects.");
                        }

                        GlbMaterialTransmissionReader.Read(member.Value);
                        continue;
                    }

                    if (extension.Name == GlbMaterialClearcoatReader.ExtensionName)
                    {
                        if (location != GlbSourceLocation.Material)
                        {
                            throw new NotSupportedException(
                                "KHR_materials_clearcoat is only represented on material objects.");
                        }

                        GlbMaterialClearcoatReader.Validate(member.Value);
                        continue;
                    }

                    var collection = extension.Name == "MSFT_texture_dds" ? "textures" : "materials";
                    if (!path.StartsWith("$." + collection + "[", StringComparison.Ordinal) ||
                        path.LastIndexOf('.') != 1)
                    {
                        throw new NotSupportedException(
                            $"Extension {extension.Name} is only represented on {collection}.");
                    }

                    if (extension.Name == "KHR_materials_emissive_strength")
                    {
                        ValidateEmissiveStrength(member.Value, extension.Value);
                    }
                }
            }

            Walk(member.Value, path + "." + member.Name, limits, ChildLocation(location, member.Name),
                cancellationToken);
        }
    }

    /// <summary>Recognizes supported texture-info owners by their actual object ancestry.</summary>
    /// <param name="parent">The structural role of the owning object.</param>
    /// <param name="member">The exact property name, never a parsed diagnostic path.</param>
    /// <returns>The child role used when admitting nested texture-transform extensions.</returns>
    private static GlbSourceLocation ChildLocation(GlbSourceLocation parent, string member)
    {
        return (parent, member) switch
        {
            (GlbSourceLocation.Root, "materials") => GlbSourceLocation.Materials,
            (GlbSourceLocation.Root, "nodes") => GlbSourceLocation.Nodes,
            (GlbSourceLocation.Root, "animations") => GlbSourceLocation.Animations,
            (GlbSourceLocation.Animation, "channels") => GlbSourceLocation.Channels,
            (GlbSourceLocation.Channel, "target") => GlbSourceLocation.AnimationTarget,
            (GlbSourceLocation.Material, "pbrMetallicRoughness") => GlbSourceLocation.MetallicRoughness,
            (GlbSourceLocation.Material, "extensions") => GlbSourceLocation.MaterialExtensions,
            (GlbSourceLocation.MaterialExtensions, "KHR_materials_specular") => GlbSourceLocation.Specular,
            (GlbSourceLocation.MaterialExtensions, GlbMaterialTransmissionReader.ExtensionName) => GlbSourceLocation
                .Transmission,
            (GlbSourceLocation.MaterialExtensions, GlbMaterialClearcoatReader.ExtensionName) => GlbSourceLocation
                .Clearcoat,
            (GlbSourceLocation.Material, "normalTexture" or "occlusionTexture" or "emissiveTexture") =>
                GlbSourceLocation.TextureInfo,
            (GlbSourceLocation.MetallicRoughness, "baseColorTexture" or "metallicRoughnessTexture") => GlbSourceLocation
                .TextureInfo,
            (GlbSourceLocation.Specular, "specularTexture" or "specularColorTexture") => GlbSourceLocation.TextureInfo,
            (GlbSourceLocation.Transmission, "transmissionTexture") => GlbSourceLocation.TextureInfo,
            (GlbSourceLocation.Clearcoat, "clearcoatTexture" or "clearcoatRoughnessTexture" or "clearcoatNormalTexture")
                => GlbSourceLocation.TextureInfo,
            _ => GlbSourceLocation.Other
        };
    }

    /// <summary>Rejects every unknown extension, including optional extensions that would otherwise lose behavior.</summary>
    private static void RequireExtension(string? name, string path)
    {
        if (name is not ("KHR_materials_unlit" or "KHR_materials_specular" or "KHR_materials_emissive_strength" or
            "MSFT_texture_dds" or GlbTextureTransformReader.ExtensionName or GlbMaterialIorReader.ExtensionName or
            GlbMaterialTransmissionReader.ExtensionName or GlbMaterialClearcoatReader.ExtensionName
            or "KHR_animation_pointer"
            or GlbNodeVisibilityReader.ExtensionName or
            GlbMeshQuantizationAdmission.ExtensionName))
        {
            throw new NotSupportedException($"GLB extension '{name}' at {path} is not represented by this importer.");
        }
    }

    /// <summary>Checks the extension's nonnegative scalar and its exclusion of unlit materials before schema decoding.</summary>
    /// <param name="extensions">The owning material's complete extension object.</param>
    /// <param name="emissive">The authored strength extension, including an empty object for the default value.</param>
    /// <exception cref="InvalidDataException">The payload is malformed or coexists with the prohibited unlit extension.</exception>
    private static void ValidateEmissiveStrength(JsonElement extensions, JsonElement emissive)
    {
        if (emissive.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("KHR_materials_emissive_strength must be an object.");
        }

        if (extensions.TryGetProperty("KHR_materials_unlit", out _))
        {
            throw new InvalidDataException("KHR_materials_emissive_strength cannot coexist with KHR_materials_unlit.");
        }

        if (GlbJson.Float(emissive, "emissiveStrength", 1) < 0)
        {
            throw new InvalidDataException("GLB emissiveStrength must be finite and nonnegative.");
        }
    }

    /// <summary>Forbids filesystem and network resource resolution while admitting embedded standard data URIs.</summary>
    private static void RequireEmbeddedUri(JsonElement owner, bool image)
    {
        if (!owner.TryGetProperty("uri", out var property))
        {
            return;
        }

        var uri = property.GetString() ?? throw new InvalidDataException("GLB resource URIs cannot be null.");
        var supported = image
            ? uri.StartsWith("data:image/png;base64,", StringComparison.Ordinal) ||
              uri.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal) ||
              uri.StartsWith("data:image/vnd-ms.dds;base64,", StringComparison.Ordinal)
            : uri.StartsWith("data:application/octet-stream;base64,", StringComparison.Ordinal) ||
              uri.StartsWith("data:application/gltf-buffer;base64,", StringComparison.Ordinal);
        if (!supported)
        {
            throw new NotSupportedException(
                "GLB import accepts embedded PNG/JPEG/DDS images and buffers; external resource reads are disabled.");
        }
    }
}
