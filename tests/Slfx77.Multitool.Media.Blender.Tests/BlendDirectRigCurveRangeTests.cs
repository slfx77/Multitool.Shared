// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks closed runtime scalar enclosures and explicit uncertainty without sampling-based admission.</summary>
public sealed class BlendDirectRigCurveRangeTests
{
    /// <summary>The measured Reporter clock narrows only fully covered windows of the identical stored segment.</summary>
    [Fact]
    public void NativeClockBoundsRetainKeyOwnershipAndFallbackOutsideTheirMeasuredFrames()
    {
        // Blender 5.1.1 stored frame controls from the original Reporter idle clip.
        float[] x = [14.047500610351562f, 14.713889122009277f, 15.380278587341309f, 16.046667098999023f];
        const uint first = 1096860618, last = 1098931975;
        var clocks = new BlendDirectRigClockBounds([new(7, x, first, last)],
            [new(7, first, last, 2071358, 1.069115325269543e-06)]);
        var channel = Channel([x[0] / 32, x[3] / 32], [1, 1, 1, 4, 4, 4], ["BEZIER"]) with
        {
            HandleRightTimes = [x[1] / 32, x[3] / 32],
            HandleLeftTimes = [x[0] / 32, x[2] / 32],
            HandleRightValues = [2, 2, 2, 4, 4, 4],
            HandleLeftValues = [1, 1, 1, 3, 3, 3]
        };
        var token = TestContext.Current.CancellationToken;
        var curve = new BlendDirectRigCurveEvaluator(channel, 1, token) { MeasuredClocks = clocks };
        var middle = curve.Enclose(.5f, .5f, token);
        Assert.False(middle.IncludesBezierFailureZero);
        Assert.InRange(middle.Components[0].Low, 3.92, 3.94);
        Assert.InRange(middle.Components[0].High - middle.Components[0].Low, 0, .00002);
        var outside = MathF.BitDecrement(BitConverter.UInt32BitsToSingle(first)) / 32;
        Assert.True(curve.Enclose(outside, .5f, token).IncludesBezierFailureZero);
        var firstKey = curve.Enclose(x[0] / 32, x[0] / 32, token);
        Assert.Equal(1, firstKey.Components[0].Low);
        Assert.Equal(1, firstKey.Components[0].High);

        var changed = channel with { HandleRightTimes = [MathF.BitIncrement(x[1]) / 32, x[3] / 32] };
        var foreign = new BlendDirectRigCurveEvaluator(changed, 1, token) { MeasuredClocks = clocks };
        Assert.True(foreign.Enclose(.5f, .5f, token).IncludesBezierFailureZero);
    }

    /// <summary>Linear output narrows with the queried time window while retaining arithmetic uncertainty.</summary>
    [Fact]
    public void LinearSubwindowIsNarrowerThanTheCompleteControlHull()
    {
        var curve = Curve(Channel([0, 1], [0, 0, 0, 10, -10, 4], ["LINEAR"]));
        var range = curve.Enclose(.2f, .3f, TestContext.Current.CancellationToken);
        Assert.True(range.IsBounded);
        Assert.False(range.UsesWholeBezierSegments);
        Assert.InRange(range.Components[0].Low, 1.9999, 2);
        Assert.InRange(range.Components[0].High, 3, 3.0001);
        Assert.InRange(range.Components[1].Low, -3.0001, -3);
        Assert.InRange(range.Components[1].High, -2, -1.9999);
        ContainsPoints(curve, range, .2f, .25f, .3f);
    }

    /// <summary>A closed window wholly owned by the native fuzzy key returns that exact held value.</summary>
    [Fact]
    public void ConstantWindowsRetainFuzzyTransitionOwnership()
    {
        var curve = Curve(Channel([0, 1], [0, 0, 0, 10, 0, 0], ["CONSTANT"]));
        var near = curve.Enclose(.999999f, 1, TestContext.Current.CancellationToken);
        Assert.Equal(10, near.Components[0].Low);
        Assert.Equal(10, near.Components[0].High);
        var before = curve.Enclose(.99999f, .99999f, TestContext.Current.CancellationToken);
        Assert.Equal(0, before.Components[0].High);
        var crossing = curve.Enclose(.99999f, 1, TestContext.Current.CancellationToken);
        Assert.Equal(0, crossing.Components[0].Low);
        Assert.Equal(10, crossing.Components[0].High);
    }

    /// <summary>Authored thirds retain an honest complete segment hull and native failure zero on a narrow Bezier query.</summary>
    [Fact]
    public void AuthoredBezierThirdsDoNotInventATimeCorrelatedRootCertificate()
    {
        var channel = Channel([0, 1], [1, 2, 3, 4, 5, 6], ["BEZIER"]) with
        {
            HandleLeftTimes = [0, 2f / 3],
            HandleRightTimes = [1f / 3, 1],
            HandleLeftValues = [1, 2, 3, 3, 4, 5],
            HandleRightValues = [2, 3, 4, 4, 5, 6]
        };
        var curve = Curve(channel);
        var range = curve.Enclose(.49f, .51f, TestContext.Current.CancellationToken);
        Assert.True(range.IsBounded);
        Assert.True(range.UsesWholeBezierSegments);
        Assert.True(range.IncludesBezierFailureZero);
        Assert.InRange(range.Components[0].Low, -.001, 0);
        Assert.InRange(range.Components[0].High, 4, 4.001);
        ContainsPoints(curve, range, .49f, .5f, .51f);
    }

