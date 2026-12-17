using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks constant post-transforms against independent between-key coordinates and authored rest.</summary>
public sealed class SceneTransformBasisTests
{
    private static readonly float[] RotationTimes = [0, 2];
    private static readonly float[] RotationValues = [0, 0, 0, 1, 0, 0, 1, 0];
    private static readonly float[] TranslationValues = [2, 3, 4, 6, 7, 8];

    private static readonly Matrix4x4 PostTransform = new(
        1, 2, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        7, 11, 13, 1);

    /// <summary>Source quaternion interpolation precedes shear and translation, then the original parent placement.</summary>
    [Fact]
    public void BetweenKeyRotationAppliesPostTransformAfterSampledTrs()
    {
        var rotation = new SceneTransformTrack(1, SceneTransformProperty.Rotation, RotationTimes, RotationValues);
        var translation =
            new SceneTransformTrack(1, SceneTransformProperty.Translation, RotationTimes, TranslationValues);
        var source = new ModelDocument("fixture", "basis", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("parent", Matrix4x4.CreateTranslation(100, 200, 300), [1]),
                new SceneNode("child", new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0)
            ],
            [Triangle()], animations:
            [
                new SceneAnimation("clip", [], transformTracks: [rotation, translation],
                    transformBases: [new SceneTransformBasis(1, PostTransform)])
            ]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);

        evaluator.EvaluateClip(pose, 0, .5f, TestContext.Current.CancellationToken);

        // At one quarter of the interval the source rotation is 45 degrees, not a matrix-key lerp.
        var root = MathF.Sqrt(2);
        Near(new Vector3(110, 221, 318), pose.GetWorldPositions(0).Span[0]);
        Near(new Vector3(110 + root, 221 + 3 * root, 318), pose.GetWorldPositions(0).Span[1]);
        Near(new Vector3(110 - 3 / root, 221 - 3 / root, 318), pose.GetWorldPositions(0).Span[2]);
        var matrices = pose.LocalMatrices.ToArray();
        var positions = pose.GetWorldPositions(0).ToArray();
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .5f)], 7, TestContext.Current.CancellationToken);
        Assert.Equal(matrices, pose.LocalMatrices.ToArray());
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(RotationTimes, rotation.Times);
        Assert.Equal(RotationValues, rotation.Values);
        Assert.Equal(TranslationValues, translation.Values);
        Assert.Equal(PostTransform, source.Animations[0].TransformBases[0].PostTransform);
    }

    /// <summary>A basis-only clip uses all authored components and never contaminates rest or a different clip.</summary>
    [Fact]
    public void BasisOnlyClipResetsAcrossRestAndPlainClipSwitches()
    {
        var rest = new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, new Vector3(2, 3, 4));
        var source = new ModelDocument("fixture", "basis", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", rest, meshIndex: 0)], [Triangle()], animations:
            [
                new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, PostTransform)]),
                new SceneAnimation("plain", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [10, 20, 30])])
            ]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);

        evaluator.EvaluateClip(pose, 0, 123, TestContext.Current.CancellationToken);
        Near(new Vector3(8, 15, 16), pose.GetWorldPositions(0).Span[0]);
        Near(new Vector3(10, 19, 16), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(rest.ToMatrix(), pose.LocalMatrices.Span[0]);
        Near(new Vector3(3, 2, 3), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateClip(pose, 1, 123, TestContext.Current.CancellationToken);
        Near(new Vector3(12, 20, 30), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        Near(new Vector3(10, 19, 16), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(rest, source.Nodes[0].LocalTrs);
        Assert.Empty(source.Animations[0].TransformTracks);
        Assert.Empty(source.Animations[0].MatrixTracks);
    }

    /// <summary>Clip construction owns its basis sequence, and neither matrix copies nor mutable interfaces change it.</summary>
    [Fact]
    public void BasisSequenceAndMatrixAreOwnedAndReadOnly()
    {
        var matrix = PostTransform;
        var basis = new SceneTransformBasis(0, matrix);
        SceneTransformBasis[] input = [basis];
        var clip = new SceneAnimation("basis", [], transformBases: input);

        matrix.M12 = 99;
        input[0] = new SceneTransformBasis(1, Matrix4x4.Identity);
        var exposedCopy = basis.PostTransform;
        exposedCopy.M41 = 99;
        Assert.NotEqual(matrix, basis.PostTransform);
        Assert.NotEqual(exposedCopy, basis.PostTransform);
        Assert.Equal(0, basis.NodeIndex);
        Assert.Equal(PostTransform, basis.PostTransform);
        Assert.Same(basis, Assert.Single(clip.TransformBases));
        var mutable = Assert.IsAssignableFrom<IList<SceneTransformBasis>>(clip.TransformBases);
        Assert.True(mutable.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => mutable[0] = input[0]);
        Assert.Throws<NotSupportedException>(() => mutable.Add(input[0]));
        Assert.Throws<NotSupportedException>(mutable.Clear);
        Assert.Throws<ArgumentException>(() => new SceneAnimation("invalid", [], transformBases: [null!]));
        Assert.Empty(new SceneAnimation("plain", []).TransformBases);
    }
}
