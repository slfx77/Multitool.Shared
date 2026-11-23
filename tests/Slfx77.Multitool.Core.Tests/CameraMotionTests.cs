using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises portable camera integration through exact input states and explicit collision surfaces.</summary>
public sealed class CameraMotionTests
{
    /// <summary>Normalized diagonal movement, combined modifiers and bounded stalled time preserve the sole pose/lens.</summary>
    /// <param name="zUp">Whether the explicit document height axis is Z rather than Y.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FlightNormalizesDiagonalMovementInEitherWorldAxis(bool zUp)
    {
        var up = zUp ? Vector3.UnitZ : Vector3.UnitY;
        var forward = zUp ? Vector3.UnitY : -Vector3.UnitZ;
        var camera = Camera(up * 2, forward, up);
        var motion = CameraMotion.Create(Options(up), CameraMotionMode.Fly);
        var input = new CameraMotionInput(Vector3.One, Vector2.Zero, boost: true, slow: true);
        var result = CameraMotion.Advance(camera, motion, input, 99,
            cancellationToken: TestContext.Current.CancellationToken);
        var moved = result.Camera.Pose.Position - camera.Pose.Position;
        Assert.InRange(Math.Abs(moved.Length() - 1), 0, 0.00001f);
        AssertVector(Vector3.Normalize(Vector3.UnitX + forward + up), moved);
        AssertVector(camera.Pivot - camera.Pose.Position, result.Camera.Pivot - result.Camera.Pose.Position);
        Assert.Same(camera.Lens, result.Camera.Lens);
        Assert.Same(camera.Limits, result.Camera.Limits);
        Assert.Equal(up * 2, camera.Pose.Position);
    }

