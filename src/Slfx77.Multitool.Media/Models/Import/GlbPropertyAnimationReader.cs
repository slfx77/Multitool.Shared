// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Imports supported animation pointers as exact material, texture-occurrence and visibility curves.</summary>
internal static class GlbPropertyAnimationReader
{
    internal const string ExtensionName = "KHR_animation_pointer";

    /// <summary>The stable layer order used by imported materials; absent role-specific maps consume no index.</summary>
    internal static IReadOnlyList<SceneTextureLayerRole> TextureRoles { get; } = Array.AsReadOnly(
    [
        SceneTextureLayerRole.BaseColor, SceneTextureLayerRole.Normal, SceneTextureLayerRole.Specular,
        SceneTextureLayerRole.SpecularColor, SceneTextureLayerRole.Glow, SceneTextureLayerRole.Occlusion,
        SceneTextureLayerRole.MetallicRoughness, SceneTextureLayerRole.Transmission,
        SceneTextureLayerRole.Clearcoat, SceneTextureLayerRole.ClearcoatRoughness, SceneTextureLayerRole.ClearcoatNormal
    ]);

    /// <summary>Returns the exact texture-info pointer relative to a material, without merging equal bindings.</summary>
    /// <param name="role">An implemented portable texture role.</param>
    /// <returns>The role-specific JSON path.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The role has no represented glTF texture occurrence.</exception>
    internal static string TexturePath(SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor => "/pbrMetallicRoughness/baseColorTexture",
            SceneTextureLayerRole.Normal => "/normalTexture",
            SceneTextureLayerRole.Specular => "/extensions/KHR_materials_specular/specularTexture",
            SceneTextureLayerRole.SpecularColor => "/extensions/KHR_materials_specular/specularColorTexture",
            SceneTextureLayerRole.Glow => "/emissiveTexture",
            SceneTextureLayerRole.Occlusion => "/occlusionTexture",
            SceneTextureLayerRole.MetallicRoughness => "/pbrMetallicRoughness/metallicRoughnessTexture",
            SceneTextureLayerRole.Transmission => "/extensions/KHR_materials_transmission/transmissionTexture",
            SceneTextureLayerRole.Clearcoat => "/extensions/KHR_materials_clearcoat/clearcoatTexture",
            SceneTextureLayerRole.ClearcoatRoughness => "/extensions/KHR_materials_clearcoat/clearcoatRoughnessTexture",
            SceneTextureLayerRole.ClearcoatNormal => "/extensions/KHR_materials_clearcoat/clearcoatNormalTexture",
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
    }

    /// <summary>Reports a present texture occurrence while rejecting malformed enclosing objects.</summary>
    /// <param name="material">The original material JSON.</param>
    /// <param name="role">The exact role to resolve.</param>
    /// <returns>Whether the role owns a texture-info object; equal image or sampler indices remain distinct roles.</returns>
    /// <exception cref="InvalidDataException">A present part of the texture path is not an object.</exception>
    internal static bool HasTexture(JsonElement material, SceneTextureLayerRole role)
    {
        var current = material;
        foreach (var name in TexturePath(role).Split('/').Skip(1))
        {
            if (current.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("A glTF material texture path requires object members.");
            }

            if (!current.TryGetProperty(name, out current))
            {
                return false;
            }
        }

        if (current.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("A glTF texture-info must be an object.");
        }

        return true;
    }

