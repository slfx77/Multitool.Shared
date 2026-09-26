// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Admits the exact source-material subset whose animated factors and layer identities match native maps.</summary>
/// <remarks>Only independently declared exact alpha state and unique, untinted modulation maps are supported.
/// Other source raster state, material approximation and ordered layer programs still require explicit lowering.</remarks>
internal static class SceneAnimatedMaterialSource
{
    /// <summary>Prevents property-enabled pose validation from admitting unsupported source material interpretation.</summary>
    /// <param name="material">The selected immutable material, whether or not it has its own property tracks.</param>
    /// <param name="materialIndex">Original material identity used in refusal diagnostics.</param>
    /// <exception cref="NotSupportedException">Source factors, layer programs or raster state need native lowering.</exception>
    internal static void Validate(SceneMaterial material, int materialIndex)
    {
        ArgumentNullException.ThrowIfNull(material);
        var source = material.Source;
        if (source is null)
        {
            if (material.RenderState is not null)
                throw Unsupported(materialIndex, "source render state requires explicit native interpretation");
            return;
        }
        if (source.RequiredPreparation is { } preparation)
            throw Unsupported(materialIndex, $"source preparation [{preparation.Code}]: {preparation.Reason}");
        var state = material.RenderState;
        if (state is null || state.Depth is not null || state.Stencil is not null || state.Cull is not null ||
            state.FrontFace is not null || state.DrawOrder is not null || state.VertexColorUse is not null ||
            state.ViewAngleOpacity is not null || !SceneMaterialAlphaSummary.Derive(state).IsExact)
            throw Unsupported(materialIndex, "source render state requires explicit exact alpha state and no other raster declarations");
        var summary = SceneMaterialSummary.Derive(material.Name, source, state, material.ExtrasJson);
        if (summary.Issues.Count != 0)
            throw Unsupported(materialIndex, $"source material lowering for {summary.Issues[0].Feature}: {summary.Issues[0].Description}");
        if (source.BaseColor != material.BaseColor ||
            (source.SpecularColor ?? material.SpecularColorFactor) != material.SpecularColorFactor ||
            (source.EmissiveColor ?? material.EmissiveFactor) != material.EmissiveFactor ||
            (source.EmissiveMultiplier ?? material.EmissiveStrength) != material.EmissiveStrength)
            throw Unsupported(materialIndex, "source factors differ from their portable defaults and require animated factor lowering");
        for (var index = 0; index < source.Layers.Count; index++)
        {
            var layer = source.Layers[index];
            var binding = Binding(material, layer.Role);
            if (binding is null || ResolveLayer(material, binding, layer.Role) != index)
                throw Unsupported(materialIndex, $"source layer {index} has no unique native map occurrence");
            if (layer.Swizzle != SceneTextureSwizzle.Identity || layer.Constant != Vector4.One ||
                layer.ResultScale != Vector4.One || layer.ClampResult || !Modulates(layer))
                throw Unsupported(materialIndex, $"source layer {index} requires texture-program lowering");
        }
    }

    /// <summary>Maps a native map to its unique source-role occurrence, retaining ordinal identity across equal bindings.</summary>
    /// <param name="material">The immutable material retaining the ordered source layers.</param>
    /// <param name="binding">The native map's exact image, sampler, coordinate set and rest transform.</param>
    /// <param name="role">The native map's declared source role, independent of binding equality.</param>
    /// <returns>The original layer ordinal, or minus one for an absent map or a material without source layers.</returns>
    /// <exception cref="NotSupportedException">The map has no unique matching occurrence in its source role.</exception>
    internal static int ResolveLayer(SceneMaterial material, SceneTextureBinding? binding, SceneTextureLayerRole role)
    {
        ArgumentNullException.ThrowIfNull(material);
        if (material.Source is null || binding is null) return -1;
        var found = -1;
        for (var index = 0; index < material.Layers.Count; index++)
        {
            if (material.Layers[index].Role != role) continue;
            if (found >= 0)
                throw new NotSupportedException($"Native texture role {role} has multiple source layer occurrences.");
            found = index;
        }
        if (found < 0 || Binding(material, role) != binding || material.Layers[found].Binding != binding)
            throw new NotSupportedException($"Native texture role {role} has no exact source layer binding.");
        return found;
    }

