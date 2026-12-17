// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Pins the frame timestep filter and frame-driven camera stepping against Bethesda Multitool's World tab (donor
///     snapshot 521559b8: <c>FrameDeltaFilter</c>, <c>FlythroughCameraController.Update</c>, <c>WalkVoidRecovery</c>).
/// </summary>
/// <remarks>
///     Expected values were derived by hand and by an independent Float32 emulation of the donor's update, not by
///     running this code (the emulation is kept with the Bethesda staging of this change). Defaults are
///     the World tab's classic units: flight 4096 per second, eye 112, jump 700, gravity 1500, ceiling headroom 8, 0.1
///     second ceiling. Each case scores the near miss a plausible wrong rule would produce: an unfiltered or merely
///     clamped interval, a zero-filled history, movement before the wheel or the look, or a missing ceiling.
/// </remarks>
public sealed class FrameDeltaFilterTests
{
    private const float Sixtieth = 1f / 60;
    private const float Tolerance = 0.001f;

    /// <summary>
    ///     Missing history repeats the sample, so the first two frames pass even when the second is long.
    /// </summary>
    [Fact]
    public void FirstTwoSamplesPassThroughUnchanged()
    {
        var filter = new FrameDeltaFilter();
        Assert.Equal(0, filter.HistoryCount);
        Assert.Equal(0.03f, filter.Push(0.03f));
        // A zero-filled history would return the median of (0.09, 0.03, 0), which is 0.03.
        Assert.Equal(0.09f, filter.Push(0.09f));
        Assert.Equal(2, filter.HistoryCount);
    }

    /// <summary>
    ///     One long frame between steady ones is replaced by the median and does not leak into later frames.
    /// </summary>
    [Fact]
    public void ALoneSpikeIsReplacedByTheMedian()
    {
        var filter = new FrameDeltaFilter();
        filter.Push(Sixtieth);
        filter.Push(Sixtieth);
        Assert.Equal(Sixtieth, filter.Push(0.09f));
        Assert.Equal(Sixtieth, filter.Push(Sixtieth));
        Assert.Equal(Sixtieth, filter.Push(Sixtieth));
    }

    /// <summary>Two long frames in a row are a real slowdown and reach the camera on the second.</summary>
    [Fact]
    public void TwoLongFramesInARowPassThrough()
    {
        var filter = new FrameDeltaFilter();
        filter.Push(Sixtieth);
        filter.Push(Sixtieth);
        Assert.Equal(Sixtieth, filter.Push(0.05f));
        Assert.Equal(0.05f, filter.Push(0.05f));
    }

    /// <summary>A sustained stall is bounded by the ceiling, which an explicit filter may lower.</summary>
    [Fact]
    public void TheCeilingBoundsASustainedStall()
    {
        var filter = new FrameDeltaFilter();
        for (var sample = 0; sample < 3; sample++)
        {
            Assert.Equal(0.1f, filter.Push(2));
        }

        var tight = new FrameDeltaFilter(0.05f);
        Assert.Equal(0.05f, tight.MaximumSeconds);
        for (var sample = 0; sample < 3; sample++)
        {
            Assert.Equal(0.05f, tight.Push(0.2f));
        }
    }

    /// <summary>
    ///     The ceiling is a monotonic clamp, so clamping the raw samples first (as the native viewport's frame interval
    ///     already is) yields exactly the donor's median-then-clamp output.
    /// </summary>
    [Fact]
    public void ClampingTheSamplesFirstGivesTheSameOutput()
    {
        float[] samples = [Sixtieth, 5, Sixtieth, 5, 5, 0, 5, Sixtieth, 0.2f, 0.2f, 0.2f, 0.05f, 0.01f, 0.07f, 0.3f];
        var raw = new FrameDeltaFilter();
        var clamped = new FrameDeltaFilter();
        foreach (var sample in samples)
        {
            Assert.Equal(raw.Push(sample), clamped.Push(Math.Min(sample, 0.1f)));
        }
    }

    /// <summary>Reset forgets the history of a previous scene, so a long first frame passes as a first frame.</summary>
    [Fact]
    public void ResetForgetsThePreviousScene()
    {
        var filter = new FrameDeltaFilter();
        filter.Push(Sixtieth);
        filter.Push(Sixtieth);
        filter.Reset();
        Assert.Equal(0, filter.HistoryCount);
        Assert.Equal(0.09f, filter.Push(0.09f));
    }

