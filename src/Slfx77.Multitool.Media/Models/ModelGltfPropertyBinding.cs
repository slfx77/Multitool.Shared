// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Describes an exact ordinary material pointer and its independent rest-value domain.</summary>
/// <param name="Path">The trusted property path relative to one compacted material.</param>
/// <param name="Defaults">Complete output components, including components without a driver.</param>
/// <param name="Minimum">Inclusive lower component bound, or negative infinity for unbounded coordinates.</param>
/// <param name="Maximum">Inclusive upper component bound, or positive infinity for HDR/coordinates.</param>
/// <param name="RequiredExtension">The property-defining material extension, when applicable.</param>
/// <param name="TextureChannel">The exact SharpGLTF texture channel requiring a transform object.</param>
internal sealed record ModelGltfPropertyBinding(
    string Path,
    IReadOnlyList<float> Defaults,
    double Minimum,
    double Maximum,
    string? RequiredExtension = null,
    string? TextureChannel = null)
{
    /// <summary>Selects the whole pointer target shared by independent scalar component drivers.</summary>
    internal static ScenePropertyTarget GroupTarget(ScenePropertyTarget target)
    {
        return new ScenePropertyTarget(target.Kind switch
        {
            ScenePropertyKind.MaterialAlpha => ScenePropertyKind.MaterialBaseColor,
            ScenePropertyKind.LayerOffsetV => ScenePropertyKind.LayerOffsetU,
            ScenePropertyKind.LayerScaleV => ScenePropertyKind.LayerScaleU,
            _ => target.Kind
        }, target.Index, target.LayerIndex);
    }

    /// <summary>Maps a source driver's first component into its complete pointer vector.</summary>
    internal static int ComponentOffset(ScenePropertyKind kind)
    {
        return kind switch
        {
            ScenePropertyKind.MaterialAlpha => 3,
            ScenePropertyKind.LayerOffsetV or ScenePropertyKind.LayerScaleV => 1,
            _ => 0
        };
    }

    /// <summary>Builds one material-factor or original layer-occurrence pointer from already admitted portable fields.</summary>
    /// <param name="target">Canonical whole-property identity.</param>
    /// <param name="material">The candidate ordinary material before image index compaction.</param>
    /// <param name="proof">The source-to-portable factor or occurrence proof.</param>
    /// <returns>The property path, complete rest vector, range and backing-object requirements.</returns>
    /// <exception cref="NotSupportedException">The source target has no implemented interchange property.</exception>
    internal static ModelGltfPropertyBinding Create(ScenePropertyTarget target, SceneMaterial material,
        ModelGltfPropertyMaterialProof proof)
    {
        var color = material.BaseColor;
        var emission = material.EmissiveFactor;
        var specular = material.SpecularColorFactor;
        return target.Kind switch
        {
            ScenePropertyKind.MaterialBaseColor => new ModelGltfPropertyBinding("/pbrMetallicRoughness/baseColorFactor",
                [color.X, color.Y, color.Z, color.W], 0, 1),
            ScenePropertyKind.MaterialEmissiveColor => new ModelGltfPropertyBinding("/emissiveFactor",
                [emission.X, emission.Y, emission.Z], 0, 1),
            ScenePropertyKind.MaterialEmissiveStrength => new ModelGltfPropertyBinding(
                "/extensions/KHR_materials_emissive_strength/emissiveStrength",
                [material.EmissiveStrength], 0, double.PositiveInfinity, "KHR_materials_emissive_strength"),
            ScenePropertyKind.MaterialSpecularColor => new ModelGltfPropertyBinding(
                "/extensions/KHR_materials_specular/specularColorFactor",
                [specular.X, specular.Y, specular.Z], 0, double.PositiveInfinity, "KHR_materials_specular"),
            ScenePropertyKind.LayerOffsetU or ScenePropertyKind.LayerScaleU or ScenePropertyKind.LayerRotation =>
                Texture(target.Kind, proof),
            _ => throw new NotSupportedException("This property requires additional GLB extension lowering: " +
                                                 target.Kind)
        };
    }

    /// <summary>Preserves the role-specific texture occurrence even when another role uses an equal image/sampler binding.</summary>
    private static ModelGltfPropertyBinding Texture(ScenePropertyKind kind, ModelGltfPropertyMaterialProof proof)
    {
        if (proof.Binding is not { } binding)
        {
            throw new NotSupportedException("The animated layer has no retained portable texture occurrence.");
        }

        var (path, channel) = proof.Role switch
        {
            SceneTextureLayerRole.BaseColor => ("/pbrMetallicRoughness/baseColorTexture", "BaseColor"),
            SceneTextureLayerRole.Normal => ("/normalTexture", "Normal"),
            SceneTextureLayerRole.Occlusion => ("/occlusionTexture", "Occlusion"),
            SceneTextureLayerRole.MetallicRoughness => ("/pbrMetallicRoughness/metallicRoughnessTexture",
                "MetallicRoughness"),
            SceneTextureLayerRole.Specular => ("/extensions/KHR_materials_specular/specularTexture", "SpecularFactor"),
            SceneTextureLayerRole.Glow => ("/emissiveTexture", "Emissive"),
            SceneTextureLayerRole.SpecularColor => ("/extensions/KHR_materials_specular/specularColorTexture",
                "SpecularColor"),
            SceneTextureLayerRole.Transmission => ("/extensions/KHR_materials_transmission/transmissionTexture",
                "Transmission"),
            SceneTextureLayerRole.Clearcoat => ("/extensions/KHR_materials_clearcoat/clearcoatTexture", "ClearCoat"),
            SceneTextureLayerRole.ClearcoatRoughness => (
                "/extensions/KHR_materials_clearcoat/clearcoatRoughnessTexture", "ClearCoatRoughness"),
            SceneTextureLayerRole.ClearcoatNormal => ("/extensions/KHR_materials_clearcoat/clearcoatNormalTexture",
                "ClearCoatNormal"),
            _ => throw new NotSupportedException("The animated layer role has no portable texture occurrence.")
        };
        var transform = binding.Transform ?? SceneTextureTransform.Identity;
        var suffix = kind == ScenePropertyKind.LayerOffsetU ? "offset" :
            kind == ScenePropertyKind.LayerScaleU ? "scale" : "rotation";
        float[] defaults = kind == ScenePropertyKind.LayerOffsetU ? [transform.Offset.X, transform.Offset.Y]
            : kind == ScenePropertyKind.LayerScaleU ? [transform.Scale.X, transform.Scale.Y] : [transform.Rotation];
        return new ModelGltfPropertyBinding(path + "/extensions/KHR_texture_transform/" + suffix, defaults,
            double.NegativeInfinity, double.PositiveInfinity, "KHR_texture_transform", channel);
    }
}