    /// <summary>The independent native stress readback lies inside the range of its actual zero-length input handles.</summary>
    [Fact]
    public void EditedFreeHandlesEncloseRetainedNativeValues()
    {
        var channel = Channel([0, .5f], [0, 0, 0, .7f, .2f, -.4f], ["BEZIER"]) with
        {
            HandleLeftTimes = [0, 0],
            HandleRightTimes = [0, .5f],
            HandleLeftValues = [0, 0, 0, 1, -.2f, 0],
            HandleRightValues = [0, 0, .3f, .7f, .2f, -.4f]
        };
        var curve = Curve(channel);
        var range = curve.Enclose(.03125f, .03125f, TestContext.Current.CancellationToken);
        Assert.True(range.IsBounded);
        // Blender 5.1.1 b70da489d7f4, FREE handles after curve.update(), frame 1.
        double[] native = [.328646183013916, -.04448844864964485, .10494976490736008];
        for (var lane = 0; lane < native.Length; lane++)
        {
            Assert.InRange(native[lane], range.Components[lane].Low, range.Components[lane].High);
        }
    }

    /// <summary>A post-update handle exceeding its entire span changes both value controls, not just the abscissae.</summary>
    [Fact]
    public void ShortSpanUsesConservativeNativeTangentClipping()
    {
        const float duration = .0005f / 32;
        var channel = Channel([0, duration], [0, 0, 0, 1, 0, 0], ["BEZIER"]) with
        {
            HandleLeftTimes = [0, duration * (2f / 3)],
            HandleRightTimes = [duration / 3, duration],
            HandleLeftValues = [0, 0, 0, -1, 0, 0],
            HandleRightValues = [2, 0, 0, 1, 0, 0]
        };
        var curve = Curve(channel);
        var range = curve.Enclose(duration * .4f, duration * .6f, TestContext.Current.CancellationToken);
        Assert.True(range.IsBounded);
        Assert.InRange(range.Components[0].Low, -.001, 0);
        Assert.InRange(range.Components[0].High, 1, 1.001);
        ContainsPoints(curve, range, duration * .4f, duration * .5f, duration * .6f);
    }

    /// <summary>A provably flat native branch bypasses the cubic solver and does not acquire a fictitious failure zero.</summary>
    [Fact]
    public void FlatBezierIsExactBeforeHandleCorrection()
    {
        var channel = Channel([0, 1], [2, -3, 4, 2, -3, 4], ["BEZIER"]);
        var range = Curve(channel).Enclose(.2f, .8f, TestContext.Current.CancellationToken);
        Assert.True(range.IsBounded);
        Assert.False(range.IncludesBezierFailureZero);
        Assert.False(range.UsesWholeBezierSegments);
        Assert.Equal(2, range.Components[0].Low);
        Assert.Equal(2, range.Components[0].High);
        Assert.Equal(-3, range.Components[1].Low);
    }

    /// <summary>Finite input controls do not license a finite range when the native scalar difference may overflow.</summary>
    [Fact]
    public void NativeIntermediateOverflowIsAnExplicitRefusal()
    {
        var curve = Curve(Channel([0, 1], [float.MaxValue, 0, 0, -float.MaxValue, 0, 0], ["LINEAR"]));
        var range = curve.Enclose(.25f, .75f, TestContext.Current.CancellationToken);
        Assert.False(range.IsBounded);
        Assert.Empty(range.Components);
        Assert.NotNull(range.Refusal);
        Assert.Contains("overflow", range.Refusal, StringComparison.Ordinal);
    }

