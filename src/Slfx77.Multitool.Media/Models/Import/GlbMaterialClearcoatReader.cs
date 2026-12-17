// SPDX-License-Identifier: 0BSD

using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Validates authored clearcoat declarations before schema normalization can discard invalid values.</summary>
internal static class GlbMaterialClearcoatReader
{
    /// <summary>The ratified glTF material extension name.</summary>
    internal const string ExtensionName = "KHR_materials_clearcoat";

    /// <summary>Checks finite factors, independent map references and incompatible material declarations.</summary>
    /// <param name="extensions">The owning material's complete extension object.</param>
    /// <exception cref="InvalidDataException">
    ///     The extension shape, factors, texture indices or material combination is
    ///     invalid.
    /// </exception>
    internal static void Validate(JsonElement extensions)
    {
        if (!extensions.TryGetProperty(ExtensionName, out var extension))
        {
            return;
        }

        if (extension.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("KHR_materials_clearcoat must be an object.");
        }

        if (extensions.TryGetProperty("KHR_materials_unlit", out _) ||
            extensions.TryGetProperty("KHR_materials_pbrSpecularGlossiness", out _))
        {
            throw new InvalidDataException(
                "KHR_materials_clearcoat cannot coexist with unlit or specular-glossiness materials.");
        }

        Factor(extension, "clearcoatFactor");
        Factor(extension, "clearcoatRoughnessFactor");
        Texture(extension, "clearcoatTexture", false);
        Texture(extension, "clearcoatRoughnessTexture", false);
        Texture(extension, "clearcoatNormalTexture", true);
    }

    /// <summary>Rejects out-of-range and nonzero underflowing factor values without clamping them.</summary>
    /// <param name="extension">The validated extension object.</param>
    /// <param name="name">The optional normalized scalar property.</param>
    private static void Factor(JsonElement extension, string name)
    {
        if (!extension.TryGetProperty(name, out var value))
        {
            return;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var precise) ||
            !double.IsFinite(precise) || precise is < 0 or > 1 ||
            !value.TryGetSingle(out var rounded) || !float.IsFinite(rounded))
        {
            throw new InvalidDataException($"GLB {name} must be finite and within [0, 1].");
        }

        if (rounded != 0)
        {
            return;
        }

        foreach (var digit in value.GetRawText())
        {
            if (digit is 'e' or 'E')
            {
                break;
            }

            if (digit is >= '1' and <= '9')
            {
                throw new InvalidDataException($"GLB {name} underflows the single-precision material domain.");
            }
        }
    }

    /// <summary>Checks texture-info indices and an independent finite normal scale; transforms use the existing importer.</summary>
    /// <param name="extension">The validated extension object.</param>
    /// <param name="name">The exact optional map field.</param>
    /// <param name="normal">Whether the texture may carry a normal scale.</param>
    private static void Texture(JsonElement extension, string name, bool normal)
    {
        if (!extension.TryGetProperty(name, out var texture))
        {
            return;
        }

        if (texture.ValueKind != JsonValueKind.Object || !texture.TryGetProperty("index", out var index) ||
            index.ValueKind != JsonValueKind.Number || !index.TryGetInt32(out var textureIndex) || textureIndex < 0)
        {
            throw new InvalidDataException($"GLB {name} requires a nonnegative integer texture index.");
        }

        if (texture.TryGetProperty("texCoord", out var coordinate) &&
            (coordinate.ValueKind != JsonValueKind.Number || !coordinate.TryGetInt32(out var uv) || uv < 0))
        {
            throw new InvalidDataException($"GLB {name} texCoord must be a nonnegative integer.");
        }

        if (normal && texture.TryGetProperty("scale", out var scale) &&
            (scale.ValueKind != JsonValueKind.Number || !scale.TryGetSingle(out var strength) ||
             !float.IsFinite(strength)))
        {
            throw new InvalidDataException("GLB clearcoatNormalTexture scale must be finite.");
        }
    }
}