    /// <summary>Flight and walking retain independent wheel speeds, and unit changes start from explicit defaults.</summary>
    [Fact]
    public void ModeChangesRetainIndependentSpeedsAndResetOnlyPhysics()
    {
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ, Vector3.UnitY);
        var collision = new CameraMotionTestCollision { Ground = 0 };
        var motion = CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Fly);
        var fly = CameraMotion.Advance(camera, motion, new CameraMotionInput(default, default, 2), 0,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(40, fly.Motion.FlySpeed);
        var walk = CameraMotion.ChangeMode(fly.Motion, CameraMotionMode.Walk, collision);
        var slower = CameraMotion.Advance(fly.Camera, walk, new CameraMotionInput(default, default, -1), 0,
            collision, TestContext.Current.CancellationToken);
        Assert.Equal(1, slower.Motion.WalkSpeed);
        Assert.Equal(40, slower.Motion.FlySpeed);
        var returnToFly = CameraMotion.ChangeMode(slower.Motion, CameraMotionMode.Fly);
        Assert.Equal(40, returnToFly.FlySpeed);
        Assert.Equal(1, returnToFly.WalkSpeed);
        var scaled = CameraMotion.Create(new CameraMotionOptions(Vector3.UnitY, 1f / 70), CameraMotionMode.Fly);
        Assert.Equal(4096f / 70, scaled.FlySpeed, 4);
        Assert.Equal(112f / 70, scaled.Options.EyeHeight, 6);
        Assert.Equal(8192f / 70, scaled.Options.MaximumFallDrop, 4);
    }

    /// <summary>Looking from an exact pole uses the current right basis and clamps elevation without changing eye or lens.</summary>
    [Fact]
    public void LookLeavesNamedViewPolesAndClampsPitch()
    {
        var camera = new CameraNavigationState(new Vector3(0, 10, 0), Vector3.Zero, -Vector3.UnitZ,
            CameraLens.Orthographic(8, 0.1f, 100), new CameraNavigationLimits(0.01, 100, 0.01f, 100));
        var motion = CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Fly);
        var result = CameraMotion.Advance(camera, motion,
            new CameraMotionInput(default, new Vector2(0.3f, 100)), 0,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(camera.Pose.Position, result.Camera.Pose.Position);
        Assert.Same(camera.Lens, result.Camera.Lens);
        Assert.InRange(Vector3.Dot(result.Camera.Pose.Forward, Vector3.UnitY), 0.9998f, 0.99999f);
        Assert.InRange(Vector3.Dot(result.Camera.Pose.Right, result.Camera.Pose.Up), -0.00001f, 0.00001f);
        _ = result.Camera.CreateFrame(400, 300);
    }

    /// <summary>Walk entry seats immediately; horizontal collision and stair smoothing affect only their intended axes.</summary>
    [Fact]
    public void WalkingSeatsCollidesAndSmoothsSteps()
    {
        var camera = Camera(new Vector3(0, 50, 0), Vector3.Normalize(new Vector3(0, 1, -1)), Vector3.UnitY);
        var collision = new CameraMotionTestCollision
            { Ground = 0, CanResolveHorizontal = true, HorizontalFraction = 0.5f };
        var motion = CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Walk, collision);
        var seated = CameraMotion.Advance(camera, motion, default, 0, collision, TestContext.Current.CancellationToken);
        Assert.Equal(2, seated.Camera.Pose.Position.Y);
        var moved = CameraMotion.Advance(seated.Camera, seated.Motion,
            new CameraMotionInput(new Vector3(0, 1, 1), default), 0.1f, collision,
            TestContext.Current.CancellationToken);
        Assert.Equal(2, moved.Camera.Pose.Position.Y);
        Assert.InRange(Math.Abs(moved.Camera.Pose.Position.Z + 0.1f), 0, 0.00001f);
        collision.Ground = 0.5f;
        var stepped = CameraMotion.Advance(moved.Camera, moved.Motion, default, 0.1f, collision,
            TestContext.Current.CancellationToken);
        var expected = 2 + 0.5 * (1 - Math.Exp(-1.2));
        Assert.InRange(Math.Abs(stepped.Camera.Pose.Position.Y - expected), 0, 0.00001);
        Assert.False(stepped.Motion.IsAirborne);
    }

    /// <summary>A low ceiling stops ascent and the following gravity samples land at the real floor.</summary>
    [Fact]
    public void JumpBonksAtCeilingAndLandsWithoutRetainingVelocity()
    {
        var collision = new CameraMotionTestCollision { Ground = 0, CanSampleCeiling = true, Ceiling = 2.4f };
        var motion = CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Walk, collision);
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ, Vector3.UnitY);
        var result = CameraMotion.Advance(camera, motion, new CameraMotionInput(default, default, jump: true),
            0.1f, collision, TestContext.Current.CancellationToken);
        Assert.InRange(Math.Abs(result.Camera.Pose.Position.Y - 2.2f), 0, 0.00001f);
        Assert.Equal(0, result.Motion.VerticalVelocity);
        Assert.True(result.Motion.IsAirborne);
        for (var sample = 0; sample < 3; sample++)
        {
            result = CameraMotion.Advance(result.Camera, result.Motion, default, 0.1f, collision,
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(2, result.Camera.Pose.Position.Y);
        Assert.False(result.Motion.IsAirborne);
        Assert.Equal(0, result.Motion.VerticalVelocity);
    }

    /// <summary>Descent over missing ground restores the exact armed anchor and blocks held-jump oscillation.</summary>
    [Fact]
    public void VoidJumpRestoresSafePoseUntilJumpIsReleased()
    {
        var collision = new CameraMotionTestCollision { Ground = 0 };
        var camera = Camera(new Vector3(3, 2, 4), -Vector3.UnitZ, Vector3.UnitY);
        var motion = CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Walk, collision);
        var held = new CameraMotionInput(Vector3.UnitX, default, jump: true);
        var result = CameraMotion.Advance(camera, motion, new CameraMotionInput(default, default, jump: true),
            0.1f, collision, TestContext.Current.CancellationToken);
        collision.Ground = null;
        for (var sample = 0; sample < 10 && result.Motion.IsAirborne; sample++)
        {
            result = CameraMotion.Advance(result.Camera, result.Motion, held, 0.1f, collision,
                TestContext.Current.CancellationToken);
        }

        Assert.False(result.Motion.IsAirborne);
        Assert.True(result.Motion.JumpBlockedUntilRelease);
        Assert.Equal(camera.Pose.Position, result.Camera.Pose.Position);
        collision.Ground = 0;
        var blocked = CameraMotion.Advance(result.Camera, result.Motion,
            new CameraMotionInput(default, default, jump: true), 0.1f, collision,
            TestContext.Current.CancellationToken);
        Assert.False(blocked.Motion.IsAirborne);
        var released = CameraMotion.Advance(blocked.Camera, blocked.Motion, default, 0.1f, collision,
            TestContext.Current.CancellationToken);
        var nextJump = CameraMotion.Advance(released.Camera, released.Motion,
            new CameraMotionInput(default, default, jump: true), 0.1f, collision,
            TestContext.Current.CancellationToken);
        Assert.True(nextJump.Motion.IsAirborne);
    }

    /// <summary>A natural ledge fall receives a bounded groundless watchdog without manufacturing an unknown floor.</summary>
    [Fact]
    public void NaturalFallRecoversAfterBoundedMissingGroundSamples()
    {
        var collision = new CameraMotionTestCollision { Ground = 0 };
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ, Vector3.UnitY);
        var motion = CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Walk, collision);
        var result = CameraMotion.Advance(camera, motion, default, 0, collision, TestContext.Current.CancellationToken);
        collision.Ground = -5;
        result = CameraMotion.Advance(result.Camera, result.Motion, default, 0.1f, collision,
            TestContext.Current.CancellationToken);
        Assert.True(result.Motion.IsAirborne);
        collision.Ground = null;
        for (var sample = 0; sample < 3; sample++)
        {
            result = CameraMotion.Advance(result.Camera, result.Motion, default, 0.1f, collision,
                TestContext.Current.CancellationToken);
        }

        Assert.False(result.Motion.IsAirborne);
        Assert.Equal(camera.Pose.Position, result.Camera.Pose.Position);
        var unknown = CameraMotion.Advance(camera,
            CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Walk, collision),
            new CameraMotionInput(default, default, jump: true), 0.1f, collision,
            TestContext.Current.CancellationToken);
        Assert.Equal(camera.Pose.Position, unknown.Camera.Pose.Position);
        Assert.False(unknown.Motion.IsAirborne);
    }

    /// <summary>Unavailable or malformed collision support never admits silent flight, lifted walls or invalid height.</summary>
    [Fact]
    public void InvalidCapabilitiesAndProviderResultsLeaveInputsUnchanged()
    {
        var options = Options(Vector3.UnitY);
        Assert.False(CameraMotion.CanUseMode(CameraMotionMode.Walk));
        Assert.Throws<NotSupportedException>(() => CameraMotion.Create(options, CameraMotionMode.Walk));
        var collision = new CameraMotionTestCollision { Ground = float.NaN };
        var motion = CameraMotion.Create(options, CameraMotionMode.Walk, collision);
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ, Vector3.UnitY);
        Assert.Throws<InvalidDataException>(() => CameraMotion.Advance(camera, motion, default, 0.1f, collision,
            TestContext.Current.CancellationToken));
        Assert.False(motion.IsAirborne);
        collision.Ground = 0;
        collision.CanResolveHorizontal = true;
        collision.HorizontalFraction = 2;
        Assert.Throws<InvalidDataException>(() => CameraMotion.Advance(camera, motion,
            new CameraMotionInput(Vector3.UnitX, default), 0.1f, collision, TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(0, 2, 0), camera.Pose.Position);
    }

    /// <summary>Pre-cancellation performs no external work, and invalid policies fail before motion can be created.</summary>
    [Fact]
    public void CancellationAndInvalidUnitsDoNotPublishMotion()
    {
        var collision = new CameraMotionTestCollision { Ground = 0 };
        var motion = CameraMotion.Create(Options(Vector3.UnitY), CameraMotionMode.Walk, collision);
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ, Vector3.UnitY);
        Assert.Throws<OperationCanceledException>(() => CameraMotion.Advance(camera, motion, default, 0.1f,
            collision, new CancellationToken(true)));
        Assert.Equal(0, collision.Queries);
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraMotionOptions(Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CameraMotionOptions(Vector3.UnitY, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraMotionOptions(Vector3.UnitY, minimumSpeed: 5000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraMotionInput(default, new Vector2(float.NaN, 0)));
    }

    /// <summary>Constructs a small explicit world-unit policy suitable for independent physics expectations.</summary>
    /// <param name="up">The fixture's height axis.</param>
    /// <returns>A validated policy with a three-step groundless watchdog.</returns>
    private static CameraMotionOptions Options(Vector3 up)
    {
        return new CameraMotionOptions(up, flySpeed: 10, walkSpeed: 2,
            minimumSpeed: 0.1f, maximumFlySpeed: 100, maximumWalkSpeed: 20, scrollFactor: 2,
            eyeHeight: 2, jumpSpeed: 4, gravity: 10, ceilingHeadroom: 0.2f, fallThreshold: 1,
            stepRiseThreshold: 0.01f, stepSettleTolerance: 0.001f, maximumFallDrop: 4,
            maximumGroundlessFallSteps: 3);
    }

    /// <summary>Creates the single target-facing fixture state with broad explicit navigation limits.</summary>
    /// <param name="eye">World-space eye position.</param>
    /// <param name="forward">Viewing direction.</param>
    /// <param name="up">Nonparallel up hint.</param>
    /// <returns>A finite immutable camera.</returns>
    private static CameraNavigationState Camera(Vector3 eye, Vector3 forward, Vector3 up)
    {
        return new CameraNavigationState(eye, eye + forward * 10, up, CameraLens.Perspective(1, 0.1f, 100),
            new CameraNavigationLimits(0.01, 100, 0.01f, 100));
    }

    /// <summary>Compares independent geometric expectations within Float32 rounding.</summary>
    /// <param name="expected">Expected vector.</param>
    /// <param name="actual">Calculated vector.</param>
    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, 0.00001f);
    }
}
