// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Proves dynamic material-factor and source-occurrence transport on top of the existing static writer plan.</summary>
/// <remarks>
///     This helper does not replace static raster, lighting or pixel admission. It retains those decisions
///     while refusing dynamic dependencies that need a different conversion, such as blend-prepared pixels,
///     independently animated packed companions, or emission color/strength normalization.
/// </remarks>
internal static class ModelGltfPropertyMaterialAdmission
{
    /// <summary>Finds an exact scalar projection or unique source map without interpreting a target by binding equality alone.</summary>
    /// <param name="material">The exact immutable source material used to create the static plan.</param>
    /// <param name="plan">Its existing supported static writer decision.</param>
    /// <param name="kind">The original material or layer property.</param>
    /// <param name="layerIndex">The original source occurrence for a layer property; minus one for factor properties.</param>
    /// <param name="token">Cancels before admission and during bounded source occurrence traversal.</param>
    /// <returns>A direct algebraic proof; output curve precision and factor ranges remain the caller's responsibility.</returns>
    /// <exception cref="InvalidDataException">The source identity or property-local layer index is inconsistent.</exception>
    /// <exception cref="NotSupportedException">Static admission or an independently animated dependency is unsupported.</exception>
    internal static ModelGltfPropertyMaterialProof Analyze(SceneMaterial material, ModelGltfMaterialPlan plan,
        ScenePropertyKind kind, int layerIndex, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(plan);
        if (!ReferenceEquals(material, plan.Source))
        {
            throw new InvalidDataException(
                "Property admission requires the exact original material of its static plan.");
        }

        if (!plan.IsSupported)
        {
            throw new NotSupportedException("Animated material properties require a supported static material plan.");
        }

        if (material.Source?.RequiredPreparation is not null)
        {
            throw new NotSupportedException("Animated material properties require completed source preparation.");
        }

        if (plan.BlendPlan is not null)
        {
            throw new NotSupportedException(
                "Animated factors or UVs cannot reuse pixels prepared from a static blend equation.");
        }

        if (kind is ScenePropertyKind.LayerOffsetU or ScenePropertyKind.LayerOffsetV or
            ScenePropertyKind.LayerScaleU or ScenePropertyKind.LayerScaleV or ScenePropertyKind.LayerRotation)
        {
            return Layer(material, plan, layerIndex, token);
        }

        if (layerIndex != -1)
        {
            throw new InvalidDataException("A material factor property cannot carry a texture-layer ordinal.");
        }

        var (role, channels, width, first) = kind switch
        {
            ScenePropertyKind.MaterialBaseColor => (SceneTextureLayerRole.BaseColor, 7, 3, 0),
            ScenePropertyKind.MaterialAlpha => (SceneTextureLayerRole.BaseColor, 8, 1, 3),
            ScenePropertyKind.MaterialEmissiveColor => (SceneTextureLayerRole.Glow, 7, 3, 0),
            ScenePropertyKind.MaterialEmissiveStrength => (SceneTextureLayerRole.Glow, 7, 1, 0),
            ScenePropertyKind.MaterialSpecularColor => (SceneTextureLayerRole.SpecularColor, 7, 3, 0),
            _ => throw new NotSupportedException("This property has no admitted ordinary material projection: " + kind)
        };
        if (role is SceneTextureLayerRole.Glow or SceneTextureLayerRole.SpecularColor && plan.PortableMaterial.Unlit)
        {
            throw new NotSupportedException("Unlit material output cannot consume animated lighting factors.");
        }

        if (kind == ScenePropertyKind.MaterialSpecularColor &&
            (material.Source?.LightingModel ?? material.LightingModel) != SceneLightingModel.MetallicRoughness &&
            !plan.RequiresDocumentLightingApproximation)
        {
            throw new NotSupportedException(
                "Animated specular color requires retained PBR lighting or the declared source lighting approximation.");
        }

        if (plan.ApproximatesPhongSpecularStrength && kind == ScenePropertyKind.MaterialSpecularColor)
        {
            throw new NotSupportedException(
                "Animated specular color cannot reuse the static Phong strength-to-F0-color approximation.");
        }

        var proof = Project(material, plan.PortableMaterial, role, channels, width, first, token);
        if (role == SceneTextureLayerRole.Glow)
        {
            RequireIndependentEmission(material, plan.PortableMaterial, proof);
        }

        return kind == ScenePropertyKind.MaterialEmissiveStrength
            ? proof with { Projection = SceneTextureLayerProjection.Identity(1), Width = 1, FirstChannel = 0 }
            : proof;
    }

