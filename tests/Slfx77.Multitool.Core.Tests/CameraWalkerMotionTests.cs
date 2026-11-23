// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks how <see cref="CameraMotion" /> threads a walker provider's state through walk samples with a scripted
///     provider (<see cref="CameraWalkerTestCollision" />): the state each query receives, when a fresh one starts, the
///     facing and time each query sees, the jump admission, and the refusal of invalid answers.
/// </summary>
/// <remarks>
///     Y up; the eye stands 2 above a flat ground at 0, walks 2 units a second, jumps at 4 against a gravity of 10, and
///     samples last 0.1 second unless a case says otherwise. Each walker answer carries the received serial plus one.
/// </remarks>
public sealed class CameraWalkerMotionTests
{
    private const string NotOwned = "The camera collision provider returned a walker state it does not own.";
    private static readonly CameraMotionInput Forward = new(Vector3.UnitZ, default);
    private static readonly CameraMotionInput Jump = new(default, default, jump: true);

    private static readonly string[] FourMovingSamples =
        ["move", "ground", "move", "ground", "move", "ground", "move", "ground"];

    private static readonly int[] ThreadedSerials = [0, 1, 2, 3, 4, 5, 4, 5];
    private static readonly int[] ProviderCounts = [0, 1, 2, 3, 4, 5, 6, 7];
    private static readonly int[] FreshSerials = [0, 1];
    private static readonly string[] SeatLookAndMove = ["ground", "ground", "move", "ground"];
    private static readonly float[] SeatLookAndMoveSeconds = [0, 0, .1f, .1f];

