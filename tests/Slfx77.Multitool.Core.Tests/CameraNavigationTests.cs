using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Independent geometric and projection invariants for immutable portable camera navigation.</summary>
public sealed class CameraNavigationTests
{
    /// <summary>Derives an explicit target-facing pose while retaining the caller's exact pivot, lens and limits.</summary>
    [Fact]
    public void ConstructionUsesExplicitDocumentCoordinatesAndRoll()
    {
        var pivot = new Vector3(10, 20, 30);
        var limits = Limits();
        var lens = CameraLens.Perspective(1, .25f, 250);
        var state = new CameraNavigationState(pivot + new Vector3(0, -5, 0), pivot, Vector3.UnitZ, lens, limits);
        Assert.Equal(pivot, state.Pivot);
        Assert.Equal(5, state.Distance);
        Assert.Equal(Vector3.UnitY, state.Pose.Forward);
        Assert.Equal(Vector3.UnitZ, state.Pose.Up);
        Assert.Equal(Vector3.UnitX, state.Pose.Right);
        Assert.Same(lens, state.Lens);
        Assert.Same(limits, state.Limits);
    }

    /// <summary>
    ///     Identity commands validate their inputs but preserve the complete immutable state without accumulating
    ///     rounding.
    /// </summary>
    [Fact]
    public void NoOpCommandsRetainExactState()
    {
        var state = new CameraNavigationState(new Vector3(7, -3, 4), new Vector3(-2, 1, -3),
            new Vector3(1, 2, 4), CameraLens.Perspective(1.2f, .1f, 100), Limits());
        Assert.Same(state, CameraNavigation.Pan(state, Vector2.Zero, 719, 411));
        Assert.Same(state, CameraNavigation.Orbit(state, Quaternion.Identity));
        Assert.Same(state, CameraNavigation.Orbit(state, new Quaternion(0, 0, 0, -float.Epsilon)));
        Assert.Same(state, CameraNavigation.OrbitWithUpHint(state, Quaternion.Identity, state.Pose.Up));
        Assert.Same(state, CameraNavigation.Dolly(state, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigation.Pan(state, Vector2.Zero, 0, 411));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigation.OrbitWithUpHint(
            State(), Quaternion.Identity, -Vector3.UnitZ));
    }

    /// <summary>An exact half turn retains the pivot and distance in both Y-up and Z-up document conventions.</summary>
    /// <param name="zUp">Whether the document uses positive Z as its explicit up reference.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrbitPreservesPivotAndDistanceWithoutGameAxisAssumptions(bool zUp)
    {
        var pivot = new Vector3(2, 3, 4);
        var up = zUp ? Vector3.UnitZ : Vector3.UnitY;
        var radial = zUp ? new Vector3(0, -8, 0) : new Vector3(0, 0, 8);
        var state = new CameraNavigationState(pivot + radial, pivot, up,
            CameraLens.Perspective(1, .5f, 50), Limits());
        var rotated = CameraNavigation.OrbitWithUpHint(state, new Quaternion(up, 0), up);
        Assert.Equal(pivot, rotated.Pivot);
        Assert.Equal(pivot - radial, rotated.Pose.Position);
        Assert.Equal(state.Distance, rotated.Distance);
        Assert.Equal(up, rotated.Pose.Up);
        Assert.Equal(-state.Pose.Forward, rotated.Pose.Forward);
        Assert.Same(state.Lens, rotated.Lens);
        Assert.Same(state.Limits, rotated.Limits);
        Assert.Equal(pivot + radial, state.Pose.Position);
    }

    /// <summary>A rational cyclic quaternion rotates eye, forward and roll together without losing a complete revolution.</summary>
    [Fact]
    public void TransportedOrbitPreservesBasisAndReturnsAfterThreeCyclicRotations()
    {
        var state = State();
        var rotation = new Quaternion(.5f, .5f, .5f, .5f);
        var first = CameraNavigation.Orbit(state, rotation);
        Assert.Equal(new Vector3(8, 0, 0), first.Pose.Position);
        Assert.Equal(-Vector3.UnitX, first.Pose.Forward);
        Assert.Equal(Vector3.UnitZ, first.Pose.Up);
        var third = CameraNavigation.Orbit(CameraNavigation.Orbit(first, rotation), rotation);
        Assert.Equal(state.Pose.Position, third.Pose.Position);
        Assert.Equal(state.Pose.Up, third.Pose.Up);
        Assert.Equal(state.Pivot, third.Pivot);
    }

