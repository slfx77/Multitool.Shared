using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete matrix contributions when positive layers carry transform bases.</summary>
public sealed class SceneTransformBasisLayerTests
{
    private static readonly float[] SingleTime = [0];
    private static readonly float[] QuarterTurn = [0, 0, MathF.Sqrt(.5f), MathF.Sqrt(.5f)];

    private static readonly Matrix4x4 PostTransform = new(
        1, 2, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        7, 11, 0, 1);

    /// <summary>Every contributing clip supplies complete sampled TRS; weights retain rest below one and normalize above it.</summary>
    /// <param name="basisWeight">Weight of the translated, rotated and sheared sample.</param>
    /// <param name="plainWeight">Weight of the plain scale-only sample.</param>
    /// <param name="expectedUnitX">Independent X coordinate of the first unit-axis vertex.</param>
    /// <param name="expectedUnitY">Independent Y coordinate of the second unit-axis vertex.</param>
    [Theory]
    [InlineData(.25f, .25f, 16.25f, 36.5f)]
    [InlineData(1, 3, 17.25f, 37.5f)]
    public void MixedBasisAndPlainLayersBlendFullMatrices(float basisWeight, float plainWeight,
        float expectedUnitX, float expectedUnitY)
    {
        var source = new ModelDocument("fixture", "layers", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("node", new SceneTrs(new Vector3(10, 20, 0), Quaternion.Identity, new Vector3(2, 3, 1)),
                    meshIndex: 0)
            ],
            [Triangle()], animations:
            [
                new SceneAnimation("basis", [], transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, [20, 30, 0]),
                        new SceneTransformTrack(0, SceneTransformProperty.Rotation, SingleTime, QuarterTurn)
                    ],
                    transformBases: [new SceneTransformBasis(0, PostTransform)]),
                new SceneAnimation("plain", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, SingleTime, [4, 5, 1])])
            ]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);

        evaluator.EvaluateLayers(pose,
            [new SceneAnimationLayer(0, 0, basisWeight), new SceneAnimationLayer(1, 0, plainWeight)], 8,
            TestContext.Current.CancellationToken);

        // Basis vertices are (27,81), (27,83), (24,75); plain vertices are (10,20), (14,20), (10,25).
        // Rest vertices are (10,20), (12,20), (10,23).
        Near(new Vector3(14.25f, 35.25f, 0), pose.GetWorldPositions(0).Span[0]);
        Near(new Vector3(expectedUnitX, 35.75f, 0), pose.GetWorldPositions(0).Span[1]);
        Near(new Vector3(13.5f, expectedUnitY, 0), pose.GetWorldPositions(0).Span[2]);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M44);
    }

    /// <summary>A disabled basis cannot switch a node's spherical component blending into matrix blending.</summary>
    [Fact]
    public void ZeroWeightBasisPreservesPlainRotationSlerp()
    {
        var source = Single(
        [
            new SceneAnimation("rotation", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, SingleTime, QuarterTurn)]),
            new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, PostTransform)])
        ]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f), new SceneAnimationLayer(1, 0, 0)], 2,
            TestContext.Current.CancellationToken);

        var root = MathF.Sqrt(.5f);
        Near(new Vector3(root, root, 0), pose.GetWorldPositions(0).Span[1]);
        Near(Vector3.Zero, pose.GetWorldPositions(0).Span[0]);
        var matrices = pose.LocalMatrices.ToArray();
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f)], 3, TestContext.Current.CancellationToken);
        Assert.Equal(matrices, pose.LocalMatrices.ToArray());
    }
}
