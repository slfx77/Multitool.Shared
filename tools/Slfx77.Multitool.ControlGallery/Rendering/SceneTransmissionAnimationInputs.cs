using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Authors two independently seekable map clips over the literal thin-surface control scene.</summary>
internal static class SceneTransmissionAnimationInputs
{
    /// <summary>Retains equal image bindings as different source occurrences with separate animation targets.</summary>
    /// <returns>A source material whose first clip shifts transmission and whose second clip shifts base color.</returns>
    internal static ModelDocument Create()
    {
        var control = SceneTransmissionProbeInputs.MappedSheet(0, 0);
        var original = control.Materials[0];
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero, clamp: false);
        var layers = new[]
        {
            new SceneTextureLayer(SceneTextureLayerRole.BaseColor, original.Texture!.Value, SceneTextureSwizzle.Identity,
                multiply, multiply, Vector4.One, Vector4.One),
            new SceneTextureLayer(SceneTextureLayerRole.Transmission, original.TransmissionTexture!.Value, SceneTextureSwizzle.Identity,
                multiply, multiply, Vector4.One, Vector4.One)
        };
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness, layers,
            indexOfRefraction: 1, metallicFactor: 0, roughnessFactor: 0, transmissionFactor: 1);
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, enabled: false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false), cull: SceneCullMode.None);
        SceneMaterial[] materials = [SceneMaterial.FromSource("animated transmitting sheet", source, state), control.Materials[1]];
        SceneAnimation[] clips =
        [
            new("transmission map", [], propertyTracks:
                [new(new(ScenePropertyKind.LayerOffsetU, 0, 1), new(1, [0, 1], [0, .5f]))]),
            new("base map", [], propertyTracks:
                [new(new(ScenePropertyKind.LayerOffsetU, 0, 0), new(1, [0, 1], [0, .5f]))])
        ];
        return new ModelDocument(control.SourceFormat, "animated transmission maps", control.Scenes, control.Nodes,
            control.Meshes, materials, control.Images, control.Samplers, clips, sourceIdentity: "animated-transmission-maps");
    }
}