    /// <summary>Selects the seven shader maps without assigning unsupported source roles a fallback.</summary>
    /// <param name="material">The source-retaining portable material summary.</param>
    /// <param name="role">The exact declared source purpose.</param>
    /// <returns>The corresponding native map, or null when absent or unsupported.</returns>
    private static SceneTextureBinding? Binding(SceneMaterial material, SceneTextureLayerRole role) => role switch
    {
        SceneTextureLayerRole.BaseColor => material.Texture,
        SceneTextureLayerRole.Normal => material.NormalTexture,
        SceneTextureLayerRole.Occlusion => material.OcclusionTexture,
        SceneTextureLayerRole.MetallicRoughness => material.MetallicRoughnessTexture,
        SceneTextureLayerRole.Specular => material.SpecularTexture,
        SceneTextureLayerRole.Glow => material.EmissiveTexture,
        SceneTextureLayerRole.SpecularColor => material.SpecularColorTexture,
        _ => null
    };

    /// <summary>Requires sample-times-accumulator algebra in every channel consumed by this native role.</summary>
    /// <param name="layer">The immutable source equation and native map role.</param>
    /// <returns>Whether all consumed channels are unclamped independent modulation.</returns>
    private static bool Modulates(SceneTextureLayer layer)
    {
        var mask = layer.Role switch
        {
            SceneTextureLayerRole.BaseColor => 15,
            SceneTextureLayerRole.Occlusion => 1,
            SceneTextureLayerRole.MetallicRoughness => 6,
            SceneTextureLayerRole.Specular => 8,
            _ => 7
        };
        for (var channel = 0; channel < 4; channel++)
        {
            if ((mask & (1 << channel)) == 0) continue;
            var equation = channel == 3 ? layer.AlphaOp : layer.ColorOp;
            if (equation.Clamp || equation.Operation != SceneBlendOperation.Add) return false;
            if (!(Factor(equation.SourceFactor, channel, SceneBlendInput.DestinationColor) && Zero(equation.DestinationFactor, channel)) &&
                !(Zero(equation.SourceFactor, channel) && Factor(equation.DestinationFactor, channel, SceneBlendInput.SourceColor)))
                return false;
        }
        return true;
    }

    /// <summary>Matches a single unscaled input component, including equivalent alpha selectors for alpha only.</summary>
    /// <param name="term">The exact retained coefficient expression.</param>
    /// <param name="channel">The consumed RGBA component.</param>
    /// <param name="input">The source or destination color required by the modulation term.</param>
    /// <returns>Whether the selected coefficient equals that input component.</returns>
    private static bool Factor(SceneBlendTerm term, int channel, SceneBlendInput input) =>
        Component(term.Constant, channel) == 0 && Component(term.Scale, channel) == 1 &&
        (term.Input == input || channel == 3 &&
            (input == SceneBlendInput.DestinationColor && term.Input == SceneBlendInput.DestinationAlpha ||
             input == SceneBlendInput.SourceColor && term.Input == SceneBlendInput.SourceAlpha));

    /// <summary>Recognizes an identically zero factor without depending on an inactive selector.</summary>
    /// <param name="term">The retained coefficient expression.</param>
    /// <param name="channel">The consumed RGBA component.</param>
    /// <returns>Whether this coefficient contributes exactly zero for every sample.</returns>
    private static bool Zero(SceneBlendTerm term, int channel) => Component(term.Constant, channel) == 0 &&
        (Component(term.Scale, channel) == 0 || term.Input == SceneBlendInput.Zero);

    /// <summary>Reads one retained RGBA coefficient without allocating temporary component buffers.</summary>
    /// <param name="value">The original vector coefficient.</param>
    /// <param name="channel">The already bounded RGBA index.</param>
    /// <returns>The unchanged scalar component.</returns>
    private static float Component(Vector4 value, int channel) => channel switch
    {
        0 => value.X, 1 => value.Y, 2 => value.Z, _ => value.W
    };

    /// <summary>Names the selected material and the precise source interpretation still needed.</summary>
    /// <param name="materialIndex">The original selected material identity.</param>
    /// <param name="reason">The concrete unsupported source operation.</param>
    /// <returns>An explicit native-admission failure.</returns>
    private static NotSupportedException Unsupported(int materialIndex, string reason) =>
        new($"Native scene material {materialIndex} requires {reason}.");
}
