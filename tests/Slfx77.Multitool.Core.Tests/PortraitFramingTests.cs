using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks anatomical crop centering, explicit game axes and complete composed-actor clipping.</summary>
public sealed class PortraitFramingTests
{
    /// <summary>Portrait and landscape outputs contain every region corner around the face rather than its geometric center.</summary>
    /// <param name="aspect">Output width divided by height.</param>
    [Theory]
    [InlineData(.5f)]
    [InlineData(1f)]
    [InlineData(2f)]
    public void ResolvedFaceIsCenteredAndAllRegionCornersFit(float aspect)
    {
        var region = Region();
        var frame = PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, aspect, .1, region);

        Assert.False(frame.Lens.IsPerspective);
        Assert.Equal(aspect, frame.AspectRatio);
        var face = Project(frame, region.FaceAnchor);
        Assert.InRange(Math.Abs(face.X), 0, .00001f);
        Assert.InRange(Math.Abs(face.Y), 0, .00001f);
        Assert.True(Math.Abs(Project(frame, region.HeadAndShouldersBounds.Center).Y) > .05f);
        AssertContained(frame, region.HeadAndShouldersBounds, true);
        AssertContained(frame, Actor(), false);
        var full = PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, aspect, .1);
        Assert.True(frame.Lens.VerticalExtent < full.Lens.VerticalExtent);
    }

    /// <summary>
    ///     Each preset retains its declared azimuth and elevation relative to subject axes rather than game-global axes.
    /// </summary>
    /// <param name="orientation">Explicit portrait camera preset.</param>
    /// <param name="azimuth">Expected signed angle toward facing crossed with up, in radians.</param>
    /// <param name="elevation">Expected elevation above the subject's horizontal plane, in radians.</param>
    [Theory]
    [InlineData(PortraitFramingOrientation.CharacterFacingRight, Math.PI / 6, Math.PI / 18)]
    [InlineData(PortraitFramingOrientation.ObjectFrontLowerLeft, -Math.PI / 4, .6154797086703874)]
    public void PresetAnglesUseSubjectFacingAndUp(PortraitFramingOrientation orientation,
        double azimuth, double elevation)
    {
        var frame = PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, 1, .1, Region(), orientation);
        var eyeDirection = -frame.Pose.Forward;
        var front = Vector3.Dot(eyeDirection, Vector3.UnitZ);
        var right = Vector3.Dot(eyeDirection, -Vector3.UnitX);
        var height = Vector3.Dot(eyeDirection, Vector3.UnitY);
        Assert.InRange(Math.Abs(front - Math.Cos(elevation) * Math.Cos(azimuth)), 0, .000001);
        Assert.InRange(Math.Abs(right - Math.Cos(elevation) * Math.Sin(azimuth)), 0, .000001);
        Assert.InRange(Math.Abs(height - Math.Sin(elevation)), 0, .000001);
        Assert.InRange(Math.Abs(Math.Atan2(right, front) - azimuth), 0, .000001);
        Assert.InRange(Math.Abs(Math.Asin(height) - elevation), 0, .000001);
    }

    /// <summary>Actual image projection retains explicit character-right or object-lower-left facing with or without anatomy.</summary>
    /// <param name="orientation">Subject profile, never inferred from the optional region.</param>
    /// <param name="rotated">Whether to rotate Y-up coordinates into Z-up coordinates.</param>
    /// <param name="hasRegion">Whether a resolved anatomical crop is available.</param>
    [Theory]
    [InlineData(PortraitFramingOrientation.CharacterFacingRight, false, false)]
    [InlineData(PortraitFramingOrientation.CharacterFacingRight, false, true)]
    [InlineData(PortraitFramingOrientation.CharacterFacingRight, true, false)]
    [InlineData(PortraitFramingOrientation.CharacterFacingRight, true, true)]
    [InlineData(PortraitFramingOrientation.ObjectFrontLowerLeft, false, false)]
    [InlineData(PortraitFramingOrientation.ObjectFrontLowerLeft, false, true)]
    [InlineData(PortraitFramingOrientation.ObjectFrontLowerLeft, true, false)]
    [InlineData(PortraitFramingOrientation.ObjectFrontLowerLeft, true, true)]
    public void SubjectFrontProjectsToSelectedImageSide(PortraitFramingOrientation orientation,
        bool rotated, bool hasRegion)
    {
        var actor = Actor();
        var region = Region();
        var facing = Vector3.UnitZ;
        var up = Vector3.UnitY;
        if (rotated)
        {
            // Two cyclic permutations send +Y to +Z without reflecting the subject.
            actor = new Bounds3(Cycle(Cycle(actor.Minimum)), Cycle(Cycle(actor.Maximum)));
            region = new PortraitRegion(Cycle(Cycle(region.FaceAnchor)),
                new Bounds3(Cycle(Cycle(region.HeadAndShouldersBounds.Minimum)),
                    Cycle(Cycle(region.HeadAndShouldersBounds.Maximum))));
            facing = Cycle(Cycle(facing));
            up = Cycle(Cycle(up));
        }

        var frame = PortraitFraming.Create(actor, facing, up, .75f, .1, hasRegion ? region : null, orientation);
        var anchor = hasRegion ? region.FaceAnchor : actor.Center;
        var projectedAnchor = Project(frame, anchor);
        var projectedFront = Project(frame, anchor + facing);
        var delta = projectedFront - projectedAnchor;

        Assert.False(frame.Lens.IsPerspective);
        Assert.InRange(Math.Abs(projectedAnchor.X), 0, .00001f);
        Assert.InRange(Math.Abs(projectedAnchor.Y), 0, .00001f);
        if (orientation == PortraitFramingOrientation.CharacterFacingRight)
        {
            Assert.True(delta.X > 0, "The character's authored facing must project rightward.");
        }
        else
        {
            Assert.True(delta.X < 0, "The object's authored front must project leftward.");
        }

        Assert.True(delta.Y < 0, "Negative clip Y projects downward in the rendered image.");
        AssertContained(frame, actor, !hasRegion);
        if (hasRegion)
        {
            AssertContained(frame, region.HeadAndShouldersBounds, true);
        }

        if (orientation != PortraitFramingOrientation.CharacterFacingRight)
        {
            return;
        }

        var defaultFrame = PortraitFraming.Create(actor, facing, up, .75f, .1, hasRegion ? region : null);
        Assert.Equal(frame.ViewProjection, defaultFrame.ViewProjection);
    }

    /// <summary>Rotating document axes, bounds and face together rotates the frame without altering the crop or clipping.</summary>
    [Fact]
    public void RotatedGameCoordinatesPreserveTheSamePortrait()
    {
        var actor = Actor();
        var region = Region();
        var original = PortraitFraming.Create(actor, Vector3.UnitZ, Vector3.UnitY, .75f, .1, region);
        var rotated = PortraitFraming.Create(new Bounds3(Cycle(actor.Minimum), Cycle(actor.Maximum)),
            Cycle(Vector3.UnitZ), Cycle(Vector3.UnitY), .75f, .1,
            new PortraitRegion(Cycle(region.FaceAnchor),
                new Bounds3(Cycle(region.HeadAndShouldersBounds.Minimum),
                    Cycle(region.HeadAndShouldersBounds.Maximum))));

        AssertVector(Cycle(original.Pose.Position), rotated.Pose.Position, .00001f);
        AssertVector(Cycle(original.Pose.Forward), rotated.Pose.Forward, .000001f);
        AssertVector(Cycle(original.Pose.Right), rotated.Pose.Right, .000001f);
        AssertVector(Cycle(original.Pose.Up), rotated.Pose.Up, .000001f);
        Assert.InRange(Math.Abs(original.Lens.VerticalExtent - rotated.Lens.VerticalExtent), 0, .00001f);
        Assert.Equal(original.Lens.Near, rotated.Lens.Near);
        Assert.Equal(original.Lens.Far, rotated.Lens.Far);
        AssertContained(rotated, new Bounds3(Cycle(actor.Minimum), Cycle(actor.Maximum)), false);
    }

    /// <summary>Camera depth includes long equipment behind and ahead of a small face crop.</summary>
    [Fact]
    public void FullActorDepthDoesNotClipEquipmentOutsideTheCrop()
    {
        var actor = new Bounds3(new Vector3(-30, -100, -300), new Vector3(40, 20, 250));
        var region = Region();
        var frame = PortraitFraming.Create(actor, Vector3.UnitZ, Vector3.UnitY, 1, .1, region);
        AssertContained(frame, actor, false);
        AssertContained(frame, region.HeadAndShouldersBounds, true);
        Assert.True(frame.Lens.Far - frame.Lens.Near > 500);
        Assert.True(frame.Lens.VerticalExtent < 20);
        Assert.True(Math.Abs(Project(frame, actor.Minimum).X) > 1 || Math.Abs(Project(frame, actor.Minimum).Y) > 1);
    }

    /// <summary>A padded anatomical box may exceed tight mesh bounds while its corners and the complete actor retain depth.</summary>
    [Fact]
    public void PaddedRegionDoesNotRequireMeshBoundsContainment()
    {
        var actor = new Bounds3(new Vector3(-1, 0, -.5f), new Vector3(1, 18, .5f));
        var region = Region();
        var frame = PortraitFraming.Create(actor, Vector3.UnitZ, Vector3.UnitY, 1, .1, region);
        AssertContained(frame, actor, false);
        AssertContained(frame, region.HeadAndShouldersBounds, true);
    }

    /// <summary>Without an anatomical region the complete actor remains visible and no face location is invented.</summary>
    [Fact]
    public void MissingRegionUsesExplicitFullActorFallback()
    {
        var actor = Actor();
        var frame = PortraitFraming.Create(actor, Vector3.UnitZ, Vector3.UnitY, 1, .1);
        AssertContained(frame, actor, true);
        var center = Project(frame, actor.Center);
        Assert.InRange(Math.Abs(center.X), 0, .00001f);
        Assert.InRange(Math.Abs(center.Y), 0, .00001f);
        Assert.True(Math.Abs(Project(frame, Region().FaceAnchor).Y) > .1f);
    }

    /// <summary>Axis lengths and a nonorthogonal up hint are normalized through the existing camera basis construction.</summary>
    [Fact]
    public void AxisMagnitudeAndForwardComponentOfUpDoNotChangeTheFrame()
    {
        var original = PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, 1, .1, Region());
        var scaled = PortraitFraming.Create(Actor(), Vector3.UnitZ * 100, new Vector3(0, 2, 7), 1, .1, Region());
        Assert.Equal(original.Pose.Position, scaled.Pose.Position);
        Assert.Equal(original.Pose.Forward, scaled.Pose.Forward);
        Assert.Equal(original.Pose.Right, scaled.Pose.Right);
        Assert.Equal(original.Pose.Up, scaled.Pose.Up);
        Assert.Equal(original.Lens.VerticalExtent, scaled.Lens.VerticalExtent);
    }

    /// <summary>Point-like actors and regions use the explicit minimum radius instead of a zero-sized projection.</summary>
    [Fact]
    public void DegenerateBoundsUseTheDeclaredMinimumRadius()
    {
        var point = new Vector3(10, 20, 30);
        var bounds = new Bounds3(point, point);
        var frame = PortraitFraming.Create(bounds, Vector3.UnitZ, Vector3.UnitY, .5f, 2,
            new PortraitRegion(point, bounds));
        Assert.InRange(Math.Abs(frame.Lens.VerticalExtent - 8.8), 0, .000001);
        AssertContained(frame, bounds, true);
    }

    /// <summary>Invalid axes, output sizes and anatomy are rejected without inventing fallback directions or dimensions.</summary>
    [Fact]
    public void InvalidInputsFailExplicitly()
    {
        Assert.Throws<ArgumentNullException>(() => new PortraitRegion(Vector3.Zero, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PortraitRegion(new Vector3(float.NaN), Actor()));
        Assert.Throws<ArgumentNullException>(() => PortraitFraming.Create(null!, Vector3.UnitZ, Vector3.UnitY, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), Vector3.Zero, Vector3.UnitY, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitZ, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), new Vector3(float.PositiveInfinity), Vector3.UnitY, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, float.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, 1, double.PositiveInfinity));
        Assert.Throws<ArithmeticException>(() =>
            PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, 1, double.MaxValue));
        var huge = new Bounds3(new Vector3(-float.MaxValue), new Vector3(float.MaxValue));
        Assert.Throws<ArithmeticException>(() =>
            PortraitFraming.Create(huge, Vector3.UnitZ, Vector3.UnitY, 1, 1, Region()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PortraitFraming.Create(Actor(), Vector3.UnitZ, Vector3.UnitY, 1, 1,
                orientation: (PortraitFramingOrientation)int.MaxValue));
    }

    /// <summary>
    ///     Projects all corners independently, optionally requiring image containment in addition to full-depth
    ///     containment.
    /// </summary>
    /// <param name="frame">Camera under test.</param>
    /// <param name="bounds">Finite document bounds.</param>
    /// <param name="includeImage">Whether corners must also remain within the image's horizontal and vertical edges.</param>
    private static void AssertContained(CameraFrame frame, Bounds3 bounds, bool includeImage)
    {
        for (var index = 0; index < 8; index++)
        {
            var point = new Vector3((index & 1) == 0 ? bounds.Minimum.X : bounds.Maximum.X,
                (index & 2) == 0 ? bounds.Minimum.Y : bounds.Maximum.Y,
                (index & 4) == 0 ? bounds.Minimum.Z : bounds.Maximum.Z);
            var projected = Project(frame, point);
            Assert.InRange(projected.Z, 0, 1);
            if (!includeImage)
            {
                continue;
            }

            Assert.InRange(projected.X, -1, 1);
            Assert.InRange(projected.Y, -1, 1);
        }
    }

    /// <summary>Projects a point through the actual drawing matrix and performs its homogeneous divide.</summary>
    /// <param name="frame">Finite camera frame.</param>
    /// <param name="point">Point in the same document coordinates.</param>
    /// <returns>Normalized device coordinates, with forward depth between zero and one.</returns>
    private static Vector3 Project(CameraFrame frame, Vector3 point)
    {
        var clip = Vector4.Transform(new Vector4(point, 1), frame.ViewProjection);
        Assert.True(float.IsFinite(clip.W) && clip.W > 0);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    /// <summary>Compares finite camera vectors after a rigid rotation within their explicit Float32 tolerance.</summary>
    /// <param name="expected">Analytic rotated vector.</param>
    /// <param name="actual">Calculated camera vector.</param>
    /// <param name="tolerance">Maximum absolute component error.</param>
    private static void AssertVector(Vector3 expected, Vector3 actual, float tolerance)
    {
        Assert.InRange(Math.Abs(expected.X - actual.X), 0, tolerance);
        Assert.InRange(Math.Abs(expected.Y - actual.Y), 0, tolerance);
        Assert.InRange(Math.Abs(expected.Z - actual.Z), 0, tolerance);
    }

    /// <summary>Applies a right-handed cyclic axis permutation without changing an axis-aligned box's corner ordering.</summary>
    /// <param name="value">Vector to rotate.</param>
    /// <returns>The same vector expressed after a 120-degree cyclic rotation.</returns>
    private static Vector3 Cycle(Vector3 value)
    {
        return new Vector3(value.Y, value.Z, value.X);
    }

    /// <summary>Creates an asymmetric face region whose geometric center must not replace the authored face anchor.</summary>
    private static PortraitRegion Region()
    {
        return new PortraitRegion(new Vector3(0, 18, 0),
            new Bounds3(new Vector3(-2, 13, -1), new Vector3(2, 20, 1)));
    }

    /// <summary>Creates a complete upright idle-actor volume in one explicit Y-up game convention.</summary>
    private static Bounds3 Actor()
    {
        return new Bounds3(new Vector3(-3, 0, -1), new Vector3(3, 20, 1));
    }
}
