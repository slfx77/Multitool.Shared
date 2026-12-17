// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks independent animation domains through composition and the complete structured dump.</summary>
public sealed class ModelCompositionCurveTrackTests
{
    /// <summary>
    ///     Distinct documents offset materials, repeated placements share them, and every node target remains
    ///     independent.
    /// </summary>
    [Fact]
    public void CompositionRebasesExactDomainsAndSharesImmutableCurves()
    {
        var source = Source();
        var clip = source.Animations[0];
        var result = ModelSceneComposer.Compose("composed",
            [
                new ModelScenePlacement("other", Source(), Matrix4x4.Identity),
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotEqual(0, result.Placements[1].MaterialOffset);
        Assert.Equal(result.Placements[1].MaterialOffset, result.Placements[2].MaterialOffset);
        foreach (var placement in result.Placements.Skip(1))
        {
            var output = result.Document.Animations[placement.AnimationOffset];
            var euler = Assert.Single(output.EulerRotationTracks);
            Assert.Equal(placement.NodeOffset, euler.NodeIndex);
            Assert.Same(clip.EulerRotationTracks[0].X, euler.X);
            Assert.Same(clip.EulerRotationTracks[0].Y, euler.Y);
            Assert.Same(clip.EulerRotationTracks[0].Z, euler.Z);
            Assert.Same(clip.EulerRotationTracks[0].Clock, euler.Clock);
            Assert.Same(clip.EulerRotationTracks[0].SourcePolicy, euler.SourcePolicy);
            var morph = Assert.Single(output.MorphTargetTracks);
            Assert.Equal(placement.NodeOffset, morph.NodeIndex);
            Assert.Equal(0, morph.TargetIndex);
            Assert.Same(clip.MorphTargetTracks[0].Weight, morph.Weight);
            for (var index = 0; index < output.PropertyTracks.Count; index++)
            {
                var original = clip.PropertyTracks[index];
                var property = output.PropertyTracks[index];
                var offset = original.Target.Kind == ScenePropertyKind.NodeVisibility
                    ? placement.NodeOffset
                    : placement.MaterialOffset;
                Assert.Equal(new ScenePropertyTarget(original.Target.Kind, offset, original.Target.LayerIndex),
                    property.Target);
                Assert.Same(original.Curve, property.Curve);
            }
        }

        Assert.Equal(0, clip.EulerRotationTracks[0].NodeIndex);
        Assert.Equal(1, clip.PropertyTracks[0].Target.LayerIndex);
        SceneValidation.ValidateStructure(result.Document, TestContext.Current.CancellationToken);
    }

    /// <summary>Dump output retains exact payloads, ordered layer identities, source policies and controller clocks.</summary>
    [Fact]
    public void StructuredDumpRetainsAllCurveCollections()
    {
        using var json = ModelDumpJsonTestHelper.Dump(Source());
        var clip = json.RootElement.GetProperty("document").GetProperty("animations")[0];
        var euler = clip.GetProperty("eulerRotationTracks")[0];
        Assert.Equal("Xyz", euler.GetProperty("order").GetString());
        Assert.Equal(-2, euler.GetProperty("clock").GetProperty("startSeconds").GetSingle());
        Assert.Equal(7, euler.GetProperty("sourcePolicy").GetProperty("priority").GetInt32());
        ModelDumpJsonTestHelper.Singles([-2, 2], euler.GetProperty("x").GetProperty("times"));
        Assert.Equal("Constant", euler.GetProperty("y").GetProperty("state").GetString());
        ModelDumpJsonTestHelper.Singles([.25f], euler.GetProperty("y").GetProperty("staticValue"));
        var property = clip.GetProperty("propertyTracks")[0];
        Assert.Equal("LayerOffsetU", property.GetProperty("target").GetProperty("kind").GetString());
        Assert.Equal(1, property.GetProperty("target").GetProperty("layerIndex").GetInt32());
        Assert.Equal("BSpline", property.GetProperty("curve").GetProperty("interpolation").GetString());
        ModelDumpJsonTestHelper.Singles([0, 2],
            property.GetProperty("curve").GetProperty("spline").GetProperty("controlPoints"));
        var morph = clip.GetProperty("morphTargetTracks")[0];
        Assert.Equal(0, morph.GetProperty("targetIndex").GetInt32());
        ModelDumpJsonTestHelper.Singles([0, .75f, 1], morph.GetProperty("weight").GetProperty("times"));
        Assert.Equal(3, clip.GetProperty("propertyTracks").GetArrayLength());
    }

    /// <summary>Builds a source with different axis/target timing and repeated texture bindings whose layer ordinals matter.</summary>
    /// <returns>A structurally valid scene requiring the new animation collections, without claiming renderer support.</returns>
    private static ModelDocument Source()
    {
        var clock = new SceneAnimationClock(1, 0, -2, 2, SceneAnimationCycle.Clamp);
        var policy = new SceneAnimationTrackSourcePolicy(7, evidence: "original controller");
        var x = new SceneCurve(1, [-2, 2], [-1, 1]);
        var y = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [.25f]);
        var z = new SceneCurve(1, [0, .5f, 2], [0, 2, 0], SceneInterpolation.Step);
        var layerCurve = new SceneCurve(1, [], [], SceneInterpolation.BSpline,
            spline: new SceneBSplineCurve(1, 1, 0, 2, new float[] { 0, 2 }));
        var clip = new SceneAnimation("same", [],
            eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, x, y, z, clock, policy)],
            propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 1), layerCurve),
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                    new SceneCurve(1, [0, 1], [1, .5f])),
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
            ],
            morphTargetTracks: [new SceneMorphTargetTrack(0, 0, new SceneCurve(1, [0, .75f, 1], [0, 1, .2f]))]);
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity, equation, equation, Vector4.One, Vector4.One);
        var material = SceneMaterial.FromSource("same", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert, [layer, layer]));
        var mesh = ScenePoseTestScenes.Triangle(targets:
            [new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]);
        return new ModelDocument("curve.fixture", "same", [new SceneDefinition("same", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)], [mesh],
            [material], [
                new SceneImage("same", new SceneImageSource("fixture", new SceneTextureDescriptor(), null,
                    missingReason: "Structure-only fixture."))
            ],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], [clip]);
    }
}
