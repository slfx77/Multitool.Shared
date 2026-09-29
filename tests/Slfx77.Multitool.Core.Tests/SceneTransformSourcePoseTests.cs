// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source channel states and compressed curves through actual transactional pose evaluation.</summary>
public sealed class SceneTransformSourcePoseTests
{
    /// <summary>Undriven layers contribute no value or blend weight; a held source value needs no synthetic time range.</summary>
    [Fact]
    public void ConstantsAndUndrivenLayersPreserveTheirDifferentMeanings()
    {
        var token = TestContext.Current.CancellationToken;
        var held = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [8, 0, 0]);
        var source = Single([
            new SceneAnimation("held", [], transformTracks: [held]),
            new SceneAnimation("inactive", [], transformTracks: [Undriven(SceneTransformProperty.Translation)])
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 100, token);
        Assert.Equal(8, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 100, 100)], 100,
            token);
        Assert.Equal(2, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateClip(pose, 1, 100, token);
        Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[0]);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.Equal(8, pose.LocalMatrices.Span[0].M41);
        Assert.Empty(held.Times);
        Assert.Empty(held.Values);
    }

    /// <summary>
    ///     Keyed fallbacks remain unchanged source metadata, including outside the key interval where the existing
    ///     endpoint hold applies.
    /// </summary>
    [Fact]
    public void KeyedStaticFallbackDoesNotReplaceValidSamples()
    {
        var token = TestContext.Current.CancellationToken;
        float[] fallback = [99, 0, 0];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 4, 0, 0],
            staticValue: fallback);
        fallback[0] = -99;
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("keyed", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(2, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 10)], 10, token);
        Assert.Equal(4, pose.LocalMatrices.Span[0].M41);
        Assert.Equal(99, track.StaticValue![0]);
    }

    /// <summary>A non-unit authored constant quaternion is retained exactly and normalized only in each sampled pose.</summary>
    [Fact]
    public void StaticRotationNormalizationDoesNotRewriteSource()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [0, 0, 2, 2]);
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("turn", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 12, token);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0)], 0, token);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(2, track.StaticValue![2]);
        Assert.Equal(2, track.StaticValue[3]);
    }

    /// <summary>Constants participate in the existing complete affine basis blend exactly once per layer.</summary>
    [Fact]
    public void ConstantBasisLayersKeepTheirAffineComposition()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Single([
            new SceneAnimation("basis", [], transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
                        state: SceneAnimationChannelState.Constant,
                        staticValue: [8, 0, 0]),
                    Undriven(SceneTransformProperty.Scale)
                ],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(10, 0, 0))])
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.Equal(18, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 10, .25f)], 10, token);
        Assert.Equal(4.5f, pose.LocalMatrices.Span[0].M41);
    }

    /// <summary>
    ///     Undriven components neither require invented TRS decomposition nor conflict with the matrix actually driving a
    ///     node.
    /// </summary>
    [Fact]
    public void UndrivenChannelsDoNotClaimMatrixOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("fixture", "matrix", [new SceneDefinition("scene", [0])],
            [new SceneNode("matrix", Matrix4x4.CreateTranslation(7, 0, 0), meshIndex: 0)], [Triangle()], animations:
            [
                new SceneAnimation("same clip", [], transformTracks: [Undriven(SceneTransformProperty.Rotation)],
                    matrixTracks:
                    [
                        new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(2, 0, 0)],
                            SceneMatrixInterpolation.LinearClamped)
                    ]),
                new SceneAnimation("undriven", [], transformTracks: [Undriven(SceneTransformProperty.Translation)])
            ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .5f), new SceneAnimationLayer(1, .5f, 100)], .5,
            token);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateClip(pose, 1, .5f, token);
        Assert.Equal(7, pose.LocalMatrices.Span[0].M41);
    }

    /// <summary>
    ///     A cubic Bezier special case has the independent analytic translation 8t cubed; signed source time and
    ///     controller clocks are both exercised.
    /// </summary>
    [Fact]
    public void SourceSplineUsesItsBasisAndAuthoredClockWithoutKeyExpansion()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneBSplineCurve(3, 3, -1, 1, [0f, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0, 0]);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
            new SceneAnimationClock(2, -1, -1, 1, SceneAnimationCycle.Clamp), spline: curve);
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("cubic", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .5f)], .5, token);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(8, pose.LocalMatrices.Span[0].M41);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Assert.Equal(1, pose.LocalMatrices.Span[0].M41);
        Assert.Empty(track.Times);
        Assert.Empty(track.Values);
        Assert.Equal(8, curve.ControlPoints[^3]);
    }

    /// <summary>Compressed quaternion controls blend before normalization, preserving exact source signs and encoded values.</summary>
    [Fact]
    public void QuantizedQuaternionSplineDrivesActualGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        short[] controls = [0, 0, 0, 32767, 0, 0, 0, 32767, 0, 0, 32767, 0, 0, 0, 32767, 0];
        var curve = new SceneBSplineCurve(3, 4, 0, 1, controls, 0, 1);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [], SceneInterpolation.BSpline,
            spline: curve);
        var evaluator =
            new ScenePoseEvaluator(Single([new SceneAnimation("turn", [], transformTracks: [track])]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .5f)], .5, token);
        Near(Vector3.UnitY, pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(controls, curve.QuantizedControlPoints);
    }

    /// <summary>
    ///     An undefined interpolated rotation fails transactionally instead of silently applying an authored static
    ///     fallback.
    /// </summary>
    [Fact]
    public void CancelingQuaternionControlsPreserveThePublishedPoseOnFailure()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneBSplineCurve(3, 4, 0, 1,
            [0f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, -1, 0, 0, 0, -1]);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [], SceneInterpolation.BSpline,
            staticValue: [0, 0, 0, 1], spline: curve);
        var evaluator = new ScenePoseEvaluator(Single([new SceneAnimation("undefined", [], transformTracks: [track])]),
            token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var version = pose.Version;
        var points = pose.GetWorldPositions(0).ToArray();
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 0, .5f, token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(points, pose.GetWorldPositions(0).ToArray());
        Assert.Throws<ArithmeticException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, .5f)], .5, token));
        Assert.Equal(version, pose.Version);
    }

    /// <summary>Inactive orientation declarations do not incorrectly reject otherwise admitted billboard content.</summary>
    [Fact]
    public void UndrivenOrientationDoesNotChangeBillboardAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("fixture", "card", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            ],
            [Triangle()],
            animations:
            [
                new SceneAnimation("inactive", [], transformTracks: [Undriven(SceneTransformProperty.Rotation)])
            ]);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        Assert.True(presentation.HasPreviewGeometry);
    }

    /// <summary>Constructs an explicitly undriven source declaration without fictitious keys or a static value.</summary>
    /// <param name="property">The exact node-zero component whose lack of ownership is retained.</param>
    /// <returns>An immutable inactive source track.</returns>
    private static SceneTransformTrack Undriven(SceneTransformProperty property)
    {
        return new SceneTransformTrack(0, property, [], [], state: SceneAnimationChannelState.NotDriven);
    }
}
