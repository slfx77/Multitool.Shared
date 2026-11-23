// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that native contribution signs remain correlated until quaternion matrix products are enclosed.</summary>
public sealed class SceneGranny2ContributionMatrixBoundsTests
{
    private static readonly Matrix4x4 Parent = new(
        1.25f, .125f, 0, 0, -.25f, 1.5f, .125f, 0,
        .0625f, 0, .75f, 0, 2, -3, 4, 1);

    /// <summary>
    ///     A sign crossing changes quaternion storage but cannot introduce a fictitious identity rotation into matrix
    ///     bounds.
    /// </summary>
    /// <param name="precision">The native x87 sampling and matrix precision.</param>
    /// <param name="scaleShear">Whether world composition uses the full x87 branch instead of the SSE rotation branch.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void NarrowContributionCrossingKeepsLocalAndWorldMatricesTight(SceneGranny2Precision precision,
        bool scaleShear)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(precision, scaleShear, false);
        var (start, stop) = WindowAround(.5f);
        Assert.Equal(SceneGranny2QuaternionMode.RestRelative, source.QuaternionMode);
        Assert.True(source.SampleFrame(start, token).Transform.Rotation.X > 0);
        Assert.True(source.SampleFrame(stop, token).Transform.Rotation.X < 0);

        SceneGranny2FrameBounds[] frames =
        [
            SceneGranny2SrtBounds.Enclose(source, start, stop, token),
            SceneGranny2SrtBounds.EncloseDefined(source, start, stop, token)
        ];
        foreach (var frame in frames)
        {
            AssertBothSigns(frame);
            var local = SceneGranny2TransformBounds.BuildLocalComposite(frame, token);
            var world = SceneGranny2TransformBounds.ComposeWorld(frame, SceneAffineMatrixEnvelope.FromMatrix(Parent),
                token);
            AssertTight(local);
            AssertTight(world);
            // Enumerate every Float32 instant in this finite window, including the exact zero-dot tie.
            for (var seconds = start; seconds <= stop; seconds = MathF.BitIncrement(seconds))
            {
                var sampled = source.SampleFrame(seconds, token);
                AssertContains(sampled.ToLocalMatrix(token), local);
                AssertContains(sampled.ComposeWorld(Parent, token), world);
                AssertFrameContains(sampled, frame);
            }
        }
    }

    /// <summary>
    ///     Nested reversed clocks and an independent selector boundary preserve contribution correlation across
    ///     source-cell aggregation.
    /// </summary>
    [Fact]
    public void MultiCellSourcePoseKeepsTightMatricesAndBothQuaternionSigns()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(SceneGranny2Precision.Pc53, true, true);
        var clipClock = new SceneAnimationClock(2, 0, 0, 2, SceneAnimationCycle.Clamp);
        var trackClock = new SceneAnimationClock(-1, 1, 0, 2, SceneAnimationCycle.Clamp);
        var (start, stop) = WindowAround(.25f);
        var windows = SceneGranny2SourceWindows.Partition(source, clipClock, trackClock, start, stop, 16, token);
        Assert.True(windows.Count > 1, "The independent translation knot must split the queried source cells.");
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            source.SamplingPrecision);
        var document = new ModelDocument("fixture", "native contribution signs", [new SceneDefinition("scene", [0])],
            [new SceneNode("parent", Parent, [1]), new SceneNode("native child", rest)], [],
            animations:
            [
                new SceneAnimation("crossing", [], matrixTracks: [new SceneMatrixTrack(1, source, trackClock)],
                    clock: clipClock)
            ]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var bounds = SceneSourcePoseBounds.Enclose(evaluator, 0, start, stop, cancellationToken: token);
        var frame = bounds.NativeFrames[1];
        Assert.NotNull(frame);
        AssertBothSigns(frame);
        AssertTight(bounds.LocalMatrices[1]);
        AssertTight(bounds.WorldMatrices[1]);
        var pose = evaluator.CreateWorkspace(0, token);
        for (var seconds = start; seconds <= stop; seconds = MathF.BitIncrement(seconds))
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            AssertContains(pose.LocalMatrices.Span[1], bounds.LocalMatrices[1]);
            AssertContains(pose.WorldMatrices.Span[1], bounds.WorldMatrices[1]);
            AssertFrameContains(source.SampleFrame(trackClock.Map(clipClock.Map(seconds)), token), frame);
        }

        Assert.Same(source, document.Animations[0].MatrixTracks[0].Granny2Srt);
    }

    /// <summary>
    ///     Copying only public component hulls cannot invent the source's hidden correlation or discard admissible raw
    ///     frames.
    /// </summary>
    [Fact]
    public void PublicFrameHullWithoutSourceCorrelationRemainsConservative()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(SceneGranny2Precision.Pc53, false, false);
        var (start, stop) = WindowAround(.5f);
        var sourceBounds = SceneGranny2SrtBounds.EncloseDefined(source, start, stop, token);
        var uncorrelated =
            new SceneGranny2FrameBounds(sourceBounds.Lanes, sourceBounds.Components, sourceBounds.Precision);
        Assert.Equal(sourceBounds.Lanes, uncorrelated.Lanes);
        var local = SceneGranny2TransformBounds.BuildLocalComposite(uncorrelated, token);
        var world = SceneGranny2TransformBounds.ComposeWorld(uncorrelated, SceneAffineMatrixEnvelope.FromMatrix(Parent),
            token);
        var zeroRotation = new SceneGranny2Frame(new SceneGrannySrt(Vector3.Zero, default, Matrix4x4.Identity),
            source.Components, source.SamplingPrecision);
        AssertContains(zeroRotation.ToLocalMatrix(token), local);
        AssertContains(zeroRotation.ComposeWorld(Parent, token), world);
        var tie = source.SampleFrame(.5f, token);
        AssertContains(tie.ToLocalMatrix(token), local);
        AssertContains(tie.ComposeWorld(Parent, token), world);
        Assert.True(local.Components[5].High - local.Components[5].Low >= 2,
            "An uncorrelated x range spanning minus one through one admits both identity and half-turn matrices.");
    }

    /// <summary>
    ///     Builds the existing rest-relative crossing with optional native scale dispatch and a separate constant-valued
    ///     selector knot.
    /// </summary>
    /// <param name="precision">The explicit source binding and sampling precision.</param>
    /// <param name="scaleShear">Whether to retain reflected, nonuniform scale and shear rows.</param>
    /// <param name="splitTranslation">Whether an independent numeric channel changes selector at the quaternion sign crossing.</param>
    /// <returns>The immutable source retaining its original quaternion controls.</returns>
    private static SceneGranny2SrtCurve Source(SceneGranny2Precision precision, bool scaleShear, bool splitTranslation)
    {
        var rotation = new SceneGrannyCurve(1, 4, [0, 1, 2], [1, 0, 0, 1, 1, 0, 0, -1, -1, 0, 0, -1]);
        var translation = splitTranslation
            ? new SceneGrannyCurve(0, 3, [0, .5f, 1], [2, 3, -4, 2, 3, -4, 2, 3, -4])
            : null;
        SceneGrannyCurve[]? rows = scaleShear
            ?
            [
                new SceneGrannyCurve(0, 3, [0], [-1.25f, .125f, 0]),
                new SceneGrannyCurve(0, 3, [0], [.25f, 1.5f, -.125f]),
                new SceneGrannyCurve(0, 3, [0], [0, .0625f, .75f])
            ]
            : null;
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, rows,
            precision, precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Provides a bounded window containing sixteen neighboring Float32 instants and their exact center.</summary>
    /// <param name="center">A positive finite center away from overflow.</param>
    /// <returns>The inclusive eighth predecessor and eighth successor.</returns>
    private static (float Start, float Stop) WindowAround(float center)
    {
        var start = center;
        var stop = center;
        for (var step = 0; step < 8; step++)
        {
            start = MathF.BitDecrement(start);
            stop = MathF.BitIncrement(stop);
        }

        return (start, stop);
    }

    /// <summary>Requires the public quaternion enclosure to preserve both actual native contribution signs.</summary>
    /// <param name="frame">The complete source frame enclosure.</param>
    private static void AssertBothSigns(SceneGranny2FrameBounds frame)
    {
        Assert.True(frame.Rotation[0].Low < -.99);
        Assert.True(frame.Rotation[0].High > .99);
    }

    /// <summary>
    ///     Rejects order-one matrix uncertainty over a sub-microsecond sign crossing without requiring exact endpoint
    ///     arithmetic.
    /// </summary>
    /// <param name="bounds">The source matrix enclosure.</param>
    private static void AssertTight(SceneAffineMatrixEnvelope bounds)
    {
        foreach (var lane in bounds.Components)
        {
            Assert.True(double.IsFinite(lane.Low));
            Assert.True(double.IsFinite(lane.High));
            Assert.InRange(lane.High - lane.Low, 0, .01);
        }
    }

    /// <summary>Checks actual stored matrix samples without reproducing the source's quaternion arithmetic.</summary>
    /// <param name="actual">The independent runtime sample.</param>
    /// <param name="bounds">The matrix enclosure under test.</param>
    private static void AssertContains(Matrix4x4 actual, SceneAffineMatrixEnvelope bounds)
    {
        var point = SceneAffineMatrixEnvelope.FromMatrix(actual);
        for (var lane = 0; lane < point.Components.Count; lane++)
        {
            Assert.InRange(point.Components[lane].Low, bounds.Components[lane].Low, bounds.Components[lane].High);
        }
    }

    /// <summary>
    ///     Checks all public pose lanes retain actual sampled values even when matrix construction uses tighter
    ///     correlations.
    /// </summary>
    /// <param name="actual">The native sampled frame.</param>
    /// <param name="bounds">The public source component hull.</param>
    private static void AssertFrameContains(SceneGranny2Frame actual, SceneGranny2FrameBounds bounds)
    {
        var point = SceneGranny2FrameBounds.FromFrame(actual, TestContext.Current.CancellationToken);
        for (var lane = 0; lane < point.Lanes.Count; lane++)
        {
            Assert.InRange(point.Lanes[lane].Low, bounds.Lanes[lane].Low, bounds.Lanes[lane].High);
        }
    }
}
