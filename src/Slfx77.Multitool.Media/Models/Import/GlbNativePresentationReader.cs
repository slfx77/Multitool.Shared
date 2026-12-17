using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Restores the exact version-one node and material presentation policies emitted by the shared exporter.</summary>
internal static class GlbNativePresentationReader
{
    /// <summary>Restores authored sky, billboard and flipbook metadata without modifying placement transforms.</summary>
    internal static SceneNodePresentation? ReadNode(JsonElement node, GlbImportContext context)
    {
        context.Check();
        if (!GlbNativeMetadata.TryRead(node, "multitoolNodePresentation", context, out var presentation))
        {
            return null;
        }

        RequireFields(presentation, "version", "isSky", "billboard", "flipbook");
        var sky = Boolean(presentation, "isSky");
        var billboard = String(presentation, "billboard") switch
        {
            "none" => SceneBillboardMode.None,
            "axial-y" => SceneBillboardMode.AxialY,
            "camera-plane" => SceneBillboardMode.CameraPlane,
            var mode => throw new NotSupportedException($"Unsupported native GLB billboard policy '{mode}'.")
        };
        SceneFlipbookFrame? frame = null;
        if (presentation.TryGetProperty("flipbook", out var flipbook))
        {
            if (flipbook.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Native GLB flipbook metadata must be an object.");
            }

            RequireFields(flipbook, "groupIdentity", "frameIndex", "frameCount", "periodSeconds");
            var groupValue = Required(flipbook, "groupIdentity", JsonValueKind.String);
            context.Budget.Add(checked(4L * groupValue.GetRawText().Length + 64));
            var group = groupValue.GetString()!;
            var index = Integer(flipbook, "frameIndex");
            var count = Integer(flipbook, "frameCount");
            var periodValue = Required(flipbook, "periodSeconds", JsonValueKind.Number);
            if (string.IsNullOrWhiteSpace(group) || count <= 0 || (uint)index >= (uint)count ||
                !periodValue.TryGetDouble(out var period) || !double.IsFinite(period) || period <= 0)
            {
                throw new InvalidDataException(
                    "Native GLB flipbook requires a nonblank group, valid frame domain and finite positive period.");
            }

            frame = new SceneFlipbookFrame(group, index, count, period);
        }

        context.Budget.Add(32);
        return new SceneNodePresentation(sky, billboard, frame);
    }

