using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Preserves standard glTF color spaces, texture identities and explicit material parameters.</summary>
internal static class GlbMaterialReader
{
    /// <summary>Supplies a stable empty object for optional material subobjects.</summary>
    private static JsonElement EmptyObject { get; } = CreateEmpty();

    /// <summary>Copies every authored sampler and appends one explicit binding for absent glTF samplers.</summary>
    internal static IReadOnlyList<SceneSampler> ReadSamplers(GlbImportContext context)
    {
        var result = new List<SceneSampler>();
        foreach (var sampler in GlbJson.Array(context.Root, "samplers"))
        {
            context.Check();
            result.Add(new SceneSampler(Wrap(GlbJson.Int(sampler, "wrapS", 10497)),
                Wrap(GlbJson.Int(sampler, "wrapT", 10497)),
                MinFilter(sampler), MagFilter(sampler)));
        }

        result.Add(new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat));
        return result;
    }

    /// <summary>Copies standard unlit or metallic-roughness surfaces; absent factors retain glTF defaults.</summary>
    internal static IReadOnlyList<SceneMaterial> ReadMaterials(GlbImportContext context, int defaultSampler)
    {
        var result = new List<SceneMaterial>();
        var textureAnimationMaterials = GlbAnimatedMaterialReader.FindTextureMaterials(context);
        foreach (var material in GlbJson.Array(context.Root, "materials"))
        {
            context.Check();
            var pbr = material.TryGetProperty("pbrMetallicRoughness", out var authored) ? authored : EmptyObject;
            var extensions = material.TryGetProperty("extensions", out var extensionObject)
                ? extensionObject
                : EmptyObject;
            var unlit = extensions.TryGetProperty("KHR_materials_unlit", out _);
            var specular = extensions.TryGetProperty("KHR_materials_specular", out var spec) ? spec : EmptyObject;
            var emissive = extensions.TryGetProperty("KHR_materials_emissive_strength", out var emission)
                ? emission
                : EmptyObject;
            var transmission =
                extensions.TryGetProperty(GlbMaterialTransmissionReader.ExtensionName, out var transmitted)
                    ? transmitted
                    : EmptyObject;
            var alpha = material.TryGetProperty("alphaMode", out var mode) ? mode.GetString() : "OPAQUE";
            GlbMaterialClearcoatReader.Validate(extensions);
            var clearcoat = extensions.TryGetProperty(GlbMaterialClearcoatReader.ExtensionName, out var coating)
                ? coating
                : EmptyObject;
            var value = new SceneMaterial(GlbJson.Name(material, ""),
                GlbJson.Vector4(pbr, "baseColorFactor", Vector4.One),
                Binding(pbr, "baseColorTexture", context, defaultSampler), alpha switch
                {
                    "OPAQUE" => SceneAlphaMode.Opaque, "MASK" => SceneAlphaMode.Mask, "BLEND" => SceneAlphaMode.Blend,
                    _ => throw new InvalidDataException("Unknown glTF alpha mode.")
                }, GlbJson.Float(material, "alphaCutoff", .5f), GlbJson.Bool(material, "doubleSided"), unlit,
                GlbJson.Metadata(material, result.Count, context))
            {
                LightingModel = SceneLightingModel.MetallicRoughness,
                IndexOfRefraction = GlbMaterialIorReader.Read(extensions),
                TransmissionFactor = GlbMaterialTransmissionReader.Read(extensions),
                TransmissionTexture = Binding(transmission, "transmissionTexture", context, defaultSampler),
                ClearcoatFactor = GlbJson.Float(clearcoat, "clearcoatFactor", 0),
                ClearcoatRoughnessFactor = GlbJson.Float(clearcoat, "clearcoatRoughnessFactor", 0),
                ClearcoatTexture = Binding(clearcoat, "clearcoatTexture", context, defaultSampler),
                ClearcoatRoughnessTexture = Binding(clearcoat, "clearcoatRoughnessTexture", context, defaultSampler),
                ClearcoatNormalTexture = Binding(clearcoat, "clearcoatNormalTexture", context, defaultSampler),
                ClearcoatNormalScale = TextureFactor(clearcoat, "clearcoatNormalTexture", "scale", 1),
                MetallicFactor = GlbJson.Float(pbr, "metallicFactor", 1),
                RoughnessFactor = GlbJson.Float(pbr, "roughnessFactor", 1),
                MetallicRoughnessTexture = Binding(pbr, "metallicRoughnessTexture", context, defaultSampler),
                NormalTexture = Binding(material, "normalTexture", context, defaultSampler),
                NormalScale = TextureFactor(material, "normalTexture", "scale", 1),
                OcclusionTexture = Binding(material, "occlusionTexture", context, defaultSampler),
                OcclusionStrength = TextureFactor(material, "occlusionTexture", "strength", 1),
                SpecularTexture = Binding(specular, "specularTexture", context, defaultSampler),
                SpecularFactor = GlbJson.Float(specular, "specularFactor", 1),
                SpecularColorTexture = Binding(specular, "specularColorTexture", context, defaultSampler),
                SpecularColorFactor = GlbJson.Vector3(specular, "specularColorFactor", Vector3.One),
                EmissiveTexture = Binding(material, "emissiveTexture", context, defaultSampler),
                EmissiveFactor = GlbJson.Vector3(material, "emissiveFactor", Vector3.Zero),
                EmissiveStrength = GlbJson.Float(emissive, "emissiveStrength", 1)
            };
            if (unlit && (value.HasLightingMaps || value.EmissiveFactor != Vector3.Zero ||
                          value.SpecularColorFactor != Vector3.One))
            {
                throw new NotSupportedException(
                    "Unlit glTF materials with authored lighting channels cannot be retained by SceneMaterial yet.");
            }

            value = GlbNativePresentationReader.ReadMaterial(material, value, context);
            result.Add(textureAnimationMaterials.Contains(result.Count)
                ? GlbAnimatedMaterialReader.RetainLayers(value, context)
                : value);
        }

        // glTF's implicit material is lit white with metallic=1 and roughness=1; Core's absent binding
        // has a different rendering default, so unbound primitives receive this explicit surface.
        result.Add(new SceneMaterial("", Vector4.One, unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness, MetallicFactor = 1, RoughnessFactor = 1 });
        return result;
    }

    /// <summary>Owns the empty element while returning its parser's rented buffers immediately.</summary>
    private static JsonElement CreateEmpty()
    {
        using var document = JsonDocument.Parse("{}");
        return document.RootElement.Clone();
    }

    /// <summary>Resolves an exact texture occurrence to its image and sampler, accepting only represented UV behavior.</summary>
    private static SceneTextureBinding? Binding(JsonElement owner, string name, GlbImportContext context,
        int defaultSampler)
    {
        if (!owner.TryGetProperty(name, out var binding))
        {
            return null;
        }

        var coordinates = GlbJson.Int(binding, "texCoord", 0);
        if (coordinates < 0)
        {
            throw new InvalidDataException("Texture-coordinate indices cannot be negative.");
        }

        var textureIndex = binding.GetProperty("index").GetInt32();
        var texture = GlbJson.At(context.Root, "textures", textureIndex);
        var usesDds = texture.TryGetProperty("extensions", out var extensions) &&
                      extensions.TryGetProperty("MSFT_texture_dds", out _);
        var image = usesDds
            ? extensions.GetProperty("MSFT_texture_dds").GetProperty("source").GetInt32()
            : texture.GetProperty("source").GetInt32();
        if ((uint)image >= (uint)context.Model.LogicalImages.Count)
        {
            throw new InvalidDataException("Invalid glTF texture image index.");
        }

        if (usesDds && !context.Model.LogicalImages[image].Content.IsDds)
        {
            throw new InvalidDataException("MSFT_texture_dds must reference a DDS image.");
        }

        return new SceneTextureBinding(image, GlbJson.Int(texture, "sampler", defaultSampler))
            { TextureCoordinateSet = coordinates, Transform = GlbTextureTransformReader.FromTextureInfo(binding) };
    }

    /// <summary>Reads one optional normal or occlusion texture multiplier.</summary>
    private static float TextureFactor(JsonElement owner, string texture, string name, float fallback)
    {
        return owner.TryGetProperty(texture, out var value) ? GlbJson.Float(value, name, fallback) : fallback;
    }

    /// <summary>Preserves each glTF wrap mode without silently clamping or repeating.</summary>
    private static SceneTextureWrap Wrap(int value)
    {
        return value switch
        {
            10497 => SceneTextureWrap.Repeat, 33071 => SceneTextureWrap.ClampToEdge,
            33648 => SceneTextureWrap.MirroredRepeat,
            _ => throw new InvalidDataException("Unknown glTF texture wrapping mode.")
        };
    }

    /// <summary>Preserves each minification policy, including independent texel and mip-level interpolation.</summary>
    private static SceneTextureFilter MinFilter(JsonElement sampler)
    {
        if (!sampler.TryGetProperty("minFilter", out var value))
        {
            return SceneTextureFilter.Automatic;
        }

        return value.GetInt32() switch
        {
            9728 => SceneTextureFilter.Nearest, 9729 => SceneTextureFilter.Linear,
            9984 => SceneTextureFilter.NearestMipmapNearest,
            9985 => SceneTextureFilter.LinearMipmapNearest,
            9986 => SceneTextureFilter.NearestMipmapLinear,
            9987 => SceneTextureFilter.LinearMipmapLinear,
            _ => throw new InvalidDataException("Unknown glTF texture minification mode.")
        };
    }

    /// <summary>Rejects mip-level selection in magnification, where glTF permits only nearest or linear interpolation.</summary>
    private static SceneTextureFilter MagFilter(JsonElement sampler)
    {
        if (!sampler.TryGetProperty("magFilter", out var value))
        {
            return SceneTextureFilter.Automatic;
        }

        return value.GetInt32() switch
        {
            9728 => SceneTextureFilter.Nearest, 9729 => SceneTextureFilter.Linear,
            _ => throw new InvalidDataException("Invalid glTF texture magnification mode.")
        };
    }
}
