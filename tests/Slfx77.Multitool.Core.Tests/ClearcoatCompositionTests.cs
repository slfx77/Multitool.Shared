// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises static clearcoat through actual composition and ordinary material property sampling.</summary>
public sealed class ClearcoatCompositionTests
{
    /// <summary>Repeated placements rebase every clearcoat resource once while retaining transforms and static values.</summary>
    [Fact]
    public void CompositionRebasesEveryIndependentBindingWithoutChangingSource()
    {
        var token = TestContext.Current.CancellationToken;
        var intensity = new SceneTextureBinding(0, 2);
        var roughness = new SceneTextureBinding(1, 0)
        {
            TextureCoordinateSet = 1,
            Transform = new SceneTextureTransform(new Vector2(.25f, .5f), new Vector2(2, -1))
        };
        var normal = new SceneTextureBinding(2, 1)
        {
            Transform = new SceneTextureTransform(new Vector2(.75f, -.25f), new Vector2(-2, 3), .5f)
                { TextureCoordinateOverride = 1 }
        };
        var material = new SceneMaterial("coated", new Vector4(.2f, .4f, .6f, .8f), unlit: false,
            extrasJson: "{\"source\":7}")
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatFactor = .625f, ClearcoatRoughnessFactor = .375f, ClearcoatNormalScale = -2,
            ClearcoatTexture = intensity, ClearcoatRoughnessTexture = roughness, ClearcoatNormalTexture = normal
        };
        var clip = new SceneAnimation("alpha", [], propertyTracks:
        [
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                new SceneCurve(1, [0, 1], [.2f, .6f]))
        ]);
        var source = ClearcoatMaterialTests.Document(material, clip);
        var leading = ClearcoatMaterialTests.Document(new SceneMaterial("ordinary", Vector4.One));
        var result = ModelSceneComposer.Compose("composed",
        [
            new ModelScenePlacement("leading", leading, Matrix4x4.Identity),
            new ModelScenePlacement("first", source, Matrix4x4.Identity),
            new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(5, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        var placement = result.Placements[1];
        Assert.Equal(3, placement.ImageOffset);
        Assert.Equal(3, placement.SamplerOffset);
        Assert.Equal(placement.MaterialOffset, result.Placements[2].MaterialOffset);
        var copied = result.Document.Materials[placement.MaterialOffset];
        Assert.Equal(.625f, copied.ClearcoatFactor);
        Assert.Equal(.375f, copied.ClearcoatRoughnessFactor);
        Assert.Equal(-2f, copied.ClearcoatNormalScale);
        Assert.Equal(intensity with { ImageIndex = 3, SamplerIndex = 5 }, copied.ClearcoatTexture);
        Assert.Equal(roughness with { ImageIndex = 4, SamplerIndex = 3 }, copied.ClearcoatRoughnessTexture);
        Assert.Equal(normal with { ImageIndex = 5, SamplerIndex = 4 }, copied.ClearcoatNormalTexture);
        Assert.Null(copied.NormalTexture);
        Assert.Equal(material.BaseColor, copied.BaseColor);
        Assert.Equal(material.ExtrasJson, copied.ExtrasJson);
        SceneValidation.ValidateStructure(result.Document, token);

        var evaluator = new ScenePoseEvaluator(result.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, placement.AnimationOffset, .5f, token);
        Assert.Equal(.4f, pose.GetMaterial(placement.MaterialOffset).BaseColor.W, 6);
        Assert.Same(copied, pose.Document.Materials[placement.MaterialOffset]);
        Assert.Equal(.625f, pose.Document.Materials[placement.MaterialOffset].ClearcoatFactor);
        Assert.Equal(normal with { ImageIndex = 5, SamplerIndex = 4 },
            pose.Document.Materials[placement.MaterialOffset].ClearcoatNormalTexture);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(.8f, pose.GetMaterial(placement.MaterialOffset).BaseColor.W);
        Assert.Equal(intensity, material.ClearcoatTexture);
        Assert.Equal(roughness, material.ClearcoatRoughnessTexture);
        Assert.Equal(normal, material.ClearcoatNormalTexture);
        Assert.Equal(-2f, material.ClearcoatNormalScale);
    }
}