    /// <summary>Fixed world-up and transported roll are distinct explicit policies for the same orbit.</summary>
    [Fact]
    public void FixedUpPolicyDoesNotImplicitlyTransportRoll()
    {
        var state = State();
        var rotation = new Quaternion(.5f, .5f, .5f, .5f);
        var transported = CameraNavigation.Orbit(state, rotation);
        var fixedUp = CameraNavigation.OrbitWithUpHint(state, rotation, Vector3.UnitY);
        Assert.Equal(transported.Pose.Position, fixedUp.Pose.Position);
        Assert.Equal(Vector3.UnitZ, transported.Pose.Up);
        Assert.Equal(Vector3.UnitY, fixedUp.Pose.Up);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraNavigation.OrbitWithUpHint(state, rotation, Vector3.UnitX));
        Assert.Equal(new Vector3(0, 0, 8), state.Pose.Position);
    }

    /// <summary>A rotation followed by its inverse preserves a translated, rolled camera within Float32 coordinate precision.</summary>
    [Fact]
    public void InverseOrbitRecoversTranslatedRolledCamera()
    {
        var state = new CameraNavigationState(new Vector3(7, 5, 12), new Vector3(2, -3, 4),
            new Vector3(1, 2, 1), CameraLens.Orthographic(12, .5f, 100), Limits());
        var rotation = new Quaternion(1, 2, 3, 4);
        var result = CameraNavigation.Orbit(CameraNavigation.Orbit(state, rotation), Quaternion.Conjugate(rotation));
        AssertVector(state.Pose.Position, result.Pose.Position, .000003f);
        AssertVector(state.Pose.Up, result.Pose.Up);
        Assert.Equal(state.Pivot, result.Pivot);
        Assert.InRange(Math.Abs(state.Distance - result.Distance), 0, .000003);
    }

    /// <summary>Quaternion normalization handles equivalent rotations across the finite Float32 exponent range.</summary>
    [Fact]
    public void QuaternionScaleDoesNotChangeRotation()
    {
        var state = State();
        var expected = CameraNavigation.Orbit(state, new Quaternion(0, 1, 0, 0));
        foreach (var scale in new[] { float.Epsilon, float.MaxValue, -float.MaxValue })
        {
            var actual = CameraNavigation.Orbit(state, new Quaternion(0, scale, 0, 0));
            Assert.Equal(expected.Pose.Position, actual.Pose.Position);
            Assert.Equal(expected.Pose.Up, actual.Pose.Up);
        }
    }

    /// <summary>
    ///     Real rounded projection scales map pan to the requested screen displacement for rolled cameras and both lens
    ///     families.
    /// </summary>
    /// <param name="perspective">Whether the supplied lens uses perspective depth.</param>
    /// <param name="width">Actual viewport width, covering portrait, square and wide allocations.</param>
    [Theory]
    [InlineData(true, 200f)]
    [InlineData(true, 400f)]
    [InlineData(true, 900f)]
    [InlineData(false, 200f)]
    [InlineData(false, 400f)]
    [InlineData(false, 900f)]
    public void PanMovesPivotPlaneByActualViewportDelta(bool perspective, float width)
    {
        const float height = 400;
        var state = new CameraNavigationState(new Vector3(3, 4, 10), new Vector3(3, 4, 2),
            new Vector3(1, 1, 0), Lens(perspective), Limits());
        var point = state.Pivot + state.Pose.Right * 2 + state.Pose.Up;
        var before = Project(state.CreateFrame(width, height), point, width, height);
        var delta = new Vector2(37, -19);
        var moved = CameraNavigation.Pan(state, delta, width, height);
        var after = Project(moved.CreateFrame(width, height), point, width, height);
        Assert.InRange(Math.Abs(after.X - before.X - delta.X), 0, .0002f);
        Assert.InRange(Math.Abs(after.Y - before.Y - delta.Y), 0, .0002f);
        AssertVector(moved.Pose.Position - state.Pose.Position, moved.Pivot - state.Pivot);
        AssertVector(state.Pose.Forward, moved.Pose.Forward);
        AssertVector(state.Pose.Up, moved.Pose.Up);
        Assert.Equal(state.Distance, moved.Distance);
        Assert.Same(state.Lens, moved.Lens);
    }

    /// <summary>Pan has an independent analytic screen-space distance and does not incorporate a game ground plane.</summary>
    [Fact]
    public void PanUsesLensDepthAndRoll()
    {
        var ortho = State(false);
        var moved = CameraNavigation.Pan(ortho, new Vector2(100, 50), 800, 400);
        Assert.Equal(new Vector3(-2, 1, 0), moved.Pivot);
        Assert.Equal(new Vector3(-2, 1, 8), moved.Pose.Position);
        var rolled = new CameraNavigationState(ortho.Pose.Position, Vector3.Zero, Vector3.UnitX,
            ortho.Lens, ortho.Limits);
        Assert.Equal(new Vector3(1, 2, 0), CameraNavigation.Pan(rolled, new Vector2(100, 50), 800, 400).Pivot);
        var farOrtho = new CameraNavigationState(new Vector3(0, 0, 16), Vector3.Zero, Vector3.UnitY,
            ortho.Lens, ortho.Limits);
        Assert.Equal(moved.Pivot, CameraNavigation.Pan(farOrtho, new Vector2(100, 50), 800, 400).Pivot);
        var perspective = State();
        var farPerspective = new CameraNavigationState(new Vector3(0, 0, 16), Vector3.Zero, Vector3.UnitY,
            perspective.Lens, perspective.Limits);
        AssertVector(2 * CameraNavigation.Pan(perspective, new Vector2(100, 50), 800, 400).Pivot,
            CameraNavigation.Pan(farPerspective, new Vector2(100, 50), 800, 400).Pivot);
    }

    /// <summary>Equivalent logical and physical viewport/delta scaling yields the same camera with no hidden DPI multiplier.</summary>
    [Fact]
    public void PanIsInvariantToConsistentViewportUnitScaling()
    {
        var state = State();
        var logical = CameraNavigation.Pan(state, new Vector2(11, -7), 640, 480);
        var physical = CameraNavigation.Pan(state, new Vector2(22, -14), 1280, 960);
        Assert.Equal(logical.Pivot, physical.Pivot);
        Assert.Equal(logical.Pose.Position, physical.Pose.Position);
        AssertVector(state.Pose.Position, CameraNavigation.Pan(logical, new Vector2(-11, 7), 640, 480).Pose.Position);
    }

    /// <summary>Perspective dolly changes distance alone, clamps explicitly and preserves lens clipping even at extreme gains.</summary>
    [Fact]
    public void PerspectiveDollyUsesDistanceAndInclusiveLimits()
    {
        var state = State();
        var close = CameraNavigation.Dolly(state, .25);
        Assert.Equal(2, close.Distance);
        Assert.Equal(new Vector3(0, 0, 2), close.Pose.Position);
        Assert.Equal(state.Pivot, close.Pivot);
        Assert.Same(state.Lens, close.Lens);
        var minimum = CameraNavigation.Dolly(state, double.Epsilon);
        var maximum = CameraNavigation.Dolly(state, double.MaxValue);
        Assert.Equal(state.Limits.MinimumDistance, minimum.Distance);
        Assert.Equal(state.Limits.MaximumDistance, maximum.Distance);
        Assert.Same(minimum, CameraNavigation.Dolly(minimum, .5));
        Assert.Same(maximum, CameraNavigation.Dolly(maximum, 2));
        Assert.Equal(state.Pose.Position, CameraNavigation.Dolly(close, 4).Pose.Position);
        Assert.Same(state.Lens, maximum.Lens);
    }

    /// <summary>Orthographic dolly changes full height without moving the eye or pivot and preserves its clipping values.</summary>
    [Fact]
    public void OrthographicDollyUsesHeightWithoutMovingTheCamera()
    {
        var state = State(false);
        var zoomed = CameraNavigation.Dolly(state, .25);
        Assert.Equal(2, zoomed.Lens.VerticalExtent);
        Assert.Equal(state.Pose.Position, zoomed.Pose.Position);
        Assert.Equal(state.Pivot, zoomed.Pivot);
        Assert.Equal(state.Distance, zoomed.Distance);
        Assert.Equal(state.Lens.Near, zoomed.Lens.Near);
        Assert.Equal(state.Lens.Far, zoomed.Lens.Far);
        var minimum = CameraNavigation.Dolly(state, double.Epsilon);
        var maximum = CameraNavigation.Dolly(state, double.MaxValue);
        Assert.Equal(state.Limits.MinimumOrthographicHeight, minimum.Lens.VerticalExtent);
        Assert.Equal(state.Limits.MaximumOrthographicHeight, maximum.Lens.VerticalExtent);
        Assert.Same(minimum, CameraNavigation.Dolly(minimum, .5));
        Assert.Same(maximum, CameraNavigation.Dolly(maximum, 2));
        Assert.Equal(state.Lens.VerticalExtent, CameraNavigation.Dolly(zoomed, 4).Lens.VerticalExtent);
    }

    /// <summary>
    ///     Ordinary translated diagonal zoom remains usable when nearest Float32 rounding crosses either exact clamp
    ///     bound.
    /// </summary>
    [Fact]
    public void DollySelectsAnAdmissibleImmediateNeighborAtBothDistanceBounds()
    {
        var pivot = new Vector3(10, -7, 3);
        var state = new CameraNavigationState(new Vector3(13, -3, 8), pivot, Vector3.UnitY, Lens(true),
            new CameraNavigationLimits(3, 17, 1, 128));
        // Independent nearest Float32 coordinates for pivot + (3,4,5) * {3,17}/sqrt(50).
        var nearestMinimum = new Vector3(11.272791862487793f, -5.302943706512451f, 5.1213202476501465f);
        var nearestMaximum = new Vector3(17.21249008178711f, 2.616652250289917f, 15.020814895629883f);
        Assert.True(Separation(nearestMinimum, pivot) < 3);
        Assert.True(Separation(nearestMaximum, pivot) > 17);
        var close = CameraNavigation.Dolly(state, .0001);
        var far = CameraNavigation.Dolly(state, 10000);
        Assert.InRange(close.Distance, 3, 3.000001);
        Assert.InRange(far.Distance, 16.999998, 17);
        AssertAdjacent(nearestMinimum, close.Pose.Position);
        AssertAdjacent(nearestMaximum, far.Pose.Position);
        Assert.Equal(new Vector3(11.272791862487793f, -5.302943706512451f, 5.121320724487305f), close.Pose.Position);
        Assert.Equal(new Vector3(17.21249008178711f, 2.616652011871338f, 15.020814895629883f), far.Pose.Position);
        Assert.Equal(pivot, close.Pivot);
        Assert.Equal(pivot, far.Pivot);
        Assert.Same(state.Lens, close.Lens);
        Assert.Same(state.Lens, far.Lens);
    }

    /// <summary>
    ///     Rounded squared-error ties must not introduce an unnecessary subnormal axis that invalidates the rendered
    ///     frame.
    /// </summary>
    [Fact]
    public void DiagonalMinimumClampPreservesZeroAxisAndProducesAValidFrame()
    {
        var state = new CameraNavigationState(new Vector3(1, 1, 0), Vector3.Zero, Vector3.UnitZ,
            Lens(true), new CameraNavigationLimits(1, 2, 1, 128));
        var result = CameraNavigation.Dolly(state, .01);
        Assert.Equal(0, result.Pose.Position.Z);
        Assert.Equal(new Vector3(.7071067690849304f, .7071068286895752f, 0), result.Pose.Position);
        Assert.Equal(Vector3.UnitZ, result.Pose.Up);
        Assert.InRange(result.Distance, 1, 2);
        _ = result.CreateFrame(800, 400);
        Assert.Equal(new Vector3(1, 1, 0), state.Pose.Position);
    }

    /// <summary>Symmetric squared and component-error ties use the documented ascending coordinate order on every invocation.</summary>
    [Fact]
    public void SymmetricClampTiesUseDeterministicCoordinateOrder()
    {
        var state = new CameraNavigationState(new Vector3(1, 1, 0), Vector3.Zero, Vector3.UnitZ,
            Lens(true), new CameraNavigationLimits(1, 2, 1, 128));
        var expected = new Vector3(.7071067690849304f, .7071068286895752f, 0);
        var symmetric = new Vector3(expected.Y, expected.X, 0);
        Assert.Equal(Separation(expected, Vector3.Zero), Separation(symmetric, Vector3.Zero));
        Assert.True(expected.X < symmetric.X);
        for (var index = 0; index < 8; index++)
        {
            Assert.Equal(expected, CameraNavigation.Dolly(state, .01).Pose.Position);
        }
    }

    /// <summary>Repeated non-axis rotations at a distance boundary keep a translated camera inside the exact bounds.</summary>
    [Fact]
    public void OrbitAtClampedDistanceRemainsUsableWithoutWideningLimits()
    {
        var state = new CameraNavigationState(new Vector3(13, -3, 8), new Vector3(10, -7, 3), Vector3.UnitY,
            Lens(true), new CameraNavigationLimits(3, 17, 1, 128));
        foreach (var factor in new[] { .0001, 10000d })
        {
            var current = CameraNavigation.Dolly(state, factor);
            var originalDistance = current.Distance;
            for (var index = 0; index < 120; index++)
            {
                current = CameraNavigation.Orbit(current, new Quaternion(1, 2, 3, 4));
                Assert.Equal(state.Pivot, current.Pivot);
                Assert.InRange(current.Distance, 3, 17);
                Assert.InRange(Math.Abs(current.Distance - originalDistance), 0, .00005);
                _ = current.CreateFrame(800, 400);
            }
        }
    }

    /// <summary>Pan uses the rounded translated pivot when selecting a local eye neighbor at the zoom boundary.</summary>
    [Fact]
    public void PanAtDistanceBoundaryPreservesExactLimitAndViewportMotion()
    {
        var state = new CameraNavigationState(new Vector3(13, -3, 8), new Vector3(10, -7, 3), Vector3.UnitY,
            Lens(false), new CameraNavigationLimits(1, Math.Sqrt(50), 1, 128));
        var roundedPivot = new Vector3(16.002450942993164f, -7, -.6014701128005981f);
        var nearestEye = new Vector3(19.002450942993164f, -3, 4.398530006408691f);
        Assert.True(Separation(nearestEye, roundedPivot) > state.Limits.MaximumDistance);
        var before = Project(state.CreateFrame(800, 400), state.Pivot, 800, 400);
        var moved = CameraNavigation.Pan(state, new Vector2(-350, 0), 800, 400);
        Assert.Equal(roundedPivot, moved.Pivot);
        AssertAdjacent(nearestEye, moved.Pose.Position);
        Assert.InRange(moved.Distance, 1, state.Limits.MaximumDistance);
        var after = Project(moved.CreateFrame(800, 400), state.Pivot, 800, 400);
        Assert.InRange(Math.Abs(after.X - before.X + 350), 0, .001f);
        Assert.InRange(Math.Abs(after.Y - before.Y), 0, .001f);
    }

    /// <summary>A fixed interval with no admissible local Float32 point fails without accepting a broad radial tolerance.</summary>
    [Fact]
    public void FixedDistanceWithoutRepresentableLocalOrbitFailsExplicitly()
    {
        var state = new CameraNavigationState(new Vector3(0, 0, 1), Vector3.Zero, Vector3.UnitY,
            Lens(true), new CameraNavigationLimits(1, 1, 1, 128));
        Assert.Throws<ArithmeticException>(() => CameraNavigation.Orbit(state, new Quaternion(1, 2, 3, 4)));
        Assert.Equal(1, state.Distance);
        Assert.Equal(Vector3.UnitZ, state.Pose.Position);
    }

    /// <summary>
    ///     Arbitrary navigation preserves explicit clipping rather than claiming that originally framed bounds stay
    ///     visible.
    /// </summary>
    [Fact]
    public void FramingResultCanBeNavigatedWithoutImplicitClippingExpansion()
    {
        var bounds = new Bounds3(new Vector3(-1), new Vector3(1));
        var frame = CameraFraming.Perspective(bounds, Vector3.UnitZ, Vector3.UnitY, 1, 2, .01);
        var state = new CameraNavigationState(frame.Pose.Position, bounds.Center, frame.Pose.Up, frame.Lens, Limits());
        var far = CameraNavigation.Dolly(state, 100);
        Assert.True(far.Distance > frame.Lens.Far);
        Assert.Same(frame.Lens, far.Lens);
        Assert.Equal(frame.Lens.Near, far.CreateFrame(800, 400).Lens.Near);
    }

    /// <summary>Large finite endpoint differences are not reduced to Float32 before a valid orbit is calculated.</summary>
    [Fact]
    public void OrbitKeepsLargeFiniteRadialArithmeticInDoublePrecision()
    {
        var state = new CameraNavigationState(new Vector3(float.MaxValue, 0, 0),
            new Vector3(-float.MaxValue, 0, 0), Vector3.UnitY, Lens(true),
            new CameraNavigationLimits(1, 1e39, 1, 100));
        Assert.Same(state, CameraNavigation.Orbit(state, Quaternion.Identity));
        var rolled = CameraNavigation.Orbit(state, new Quaternion(1, 0, 0, 0));
        Assert.Equal(state.Pose.Position, rolled.Pose.Position);
        Assert.Equal(-Vector3.UnitY, rolled.Pose.Up);
        Assert.Equal(state.Distance, rolled.Distance);
    }

    /// <summary>Unrepresentable orbit and pan results fail without publishing a repaired or partially changed camera.</summary>
    [Fact]
    public void FailedMovementRetainsOriginalState()
    {
        var state = new CameraNavigationState(new Vector3(float.MaxValue, 0, 0),
            new Vector3(-float.MaxValue, 0, 0), Vector3.UnitY, Lens(true),
            new CameraNavigationLimits(1, 1e39, 1, 100));
        Assert.Throws<ArithmeticException>(() => CameraNavigation.Orbit(state, new Quaternion(0, 1, 0, 0)));
        Assert.Equal(new Vector3(float.MaxValue, 0, 0), state.Pose.Position);
        Assert.Equal(new Vector3(-float.MaxValue, 0, 0), state.Pivot);
        var ordinary = State(false);
        Assert.Throws<ArithmeticException>(() => CameraNavigation.Pan(ordinary, new Vector2(float.MaxValue, 0), 1, 1));
        Assert.Equal(Vector3.Zero, ordinary.Pivot);
        Assert.Equal(new Vector3(0, 0, 8), ordinary.Pose.Position);
    }

    /// <summary>Limits cannot silently clamp an initially inconsistent pose or orthographic lens into a different view.</summary>
    [Fact]
    public void InitialOutOfBoundsAndUndefinedStatesAreRejected()
    {
        var lens = Lens(true);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CameraNavigationState(Vector3.Zero, Vector3.Zero, Vector3.UnitY, lens, Limits()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CameraNavigationState(new Vector3(0, 0, .25f), Vector3.Zero, Vector3.UnitY, lens, Limits()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CameraNavigationState(new Vector3(0, 0, 256), Vector3.Zero, Vector3.UnitY, lens, Limits()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CameraNavigationState(new Vector3(0, 0, 8), Vector3.Zero, Vector3.UnitZ, lens, Limits()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationState(new Vector3(0, 0, 8), Vector3.Zero,
            Vector3.UnitY,
            CameraLens.Orthographic(.25f, 1, 100), Limits()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationState(new Vector3(0, 0, 8), Vector3.Zero,
            Vector3.UnitY,
            CameraLens.Orthographic(256, 1, 100), Limits()));
        Assert.Throws<ArgumentNullException>(() =>
            new CameraNavigationState(Vector3.UnitZ, Vector3.Zero, Vector3.UnitY, null!, Limits()));
        Assert.Throws<ArgumentNullException>(() =>
            new CameraNavigationState(Vector3.UnitZ, Vector3.Zero, Vector3.UnitY, lens, null!));
    }

    /// <summary>Zero, reversed and non-finite bounds fail at construction rather than reaching a navigation command.</summary>
    [Fact]
    public void InvalidLimitsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(0, 1, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(2, 1, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(1, 2, 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(1, 2, 2, 1));
        foreach (var value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(value, 2, 1, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(1, value, 1, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(1, 2, value, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CameraNavigationLimits(1, 2, 1, value));
        }
    }

    /// <summary>Non-finite and zero commands never enter quaternion, pan or dolly arithmetic.</summary>
    [Fact]
    public void InvalidCommandsAreRejected()
    {
        var state = State();
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigation.Orbit(state, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigation.Dolly(state, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigation.Dolly(state, -1));
        foreach (var value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                CameraNavigation.Orbit(state, new Quaternion(value, 0, 0, 1)));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                CameraNavigation.Pan(state, new Vector2(value, 0), 400, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                CameraNavigation.Pan(state, new Vector2(0, value), 400, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigation.Dolly(state, value));
            Assert.Throws<ArgumentOutOfRangeException>(() => state.CreateFrame(value, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => state.CreateFrame(400, value));
        }

        Assert.Throws<ArgumentNullException>(() => CameraNavigation.Orbit(null!, Quaternion.Identity));
        Assert.Throws<ArgumentNullException>(() => CameraNavigation.Pan(null!, Vector2.Zero, 400, 400));
        Assert.Throws<ArgumentNullException>(() => CameraNavigation.Dolly(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.CreateFrame(-1, 400));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.CreateFrame(400, 0));
        Assert.Throws<ArithmeticException>(() => state.CreateFrame(float.MaxValue, float.Epsilon));
    }

    /// <summary>Provides deliberate finite document-unit bounds without a production default.</summary>
    /// <returns>Distance and orthographic-height intervals containing the authored test fixtures.</returns>
    private static CameraNavigationLimits Limits()
    {
        return new CameraNavigationLimits(1, 128, 1, 128);
    }

    /// <summary>Creates one independently specified lens with stable clipping for both projection families.</summary>
    /// <param name="perspective">Whether to use a perspective field of view.</param>
    /// <returns>The requested explicit lens.</returns>
    private static CameraLens Lens(bool perspective)
    {
        return perspective
            ? CameraLens.Perspective(MathF.PI / 2, .5f, 50)
            : CameraLens.Orthographic(8, .5f, 50);
    }

    /// <summary>Builds the canonical eight-unit Y-up camera used by analytic axis fixtures.</summary>
    /// <param name="perspective">Whether the lens is perspective or orthographic.</param>
    /// <returns>A new independent immutable state.</returns>
    private static CameraNavigationState State(bool perspective = true)
    {
        return new CameraNavigationState(new Vector3(0, 0, 8), Vector3.Zero, Vector3.UnitY, Lens(perspective),
            Limits());
    }

    /// <summary>Projects an independently selected world point to actual viewport coordinates.</summary>
    /// <param name="frame">Complete camera under test.</param>
    /// <param name="point">World point on the unchanged original pivot plane.</param>
    /// <param name="width">Actual viewport width.</param>
    /// <param name="height">Actual viewport height.</param>
    /// <returns>Top-left-origin viewport coordinates.</returns>
    private static Vector2 Project(CameraFrame frame, Vector3 point, float width, float height)
    {
        var clip = Vector4.Transform(new Vector4(point, 1), frame.ViewProjection);
        return new Vector2((clip.X / clip.W + 1) * width / 2, (1 - clip.Y / clip.W) * height / 2);
    }

    /// <summary>Measures independently authored endpoint fixtures with double differences.</summary>
    /// <param name="left">First stored endpoint.</param>
    /// <param name="right">Second stored endpoint.</param>
    /// <returns>The Euclidean separation of the actual fixture coordinates.</returns>
    private static double Separation(Vector3 left, Vector3 right)
    {
        var x = (double)left.X - right.X;
        var y = (double)left.Y - right.Y;
        var z = (double)left.Z - right.Z;
        return Math.Sqrt(x * x + y * y + z * z);
    }

    /// <summary>Requires a repaired fixture eye to stay within one immediately adjacent Float32 value per coordinate.</summary>
    /// <param name="nearest">Independent nearest-rounded coordinate expectation.</param>
    /// <param name="actual">Admitted result from the bounded local selection policy.</param>
    private static void AssertAdjacent(Vector3 nearest, Vector3 actual)
    {
        Assert.InRange(actual.X, float.BitDecrement(nearest.X), float.BitIncrement(nearest.X));
        Assert.InRange(actual.Y, float.BitDecrement(nearest.Y), float.BitIncrement(nearest.Y));
        Assert.InRange(actual.Z, float.BitDecrement(nearest.Z), float.BitIncrement(nearest.Z));
    }

    /// <summary>Checks independent vector expectations with a bound chosen for Float32 geometric calculations.</summary>
    /// <param name="expected">Analytic expected vector.</param>
    /// <param name="actual">Calculated vector.</param>
    /// <param name="tolerance">Maximum component error, defaulting to one millionth of a document unit.</param>
    private static void AssertVector(Vector3 expected, Vector3 actual, float tolerance = .000001f)
    {
        Assert.InRange(Math.Abs(expected.X - actual.X), 0, tolerance);
        Assert.InRange(Math.Abs(expected.Y - actual.Y), 0, tolerance);
        Assert.InRange(Math.Abs(expected.Z - actual.Z), 0, tolerance);
    }
}
