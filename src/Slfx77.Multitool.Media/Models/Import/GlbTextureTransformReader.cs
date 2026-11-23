using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Reads complete per-occurrence glTF texture transforms without baking or replacing source UVs.</summary>
internal static class GlbTextureTransformReader
{
    /// <summary>The exact standardized extension identifier shared by placement admission and binding import.</summary>
    internal const string ExtensionName = "KHR_texture_transform";

    /// <summary>Reads an optional transform from one already identified material texture-info object.</summary>
    /// <param name="textureInfo">The source binding retaining its separate outer coordinate index.</param>
    /// <returns>The authored transform, including explicit identity, or null when the extension is absent.</returns>
    internal static SceneTextureTransform? FromTextureInfo(JsonElement textureInfo)
    {
        return textureInfo.TryGetProperty("extensions", out var extensions) &&
               extensions.TryGetProperty(ExtensionName, out var transform)
            ? Read(transform)
            : null;
    }

    /// <summary>Preserves exact finite offset, scale, rotation and optional coordinate override with glTF defaults.</summary>
    /// <param name="transform">The complete extension object, checked before the schema reader can normalize it.</param>
    /// <returns>Typed source values without scale clamping, rotation wrapping or coordinate substitution.</returns>
    /// <exception cref="InvalidDataException">Values have an invalid shape or nonfinite/negative index domain.</exception>
    /// <exception cref="NotSupportedException">An unknown transform member could carry unrepresented behavior.</exception>
    internal static SceneTextureTransform Read(JsonElement transform)
    {
        if (transform.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("KHR_texture_transform must be an object.");
        }

        foreach (var member in transform.EnumerateObject())
        {
            if (member.Name is not ("offset" or "scale" or "rotation" or "texCoord" or "extras" or "extensions"))
            {
                throw new NotSupportedException($"KHR_texture_transform member '{member.Name}' is not represented.");
            }
        }

        int? coordinateOverride =
            transform.TryGetProperty("texCoord", out var coordinate) ? coordinate.GetInt32() : null;
        if (coordinateOverride < 0)
        {
            throw new InvalidDataException("Texture-transform coordinate overrides cannot be negative.");
        }

        return new SceneTextureTransform(Vector(transform, "offset", Vector2.Zero),
            Vector(transform, "scale", Vector2.One),
            GlbJson.Float(transform, "rotation", 0)) { TextureCoordinateOverride = coordinateOverride };
    }

    /// <summary>Reads exactly two finite components, allowing zero and negative authored scales.</summary>
    /// <param name="owner">The admitted extension object.</param>
    /// <param name="name">The offset or scale property.</param>
    /// <param name="fallback">The standard default when the property is absent.</param>
    /// <returns>The exact finite vector.</returns>
    /// <exception cref="InvalidDataException">The vector has a nonarray shape, wrong length or nonfinite component.</exception>
    private static Vector2 Vector(JsonElement owner, string name, Vector2 fallback)
    {
        if (!owner.TryGetProperty(name, out var value))
        {
            return fallback;
        }

        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 2)
        {
            throw new InvalidDataException($"KHR_texture_transform {name} requires exactly two components.");
        }

        return new Vector2(GlbJson.Finite(value[0]), GlbJson.Finite(value[1]));
    }
}