    /// <summary>Preserves one original source occurrence through a unique portable role and unchanged sampling domain.</summary>
    /// <param name="material">The original source material.</param>
    /// <param name="plan">The independently admitted static conversion.</param>
    /// <param name="index">The original source layer ordinal.</param>
    /// <param name="token">Cancels unique-role traversal.</param>
    /// <returns>A scalar transform proof with the exact original role and binding.</returns>
    private static ModelGltfPropertyMaterialProof Layer(SceneMaterial material, ModelGltfMaterialPlan plan,
        int index, CancellationToken token)
    {
        if ((uint)index >= (uint)material.Layers.Count)
        {
            throw new InvalidDataException(
                "An animated texture transform requires its exact original source layer ordinal.");
        }

        var role = material.Layers[index].Role;
        if (plan.NormalMapPlan?.Specular is not null &&
            role is SceneTextureLayerRole.Normal or SceneTextureLayerRole.Specular)
        {
            throw new NotSupportedException(
                "Independent normal/specular UV animation cannot reuse a coupled companion image.");
        }

        if (role != SceneTextureLayerRole.BaseColor && plan.PortableMaterial.Unlit)
        {
            throw new NotSupportedException("Unlit material output cannot consume animated lighting-map transforms.");
        }

        var channels = role switch
        {
            SceneTextureLayerRole.BaseColor => 15,
            SceneTextureLayerRole.Normal or SceneTextureLayerRole.Glow or SceneTextureLayerRole.SpecularColor
                or SceneTextureLayerRole.ClearcoatNormal => 7,
            SceneTextureLayerRole.Occlusion or SceneTextureLayerRole.Transmission
                or SceneTextureLayerRole.Clearcoat => 1,
            SceneTextureLayerRole.ClearcoatRoughness => 2,
            SceneTextureLayerRole.MetallicRoughness => 6,
            SceneTextureLayerRole.Specular => 8,
            _ => throw new NotSupportedException("The animated source layer has no ordinary material map: " + role)
        };
        var proof = Project(material, plan.PortableMaterial, role, channels, 1, 0, token,
            role == SceneTextureLayerRole.Specular ? plan.ScalarAlphaPlan : null);
        if (proof.SourceLayerIndex != index || proof.Binding is null)
        {
            throw new NotSupportedException(
                "An animated source layer cannot be dropped or mapped to another equal binding.");
        }

        return proof with { Projection = SceneTextureLayerProjection.Identity(1), FirstChannel = 0 };
    }

