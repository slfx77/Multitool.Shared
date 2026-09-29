// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks typed property values through the actual pose banks, source clocks and normal mixer.</summary>
public sealed class ScenePropertyPoseTests
{
    /// <summary>Original material factors and ordered layer transforms remain independent under source clocks.</summary>
    [Fact]
    public void DirectSamplingRetainsSourceDefaultsAndExactLayerOccurrence()
    {
        var token = TestContext.Current.CancellationToken;
        var clip = new SceneAnimation("properties", [],
            clock: new SceneAnimationClock(2, 0, 0, 4, SceneAnimationCycle.Clamp),
            propertyTracks:
            [
                Track(ScenePropertyKind.MaterialBaseColor, new SceneCurve(3, [0, 4], [0, 1, 2, 4, 5, 6])),
                Track(ScenePropertyKind.MaterialAlpha, new SceneCurve(1, [0, 2], [.2f, .8f]),
                    clock: new SceneAnimationClock(.5f, 0, 0, 2, SceneAnimationCycle.Clamp)),
                Track(ScenePropertyKind.LayerOffsetU, new SceneCurve(1, [0, 4], [1, 5]), 1)
            ]);
        var source = Source([clip]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(new Vector4(.2f, .3f, .4f, .6f), pose.GetMaterial(0).BaseColor);
        Assert.Null(pose.GetMaterial(0).AmbientColor);
        var originalLayer = pose.GetTextureLayerTransform(0, 0);
        Assert.Equal(new Vector2(3, 4), originalLayer.Offset);
        Assert.Equal(1, originalLayer.TextureCoordinateOverride);

        evaluator.EvaluateClip(pose, 0, 1, token);
        var material = pose.GetMaterial(0);
        Assert.Equal(new Vector4(2, 3, 4, .5f), material.BaseColor);
        Assert.Equal(new Vector3(.1f, .2f, .3f), material.SpecularColor);
        Assert.Equal(new Vector3(.5f, .6f, .7f), material.EmissiveColor);
        Assert.Equal(2, material.EmissiveStrength);
        Assert.Equal(originalLayer, pose.GetTextureLayerTransform(0, 0));
        Assert.Equal(originalLayer with { Offset = new Vector2(3, 4) }, pose.GetTextureLayerTransform(0, 1));
        evaluator.EvaluateClip(pose, 0, 2, token);
        Assert.Equal(new Vector2(5, 4), pose.GetTextureLayerTransform(0, 1).Offset);
        Assert.Equal(originalLayer.Scale, pose.GetTextureLayerTransform(0, 1).Scale);
        Assert.Equal(1, pose.GetTextureLayerTransform(0, 1).TextureCoordinateOverride);
        Assert.Equal(new Vector2(3, 4), source.Materials[0].Layers[1].Binding.Transform!.Value.Offset);
    }

    /// <summary>Independent properties blend only their own contributors; an unknown ambient remainder stays unknown.</summary>
    [Fact]
    public void LayerMixingUsesIndependentResidualsAndUnknownAmbient()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source([
            new SceneAnimation("alpha", [], propertyTracks: [Track(ScenePropertyKind.MaterialAlpha, Held(0))]),
            new SceneAnimation("emission", [],
                propertyTracks: [Track(ScenePropertyKind.MaterialEmissiveStrength, Held(6))]),
            new SceneAnimation("ambient", [],
                propertyTracks: [Track(ScenePropertyKind.MaterialAmbientColor, new SceneCurve(3, [0], [1, 2, 3]))])
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose,
        [
            new SceneAnimationLayer(0, 0, .5f), new SceneAnimationLayer(1, 0, .25f), new SceneAnimationLayer(2, 0, .5f)
        ], 1, token);
        Assert.Equal(.3f, pose.GetMaterial(0).BaseColor.W);
        Assert.Equal(3, pose.GetMaterial(0).EmissiveStrength);
        Assert.Null(pose.GetMaterial(0).AmbientColor);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(2, 0)], 2, token);
        Assert.Equal(new Vector3(1, 2, 3), pose.GetMaterial(0).AmbientColor);
        Assert.Equal(.6f, pose.GetMaterial(0).BaseColor.W);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(2, 0, .5f)], 3, token);
        Assert.Null(pose.GetMaterial(0).AmbientColor);
        evaluator.EvaluateRest(pose, token);
        Assert.Null(pose.GetMaterial(0).AmbientColor);
        Assert.Equal(2, pose.GetMaterial(0).EmissiveStrength);
    }

    /// <summary>STEP visibility follows the pose clock, ancestor visibility and an explicit weighted binary policy.</summary>
    [Fact]
    public void VisibilityPropagatesThroughPresentationAndWeightedRest()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("fixture", "visibility", [new SceneDefinition("scene", [0])],
            [new SceneNode("parent", Matrix4x4.Identity, [1]), new SceneNode("child", Matrix4x4.Identity)], [],
            animations:
            [
                new SceneAnimation("visibility", [], propertyTracks:
                [
                    Track(ScenePropertyKind.NodeVisibility, new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
                ])
            ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.False(pose.IsNodeVisible(0));
        Assert.True(pose.IsNodeVisible(1));
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        var camera = new CameraFrame(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, .1f, 10), 1);
        presentation.Update(pose, camera, token);
        Assert.False(presentation.IsVisible(0));
        Assert.False(presentation.IsVisible(1));
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 1, .5f)], 0, token);
        Assert.True(pose.IsNodeVisible(0));
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 1, MathF.BitIncrement(.5f))], 0, token);
        Assert.False(pose.IsNodeVisible(0));
        evaluator.EvaluateClip(pose, 0, 0, token);
        presentation.Update(pose, camera, token);
        Assert.True(presentation.IsVisible(1));
    }

    /// <summary>Property payload is budgeted before allocation and canceled samples preserve all published values.</summary>
    [Fact]
    public void PropertyBudgetAndPublicationAreAtomic()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("fixture", "budget", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [], animations:
            [
                new SceneAnimation("visibility", [], propertyTracks:
                [
                    Track(ScenePropertyKind.NodeVisibility, new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
                ])
            ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        // Legacy 442 bytes plus two banks of one visibility double, one weight double and one offset Int32.
        var pose = evaluator.CreateWorkspace(0, 482, token);
        Assert.Equal(482, pose.BufferByteCount);
        Assert.Throws<InvalidOperationException>(() => evaluator.CreateWorkspace(0, 481, token));
        Assert.Throws<InvalidOperationException>(() => pose.IsNodeVisible(0));
        evaluator.EvaluateClip(pose, 0, 1, token);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, cancellation.Token));
        Assert.False(pose.IsNodeVisible(0));
        Assert.Equal(1, pose.Version);
        evaluator.EvaluateRest(pose, token);
        Assert.True(pose.IsNodeVisible(0));
        Assert.Equal(2, pose.Version);
    }

    /// <summary>Builds a scalar keyed constant without encoding any implicit clock.</summary>
    /// <param name="value">The exact retained value.</param>
    /// <returns>A complete scalar curve.</returns>
    private static SceneCurve Held(float value)
    {
        return new SceneCurve(1, [0], [value]);
    }

    /// <summary>Builds one exact property driver for material or node zero.</summary>
    /// <param name="kind">The declared property kind.</param>
    /// <param name="curve">The owned source payload.</param>
    /// <param name="layer">The ordered layer occurrence where applicable.</param>
    /// <param name="clock">An independent controller clock.</param>
    /// <returns>An immutable track.</returns>
    private static ScenePropertyTrack Track(ScenePropertyKind kind, SceneCurve curve, int layer = -1,
        SceneAnimationClock? clock = null)
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(kind, 0, layer), curve, clock);
    }

    /// <summary>Builds original material values and repeated layer bindings without requiring texture decoding.</summary>
    /// <param name="clips">The exact independent animation clips.</param>
    /// <returns>A property-bearing pose source with no geometry requiring renderer interpretation.</returns>
    private static ModelDocument Source(IEnumerable<SceneAnimation> clips)
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(3, 4), new Vector2(2, -1), .25f)
                { TextureCoordinateOverride = 1 }
        };
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, binding, SceneTextureSwizzle.Identity,
            equation, equation, Vector4.One, Vector4.One);
        var material = SceneMaterial.FromSource("material", new SceneMaterialSource(new Vector4(.2f, .3f, .4f, .6f),
            true,
            SceneLightingModel.Lambert, [layer, layer], specularColor: new Vector3(.1f, .2f, .3f),
            emissiveColor: new Vector3(.5f, .6f, .7f), emissiveMultiplier: 2));
        return new ModelDocument("fixture", "properties", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [], [material],
            [
                new SceneImage("texture",
                    new SceneImageSource("fixture", new SceneTextureDescriptor(), null,
                        missingReason: "Numeric fixture."))
            ],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], clips);
    }
}
