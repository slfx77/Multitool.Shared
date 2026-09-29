// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks whole-domain orientation proofs without substituting sampled key signs for continuous bounds.</summary>
public sealed class SceneTransformOrientationTests
{
    private static readonly int[] NegativePositive = [-1, 1];
    private static readonly int[] PositiveNegative = [1, -1];
    private static readonly int[] UnprovedPair = [0, 0];

    /// <summary>Repeated reflections compose through ancestors and an explicit output parent.</summary>
    [Fact]
    public void HierarchyAndOutputRootComposeIndependentSigns()
    {
        var source = Document([Node(new Vector3(-1, 1, 1), [1]), Node(new Vector3(-1, 1, 1))]);
        Assert.Equal(NegativePositive, Evaluate(source));
        Assert.Equal(PositiveNegative, Evaluate(source, Matrix4x4.CreateScale(-1, 1, 1)));
        Assert.Equal(UnprovedPair, Evaluate(source, Matrix4x4.CreateScale(0, 1, 1)));
    }

    /// <summary>Endpoint or Bezier-hull bounds establish the whole scale interval, including held endpoint regions.</summary>
    /// <param name="interpolation">The ordinary interpolation whose complete convex hull is qualified.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public void PositiveScaleHullsRemainPositive(SceneInterpolation interpolation)
    {
        float[] values = interpolation == SceneInterpolation.CubicSpline
            ? [0, 0, 0, 1, 1, 1, 0.5f, 0, 0, 0.5f, 0, 0, 2, 1, 1, 0, 0, 0]
            : [1, 1, 1, 2, 1, 1];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], values, interpolation);
        var source = Document([Node(Vector3.One)], [new SceneAnimation("scale", [], transformTracks: [track])]);
        Assert.Equal(1, Assert.Single(Evaluate(source)));
        Assert.Equal(values, track.Values);
    }

    /// <summary>Positive endpoint scales do not certify a cubic that crosses zero between its keys.</summary>
    [Fact]
    public void CubicInteriorReflectionRemainsUnproved()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1],
            [0, 0, 0, 1, 1, 1, -12, 0, 0, 12, 0, 0, 1, 1, 1, 0, 0, 0], SceneInterpolation.CubicSpline);
        var source = Document([Node(Vector3.One, [1]), Node(Vector3.One)],
            [new SceneAnimation("overshoot", [], transformTracks: [track])]);
        Assert.Equal(UnprovedPair, Evaluate(source));
    }

    /// <summary>Every clip is included; a constant negative scale in another clip invalidates a positive rest proof.</summary>
    [Fact]
    public void OppositeClipSignCannotUseRestOrientation()
    {
        var positive = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 1, 1]);
        var negative = new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [-1, 1, 1]);
        var source = Document([Node(Vector3.One)],
        [
            new SceneAnimation("positive", [], transformTracks: [positive]),
            new SceneAnimation("negative", [], transformTracks: [negative])
        ]);
        Assert.Equal(0, Assert.Single(Evaluate(source)));
    }

    /// <summary>Positive source spline controls do not acquire an unsupported source-curve proof.</summary>
    [Fact]
    public void SourceSplineRemainsExplicitlyUnproved()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [], SceneInterpolation.BSpline,
            spline: new SceneBSplineCurve(1, 3, 0, 1, [1, 1, 1, 2, 1, 1]));
        Assert.Equal(0, Assert.Single(Evaluate(Document([Node(Vector3.One)],
            [new SceneAnimation("source", [], transformTracks: [track])]))));
    }

    /// <summary>Positive matrix keys and positive post-transform bases remain separate unimplemented domain proofs.</summary>
    [Fact]
    public void MatrixCurvesAndPostTransformsAreNotInferredFromKeys()
    {
        var nodes = new[] { Node(Vector3.One) };
        var matrix = new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateScale(-1, -1, 1)],
            SceneMatrixInterpolation.LinearClamped);
        Assert.Equal(0,
            Assert.Single(Evaluate(Document(nodes, [new SceneAnimation("matrix", [], matrixTracks: [matrix])]))));
        Assert.Equal(0, Assert.Single(Evaluate(Document(nodes,
            [new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, Matrix4x4.Identity)])]))));
    }

    /// <summary>Normalized shortest-path rotations retain orientation while component curves can reach zero.</summary>
    [Fact]
    public void RotationPoliciesNeedTheirOwnNonzeroDomain()
    {
        var ordinary = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 1, 0, 0]);
        var cubic = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0],
            SceneInterpolation.CubicSpline);
        Assert.Equal(1,
            Assert.Single(Evaluate(Document([Node(Vector3.One)],
                [new SceneAnimation("rotation", [], transformTracks: [ordinary])]))));
        Assert.Equal(0,
            Assert.Single(Evaluate(Document([Node(Vector3.One)],
                [new SceneAnimation("zero", [], transformTracks: [cubic])]))));
        var axis = new SceneCurve(1, [0, 1], [0, 1]);
        Assert.Equal(0, Assert.Single(Evaluate(Document([Node(Vector3.One)],
        [
            new SceneAnimation("Euler", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, axis, axis, axis)])
        ]))));
    }

    /// <summary>Camera-dependent source reflection and unknown facing invalidate the whole descendant path.</summary>
    /// <param name="reflection">Whether the source explicitly declares a post-facing reflection.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BillboardAncestryRemainsUnproved(bool reflection)
    {
        var billboard = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, 42, null, null, null, null,
            reflection ? Vector3.UnitX : null);
        var parent = new SceneNode("parent", Matrix4x4.Identity, [1]) { Billboard = billboard };
        Assert.Equal(UnprovedPair, Evaluate(Document([parent, Node(Vector3.One)])));
    }

    /// <summary>Cancellation is observed before publishing any proof.</summary>
    [Fact]
    public void CancellationReturnsNoPartialProof()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneTransformOrientation.Evaluate(
            Document([Node(Vector3.One)]), token: cancellation.Token));
    }

    /// <summary>Creates an authored TRS node with optional exact child identities.</summary>
    /// <param name="scale">The rest scale.</param>
    /// <param name="children">The child domain.</param>
    /// <returns>An immutable node.</returns>
    private static SceneNode Node(Vector3 scale, IEnumerable<int>? children = null)
    {
        return new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, scale), children);
    }

    /// <summary>Creates one hierarchy rooted at node zero without adding geometry to a transform-only test.</summary>
    /// <param name="nodes">The exact node domain.</param>
    /// <param name="animations">Independent clips.</param>
    /// <returns>The immutable document.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "orientation", [new SceneDefinition("scene", [0])], nodes, [],
            animations: animations);
    }

    /// <summary>Validates the public helper's required input before evaluating the orientation proof.</summary>
    /// <param name="document">The test source.</param>
    /// <param name="root">An actual output parent.</param>
    /// <returns>The signed proof per node.</returns>
    private static int[] Evaluate(ModelDocument document, Matrix4x4? root = null)
    {
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        return SceneTransformOrientation.Evaluate(document, root, TestContext.Current.CancellationToken);
    }
}