    /// <summary>
    ///     Invalid samples and ceilings are rejected, and a rejected sample leaves the history unchanged.
    /// </summary>
    [Fact]
    public void InvalidSamplesAreRejectedWithoutTouchingTheHistory()
    {
        var filter = new FrameDeltaFilter();
        filter.Push(Sixtieth);
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Push(-0.001f));
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Push(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Push(float.PositiveInfinity));
        Assert.Equal(1, filter.HistoryCount);
        Assert.Equal(0.02f, filter.Push(0.02f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameDeltaFilter(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameDeltaFilter(float.NaN));
    }

    /// <summary>
    ///     Five frames of W at 4096 units per second with one 0.25 second stall travel exactly five sixtieths of a
    ///     second; integrating the merely clamped interval would travel twice as far.
    /// </summary>
    [Fact]
    public void FilteredFlightIgnoresALoneStall()
    {
        var options = new CameraMotionOptions(Vector3.UnitZ);
        var forward = new CameraMotionInput(new Vector3(0, 0, 1), Vector2.Zero);
        var filtered = CameraMotion.Advance(Level(Vector3.Zero), CameraMotion.Create(options, CameraMotionMode.Fly),
            default, 0, cancellationToken: TestContext.Current.CancellationToken);
        var clamped = filtered;
        var filter = new FrameDeltaFilter();
        float[] samples = [Sixtieth, Sixtieth, 0.25f, Sixtieth, Sixtieth];
        foreach (var sample in samples)
        {
            filtered = CameraMotion.Advance(filtered.Camera, filtered.Motion, forward, filter.Push(sample),
                cancellationToken: TestContext.Current.CancellationToken);
            clamped = CameraMotion.Advance(clamped.Camera, clamped.Motion, forward, sample,
                cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.Equal(4096f * 5 / 60, filtered.Camera.Pose.Position.Y, 0.01f);
        Assert.Equal(0f, filtered.Camera.Pose.Position.X, Tolerance);
        Assert.Equal(0f, filtered.Camera.Pose.Position.Z, Tolerance);
        Assert.Equal(4096f * (4f / 60 + 0.1f), clamped.Camera.Pose.Position.Y, 0.01f);
    }

    /// <summary>
    ///     A wheel detent in a frame speeds that frame's movement, as the donor applies scroll before keys.
    /// </summary>
    [Fact]
    public void WheelSpeedAppliesBeforeMovementInTheSameFrame()
    {
        var options = new CameraMotionOptions(Vector3.UnitZ);
        var result = CameraMotion.Advance(Level(Vector3.Zero), CameraMotion.Create(options, CameraMotionMode.Fly),
            new CameraMotionInput(new Vector3(0, 0, 1), Vector2.Zero, 1), Sixtieth,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(4096 * 1.2f, result.Motion.FlySpeed, 0.01f);
        Assert.Equal(4096 * 1.2f / 60, result.Camera.Pose.Position.Y, 0.01f);
        Assert.NotEqual(4096f / 60, result.Camera.Pose.Position.Y, 1f);
    }

    /// <summary>
    ///     A 100 DIP drag at the World tab's 0.003 radians per DIP turns 0.3 radians right before the same frame's W
    ///     moves along the new heading.
    /// </summary>
    [Fact]
    public void LookAppliesBeforeMovementInTheSameFrame()
    {
        var options = new CameraMotionOptions(Vector3.UnitZ);
        var result = CameraMotion.Advance(Level(Vector3.Zero), CameraMotion.Create(options, CameraMotionMode.Fly),
            new CameraMotionInput(new Vector3(0, 0, 1), new Vector2(100 * 0.003f, 0)), Sixtieth,
            cancellationToken: TestContext.Current.CancellationToken);
        var step = 4096f / 60;
        Assert.Equal(step * MathF.Sin(0.3f), result.Camera.Pose.Position.X, 0.01f);
        Assert.Equal(step * MathF.Cos(0.3f), result.Camera.Pose.Position.Y, 0.01f);
        Assert.NotEqual(0f, result.Camera.Pose.Position.X, 1f);
    }

    /// <summary>Shift multiplies a step by four and Ctrl by a quarter, independently.</summary>
    /// <param name="boost">Whether Shift is held.</param>
    /// <param name="slow">Whether Ctrl is held.</param>
    /// <param name="expected">The distance of one sixtieth of a second at 4096 units per second.</param>
    [Theory]
    [InlineData(false, false, 4096f / 60)]
    [InlineData(true, false, 4096f * 4 / 60)]
    [InlineData(false, true, 4096f / 4 / 60)]
    [InlineData(true, true, 4096f / 60)]
    public void ModifiersScaleTheStep(bool boost, bool slow, float expected)
    {
        var options = new CameraMotionOptions(Vector3.UnitZ);
        var result = CameraMotion.Advance(Level(Vector3.Zero), CameraMotion.Create(options, CameraMotionMode.Fly),
            new CameraMotionInput(new Vector3(0, 0, 1), Vector2.Zero, 0, boost, slow), Sixtieth,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.Camera.Pose.Position.Y, 0.01f);
    }

    /// <summary>
    ///     A jump under a ceiling at 200 at 60 Hz: the eye bonks at 192 (200 minus headroom 8) on frame 9, falls, and
    ///     lands at 112 on frame 29, the donor's trace. Without the ceiling the same frame reaches 198.25 and the jump
    ///     lands only on frame 56.
    /// </summary>
    [Fact]
    public void JumpUnderALowCeilingFollowsTheWorldTabTrace()
    {
        var collision = new CameraMotionTestCollision { Ground = 0, CanSampleCeiling = true, Ceiling = 200 };
        var trace = Walk(collision, 32, frame => frame == 1, _ => Sixtieth);
        AssertFrame(trace, 1, 123.25f, true);
        Assert.Equal(675f, trace[0].Motion.VerticalVelocity, Tolerance);
        AssertFrame(trace, 8, 190.33333f, true);
        AssertFrame(trace, 9, 192, true);
        Assert.Equal(0f, trace[8].Motion.VerticalVelocity);
        AssertFrame(trace, 10, 191.58333f, true);
        AssertFrame(trace, 28, 112.83334f, true);
        AssertFrame(trace, 29, 112, false);

        var open = new CameraMotionTestCollision { Ground = 0 };
        var free = Walk(open, 60, frame => frame == 1, _ => Sixtieth);
        AssertFrame(free, 9, 198.25f, true);
        Assert.True(free[54].Motion.IsAirborne);
        AssertFrame(free, 56, 112, false);
    }

    /// <summary>
    ///     A 0.25 second stall on frame 5 of that jump is filtered away and the trace is unchanged; integrating the
    ///     clamped interval instead would already bonk on frame 5 and be falling at 187.83 by frame 9.
    /// </summary>
    [Fact]
    public void AStalledFrameMidJumpLeavesTheTraceUnchanged()
    {
        var collision = new CameraMotionTestCollision { Ground = 0, CanSampleCeiling = true, Ceiling = 200 };
        var trace = Walk(collision, 32, frame => frame == 1, frame => frame == 5 ? 0.25f : Sixtieth);
        AssertFrame(trace, 5, 164.08333f, true);
        AssertFrame(trace, 9, 192, true);
        AssertFrame(trace, 29, 112, false);

        var raw = Walk(collision, 9, frame => frame == 1, frame => frame == 5 ? 0.25f : Sixtieth, filtered: false);
        AssertFrame(raw, 5, 192, true);
        AssertFrame(raw, 9, 187.83333f, true);
    }

    /// <summary>
    ///     A jump whose floor vanishes after launch restores the exact launch pose on frame 28, the first descending
    ///     frame (velocity 700 minus 28 steps of 25), and stays blocked while jump is held, as the donor's void
    ///     recovery does.
    /// </summary>
    [Fact]
    public void AVoidJumpRestoresTheLaunchPoseOnTheFirstDescendingFrame()
    {
        var collision = new CameraMotionTestCollision { Ground = 0 };
        var trace = Walk(collision, 31, frame => frame <= 30, _ => Sixtieth,
            frame => { collision.Ground = frame <= 1 ? 0 : null; });
        AssertFrame(trace, 27, 269.5f, true);
        AssertFrame(trace, 28, 112, false);
        Assert.True(trace[27].Motion.JumpBlockedUntilRelease);
        AssertFrame(trace, 30, 112, false);
        Assert.True(trace[29].Motion.JumpBlockedUntilRelease);
        Assert.False(trace[30].Motion.JumpBlockedUntilRelease);
        Assert.Equal(new Vector3(0, 0, 112), trace[27].Camera.Pose.Position);
    }

    /// <summary>After a void recovery, releasing and pressing jump again over a floor launches a new jump.</summary>
    [Fact]
    public void ReleasingJumpAfterARecoveryAllowsTheNextJump()
    {
        var collision = new CameraMotionTestCollision { Ground = 0 };
        var trace = Walk(collision, 31, frame => frame <= 28 || frame == 30, _ => Sixtieth,
            frame => { collision.Ground = frame <= 1 || frame >= 29 ? 0 : null; });
        AssertFrame(trace, 28, 112, false);
        Assert.True(trace[27].Motion.JumpBlockedUntilRelease);
        AssertFrame(trace, 29, 112, false);
        Assert.False(trace[28].Motion.JumpBlockedUntilRelease);
        AssertFrame(trace, 30, 123.25f, true);
    }

    /// <summary>Runs a seated walking camera through frames of filtered (or raw) intervals.</summary>
    /// <param name="collision">The synthetic floor and ceiling.</param>
    /// <param name="frames">The number of frames.</param>
    /// <param name="jump">Whether jump is held on a one-based frame.</param>
    /// <param name="raw">The measured interval of a one-based frame.</param>
    /// <param name="beforeFrame">Optional change to the surfaces before a one-based frame.</param>
    /// <param name="filtered">Whether the interval passes through a <see cref="FrameDeltaFilter" />.</param>
    /// <returns>One result per frame, index zero for frame one.</returns>
    private static List<CameraMotionResult> Walk(CameraMotionTestCollision collision, int frames, Func<int, bool> jump,
        Func<int, float> raw, Action<int>? beforeFrame = null, bool filtered = true)
    {
        var options = new CameraMotionOptions(Vector3.UnitZ);
        var current = CameraMotion.Advance(Level(new Vector3(0, 0, 112)),
            CameraMotion.Create(options, CameraMotionMode.Walk, collision), default, 0, collision,
            TestContext.Current.CancellationToken);
        Assert.Equal(112f, current.Camera.Pose.Position.Z);
        var filter = new FrameDeltaFilter();
        var results = new List<CameraMotionResult>(frames);
        for (var frame = 1; frame <= frames; frame++)
        {
            beforeFrame?.Invoke(frame);
            var elapsed = filtered ? filter.Push(raw(frame)) : raw(frame);
            current = CameraMotion.Advance(current.Camera, current.Motion,
                new CameraMotionInput(Vector3.Zero, Vector2.Zero, jump: jump(frame)), elapsed, collision,
                TestContext.Current.CancellationToken);
            results.Add(current);
        }

        return results;
    }

    /// <summary>Checks the eye height and airborne state of a one-based frame.</summary>
    /// <param name="trace">The per-frame results.</param>
    /// <param name="frame">The one-based frame.</param>
    /// <param name="height">The expected eye height.</param>
    /// <param name="airborne">Whether the camera is expected to be in the air.</param>
    private static void AssertFrame(List<CameraMotionResult> trace, int frame, float height, bool airborne)
    {
        Assert.Equal(height, Height(trace, frame), Tolerance);
        Assert.Equal(airborne, trace[frame - 1].Motion.IsAirborne);
    }

    /// <summary>Reads the eye height of a one-based frame.</summary>
    /// <param name="trace">The per-frame results.</param>
    /// <param name="frame">The one-based frame.</param>
    /// <returns>The eye's Z.</returns>
    private static float Height(List<CameraMotionResult> trace, int frame)
    {
        return trace[frame - 1].Camera.Pose.Position.Z;
    }

    /// <summary>Creates a level camera looking along +Y with Z up and broad limits.</summary>
    /// <param name="eye">The eye position.</param>
    /// <returns>A camera whose pivot lies 100 units ahead.</returns>
    private static CameraNavigationState Level(Vector3 eye)
    {
        return new CameraNavigationState(eye, eye + new Vector3(0, 100, 0), Vector3.UnitZ,
            CameraLens.Perspective(1, 1, 100_000), new CameraNavigationLimits(0.01, 1_000_000, 0.01f, 1_000_000));
    }
}
