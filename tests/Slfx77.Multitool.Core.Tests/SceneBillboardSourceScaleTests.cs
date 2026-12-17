// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks separated source-scale facts and native admission without inventing nonpositive engine behavior.</summary>
public sealed class SceneBillboardSourceScaleTests
{
    /// <summary>Nonfinite scalars cannot become an exact source declaration.</summary>
    /// <param name="value">The invalid source scalar.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonfiniteSourceScaleIsRejected(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboardSourceScale(value));
    }

    /// <summary>The contract preserves signed zero and text exactly while rejecting undefined provenance.</summary>
    [Fact]
    public void SourceFactsRemainIndependentFromFacingEvidence()
    {
        var negativeZero = BitConverter.Int64BitsToDouble(long.MinValue);
        const string evidence = " \tstored scalar\r\nκ  ";
        var value = new SceneBillboardSourceScale(negativeZero, SceneValueProvenance.ReverseEngineered, evidence);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(value.RestWorldScale));
        Assert.Equal(evidence, value.Evidence);
        Assert.Equal(SceneValueProvenance.ReverseEngineered, value.Provenance);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboardSourceScale(1, (SceneValueProvenance)999));
        Assert.Null(Plane().SourceScale);
    }

    /// <summary>Identical matrices do not make positive source scale and negative source scale interchangeable.</summary>
    [Fact]
    public void MatrixHandednessDoesNotSupplyTheSourceScalar()
    {
        var matrix = Matrix4x4.CreateScale(-1);
        var positive = Plane(new SceneBillboardSourceScale(1));
        var negative = Plane(new SceneBillboardSourceScale(-1));
        var camera = new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY);
        Assert.Equal(Matrix4x4.Identity, SceneBillboardEvaluator.Evaluate(positive, matrix, camera));
        Assert.Throws<NotSupportedException>(() => SceneBillboardEvaluator.Evaluate(negative, matrix, camera));
        Assert.Equal(Matrix4x4.CreateScale(-1), matrix);
        Assert.Equal(1, positive.SourceScale!.RestWorldScale);
        Assert.Equal(-1, negative.SourceScale!.RestWorldScale);
    }

    /// <summary>The near-camera early-return branch cannot hide a declared unsupported source scalar.</summary>
    /// <param name="value">The finite nonpositive rest scalar.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void NonpositiveSourceScaleIsRejectedBeforeDistanceFallback(double value)
    {
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true,
            Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.NodeUp, null,
            unfacedDistanceSquared: 1) { SourceScale = new SceneBillboardSourceScale(value) };
        var camera = new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);
        Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(billboard, Matrix4x4.Identity, camera));
        Assert.Throws<NotSupportedException>(() => new ScenePresentationWorkspace(
            Document([new SceneNode("card", Matrix4x4.Identity) { Billboard = billboard }]), 0,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Two negative authored local factors can have a declared positive world scalar at the billboard occurrence.</summary>
    [Fact]
    public void PositiveWorldScalarDoesNotBecomeALocalScaleRestriction()
    {
        var source = Document([
            new SceneNode("parent", Matrix4x4.CreateScale(-2), [1]),
            new SceneNode("card", Matrix4x4.CreateScale(-.5f)) { Billboard = Plane(new SceneBillboardSourceScale(1)) }
        ]);
        var workspace = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        Assert.True(workspace.RequiresCamera);
        Assert.Equal(Matrix4x4.CreateScale(-.5f), source.Nodes[1].LocalTransform);
    }

    /// <summary>A positive rest value does not qualify a driven scale channel, even one whose stated values are positive.</summary>
    [Fact]
    public void AnimatedAncestorScaleNeedsIndependentSampledEvidence()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 2, 2]);
        var source = Document([
            new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1]),
            new SceneNode("card", Matrix4x4.Identity) { Billboard = Plane(new SceneBillboardSourceScale(1)) }
        ], [new SceneAnimation("scale", [], transformTracks: [track])]);
        var affected =
            SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(source, TestContext.Current.CancellationToken);
        Assert.True(affected[0]);
        Assert.True(affected[1]);
        var error = Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
        Assert.Contains("sampled source-scale", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Source scalar admission does not prohibit ordinary animation that leaves its value unchanged.</summary>
    [Fact]
    public void TranslationRotationAndUndrivenScaleRemainAdmitted()
    {
        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 1, 0, 0]);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3]);
        var scale = new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
            state: SceneAnimationChannelState.NotDriven);
        var source = Document([
            new SceneNode("card", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
                { Billboard = Plane(new SceneBillboardSourceScale(1)) }
        ], [new SceneAnimation("move", [], transformTracks: [rotation, translation, scale])]);
        Assert.False(Assert.Single(
            SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(source, TestContext.Current.CancellationToken)));
        Assert.True(new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken).RequiresCamera);
    }

    /// <summary>Matrix-channel endpoints need a full supported basis-preservation proof, not a positive determinant check.</summary>
    /// <param name="basisChanges">Whether the second matrix changes the basis rather than only translation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MatrixAnimationUsesExistingBasisAdmission(bool basisChanges)
    {
        var end = basisChanges ? Matrix4x4.CreateScale(2) : Matrix4x4.CreateTranslation(1, 2, 3);
        var track = new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, end], SceneMatrixInterpolation.LinearClamped);
        var source = Document(
            [new SceneNode("card", Matrix4x4.Identity) { Billboard = Plane(new SceneBillboardSourceScale(1)) }],
            [new SceneAnimation("matrix", [], matrixTracks: [track])]);
        Assert.Equal(basisChanges, Assert.Single(SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(source,
            TestContext.Current.CancellationToken)));
        if (basisChanges)
        {
            Assert.Throws<NotSupportedException>(() =>
                new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.True(new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken)
                .RequiresCamera);
        }
    }

    /// <summary>An unrelated scene's scale changes cannot invalidate a selected static occurrence.</summary>
    [Fact]
    public void AnimationPropagationPreservesOccurrenceAndSceneIdentity()
    {
        var nodes = new SceneNode[]
        {
            new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [2]),
            new("same", Matrix4x4.Identity) { Billboard = Plane(new SceneBillboardSourceScale(1)) },
            new("same", Matrix4x4.Identity) { Billboard = Plane(new SceneBillboardSourceScale(1)) }
        };
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [2, 2, 2]);
        var source = new ModelDocument("fixture", "occurrences",
            [new SceneDefinition("animated", [0]), new SceneDefinition("static", [1])], nodes, [],
            animations: [new SceneAnimation("scale", [], transformTracks: [track])]);
        var affected =
            SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(source, TestContext.Current.CancellationToken);
        Assert.True(affected[0]);
        Assert.False(affected[1]);
        Assert.True(affected[2]);
        Assert.True(new ScenePresentationWorkspace(source, 1, TestContext.Current.CancellationToken).RequiresCamera);
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation returns no partial source-scale analysis.</summary>
    [Fact]
    public void CancellationStopsSourceScaleAnalysis()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(
            Document(
                [new SceneNode("card", Matrix4x4.Identity) { Billboard = Plane(new SceneBillboardSourceScale(1)) }]),
            canceled.Token));
    }

    /// <summary>Creates an existing camera-plane rule with optional separate source-scalar evidence.</summary>
    /// <param name="scale">The occurrence's optional rest world scalar.</param>
    /// <returns>An immutable source declaration.</returns>
    private static SceneBillboard Plane(SceneBillboardSourceScale? scale = null)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera) { SourceScale = scale };
    }

    /// <summary>Creates a one-root presentation scene without fabricating render geometry.</summary>
    /// <param name="nodes">Exact node occurrences.</param>
    /// <param name="clips">Optional animation channels.</param>
    /// <returns>The immutable scene for actual presentation admission.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneAnimation>? clips = null)
    {
        return new ModelDocument("fixture", "source-scale", [new SceneDefinition("scene", [0])], nodes, [],
            animations: clips);
    }
}
