// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the named rotation policy through public pose evaluation against independent literal controls.</summary>
public sealed class SceneGamebryoRotationTests
{
    /// <summary>Large-angle samples use each nonuniform interval and both halves of the verified counter-warp.</summary>
    /// <param name="seconds">Absolute time in an eight-second or three-second source segment.</param>
    /// <param name="x">Literal X coordinate of the rotated unit-X vertex.</param>
    /// <param name="y">Literal Y coordinate of the rotated unit-X vertex.</param>
    [Theory]
    [InlineData(3, 0.91611642f, 0.40091234f)]
    [InlineData(4, 0.67730582f, 0.73570162f)]
    [InlineData(8, -0.67730582f, 0.73570162f)]
    [InlineData(9, -0.91611636f, 0.40091234f)]
    [InlineData(10.75f, -0.67730582f, 0.73570162f)]
    [InlineData(12.25f, 0.67730582f, 0.73570162f)]
    public void CounterWarpUsesSourceIntervals(float seconds, float x, float y)
    {
        // RE-17 independently verified k=.5854922*(1-.8227969*dot)^2 and its symmetric cubic warp.
        // At dot=0, t=.25 gives warp=.3048899174 and normalized z=.4016803503,w=.9157799482.
        // These literal orientation controls allow Float32 rounding, not engine x87/FastNormalize bit identity.
        var track = Rotation([2, 10, 13], [0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 1]);
        var point = Sample(track, seconds);
        AssertPoint(new Vector3(x, y, 0), point);
        Assert.InRange(point.Length(), 0.999999f, 1.000001f);
        Assert.Equal(new float[] { 2, 10, 13 }, track.Times);
    }

    /// <summary>Outside samples hold endpoints, and an interior exact key retains its authored orientation.</summary>
    /// <param name="seconds">Time before, on or after an authored key.</param>
    /// <param name="x">The exact endpoint orientation's unit-X coordinate.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 1)]
    [InlineData(10, -1)]
    [InlineData(13, 1)]
    [InlineData(20, 1)]
    public void EndpointAndExactKeySamplesHold(float seconds, float x)
    {
        AssertPoint(new Vector3(x, 0, 0),
            Sample(Rotation([2, 10, 13], [0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 1]), seconds));
    }

    /// <summary>A single key supplies a held normalized rotation without requiring a neighboring segment.</summary>
    [Fact]
    public void SingleKeyRetainsItsAuthoredSign()
    {
        var track = Rotation([5], [0, -1, 0, 0]);
        foreach (var time in new float[] { 0, 5, 20 })
        {
            AssertPoint(-Vector3.UnitX, Sample(track, time));
        }

        Assert.Equal(new Quaternion(0, -1, 0, 0),
            ScenePoseChannel.SampleRotation(track, 5, TestContext.Current.CancellationToken));
        Assert.Equal(new float[] { 0, -1, 0, 0 }, track.Values);
    }

