// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises numeric track participation in the existing complete pose mixer and presentation admission.</summary>
public sealed class SceneCurveTrackLayerTests
{
    /// <summary>Unrelated targets retain independent participation and supply their own rest remainder.</summary>
    [Fact]
    public void IndividualTargetsDoNotDiluteEachOther()
    {
        var source = MorphSource([
            MorphClip(0, 1), MorphClip(1, .8f),
            new SceneAnimation("vector", [new SceneMorphTrack(0, 3, [0], [0, 0, 0])])
        ]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 0, .75f)], 3,
            token);
        Weights(pose, .4f, .7f, .6f);
        evaluator.EvaluateLayers(pose,
        [
            new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 0, .5f), new SceneAnimationLayer(2, 0, .25f)
        ], 4, token);
        Weights(pose, .35f, .5f, .45f);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 0, .75f)], 5,
            token);
        Weights(pose, .4f, .7f, .6f);
        Assert.Equal(5, pose.PresentationTimeSeconds);
    }

    /// <summary>Complete vectors and individual targets share a target's normalization while untargeted weights keep defaults.</summary>
    [Fact]
    public void VectorAndIndividualLayersNormalizeOverweightAndReset()
    {
        var source = MorphSource([
            MorphClip(0, 1), new SceneAnimation("vector", [new SceneMorphTrack(0, 3, [0], [-1, .8f, .2f])])
        ]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, 3), new SceneAnimationLayer(1, 0)], 0, token);
        Weights(pose, .5f, .8f, .2f);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, 0), new SceneAnimationLayer(1, 0, 0)], 1, token);
        Weights(pose, .2f, .4f, .6f);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Weights(pose, 1, .4f, .6f);
    }

    /// <summary>Extreme finite layer weights and opposite values retain finite independent averages.</summary>
    [Fact]
    public void IndividualTargetWeightsUseDoubleAccumulation()
    {
        var source = MorphSource([MorphClip(0, float.MaxValue), MorphClip(0, -float.MaxValue)]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose,
            [new SceneAnimationLayer(0, 0, float.MaxValue), new SceneAnimationLayer(1, 0, float.MaxValue)], 0, token);
        Weights(pose, 0, .4f, .6f);
    }

    /// <summary>Euler and quaternion layers share the existing shortest-arc rotation contribution.</summary>
    [Fact]
    public void EulerLayersBlendWithQuaternionAndAuthoredRest()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ScenePoseTestScenes.Single([
            EulerClip(MathF.PI / 2),
            new SceneAnimation("quaternion", [],
                transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0], [0, 0, 1, 0])])
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f)], 0, token);
        var diagonal = MathF.Sqrt(.5f);
        ScenePoseTestScenes.Near(new Vector3(diagonal, diagonal, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0)], 1, token);
        ScenePoseTestScenes.Near(new Vector3(-diagonal, diagonal, 0), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>An Euler-only layer participates when another clip requires complete transform-basis mixing.</summary>
    [Fact]
    public void EulerOnlyLayerCompletesItsBasisAffectedNode()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ScenePoseTestScenes.Single([
            new SceneAnimation("basis", [],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(10, 0, 0))]),
            EulerClip(MathF.PI / 2)
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0)], 1, token);
        ScenePoseTestScenes.Near(new Vector3(5, 0, 0), pose.GetWorldPositions(0).Span[0]);
        ScenePoseTestScenes.Near(new Vector3(5.5f, .5f, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(1, 0)], 2, token);
        ScenePoseTestScenes.Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Cross-clip Euler and full-matrix ownership conflicts cannot replace a published pose.</summary>
    [Fact]
    public void EulerMatrixConflictPreservesPublishedPose()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ScenePoseTestScenes.Single([
            EulerClip(MathF.PI / 2),
            new SceneAnimation("matrix", [],
                matrixTracks:
                [new SceneMatrixTrack(0, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey)])
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        var previous = pose.GetWorldPositions(0).ToArray();
        var version = pose.Version;
        Assert.Throws<NotSupportedException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0)], 2, token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(previous, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>Only documents with individual morph drivers allocate the two target-participation banks.</summary>
    [Fact]
    public void IndividualTargetParticipationHasAnExactAdmissionBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(MorphSource([MorphClip(0, 1)]), token);
        // Each bank adds three double participation weights to its legacy 281-byte three-target payload.
        var pose = evaluator.CreateWorkspace(0, 610, token);
        Assert.Equal(610, pose.BufferByteCount);
        Assert.Throws<InvalidOperationException>(() => evaluator.CreateWorkspace(0, 609, token));
        var legacy =
            new ScenePoseEvaluator(
                MorphSource([new SceneAnimation("vector", [new SceneMorphTrack(0, 3, [0], [1, 0, 0])])]), token);
        Assert.Equal(562, legacy.CreateWorkspace(0, 562, token).BufferByteCount);
    }

    /// <summary>Euler orientation in billboard ancestry stays explicitly unsupported until camera-facing parity exists.</summary>
    [Fact]
    public void EulerAncestryCannotBypassBillboardAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("fixture", "billboard", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1]),
                new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            ],
            [ScenePoseTestScenes.Triangle()], animations: [EulerClip(MathF.PI / 2)]);
        _ = new ScenePoseEvaluator(source, token);
        var error = Assert.Throws<NotSupportedException>(() => new ScenePresentationWorkspace(source, 0, token));
        Assert.Contains("basis-changing", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Checks three independently calculated morph weights at ordinary single-precision tolerance.</summary>
    /// <param name="pose">The complete published sample.</param>
    /// <param name="first">Expected first target.</param>
    /// <param name="second">Expected second target.</param>
    /// <param name="third">Expected third target.</param>
    private static void Weights(ScenePoseWorkspace pose, float first, float second, float third)
    {
        var values = pose.GetMorphWeights(0).Span;
        Assert.Equal(3, values.Length);
        Assert.InRange(MathF.Abs(values[0] - first), 0, .000001f);
        Assert.InRange(MathF.Abs(values[1] - second), 0, .000001f);
        Assert.InRange(MathF.Abs(values[2] - third), 0, .000001f);
    }

    /// <summary>Creates an independent scalar target driver without inventing keys for other targets.</summary>
    /// <param name="target">The exact mesh target ordinal.</param>
    /// <param name="value">The held authored weight.</param>
    /// <returns>A one-channel clip.</returns>
    private static SceneAnimation MorphClip(int target, float value)
    {
        return new SceneAnimation("individual", [],
            morphTargetTracks: [new SceneMorphTargetTrack(0, target, new SceneCurve(1, [0], [value]))]);
    }

    /// <summary>Creates an exact positive-radian Z rotation with constant zero X/Y angles.</summary>
    /// <param name="angle">The held Z-axis angle.</param>
    /// <returns>A clip targeting node zero.</returns>
    private static SceneAnimation EulerClip(float angle)
    {
        return new SceneAnimation("Euler", [], eulerRotationTracks:
        [
            new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, new SceneCurve(1, [0], [0]),
                new SceneCurve(1, [0], [0]),
                new SceneCurve(1, [0], [angle]))
        ]);
    }

    /// <summary>Builds a single placed triangle with three relative targets and nonzero authored instance defaults.</summary>
    /// <param name="clips">The exact clips to evaluate.</param>
    /// <returns>An immutable fixture with independent XYZ target deltas.</returns>
    private static ModelDocument MorphSource(IEnumerable<SceneAnimation> clips)
    {
        return new ModelDocument("fixture", "morphs",
            [new SceneDefinition("scene", [0])], [
                new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                    meshIndex: 0, morphWeights: [.2f, .4f, .6f])
            ], [
                ScenePoseTestScenes.Triangle(targets:
                [
                    new SceneMorphTarget("X", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]),
                    new SceneMorphTarget("Y", [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY]),
                    new SceneMorphTarget("Z", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])
                ])
            ], animations: clips);
    }
}
