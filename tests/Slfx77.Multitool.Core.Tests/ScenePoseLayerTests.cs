using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Independent weighted coordinates cover overlapping and independent simultaneous animation properties.</summary>
public sealed class ScenePoseLayerTests
{
    /// <summary>
    ///     One unit-weight layer preserves the exact existing channel sampler output, including cubic tangents and
    ///     endpoint holds.
    /// </summary>
    /// <param name="time">The independent channel time admitted by both APIs.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(1.5f)]
    [InlineData(3)]
    [InlineData(20)]
    public void OneUnitLayerMatchesExistingSingleClipPositionsExactly(float time)
    {
        var target = new SceneMorphTarget("face", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = Single([
                new SceneAnimation("clip", [new SceneMorphTrack(0, 1, [1, 3], [-1, 2])],
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [1, 3],
                            [0, 0, 0, 2, 0, 0, 4, 0, 0, -2, 0, 0, 6, 0, 0, 2, 0, 0], SceneInterpolation.CubicSpline),
                        new SceneTransformTrack(0, SceneTransformProperty.Rotation, [1, 3], [0, 0, 0, 1, 0, 0, 1, 0]),
                        new SceneTransformTrack(0, SceneTransformProperty.Scale, [1, 3], [2, 3, 4, 4, 5, 6],
                            SceneInterpolation.Step)
                    ])
            ],
            Triangle(targets: [target]));
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
        var matrices = pose.LocalMatrices.ToArray();
        var positions = pose.GetWorldPositions(0).ToArray();
        var morph = pose.GetMorphWeights(0).ToArray();
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, time)], time, TestContext.Current.CancellationToken);
        Assert.Equal(matrices, pose.LocalMatrices.ToArray());
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(morph, pose.GetMorphWeights(0).ToArray());
    }

    /// <summary>Unrelated scale channels do not dilute translation, and each property retains its authored remainder.</summary>
    [Fact]
    public void IndependentPropertiesBlendTheirOwnAuthoredRest()
    {
        var source = new ModelDocument("fixture", "layers", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("node", new SceneTrs(new Vector3(10, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
            ],
            [Triangle()], animations:
            [
                new SceneAnimation("same", [],
                    transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [20, 0, 0])]),
                new SceneAnimation("same", [],
                    transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0], [5, 1, 1])])
            ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 0, .75f)], 12,
            TestContext.Current.CancellationToken);
        Near(new Vector3(12.5f, 0, 0), pose.GetWorldPositions(0).Span[0]);
        Near(new Vector3(16.5f, 0, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(12, pose.PresentationTimeSeconds);
        Assert.True(pose.IsLayeredPose);
        Assert.Null(pose.ClipIndex);
        Assert.Null(pose.AuthoredDurationSeconds);
        Assert.Equal(0, pose.SampleTimeSeconds);
    }

    /// <summary>Normal mixing supplies rest only below unit total and normalizes weights above it.</summary>
    /// <param name="firstWeight">Contribution of the twenty-unit sample.</param>
    /// <param name="secondWeight">Contribution of the forty-unit sample.</param>
    /// <param name="expected">Independent weighted translation including ten-unit rest.</param>
    [Theory]
    [InlineData(.25f, .25f, 20)]
    [InlineData(1, 1, 30)]
    [InlineData(1, 3, 35)]
    [InlineData(0, .5f, 25)]
    [InlineData(0, 0, 10)]
    public void OverlappingTranslationsNormalizePerProperty(float firstWeight, float secondWeight, float expected)
    {
        var source = new ModelDocument("fixture", "layers", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("node", new SceneTrs(new Vector3(10, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
            ],
            [Triangle()], animations:
            [
                new SceneAnimation("same", [],
                    transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [20, 0, 0])]),
                new SceneAnimation("same", [],
                    transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [40, 0, 0])])
            ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose,
            [new SceneAnimationLayer(0, 0, firstWeight), new SceneAnimationLayer(1, 0, secondWeight)], 0,
            TestContext.Current.CancellationToken);
        Assert.Equal(expected, pose.GetWorldPositions(0).Span[0].X);
    }

    /// <summary>
    ///     Different times from the same exact source clip remain distinct, and a later sample never accumulates prior
    ///     state.
    /// </summary>
    [Fact]
    public void RepeatedClipIdentityUsesIndependentTimesAndResetsEveryEvaluation()
    {
        var source = Single([
            new SceneAnimation("clip", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 4], [0, 0, 0, 8, 0, 0])])
        ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, ScenePoseEvaluator.DefaultMaxBufferBytes,
            TestContext.Current.CancellationToken, 2);
        SceneAnimationLayer[] layers = [new(0, 1), new(0, 3)];
        evaluator.EvaluateLayers(pose, layers, 8, TestContext.Current.CancellationToken);
        Assert.Equal(4, pose.GetWorldPositions(0).Span[0].X);
        Assert.Equal(layers, pose.AnimationLayers);
        layers[0] = new SceneAnimationLayer(0, 0);
        Assert.Equal(1, pose.AnimationLayers[0].TimeSeconds);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(0, 0)], 9,
            TestContext.Current.CancellationToken);
        Assert.Equal(0, pose.GetWorldPositions(0).Span[0].X);
        evaluator.EvaluateClip(pose, 0, 3, TestContext.Current.CancellationToken);
        Assert.False(pose.IsLayeredPose);
        Assert.Equal(0, pose.ClipIndex);
        Assert.Equal(new SceneAnimationLayer(0, 3), Assert.Single(pose.AnimationLayers));
    }

    /// <summary>Rotations follow the short arc between antipodal representations instead of averaging quaternion components.</summary>
    [Fact]
    public void RotationLayersUseShortestSphericalArcAndAuthoredRemainder()
    {
        var root = MathF.Sqrt(.5f);
        var source = Single(
        [
            new SceneAnimation("quarter", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0], [0, 0, root, root])]),
            new SceneAnimation("opposite sign", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0], [0, 0, -root, -root])]),
            new SceneAnimation("half", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0], [0, 0, 1, 0])])
        ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0)], 0,
            TestContext.Current.CancellationToken);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f)], 0, TestContext.Current.CancellationToken);
        Near(new Vector3(root, root, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, 3), new SceneAnimationLayer(2, 0)], 0,
            TestContext.Current.CancellationToken);
        Near(new Vector3(-.38268343f, .9238795f, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Full matrix mixing retains shear and independent matrix interpolation policies without TRS decomposition.</summary>
    [Fact]
    public void MatrixLayersBlendShearAndUseIndependentChannelTimes()
    {
        var original = Matrix4x4.Identity;
        original.M12 = 2;
        original.M41 = 4;
        var first = original;
        first.M12 = 6;
        first.M41 = 12;
        var last = original;
        last.M12 = 10;
        last.M41 = 20;
        var source = new ModelDocument("fixture", "matrix", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", original, meshIndex: 0)], [Triangle()], animations:
            [
                new SceneAnimation("matrix", [],
                    matrixTracks:
                    [new SceneMatrixTrack(0, [0, 2], [original, first], SceneMatrixInterpolation.NextKey)]),
                new SceneAnimation("matrix", [],
                    matrixTracks:
                    [new SceneMatrixTrack(0, [0, 2], [original, last], SceneMatrixInterpolation.LinearClamped)])
            ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 2, .25f)], 3,
            TestContext.Current.CancellationToken);
        Assert.Equal(5, pose.LocalMatrices.Span[0].M12);
        Assert.Equal(10, pose.LocalMatrices.Span[0].M41);
        Near(new Vector3(11, 5, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 2)], 4,
            TestContext.Current.CancellationToken);
        Near(new Vector3(17, 8, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Layered morphs deform before skinning, while independently animated joints affect the same final sample.</summary>
    [Fact]
    public void MixedMorphAndJointChannelsKeepMorphBeforeSkin()
    {
        var target = new SceneMorphTarget("face", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = new ModelDocument("fixture", "skin", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("joint", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)),
                new SceneNode("mesh", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0, skinIndex: 0)
            ],
            [Triangle(Influences([0], [1]), [target])], animations:
            [
                new SceneAnimation("morph", [new SceneMorphTrack(1, 1, [0], [2])]),
                new SceneAnimation("morph and joint", [new SceneMorphTrack(1, 1, [0], [4])],
                    transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0], [2, 3, 1])])
            ],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0)], 0,
            TestContext.Current.CancellationToken);
        Assert.Equal(3, pose.GetMorphWeights(1).Span[0]);
        Near(new Vector3(8, 0, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 0, .25f)], 1,
            TestContext.Current.CancellationToken);
        Assert.Equal(1.5f, pose.GetMorphWeights(1).Span[0]);
        Near(new Vector3(3.125f, 0, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Finite extreme weights and translation values avoid overflow in intermediate normalized arithmetic.</summary>
    [Fact]
    public void LargeOppositeComponentsAndWeightsRemainFinite()
    {
        var source = Single(
        [
            new SceneAnimation("positive", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [float.MaxValue, 0, 0])]),
            new SceneAnimation("negative", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [-float.MaxValue, 0, 0])])
        ]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose,
            [new SceneAnimationLayer(0, 0, float.MaxValue), new SceneAnimationLayer(1, 0, float.MaxValue)], 0,
            TestContext.Current.CancellationToken);
        Near(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }
}