    /// <summary>A negative authored dot is not silently replaced with the short arc used by ordinary Linear.</summary>
    /// <param name="seconds">A quarter or three-quarter position in the source interval.</param>
    /// <param name="x">Literal counter-warped point X.</param>
    /// <param name="y">Literal counter-warped point Y.</param>
    [Theory]
    [InlineData(4, 0.37388271f, 0.92747599f)]
    [InlineData(8, -0.99015927f, 0.13994604f)]
    public void AuthoredSignsRemainTheReadersResponsibility(float seconds, float x, float y)
    {
        float[] values = [0, 0, 0, 1, 0, 0, 0.8660254f, -0.5f];
        var track = Rotation([2, 10], values);
        AssertPoint(new Vector3(x, y, 0), Sample(track, seconds));
        var ordinary = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [2, 10], values);
        Assert.True(Sample(ordinary, seconds).Y < -0.49f);
        Assert.Equal(values, track.Values);
    }

    /// <summary>Adding the named policy leaves the established shortest-path Slerp behavior unchanged.</summary>
    [Fact]
    public void OrdinaryLinearStillUsesSlerp()
    {
        var ordinary = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [2, 10],
            [0, 0, 0, 1, 0, 0, 1, 0]);
        AssertPoint(new Vector3(0.70710678f, 0.70710678f, 0), Sample(ordinary, 4));
        AssertPoint(new Vector3(-0.70710678f, 0.70710678f, 0), Sample(ordinary, 8));
        var antipodal = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [2, 10],
            [0, 0, 0, 1, 0, 0, 0, -1]);
        AssertPoint(Vector3.UnitX, Sample(antipodal, 6));
    }

    /// <summary>Unaligned antipodal keys produce an undefined midpoint instead of triggering an implicit sign repair.</summary>
    [Fact]
    public void AntipodalMidpointRefusesAnUndefinedRotation()
    {
        var evaluator = CreateEvaluator(Rotation([2, 10], [0, 0, 0, 1, 0, 0, 0, -1]));
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 2, TestContext.Current.CancellationToken);
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 0, 6,
            TestContext.Current.CancellationToken));
        Assert.Equal(2, pose.SampleTimeSeconds);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>The rotation-only policy cannot be attached to component channels or a non-keyed declaration.</summary>
    /// <param name="property">The otherwise valid transform property.</param>
    /// <param name="state">The otherwise complete channel state.</param>
    [Theory]
    [InlineData(SceneTransformProperty.Translation, SceneAnimationChannelState.Keyed)]
    [InlineData(SceneTransformProperty.Scale, SceneAnimationChannelState.Keyed)]
    [InlineData(SceneTransformProperty.Rotation, SceneAnimationChannelState.Constant)]
    [InlineData(SceneTransformProperty.Rotation, SceneAnimationChannelState.NotDriven)]
    public void OnlyKeyedRotationsAdmitThePolicy(SceneTransformProperty property, SceneAnimationChannelState state)
    {
        var track = new SceneTransformTrack(0, property,
            state == SceneAnimationChannelState.Keyed ? [0] : [],
            state == SceneAnimationChannelState.Keyed ? [1, 1, 1] : [],
            SceneInterpolation.GamebryoCounterWarpedNlerp, state: state,
            staticValue: state == SceneAnimationChannelState.Constant ? [0, 0, 0, 1] : null);
        Assert.Throws<InvalidDataException>(() => CreateEvaluator(track));
    }

    /// <summary>Morph components cannot acquire quaternion semantics through the shared interpolation enum.</summary>
    [Fact]
    public void MorphWeightsRejectThePolicy()
    {
        var target = new SceneMorphTarget("target", [Vector3.Zero, Vector3.Zero, Vector3.Zero]);
        var source = Single([
            new SceneAnimation("morph", [
                new SceneMorphTrack(0, 1, [0], [1],
                    SceneInterpolation.GamebryoCounterWarpedNlerp)
            ])
        ], Triangle(targets: [target]));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(source, TestContext.Current.CancellationToken));
    }

    /// <summary>The new policy reuses unit-key validation instead of accepting raw nonunit or nonfinite engine values.</summary>
    /// <param name="w">An invalid quaternion scalar component with all vector components zero.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void KeysStillRequireFiniteUnitRotations(float w)
    {
        Assert.Throws<InvalidDataException>(() => CreateEvaluator(Rotation([0], [0, 0, 0, w])));
    }

    /// <summary>Canceled rotation sampling cannot change the last published pose or bypass direct-sampler cancellation.</summary>
    /// <param name="interpolation">Either the new policy or the existing direct Slerp branch.</param>
    [Theory]
    [InlineData(SceneInterpolation.GamebryoCounterWarpedNlerp)]
    [InlineData(SceneInterpolation.Linear)]
    public void CancellationPreservesPublishedPose(SceneInterpolation interpolation)
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [2, 10],
            [0, 0, 0, 1, 0, 0, 1, 0], interpolation);
        var evaluator = CreateEvaluator(track);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 2, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 4, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ScenePoseChannel.SampleRotation(track, 4, cancellation.Token));
        Assert.Equal(2, pose.SampleTimeSeconds);
        Assert.Equal(Vector3.UnitX, pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Creates an exact rotation declaration without deriving or aligning any source quaternion.</summary>
    /// <param name="times">Authored absolute key times.</param>
    /// <param name="values">Authored XYZW components in key order.</param>
    /// <returns>A keyed track using only the explicitly named new policy.</returns>
    private static SceneTransformTrack Rotation(float[] times, float[] values)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoCounterWarpedNlerp);
    }

    /// <summary>Prepares a public evaluator over one explicitly authored TRS triangle.</summary>
    /// <param name="track">The exact source track to validate.</param>
    /// <returns>The direct Core evaluator, without an export or test-side sampler.</returns>
    private static ScenePoseEvaluator CreateEvaluator(SceneTransformTrack track)
    {
        return new ScenePoseEvaluator(Single([new SceneAnimation("rotation", [], transformTracks: [track])]),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Observes the public evaluator's deformed unit-X vertex.</summary>
    /// <param name="track">The source rotation policy and keys.</param>
    /// <param name="seconds">Absolute sample time.</param>
    /// <returns>The actual rotated source vertex.</returns>
    private static Vector3 Sample(SceneTransformTrack track, float seconds)
    {
        var evaluator = CreateEvaluator(track);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, seconds, TestContext.Current.CancellationToken);
        return pose.GetWorldPositions(0).Span[1];
    }

    /// <summary>Allows only the rounding of normalized Float32 quaternions and their resulting matrix products.</summary>
    /// <param name="expected">An independent literal geometric control.</param>
    /// <param name="actual">The direct evaluator's position.</param>
    private static void AssertPoint(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 0.000002f, $"Expected {expected}, actual {actual}.");
    }
}