    /// <summary>Imports one supported pointer, retaining complete cubic values and incoming/outgoing derivatives.</summary>
    /// <param name="target">The original channel target, with no node member.</param>
    /// <param name="output">Its exact output accessor.</param>
    /// <param name="times">Validated input seconds.</param>
    /// <param name="interpolation">The declared sampler interpolation.</param>
    /// <param name="tracks">Receives independent typed components in source channel order.</param>
    /// <param name="context">The import's cancellation and allocation scope.</param>
    /// <exception cref="InvalidDataException">Pointer structure, identity or accessor payload is invalid.</exception>
    /// <exception cref="NotSupportedException">The pointer addresses a property outside this implementation.</exception>
    internal static void Read(JsonElement target, Accessor output, float[] times, SceneInterpolation interpolation,
        List<ScenePropertyTrack> tracks, GlbImportContext context)
    {
        context.Check();
        if (target.TryGetProperty("node", out _) || !target.TryGetProperty("extensions", out var extensions) ||
            extensions.ValueKind != JsonValueKind.Object ||
            !extensions.TryGetProperty(ExtensionName, out var extension) ||
            extension.ValueKind != JsonValueKind.Object || !extension.TryGetProperty("pointer", out var pointerValue) ||
            pointerValue.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException(
                "A pointer channel requires KHR_animation_pointer.pointer and forbids target.node.");
        }

        var pointer = pointerValue.GetString()!;
        if (pointer.Length > 512)
        {
            throw new NotSupportedException("The animation pointer has no represented property path.");
        }

        var parts = pointer.Split('/');
        if (parts.Length < 4 || parts[0].Length != 0 ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
            index < 0 || parts[2] != index.ToString(CultureInfo.InvariantCulture))
        {
            throw new InvalidDataException("Animation pointer indices must be canonical nonnegative decimal integers.");
        }

        var suffix = "/" + string.Join("/", parts, 3, parts.Length - 3);
        var layer = -1;
        ScenePropertyKind kind;
        int width;
        if (parts[1] == "nodes")
        {
            var node = Indexed(context.Root, "nodes", index);
            if (suffix != "/extensions/KHR_node_visibility/visible")
            {
                throw new NotSupportedException($"The node animation pointer '{pointer}' is not represented.");
            }

            RequireEnclosingObjects(node, suffix);
            if (interpolation != SceneInterpolation.Step || output.Encoding != EncodingType.UNSIGNED_BYTE)
            {
                throw new InvalidDataException(
                    "Node visibility requires STEP interpolation and UNSIGNED_BYTE SCALAR output.");
            }

            kind = ScenePropertyKind.NodeVisibility;
            width = 1;
        }
        else if (parts[1] == "materials")
        {
            var material = Indexed(context.Root, "materials", index);
            (kind, width) = suffix switch
            {
                "/pbrMetallicRoughness/baseColorFactor" => (ScenePropertyKind.MaterialBaseColor, 4),
                "/pbrMetallicRoughness/baseColorFactor/3" => (ScenePropertyKind.MaterialAlpha, 1),
                "/emissiveFactor" => (ScenePropertyKind.MaterialEmissiveColor, 3),
                "/extensions/KHR_materials_emissive_strength/emissiveStrength" => (
                    ScenePropertyKind.MaterialEmissiveStrength, 1),
                "/extensions/KHR_materials_specular/specularColorFactor" =>
                    (ScenePropertyKind.MaterialSpecularColor, 3),
                _ => TextureTarget(material, suffix, out layer)
            };
            var definition = suffix.EndsWith("/0", StringComparison.Ordinal) ||
                             suffix.EndsWith("/1", StringComparison.Ordinal) ||
                             suffix.EndsWith("/3", StringComparison.Ordinal)
                ? suffix[..^2]
                : suffix;
            RequireEnclosingObjects(material, definition);
        }
        else
        {
            throw new NotSupportedException($"The animation pointer '{pointer}' is not represented.");
        }

        var multiplier = interpolation == SceneInterpolation.CubicSpline ? 3 : 1;
        var values = GlbAnimationAccessors.Components(output, width, checked(times.Length * multiplier), context);
        ValidateValues(values, width, kind, interpolation, context);
        switch (kind)
        {
            case ScenePropertyKind.MaterialBaseColor:
                Append(kind, index, layer, 0, 3, width, times, values, interpolation, tracks, context);
                Append(ScenePropertyKind.MaterialAlpha, index, layer, 3, 1, width, times, values, interpolation, tracks,
                    context);
                break;
            case ScenePropertyKind.LayerOffsetU when width == 2:
            case ScenePropertyKind.LayerScaleU when width == 2:
                Append(kind, index, layer, 0, 1, width, times, values, interpolation, tracks, context);
                Append(
                    kind == ScenePropertyKind.LayerOffsetU
                        ? ScenePropertyKind.LayerOffsetV
                        : ScenePropertyKind.LayerScaleV,
                    index, layer, 1, 1, width, times, values, interpolation, tracks, context);
                break;
            default:
                Append(kind, index, layer, 0, width, width, times, values, interpolation, tracks, context);
                break;
        }
    }

    /// <summary>Resolves an original JSON array identity, excluding synthesized fallback materials.</summary>
    private static JsonElement Indexed(JsonElement root, string name, int index)
    {
        if (!root.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array ||
            (uint)index >= (uint)array.GetArrayLength() || array[index].ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"The animation pointer references a missing {name} object.");
        }