    /// <summary>
    ///     Shares exact layer algebra while retaining original role identity and independently admitted portable
    ///     bindings.
    /// </summary>
    /// <param name="material">The original source material.</param>
    /// <param name="portable">The static writer's candidate before image/sampler index remapping.</param>
    /// <param name="role">The precise map purpose consumed by this property.</param>
    /// <param name="channels">The consumed RGBA coefficient mask.</param>
    /// <param name="width">The property-local output width.</param>
    /// <param name="first">The first RGBA coefficient used by a local component.</param>
    /// <param name="token">Cancels each bounded source occurrence check.</param>
    /// <param name="scalarAlpha">An exact independently prepared scalar occurrence, only for UV transport.</param>
    /// <returns>The coefficient proof and exact source occurrence, or identity without a source map.</returns>
    private static ModelGltfPropertyMaterialProof Project(SceneMaterial material, SceneMaterial portable,
        SceneTextureLayerRole role, int channels, int width, int first, CancellationToken token,
        ModelGltfScalarAlphaPlan? scalarAlpha = null)
    {
        var binding = Binding(portable, role);
        if (material.Source is null)
        {
            return new ModelGltfPropertyMaterialProof(width, first, SceneTextureLayerProjection.Identity(channels), -1,
                role, binding);
        }

        var selected = -1;
        for (var index = 0; index < material.Layers.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (material.Layers[index].Role != role)
            {
                continue;
            }

            if (selected >= 0)
            {
                throw new NotSupportedException(
                    "An animated material map requires one unique source occurrence per role.");
            }

            selected = index;
        }

        if (selected < 0)
        {
            if (binding is not null)
            {
                throw new NotSupportedException("A prepared material map has no matching original source occurrence.");
            }

            return new ModelGltfPropertyMaterialProof(width, first, SceneTextureLayerProjection.Identity(channels), -1,
                role, null);
        }

        var layer = material.Layers[selected];
        if (binding != layer.Binding)
        {
            throw new NotSupportedException(
                "Animated source sampling differs from its prepared portable material binding.");
        }

        if (scalarAlpha is not null)
        {
            if (role != SceneTextureLayerRole.Specular || channels != 8 ||
                selected != scalarAlpha.SourceLayerIndex || !ReferenceEquals(layer, scalarAlpha.SourceLayer) ||
                binding != scalarAlpha.Binding)
            {
                throw new NotSupportedException(
                    "Animated scalar preparation requires its exact original source occurrence.");
            }

            layer = ModelGltfNormalCompanion.WithAlphaSelector(layer);
        }

        if (!SceneTextureLayerProjection.TryCreate(layer, channels, out var projection))
        {
            throw new NotSupportedException(
                "Animated material layers require unclamped independent sampled-channel projection.");
        }

        return new ModelGltfPropertyMaterialProof(width, first, projection, selected, role, binding);
    }

    /// <summary>Rejects static emission normalization that would couple separately animated color and strength.</summary>
    /// <param name="material">The unchanged original source factors.</param>
    /// <param name="portable">The static writer's emission fields.</param>
    /// <param name="proof">The glow layer's RGB projection, before selecting scalar strength identity.</param>
    private static void RequireIndependentEmission(SceneMaterial material, SceneMaterial portable,
        ModelGltfPropertyMaterialProof proof)
    {
        if (material.Source is not { } source)
        {
            return;
        }

        if (portable.EmissiveStrength != (source.EmissiveMultiplier ?? 1))
        {
            throw new NotSupportedException(
                "Animated emission requires independent source color and strength without static normalization.");
        }

        var color = source.EmissiveColor ?? Vector3.Zero;
        for (var channel = 0; channel < 3; channel++)
        {
            var coefficient = proof.Projection.GetComponent(channel);
            var factor = channel switch { 0 => color.X, 1 => color.Y, _ => color.Z };
            var projected = coefficient.UsesSource ? factor * coefficient.Multiplier : coefficient.Multiplier;
            if (projected < 0 || projected > 1)
            {
                throw new NotSupportedException(
                    "Animated emission color cannot reuse a statically normalized color/strength split.");
            }
        }
    }

    /// <summary>Selects ordinary texture roles without inferring source identity from a shared image or sampler.</summary>
    /// <param name="material">The admitted ordinary material fields.</param>
    /// <param name="role">The original declared layer purpose.</param>
    /// <returns>The matching map, or null for absent and unsupported roles.</returns>
    private static SceneTextureBinding? Binding(SceneMaterial material, SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor => material.Texture,
            SceneTextureLayerRole.Normal => material.NormalTexture,
            SceneTextureLayerRole.Occlusion => material.OcclusionTexture,
            SceneTextureLayerRole.MetallicRoughness => material.MetallicRoughnessTexture,
            SceneTextureLayerRole.Specular => material.SpecularTexture,
            SceneTextureLayerRole.SpecularColor => material.SpecularColorTexture,
            SceneTextureLayerRole.Glow => material.EmissiveTexture,
            SceneTextureLayerRole.Transmission => material.TransmissionTexture,
            SceneTextureLayerRole.Clearcoat => material.ClearcoatTexture,
            SceneTextureLayerRole.ClearcoatRoughness => material.ClearcoatRoughnessTexture,
            SceneTextureLayerRole.ClearcoatNormal => material.ClearcoatNormalTexture,
            _ => null
        };
    }
}
