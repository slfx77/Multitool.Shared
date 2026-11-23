// SPDX-License-Identifier: 0BSD

using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Admits ordinary glTF transmission before schema normalization can discard malformed declarations.</summary>
internal static class GlbMaterialTransmissionReader
{
    /// <summary>The exact material extension identifier.</summary>
    internal const string ExtensionName = "KHR_materials_transmission";

    /// <summary>Reads a finite transmission factor in [0, 1], retaining zero when the extension or factor is absent.</summary>
    /// <param name="extensions">The complete extension object of the owning material.</param>
    /// <returns>The declared factor in the portable single-precision domain.</returns>
    /// <exception cref="InvalidDataException">
    ///     The extension, factor or texture reference is malformed, or the shading model is
    ///     incompatible.
    /// </exception>
    internal static float Read(JsonElement extensions)
    {
        if (!extensions.TryGetProperty(ExtensionName, out var extension))
        {
            return 0;
        }

        if (extension.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("KHR_materials_transmission must be an object.");
        }

        if (extensions.TryGetProperty("KHR_materials_unlit", out _) ||
            extensions.TryGetProperty("KHR_materials_pbrSpecularGlossiness", out _))
        {
            throw new InvalidDataException(
                "KHR_materials_transmission cannot coexist with unlit or specular-glossiness materials.");
        }

        ValidateTexture(extension);
        if (!extension.TryGetProperty("transmissionFactor", out var value))
        {
            return 0;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var precise) ||
            !double.IsFinite(precise) || precise < 0 || precise > 1 ||
            !value.TryGetSingle(out var factor) || !float.IsFinite(factor) ||
            (factor == 0 && !IsZeroLiteral(value)))
        {
            throw new InvalidDataException(
                "GLB transmissionFactor must be finite and within [0, 1] in the single-precision domain.");
        }

        return factor;
    }

    /// <summary>Checks the texture-info shape and integer domains before resolving its image, sampler and transform.</summary>
    /// <param name="extension">The already admitted transmission object.</param>
    /// <exception cref="InvalidDataException">The texture reference has an invalid shape or index.</exception>
    private static void ValidateTexture(JsonElement extension)
    {
        if (!extension.TryGetProperty("transmissionTexture", out var texture))
        {
            return;
        }

        if (texture.ValueKind != JsonValueKind.Object || !texture.TryGetProperty("index", out var index) ||
            index.ValueKind != JsonValueKind.Number || !index.TryGetInt32(out var textureIndex) || textureIndex < 0)
        {
            throw new InvalidDataException(
                "GLB transmissionTexture requires an object with a nonnegative integer index.");
        }

        if (texture.TryGetProperty("texCoord", out var coordinate) &&
            (coordinate.ValueKind != JsonValueKind.Number || !coordinate.TryGetInt32(out var coordinateIndex) ||
             coordinateIndex < 0))
        {
            throw new InvalidDataException("GLB transmissionTexture texCoord must be a nonnegative integer.");
        }
    }

    /// <summary>Distinguishes authored zero from a nonzero factor that underflows the portable numeric domain.</summary>
    /// <param name="value">An authored JSON number whose single-precision value is zero.</param>
    /// <returns>Whether its significand contains only zero digits.</returns>
    private static bool IsZeroLiteral(JsonElement value)
    {
        foreach (var character in value.GetRawText())
        {
            if (character is 'e' or 'E')
            {
                break;
            }

            if (character is >= '1' and <= '9')
            {
                return false;
            }
        }

        return true;
    }
}