    /// <summary>Control arrays are copied once and neither later channel mutation nor caller cancellation changes range ownership.</summary>
    [Fact]
    public void CancellationAndCopiedControlsRemainAuthoritative()
    {
        float[] values = [0, 0, 0, 10, 0, 0];
        var curve = Curve(Channel([0, 1], values, ["LINEAR"]));
        values[3] = 1000;
        Assert.InRange(curve.Enclose(.5f, .5f, TestContext.Current.CancellationToken).Components[0].High, 5, 5.0001);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => curve.Enclose(0, 1, cancelled.Token));
        Assert.Equal(cancelled.Token, error.CancellationToken);
    }

    /// <summary>Missing properties use true rest values and retain candidate, clip, joint and window identity.</summary>
    [Fact]
    public void SparseClipUsesSignedScaleAndRawQuaternionRest()
    {
        var candidate = Candidate(Channel([0, 1], [0, 0, 0, 10, 0, 0], ["LINEAR"]));
        var owner = new BlendDirectRigEvaluator(candidate, TestContext.Current.CancellationToken);
        _ = owner.EncloseProperty(0, 0, "location", 0, .5f, TestContext.Current.CancellationToken);
        var range = owner.EncloseProperty(1, 0, "location", .1f, .4f, TestContext.Current.CancellationToken);
        Assert.Same(owner, range.Owner);
        Assert.Same(candidate, range.Owner.Candidate);
        Assert.Equal(1, range.SourceClip);
        Assert.Equal(0, range.Joint);
        Assert.Equal("location", range.Property);
        Assert.Equal(.1f, range.StartSeconds);
        Assert.Equal(.4f, range.StopSeconds);
        Assert.Equal(3, range.Range.Components[0].Low);
        Assert.Equal(3, range.Range.Components[0].High);
        Assert.Equal(-2, owner.EncloseProperty(1, 0, "scale", 0, .5f, TestContext.Current.CancellationToken).Range.Components[0].Low);
        Assert.Equal(2, owner.EncloseProperty(1, 0, "rotation_quaternion", 0, .5f, TestContext.Current.CancellationToken).Range.Components[0].Low);
    }

    /// <summary>Constant extrapolation at either clip boundary remains exact even when keys occupy a shorter interval.</summary>
    [Fact]
    public void ClipBoundariesRetainConstantExtrapolation()
    {
        var curve = Curve(Channel([.25f, .75f], [2, 0, 0, 8, 0, 0], ["LINEAR"]));
        Assert.Equal(2, curve.Enclose(0, .1f, TestContext.Current.CancellationToken).Components[0].Low);
        Assert.Equal(8, curve.Enclose(.9f, 1, TestContext.Current.CancellationToken).Components[0].High);
        ContainsPoints(curve, curve.Enclose(0, 1, TestContext.Current.CancellationToken), 0, .5f, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.Enclose(0, 1.01f, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.Enclose(.5f, .4f, TestContext.Current.CancellationToken));
    }

    /// <summary>A zero-duration original clip still owns its one exact stored key.</summary>
    [Fact]
    public void InstantClipHasAnExactRange()
    {
        var curve = new BlendDirectRigCurveEvaluator(Channel([0], [2, -1, 3], []), 0, TestContext.Current.CancellationToken);
        var range = curve.Enclose(0, 0, TestContext.Current.CancellationToken);
        Assert.Equal(2, range.Components[0].Low);
        Assert.Equal(2, range.Components[0].High);
        Assert.False(range.IncludesBezierFailureZero);
    }

    /// <summary>Exact final-key ownership precedes first-key fuzzy matching even in a sub-threshold clip.</summary>
    [Fact]
    public void TinyClipFinalKeyPrecedesFuzzyFirstKey()
    {
        const float duration = .00005f / 32;
        var curve = new BlendDirectRigCurveEvaluator(Channel([0, duration], [2, 0, 0, 8, 0, 0], ["LINEAR"]),
            duration, TestContext.Current.CancellationToken);
        var before = curve.Enclose(duration / 2, duration / 2, TestContext.Current.CancellationToken);
        Assert.Equal(2, before.Components[0].Low);
        Assert.Equal(2, before.Components[0].High);
        var final = curve.Enclose(duration, duration, TestContext.Current.CancellationToken);
        Assert.Equal(8, final.Components[0].Low);
        Assert.Equal(8, final.Components[0].High);
        ContainsPoints(curve, final, duration);
        var closed = curve.Enclose(duration / 2, duration, TestContext.Current.CancellationToken);
        Assert.InRange(2d, closed.Components[0].Low, closed.Components[0].High);
        Assert.InRange(8d, closed.Components[0].Low, closed.Components[0].High);
    }

    private static BlendDirectRigCurveEvaluator Curve(BlendDirectRigChannel channel) => new(channel, 1, TestContext.Current.CancellationToken);

    private static BlendDirectRigChannel Channel(float[] times, float[] values, string[] modes) =>
        new(0, "location", 3, times, values, modes, times, times, values, values);

    private static void ContainsPoints(BlendDirectRigCurveEvaluator curve, BlendDirectRigCurveRange range, params float[] times)
    {
        Span<float> point = stackalloc float[3];
        foreach (var time in times)
        {
            curve.Evaluate(time * 32, point);
            for (var component = 0; component < point.Length; component++)
            {
                Assert.InRange(point[component], range.Components[component].Low, range.Components[component].High);
            }
        }
    }

    private static BlendDirectRigActions Candidate(BlendDirectRigChannel channel)
    {
        var source = new ModelDocument("ranges", "direct", [new SceneDefinition("scene", [0])],
            [new SceneNode("bone", Matrix4x4.Identity)], [],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
        return new(source, 0, [Matrix4x4.Identity], [Matrix4x4.Identity], [-1],
            [new BlendDirectRigPose([3, 0, 0], [2, 0, 0, 0], [-2, 1, 1])],
            [new(0, "moving", 1, [], [channel]), new(1, "rest", .5f, [], [])], 0, 0, 0);
    }
}
