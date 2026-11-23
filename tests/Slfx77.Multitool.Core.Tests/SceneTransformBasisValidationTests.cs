using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks basis domains, matrix ownership, workspace budgets and atomic publication.</summary>
public sealed class SceneTransformBasisValidationTests
{
    private static readonly float[] SingleTime = [0];
    private static readonly Matrix4x4[] IdentityMatrix = [Matrix4x4.Identity];

    /// <summary>Bases require an exact existing node, regardless of whether the clip has component channels.</summary>
    /// <param name="nodeIndex">The index outside the single-node fixture.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void InvalidBasisNodeIsRejected(int nodeIndex)
    {
        var source = Single([
            new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(nodeIndex, Matrix4x4.Identity)])
        ]);

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(source, TestContext.Current.CancellationToken));
    }

    /// <summary>Nonfinite and projective corrections are rejected without silently repairing their matrix values.</summary>
    /// <param name="invalidKind">The nonfinite or non-affine matrix component to exercise.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void NonfiniteAndNonAffineBasesAreRejected(int invalidKind)
    {
        var matrix = Matrix4x4.Identity;
        switch (invalidKind)
        {
            case 0: matrix.M11 = float.NaN; break;
            case 1: matrix.M41 = float.PositiveInfinity; break;
            case 2: matrix.M23 = float.NegativeInfinity; break;
            case 3: matrix.M14 = 1; break;
            case 4: matrix.M34 = 1; break;
            case 5: matrix.M44 = 0; break;
        }

        var source = Single([new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, matrix)])]);

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(source, TestContext.Current.CancellationToken));
    }

    /// <summary>Matrix-only targets, repeated bases and competing matrix tracks cannot acquire inferred component semantics.</summary>
    [Fact]
    public void MissingAuthoredComponentsAndDuplicateMatrixOwnershipAreRejected()
    {
        var basis = new SceneTransformBasis(0, Matrix4x4.Identity);
        var matrixOnly = new ModelDocument("fixture", "matrix", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [Triangle()],
            animations: [new SceneAnimation("basis", [], transformBases: [basis])]);
        var duplicate = Single([new SceneAnimation("basis", [], transformBases: [basis, basis])]);
        var conflict = Single([
            new SceneAnimation("basis", [], matrixTracks:
                [new SceneMatrixTrack(0, SingleTime, IdentityMatrix, SceneMatrixInterpolation.LinearClamped)],
                transformBases: [basis])
        ]);

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(matrixOnly, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(duplicate, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(conflict, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Translation-only bases preserve billboard facing; basis-changing corrections remain unsupported on either
    ///     ancestry target.
    /// </summary>
    /// <param name="nodeIndex">The basis target, either the parent or the billboard itself.</param>
    /// <param name="changesBasis">Whether the correction changes scale instead of only the pivot.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void BasisOnlyBillboardAncestryRetainsTranslationAdmission(int nodeIndex, bool changesBasis)
    {
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var source = new ModelDocument("fixture", "billboard", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("parent", rest, [1]),
                new SceneNode("card", rest, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            ],
            [Triangle()], animations:
            [
                new SceneAnimation("basis", [], transformBases:
                [
                    new SceneTransformBasis(nodeIndex, changesBasis
                        ? Matrix4x4.CreateScale(2)
                        : Matrix4x4.CreateTranslation(1, 0, 0))
                ])
            ]);

        SceneValidation.Validate(source, TestContext.Current.CancellationToken);

        if (changesBasis)
        {
            Assert.Throws<NotSupportedException>(() =>
                new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.True(new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken)
                .HasPreviewGeometry);
        }
    }

    /// <summary>Positive matrix and basis layers conflict, while either disabled source contributes no ownership.</summary>
    [Fact]
    public void MatrixAndBasisLayerConflictPreservesPublishedPose()
    {
        var source = Single(
        [
            new SceneAnimation("matrix", [], matrixTracks:
                [new SceneMatrixTrack(0, SingleTime, IdentityMatrix, SceneMatrixInterpolation.LinearClamped)]),
            new SceneAnimation("basis", [],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(7, 0, 0))])
        ]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, 0), new SceneAnimationLayer(1, 0)], 5,
            TestContext.Current.CancellationToken);
        var matrices = pose.LocalMatrices;
        var positions = pose.GetWorldPositions(0);
        var layers = pose.AnimationLayers;
        SceneAnimationLayer[] conflict = [new(0, 0), new(1, 0)];

        Assert.Throws<NotSupportedException>(() =>
            ScenePoseEvaluator.ValidateLayers(source, conflict, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() =>
            evaluator.EvaluateLayers(pose, conflict, 6, TestContext.Current.CancellationToken));
        Assert.Equal(1, pose.Version);
        Assert.Equal(5, pose.PresentationTimeSeconds);
        Assert.Equal(7, matrices.Span[0].M41);
        Assert.Equal(new Vector3(8, 0, 0), positions.Span[1]);
        Assert.Equal(new SceneAnimationLayer(1, 0), layers[1]);
        ScenePoseEvaluator.ValidateLayers(source, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0, 0)],
            TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0, 0)], 7,
            TestContext.Current.CancellationToken);
        Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[0]);
    }

    /// <summary>Post-multiplication overflow and cancellation leave the prior numeric bank and layer identity published.</summary>
    [Fact]
    public void BasisArithmeticFailureAndCancellationDoNotPublishPartialPose()
    {
        var source = Single(
        [
            new SceneAnimation("good", [],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(5, 7, 0))]),
            new SceneAnimation("overflow", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Scale, SingleTime, [2, 1, 1])],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateScale(float.MaxValue, 1, 1))])
        ]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .25f)], 7, TestContext.Current.CancellationToken);
        var matrices = pose.LocalMatrices;
        var positions = pose.GetWorldPositions(0);
        var layers = pose.AnimationLayers;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<ArithmeticException>(() =>
            evaluator.EvaluateClip(pose, 1, 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArithmeticException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(1, 0)], 8, TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 0, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0)], 8, cancellation.Token));
        Assert.Equal(1, pose.Version);
        Assert.Equal(7, pose.PresentationTimeSeconds);
        Assert.Equal(5, matrices.Span[0].M41);
        Assert.Equal(new Vector3(6, 7, 0), positions.Span[1]);
        Assert.Equal(new SceneAnimationLayer(0, .25f), Assert.Single(layers));
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(2, pose.Version);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Only documents containing a basis reserve a complete forty-byte TRS scratch value in each node bank.</summary>
    [Fact]
    public void BasisWorkspaceBudgetCountsBothTrsScratchBanks()
    {
        var plain = new ScenePoseEvaluator(Single([
                new SceneAnimation("plain", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, [0, 0, 0])])
            ]),
            TestContext.Current.CancellationToken);
        var basis = new ScenePoseEvaluator(
            Single([new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, Matrix4x4.Identity)])]),
            TestContext.Current.CancellationToken);
        var plainPose = plain.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var basisPose = basis.CreateWorkspace(0, 594, TestContext.Current.CancellationToken);

        // Each ordinary animated bank has 168 node bytes, 36 positions, 12 layer bytes, 40 blend weights and one flag.
        Assert.Equal(514, plainPose.BufferByteCount);
        Assert.Equal(594, basisPose.BufferByteCount);
        Assert.Equal(80, basisPose.BufferByteCount - plainPose.BufferByteCount);
        Assert.Throws<InvalidOperationException>(() =>
            basis.CreateWorkspace(0, 593, TestContext.Current.CancellationToken));
        basis.EvaluateLayers(basisPose, [new SceneAnimationLayer(0, 0)], 0, TestContext.Current.CancellationToken);
        Assert.Equal(Vector3.UnitX, basisPose.GetWorldPositions(0).Span[1]);
    }
}