    /// <summary>
    ///     Each walker query receives the state the previous answer returned and the sample publishes the last one;
    ///     a sample whose ground query throws publishes nothing, so a retry from the caller's motion hands the
    ///     provider the same state again.
    /// </summary>
    /// <remarks>
    ///     Near miss: the provider's own counter, the walker a provider would keep inside itself, is recorded beside
    ///     each serial; it reaches 6 on the retry where the threaded state is back at 4.
    /// </remarks>
    [Fact]
    public void WalkerStateThreadsThroughEachSampleAndOnlyCompleteSamplesPublishIt()
    {
        var token = TestContext.Current.CancellationToken;
        var walker = new CameraWalkerTestCollision { Ground = 0 };
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ);
        var first = CameraMotion.Advance(camera, CameraMotion.Create(Options(), CameraMotionMode.Walk, walker),
            Forward, .1f, walker, token);
        Assert.Equal(2, Serial(first.Motion));
        var second = CameraMotion.Advance(first.Camera, first.Motion, Forward, .1f, walker, token);
        Assert.Equal(4, Serial(second.Motion));
        walker.GroundFailure = new InvalidOperationException("The scripted ground query failed.");
        Assert.Throws<InvalidOperationException>(() =>
            CameraMotion.Advance(second.Camera, second.Motion, Forward, .1f, walker, token));
        walker.GroundFailure = null;
        var retried = CameraMotion.Advance(second.Camera, second.Motion, Forward, .1f, walker, token);
        Assert.Equal(6, Serial(retried.Motion));
        Assert.Equal(FourMovingSamples, walker.Queries.Select(query => query.Member));
        Assert.Equal(ThreadedSerials, walker.Queries.Select(query => query.Serial));
        Assert.Equal(ProviderCounts, walker.Queries.Select(query => query.Counter));
        Assert.Equal(1, walker.Created);
        Assert.All(walker.Queries, query => Assert.False(query.Foreign));
    }

    /// <summary>
    ///     A mode change away and back, a newly created motion state and the same motion state handed to another
    ///     provider each start a fresh walker, and so does a walk sample with a provider that keeps no walker state;
    ///     a change to the same mode keeps the state.
    /// </summary>
    /// <remarks>
    ///     Near misses: reusing the first provider's state with the second, which the second records as a foreign
    ///     state with serial 2, and keeping that state through the stateless sample, which would hand the first
    ///     provider its serial 2 again instead of creating a state.
    /// </remarks>
    [Fact]
    public void ModeChangesAndAnotherProviderStartAFreshWalker()
    {
        var token = TestContext.Current.CancellationToken;
        var first = new CameraWalkerTestCollision { Ground = 0 };
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ);
        var walking = CameraMotion.Advance(camera, CameraMotion.Create(Options(), CameraMotionMode.Walk, first),
            Forward, .1f, first, token);
        Assert.Equal(2, Serial(walking.Motion));
        Assert.Same(walking.Motion, CameraMotion.ChangeMode(walking.Motion, CameraMotionMode.Walk, first));

        var flying = CameraMotion.ChangeMode(walking.Motion, CameraMotionMode.Fly);
        Assert.Null(flying.Walker);
        var back = CameraMotion.ChangeMode(flying, CameraMotionMode.Walk, first);
        Assert.Null(back.Walker);
        _ = CameraMotion.Advance(walking.Camera, back, Forward, .1f, first, token);
        Assert.Equal(2, first.Created);
        Assert.Equal(0, first.Queries[2].Serial);
        var created = CameraMotion.Create(Options(), CameraMotionMode.Walk, first);
        _ = CameraMotion.Advance(walking.Camera, created, Forward, .1f, first, token);
        Assert.Equal(3, first.Created);
        Assert.Equal(0, first.Queries[4].Serial);

        var second = new CameraWalkerTestCollision { Ground = 0 };
        var handed = CameraMotion.Advance(walking.Camera, walking.Motion, Forward, .1f, second, token);
        Assert.Equal(1, second.Created);
        Assert.Equal(FreshSerials, second.Queries.Select(query => query.Serial));
        Assert.All(second.Queries, query => Assert.False(query.Foreign));
        Assert.Same(second, handed.Motion.Walker?.Provider);
        Assert.Equal(6, first.Queries.Count);

        var plain = new CameraMotionTestCollision { Ground = 0 };
        var cleared = CameraMotion.Advance(walking.Camera, walking.Motion, Forward, .1f, plain, token);
        Assert.Null(cleared.Motion.Walker);
        _ = CameraMotion.Advance(cleared.Camera, cleared.Motion, Forward, .1f, first, token);
        Assert.Equal(4, first.Created);
        Assert.Equal(0, first.Queries[^2].Serial);
    }

    /// <summary>
    ///     Both walker queries receive the camera's ground-plane forward after the sample's look: a camera at the
    ///     origin facing -Z, pitched 30 degrees down, that yaws 0.5 radian right while strafing right faces
    ///     (sin 0.5, 0, -cos 0.5).
    /// </summary>
    /// <remarks>
    ///     Near misses: the requested move's direction (cos 0.5, 0, sin 0.5), perpendicular to the facing and so
    ///     sqrt 2 away, and the forward before the look, -Z, 0.4948 away.
    /// </remarks>
    [Fact]
    public void FacingIsTheGroundForwardAfterThisSamplesLook()
    {
        var token = TestContext.Current.CancellationToken;
        var walker = new CameraWalkerTestCollision { Ground = -2 };
        var camera = Camera(Vector3.Zero, new Vector3(0, -.5f, -MathF.Sqrt(3) / 2));
        _ = CameraMotion.Advance(camera, CameraMotion.Create(Options(), CameraMotionMode.Walk, walker),
            new CameraMotionInput(Vector3.UnitX, new Vector2(.5f, 0)), .1f, walker, token);
        var move = walker.Queries[0];
        var ground = walker.Queries[1];
        Assert.Equal("move", move.Member);
        Assert.Equal("ground", ground.Member);
        Near(new Vector3(.479426f, 0, -.877583f), move.Facing);
        Near(new Vector3(.479426f, 0, -.877583f), ground.Facing);
        Near(new Vector3(.877583f, 0, .479426f), Vector3.Normalize(move.Requested));
        Assert.InRange(Vector3.Distance(Vector3.Normalize(move.Requested), move.Facing), 1.414f, 1.415f);
        Assert.InRange(Vector3.Distance(-Vector3.UnitZ, move.Facing), .494f, .496f);
    }

    /// <summary>
    ///     Walker queries receive the bounded sample time: a stalled sample of 99 seconds reaches both as 0.1 second,
    ///     the options' maximum, and the move covers 0.1 second at 2 units a second; zero-time seating and look
    ///     samples ask the ground alone, with zero time.
    /// </summary>
    /// <remarks>Near miss: the unbounded time would hand the provider 99.</remarks>
    [Fact]
    public void StepTimeIsTheBoundedSampleTime()
    {
        var token = TestContext.Current.CancellationToken;
        var walker = new CameraWalkerTestCollision { Ground = 0 };
        var seated = Seat(walker);
        var ground = Assert.Single(walker.Queries);
        Assert.Equal("ground", ground.Member);
        Assert.Equal(0, ground.ElapsedSeconds);
        var looked = CameraMotion.Advance(seated.Camera, seated.Motion,
            new CameraMotionInput(Vector3.UnitZ, new Vector2(.25f, 0)), 0, walker, token);
        _ = CameraMotion.Advance(looked.Camera, looked.Motion, Forward, 99, walker, token);
        Assert.Equal(SeatLookAndMove, walker.Queries.Select(query => query.Member));
        Assert.Equal(SeatLookAndMoveSeconds, walker.Queries.Select(query => query.ElapsedSeconds));
        Assert.InRange(walker.Queries[2].Requested.Length(), .19999f, .20001f);
    }

    /// <summary>
    ///     A held jump the walker refuses neither launches nor latches: three refused samples keep the walker on the
    ///     ground with its eye unchanged, and the first admitted sample, jump still held, launches it (eye 2.3 after
    ///     0.1 second at 4 against a gravity of 10).
    /// </summary>
    /// <remarks>
    ///     Near miss: the same refusing provider seen through its base interface alone, as a provider without walker
    ///     state is walked, launches in the first sample.
    /// </remarks>
    [Fact]
    public void HeldJumpWaitsForAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var walker = new CameraWalkerTestCollision { Ground = 0, JumpAdmitted = false };
        var seated = Seat(walker);
        var result = seated;
        for (var sample = 1; sample <= 3; sample++)
        {
            result = CameraMotion.Advance(result.Camera, result.Motion, Jump, .1f, walker, token);
            Assert.False(result.Motion.IsAirborne);
            Assert.False(result.Motion.JumpBlockedUntilRelease);
            Assert.Equal(seated.Camera.Pose.Position, result.Camera.Pose.Position);
        }

        walker.JumpAdmitted = true;
        result = CameraMotion.Advance(result.Camera, result.Motion, Jump, .1f, walker, token);
        Assert.True(result.Motion.IsAirborne);
        Assert.InRange(Math.Abs(result.Camera.Pose.Position.Y - 2.3f), 0, .00001f);

        var refusing = new CameraWalkerTestCollision { Ground = 0, JumpAdmitted = false };
        var view = new StatelessView(refusing);
        var plain = Seat(view);
        var launched = CameraMotion.Advance(plain.Camera, plain.Motion, Jump, .1f, view, token);
        Assert.True(launched.Motion.IsAirborne);
        Assert.Empty(refusing.Queries);
        Assert.Equal(2, refusing.BaseQueries);
    }

    /// <summary>
    ///     A provider without walker state walks as before: the same query counts (one ground query to seat, then one
    ///     horizontal and one ground query for a move) and no walker state. A composite whose ground source is a
    ///     walker provider asks that source's base ground member only.
    /// </summary>
    [Fact]
    public void StatelessProvidersAreUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var plain = new CameraMotionTestCollision { Ground = 0, CanResolveHorizontal = true };
        var seated = Seat(plain);
        Assert.Null(seated.Motion.Walker);
        Assert.Equal(1, plain.Queries);
        var moved = CameraMotion.Advance(seated.Camera, seated.Motion, Forward, .1f, plain, token);
        Assert.Null(moved.Motion.Walker);
        Assert.Equal(3, plain.Queries);
        Near(new Vector3(0, 2, -.2f), moved.Camera.Pose.Position);

        var source = new CameraWalkerTestCollision { Ground = 0 };
        var geometry = new CameraMotionTestCollision { CanResolveHorizontal = true };
        var body = new SceneWalkBody(2, .4f, .3f, .2f, .01f);
        var composite = new CompositeCameraCollisionProvider(source, geometry, body);
        var composed = CameraMotion.Advance(Camera(new Vector3(0, 2, 0), -Vector3.UnitZ),
            CameraMotion.Create(Options(), CameraMotionMode.Walk, composite), Forward, .1f, composite, token);
        Assert.Null(composed.Motion.Walker);
        Assert.Equal(0, source.Created);
        Assert.Empty(source.Queries);
        Assert.Equal(1, source.BaseQueries);
        Assert.Equal(2, geometry.Queries);
        Near(new Vector3(0, 2, -.2f), composed.Camera.Pose.Position);
    }

    /// <summary>
    ///     A created or answered state of another provider, an answer without a state, a non-finite height and an
    ///     enlarged or non-finite move are each refused, and the same motion then walks normally, handing the provider
    ///     the state it holds; the value types refuse a missing state, a zero or non-finite facing and a negative or
    ///     non-finite time.
    /// </summary>
    /// <remarks>
    ///     Control: the same moving sample from the same motion, answered validly, succeeds and hands the provider
    ///     the state the caller holds (serial 1), and a nonzero facing that is not a unit vector is accepted as given.
    /// </remarks>
    [Fact]
    public void InvalidWalkerAnswersAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var walker = new CameraWalkerTestCollision { Ground = 0 };
        var other = new CameraWalkerTestCollision { Ground = 0 };
        var camera = Camera(new Vector3(0, 2, 0), -Vector3.UnitZ);
        var fresh = CameraMotion.Create(Options(), CameraMotionMode.Walk, walker);
        walker.Owner = other;
        Assert.Equal(NotOwned, Refused(camera, fresh, default, walker).Message);
        Assert.Empty(walker.Queries);
        walker.Owner = null;
        var seated = CameraMotion.Advance(camera, fresh, default, 0, walker, token);
        Assert.Equal(new Vector3(0, 2, 0), seated.Camera.Pose.Position);
        Assert.Equal(1, Serial(seated.Motion));

        walker.Owner = other;
        Assert.Equal(NotOwned, Refused(seated.Camera, seated.Motion, Forward, walker).Message);
        Assert.Equal(NotOwned, Refused(seated.Camera, seated.Motion, default, walker).Message);
        walker.Owner = null;
        walker.EmptyAnswers = true;
        Assert.Equal(NotOwned, Refused(seated.Camera, seated.Motion, Forward, walker).Message);
        Assert.Equal(NotOwned, Refused(seated.Camera, seated.Motion, default, walker).Message);
        walker.EmptyAnswers = false;
        walker.Ground = float.NaN;
        Assert.Equal("The camera collision provider returned a non-finite height.",
            Refused(seated.Camera, seated.Motion, default, walker).Message);
        walker.Ground = float.PositiveInfinity;
        Assert.Equal("The camera collision provider returned a non-finite height.",
            Refused(seated.Camera, seated.Motion, default, walker).Message);
        walker.Ground = 0;
        walker.HorizontalFraction = 2;
        Assert.Equal("The camera collision provider enlarged or lifted a horizontal move.",
            Refused(seated.Camera, seated.Motion, Forward, walker).Message);
        walker.HorizontalFraction = float.NaN;
        Assert.Equal("The camera collision provider returned a non-finite displacement.",
            Refused(seated.Camera, seated.Motion, Forward, walker).Message);
        walker.HorizontalFraction = 1;

        var state = seated.Motion.Walker!;
        var control = CameraMotion.Advance(seated.Camera, seated.Motion, Forward, .1f, walker, token);
        Assert.Equal(1, walker.Queries[^2].Serial);
        Assert.Equal(3, Serial(control.Motion));
        Near(new Vector3(0, 2, -.2f), control.Camera.Pose.Position);

        Assert.Throws<ArgumentNullException>(() => new CameraWalkerStep(null!, Vector3.UnitX, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraWalkerStep(state, Vector3.Zero, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraWalkerStep(state, new Vector3(float.NaN, 0, 0), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraWalkerStep(state, Vector3.UnitX, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraWalkerStep(state, Vector3.UnitX, float.NaN));
        Assert.Throws<ArgumentNullException>(() => new CameraWalkerMove(Vector3.Zero, null!));
        Assert.Throws<ArgumentNullException>(() => new CameraWalkerGround(0, true, null!));
        Assert.Throws<ArgumentNullException>(() => new CameraWalkerTestState(null!, 0));
        Assert.Equal(new Vector3(0, 0, -2), new CameraWalkerStep(state, new Vector3(0, 0, -2), 0).Facing);
    }

    /// <summary>Advances one sample that must be refused as invalid data.</summary>
    /// <param name="camera">The caller's camera.</param>
    /// <param name="motion">The caller's motion state.</param>
    /// <param name="input">The sample's input.</param>
    /// <param name="walker">The scripted provider.</param>
    /// <returns>The refusal.</returns>
    private static InvalidDataException Refused(CameraNavigationState camera, CameraMotionState motion,
        CameraMotionInput input, CameraWalkerTestCollision walker)
    {
        return Assert.Throws<InvalidDataException>(() =>
            CameraMotion.Advance(camera, motion, input, .1f, walker, TestContext.Current.CancellationToken));
    }

    /// <summary>Seats a new walk at (0, 2, 0) facing -Z with a zero-time sample.</summary>
    /// <param name="collision">The provider to walk.</param>
    /// <returns>The seated camera and motion.</returns>
    private static CameraMotionResult Seat(ICameraCollisionProvider collision)
    {
        return CameraMotion.Advance(Camera(new Vector3(0, 2, 0), -Vector3.UnitZ),
            CameraMotion.Create(Options(), CameraMotionMode.Walk, collision), default, 0, collision,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Reads the scripted walker serial a motion state carries.</summary>
    /// <param name="motion">The motion state.</param>
    /// <returns>The serial.</returns>
    private static int Serial(CameraMotionState motion)
    {
        return Assert.IsType<CameraWalkerTestState>(motion.Walker).Serial;
    }

    /// <summary>The fixture's Y-up policy, the one <see cref="CameraMotionTests" /> uses.</summary>
    /// <returns>The policy: eye height 2, walk speed 2, jump 4, gravity 10, samples of at most 0.1 s.</returns>
    private static CameraMotionOptions Options()
    {
        return new CameraMotionOptions(Vector3.UnitY, flySpeed: 10, walkSpeed: 2,
            minimumSpeed: 0.1f, maximumFlySpeed: 100, maximumWalkSpeed: 20, scrollFactor: 2,
            eyeHeight: 2, jumpSpeed: 4, gravity: 10, ceilingHeadroom: 0.2f, fallThreshold: 1,
            stepRiseThreshold: 0.01f, stepSettleTolerance: 0.001f, maximumFallDrop: 4,
            maximumGroundlessFallSteps: 3);
    }

    /// <summary>Creates a target-facing camera with broad navigation limits.</summary>
    /// <param name="eye">World-space eye position.</param>
    /// <param name="forward">Unit viewing direction.</param>
    /// <returns>The camera.</returns>
    private static CameraNavigationState Camera(Vector3 eye, Vector3 forward)
    {
        return new CameraNavigationState(eye, eye + forward * 10, Vector3.UnitY, CameraLens.Perspective(1, 0.1f, 100),
            new CameraNavigationLimits(0.01, 100, 0.01f, 100));
    }

    /// <summary>Compares vectors within a Float32 tolerance.</summary>
    /// <param name="expected">The expected vector.</param>
    /// <param name="actual">The actual vector.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .00001f);
    }

    /// <summary>The scripted walker seen through the base interface alone, as a stateless provider.</summary>
    /// <param name="inner">The scripted walker whose base members answer.</param>
    private sealed class StatelessView(CameraWalkerTestCollision inner) : ICameraCollisionProvider
    {
        /// <summary>Gets the inner provider's ground capability.</summary>
        public bool CanSampleGround => inner.CanSampleGround;

        /// <summary>Gets the inner provider's ceiling capability.</summary>
        public bool CanSampleCeiling => inner.CanSampleCeiling;

        /// <summary>Gets the inner provider's horizontal capability.</summary>
        public bool CanResolveHorizontal => inner.CanResolveHorizontal;

        /// <summary>Asks the inner provider's base ground member.</summary>
        /// <param name="eye">The eye.</param>
        /// <param name="worldUp">The height axis.</param>
        /// <param name="cancellationToken">Cancellation for the query.</param>
        /// <returns>The inner provider's answer.</returns>
        public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
        {
            return inner.SampleGround(eye, worldUp, cancellationToken);
        }

        /// <summary>Asks the inner provider's base ceiling member.</summary>
        /// <param name="eye">The eye.</param>
        /// <param name="worldUp">The height axis.</param>
        /// <param name="cancellationToken">Cancellation for the query.</param>
        /// <returns>The inner provider's answer.</returns>
        public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
        {
            return inner.SampleCeiling(eye, worldUp, cancellationToken);
        }

        /// <summary>Asks the inner provider's base horizontal member.</summary>
        /// <param name="eye">The eye.</param>
        /// <param name="requestedDisplacement">The requested move.</param>
        /// <param name="worldUp">The height axis.</param>
        /// <param name="cancellationToken">Cancellation for the query.</param>
        /// <returns>The inner provider's answer.</returns>
        public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
            CancellationToken cancellationToken)
        {
            return inner.ResolveHorizontal(eye, requestedDisplacement, worldUp, cancellationToken);
        }
    }
}