        return array[index];
    }

    /// <summary>
    ///     Requires every enclosing object, allowing only a final property with its specification-defined default to be
    ///     absent.
    /// </summary>
    private static void RequireEnclosingObjects(JsonElement owner, string suffix)
    {
        var path = suffix.Split('/');
        for (var index = 1; index < path.Length - 1; index++)
        {
            if (owner.ValueKind != JsonValueKind.Object || !owner.TryGetProperty(path[index], out owner) ||
                owner.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException(
                    "An animation pointer targets a property whose enclosing object is absent.");
            }
        }
    }

    /// <summary>Maps a role-specific transform pointer to the exact present-map layer ordinal.</summary>
    private static (ScenePropertyKind Kind, int Width) TextureTarget(JsonElement material, string suffix, out int layer)
    {
        layer = -1;
        var ordinal = 0;
        foreach (var role in TextureRoles)
        {
            var prefix = TexturePath(role) + "/extensions/KHR_texture_transform/";
            if (suffix.StartsWith(prefix, StringComparison.Ordinal))
            {
                if (!HasTexture(material, role))
                {
                    throw new InvalidDataException(
                        "An animated texture transform has no corresponding texture-info occurrence.");
                }

                layer = ordinal;
                return suffix[prefix.Length..] switch
                {
                    "offset" => (ScenePropertyKind.LayerOffsetU, 2),
                    "scale" => (ScenePropertyKind.LayerScaleU, 2),
                    "offset/0" => (ScenePropertyKind.LayerOffsetU, 1),
                    "offset/1" => (ScenePropertyKind.LayerOffsetV, 1),
                    "scale/0" => (ScenePropertyKind.LayerScaleU, 1),
                    "scale/1" => (ScenePropertyKind.LayerScaleV, 1),
                    "rotation" => (ScenePropertyKind.LayerRotation, 1),
                    _ => throw new NotSupportedException($"Texture animation pointer '{suffix}' is not represented.")
                };
            }

            if (HasTexture(material, role))
            {
                ordinal++;
            }
        }

        throw new NotSupportedException($"Material animation pointer '{suffix}' is not represented.");
    }

    /// <summary>Checks key values in their property domain without clamping or applying value bounds to cubic derivatives.</summary>
    private static void ValidateValues(float[] values, int width, ScenePropertyKind kind,
        SceneInterpolation interpolation, GlbImportContext context)
    {
        var bounded = kind is ScenePropertyKind.MaterialBaseColor or ScenePropertyKind.MaterialAlpha
            or ScenePropertyKind.MaterialEmissiveColor;
        var nonnegative = bounded ||
                          kind is ScenePropertyKind.MaterialSpecularColor or ScenePropertyKind.MaterialEmissiveStrength;
        if (!nonnegative)
        {
            return;
        }

        for (var index = 0; index < values.Length; index++)
        {
            context.Check(index);
            if (interpolation == SceneInterpolation.CubicSpline && index / width % 3 != 1)
            {
                continue;
            }

            if (values[index] < 0 || (bounded && values[index] > 1))
            {
                throw new InvalidDataException("A glTF property key lies outside its declared property domain.");
            }
        }
    }

    /// <summary>
    ///     Copies selected vector components for every key and tangent, preserving their original order and
    ///     interpolation.
    /// </summary>
    private static void Append(ScenePropertyKind kind, int index, int layer, int first, int count, int sourceWidth,
        float[] times, float[] values, SceneInterpolation interpolation, List<ScenePropertyTrack> tracks,
        GlbImportContext context)
    {
        var elements = values.Length / sourceWidth;
        context.Budget.Add(checked(elements * (long)count * 8 + times.LongLength * 8 + 128));
        var components = new float[checked(elements * count)];
        for (var element = 0; element < elements; element++)
        {
            context.Check(element);
            for (var component = 0; component < count; component++)
            {
                var value = values[element * sourceWidth + first + component];
                components[element * count + component] =
                    kind == ScenePropertyKind.NodeVisibility ? value == 0 ? 0 : 1 : value;
            }
        }

        context.Check();
        var curve = new SceneCurve(count, times, components, interpolation);
        context.Check();
        tracks.Add(new ScenePropertyTrack(new ScenePropertyTarget(kind, index, layer), curve));
    }
}