    /// <summary>
    ///     Restores supported additive or subtractive blending while retaining every independently decoded standard
    ///     material channel.
    /// </summary>
    internal static SceneMaterial ReadMaterial(JsonElement material, SceneMaterial standard, GlbImportContext context)
    {
        context.Check();
        if (!GlbNativeMetadata.TryRead(material, "multitoolMaterialPresentation", context, out var presentation))
        {
            return standard;
        }

        RequireFields(presentation, "version", "alphaMode", "sourceColorFactor", "destinationColorFactor",
            "colorOperation", "sourceAlphaFactor", "destinationAlphaFactor", "alphaOperation", "depthTest",
            "depthWrite", "renderPass", "interchangeFallback");
        var mode = String(presentation, "alphaMode") switch
        {
            "additive" => SceneAlphaMode.Additive,
            "subtractive" => SceneAlphaMode.Subtractive,
            var value => throw new NotSupportedException(
                $"Native GLB presentation policy 'alphaMode={value}' is not supported.")
        };
        var subtractive = mode == SceneAlphaMode.Subtractive;
        var label = subtractive ? "subtractive" : "additive";
        RequirePolicy(presentation, "sourceColorFactor", "source-alpha");
        RequirePolicy(presentation, "destinationColorFactor", "one");
        RequirePolicy(presentation, "colorOperation", subtractive ? "reverse-subtract" : "add");
        RequirePolicy(presentation, "sourceAlphaFactor", subtractive ? "zero" : "one");
        RequirePolicy(presentation, "destinationAlphaFactor", "one");
        RequirePolicy(presentation, "alphaOperation", "add");
        var depthTest = Boolean(presentation, "depthTest");
        var depthWrite = Boolean(presentation, "depthWrite");
        if (!depthTest || depthWrite)
        {
            throw new NotSupportedException(
                $"Native GLB {label} presentation requires depth testing and disabled depth writes.");
        }

        RequirePolicy(presentation, "renderPass", "after-transparency");
        RequirePolicy(presentation, "interchangeFallback", "BLEND");
        if (standard.AlphaMode != SceneAlphaMode.Blend)
        {
            throw new InvalidDataException(
                $"Native GLB {label} presentation requires its declared standard BLEND fallback.");
        }

        context.Budget.Add(checked(256L + 4L * (standard.ExtrasJson?.Length ?? 0)));
        return new SceneMaterial(standard.Name, standard.BaseColor, standard.Texture, mode,
            standard.AlphaCutoff, standard.DoubleSided, standard.Unlit, standard.ExtrasJson)
        {
            LightingModel = standard.LightingModel,
            IndexOfRefraction = standard.IndexOfRefraction,
            TransmissionFactor = standard.TransmissionFactor,
            TransmissionTexture = standard.TransmissionTexture,
            ClearcoatFactor = standard.ClearcoatFactor,
            ClearcoatRoughnessFactor = standard.ClearcoatRoughnessFactor,
            ClearcoatNormalScale = standard.ClearcoatNormalScale,
            ClearcoatTexture = standard.ClearcoatTexture,
            ClearcoatRoughnessTexture = standard.ClearcoatRoughnessTexture,
            ClearcoatNormalTexture = standard.ClearcoatNormalTexture,
            NormalTexture = standard.NormalTexture,
            NormalScale = standard.NormalScale,
            MetallicRoughnessTexture = standard.MetallicRoughnessTexture,
            MetallicFactor = standard.MetallicFactor,
            RoughnessFactor = standard.RoughnessFactor,
            SpecularTexture = standard.SpecularTexture,
            SpecularFactor = standard.SpecularFactor,
            SpecularColorTexture = standard.SpecularColorTexture,
            SpecularColorFactor = standard.SpecularColorFactor,
            OcclusionTexture = standard.OcclusionTexture,
            OcclusionStrength = standard.OcclusionStrength,
            EmissiveTexture = standard.EmissiveTexture,
            EmissiveFactor = standard.EmissiveFactor,
            EmissiveStrength = standard.EmissiveStrength
        };
    }

    /// <summary>Declines unknown semantic fields inside a recognized protocol instead of silently dropping their behavior.</summary>
    private static void RequireFields(JsonElement owner, params string[] names)
    {
        foreach (var member in owner.EnumerateObject())
        {
            if (!names.Contains(member.Name, StringComparer.Ordinal))
            {
                throw new NotSupportedException($"Native GLB presentation field '{member.Name}' is not supported.");
            }
        }
    }

    /// <summary>Requires the authored type of one mandatory protocol field without coercion or defaults.</summary>
    private static JsonElement Required(JsonElement owner, string name, JsonValueKind kind)
    {
        if (!owner.TryGetProperty(name, out var value) || value.ValueKind != kind)
        {
            throw new InvalidDataException($"Native GLB presentation field '{name}' requires {kind}.");
        }

        return value;
    }

    /// <summary>Reads a required exact string policy or source identity.</summary>
    private static string String(JsonElement owner, string name)
    {
        return Required(owner, name, JsonValueKind.String).GetString()!;
    }

    /// <summary>Reads a required bounded frame ordinal or count without rounding fractional numbers.</summary>
    private static int Integer(JsonElement owner, string name)
    {
        if (!Required(owner, name, JsonValueKind.Number).TryGetInt32(out var value))
        {
            throw new InvalidDataException($"Native GLB presentation field '{name}' requires a 32-bit integer.");
        }

        return value;
    }

    /// <summary>Requires an authored Boolean and preserves its value.</summary>
    private static bool Boolean(JsonElement owner, string name)
    {
        if (!owner.TryGetProperty(name, out var value) ||
            value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new InvalidDataException($"Native GLB presentation field '{name}' requires a Boolean.");
        }

        return value.GetBoolean();
    }

    /// <summary>
    ///     Declines additive or subtractive equations, pass orders or fallback policies that the shared material cannot
    ///     represent.
    /// </summary>
    private static void RequirePolicy(JsonElement owner, string name, string expected)
    {
        var value = String(owner, name);
        if (!string.Equals(value, expected, StringComparison.Ordinal))
        {
            throw new NotSupportedException($"Native GLB presentation policy '{name}={value}' is not supported.");
        }
    }
}
