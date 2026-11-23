using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Reads the dielectric index without coercing invalid values or losing the special zero convention.</summary>
internal static class GlbMaterialIorReader
{
    /// <summary>The exact glTF extension identifier.</summary>
    internal const string ExtensionName = "KHR_materials_ior";

    /// <summary>Retains a finite index at least one, or zero for effective infinity; absent values use 1.5.</summary>
    /// <param name="extensions">The owning material's complete extensions object.</param>
    /// <returns>The source index in the portable single-precision domain.</returns>
    /// <exception cref="InvalidDataException">
    ///     The extension has a wrong shape, an incompatible shading extension or an invalid
    ///     index.
    /// </exception>
    internal static float Read(JsonElement extensions)
    {
        if (!extensions.TryGetProperty(ExtensionName, out var extension))
        {
            return 1.5f;
        }

        if (extension.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("KHR_materials_ior must be an object.");
        }

        if (extensions.TryGetProperty("KHR_materials_unlit", out _) ||
            extensions.TryGetProperty("KHR_materials_pbrSpecularGlossiness", out _))
        {
            throw new InvalidDataException(
                "KHR_materials_ior cannot coexist with unlit or specular-glossiness materials.");
        }

        if (!extension.TryGetProperty("ior", out var value))
        {
            return 1.5f;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var precise) ||
            !double.IsFinite(precise) || (precise != 0 && precise < 1) ||
            !value.TryGetSingle(out var index) || !float.IsFinite(index) ||
            (precise == 0 && !IsZeroLiteral(value)))
        {
            throw new InvalidDataException(
                "GLB ior must be finite and either zero or at least one within the single-precision domain.");
        }

        return index;
    }

    /// <summary>Distinguishes authored zero from an extremely small nonzero number that underflows double precision.</summary>
    /// <param name="value">An already parsed JSON number whose double-precision result is zero.</param>
    /// <returns>Whether every significand digit is zero, independently of sign, decimal point or exponent.</returns>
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
