// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks the default 3D view's movement scale, start camera, lens, light and element framing.</summary>
public sealed class WorldSceneCameraPlanTests
{
    private const double BethesdaMetersPerUnit = 1.8288 / 128;

    /// <summary>
    ///     Units with provenance keep the World tab constants at their physical size: exactly the Bethesda values for
    ///     Bethesda units, a 1.6 meter eye for meters. Unknown units scale with the scene instead.
    /// </summary>
    /// <remarks>Control: assumed meters scale like meters, not like the scene's size.</remarks>
    [Fact]
    public void UnitScaleFollowsTheUnitsProvenance()
    {
        var bethesda = Scene(new SceneUnits(BethesdaMetersPerUnit, SceneValueProvenance.ReverseEngineered));
        Assert.Equal(1, WorldSceneCameraPlan.ResolveUnitScale(bethesda), 1e-6);
        var motion = WorldSceneCameraPlan.CreateMotionOptions(bethesda, Vector3.UnitZ);
        Assert.Equal(112, motion.EyeHeight, 1e-3);
        Assert.Equal(4096, motion.FlySpeed, 1e-2);
        var meters = Scene(new SceneUnits(1, SceneValueProvenance.Authored));
        Assert.Equal(1.6002, WorldSceneCameraPlan.CreateMotionOptions(meters, Vector3.UnitZ).EyeHeight, 1e-4);
        var assumed = Scene(new SceneUnits(1, SceneValueProvenance.Assumed));
        Assert.Equal(1.6002, WorldSceneCameraPlan.CreateMotionOptions(assumed, Vector3.UnitZ).EyeHeight, 1e-4);
        var unknown = Scene(SceneUnits.Unknown);
        // The eye is 3.4 percent of the bounds radius (about 5,815 units here), whatever the unit factor says.
        var radius = unknown.Bounds.Radius;
        Assert.Equal(radius * .034, WorldSceneCameraPlan.CreateMotionOptions(unknown, Vector3.UnitZ).EyeHeight,
            radius * 1e-6);
    }

    /// <summary>
    ///     A start pose keeps its eye and direction exactly, pivots four eye heights ahead, and its basis is the world-up
    ///     look-at basis bit for bit, as camera input requires.
    /// </summary>
    [Fact]
    public void StartPoseKeepsEyeAndDirection()
    {
        var scene = Scene(Bethesda(), new CameraPose(new Vector3(10, 20, 30), Vector3.UnitX, Vector3.UnitZ));
        var motion = WorldSceneCameraPlan.CreateMotionOptions(scene, Vector3.UnitZ);
        var camera = WorldSceneCameraPlan.CreateStartCamera(scene, Vector3.UnitZ, motion, 16f / 9);
        Assert.Equal(new Vector3(10, 20, 30), camera.Pose.Position);
        Assert.Equal(new Vector3(458, 20, 30), camera.Pivot);
        Assert.Equal(Vector3.UnitX, camera.Pose.Forward);
        var expected = CameraPose.LookAt(camera.Pose.Position, camera.Pivot, Vector3.UnitZ);
        Assert.Equal(expected.Right, camera.Pose.Right);
        Assert.Equal(expected.Up, camera.Pose.Up);
    }

    /// <summary>A start pose looking straight down is tilted to the polar margin toward the map's north.</summary>
    /// <remarks>Control: a pose 37 degrees below the horizon is kept unchanged.</remarks>
    [Fact]
    public void PolarStartPosesAreTiltedOffThePole()
    {
        var down = Scene(Bethesda(), new CameraPose(new Vector3(0, 0, 500), -Vector3.UnitZ, Vector3.UnitY));
        var motion = WorldSceneCameraPlan.CreateMotionOptions(down, Vector3.UnitZ);
        var camera = WorldSceneCameraPlan.CreateStartCamera(down, Vector3.UnitZ, motion, 1);
        var margin = WorldSceneCameraPlan.PolarMargin;
        Assert.Equal(0, camera.Pose.Forward.X, 1e-6);
        Assert.Equal(Math.Sin(margin), camera.Pose.Forward.Y, 1e-6);
        Assert.Equal(-Math.Cos(margin), camera.Pose.Forward.Z, 1e-6);
        var polar = Math.Acos(Vector3.Dot(Vector3.Normalize(camera.Pose.Position - camera.Pivot), Vector3.UnitZ));
        Assert.True(polar >= margin / 2 && polar <= Math.PI - margin / 2);

        var kept = WorldSceneCameraPlan.ClampForward(new Vector3(0, .8f, -.6f), Vector3.UnitZ, Vector3.UnitX, margin);
        Assert.Equal(0, kept.X, 1e-6);
        Assert.Equal(.8, kept.Y, 1e-6);
        Assert.Equal(-.6, kept.Z, 1e-6);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldSceneCameraPlan.ClampForward(Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX, 0));
    }

    /// <summary>
    ///     Without a start pose the whole scene is framed from 35 degrees above its south side (the map's +Y), pivoting
    ///     on the scene center.
    /// </summary>
    /// <remarks>Control: a south-up map (vertical axis +Y) puts the eye on the other side.</remarks>
    [Fact]
    public void FramingLooksNorthFromAboveTheSouth()
    {
        var scene = Scene(Bethesda());
        var motion = WorldSceneCameraPlan.CreateMotionOptions(scene, Vector3.UnitZ);
        var camera = WorldSceneCameraPlan.CreateStartCamera(scene, Vector3.UnitZ, motion, 16f / 9);
        var center = scene.Bounds.Center;
        Assert.Equal(center, camera.Pivot);
        Assert.Equal(center.X, camera.Pose.Position.X, 1e-2);
        Assert.True(camera.Pose.Position.Y < center.Y);
        var elevation = Math.Atan2(camera.Pose.Position.Z - center.Z, center.Y - camera.Pose.Position.Y);
        Assert.Equal(35 * Math.PI / 180, elevation, 1e-4);
        Assert.True(camera.Distance > scene.Bounds.Radius);

        var southUp = Scene(Bethesda(), frame: new MapCoordinateSpace("w", null, "u", Vector3.Zero, Vector3.UnitX,
            Vector3.UnitY));
        var flipped = WorldSceneCameraPlan.CreateStartCamera(southUp, Vector3.UnitZ, motion, 16f / 9);
        Assert.True(flipped.Pose.Position.Y > center.Y);
    }

    /// <summary>
    ///     The lens is the World tab's: 60 degrees, a near plane of 16 scaled units, and a far plane reaching twice past
    ///     the scene from the eye.
    /// </summary>
    [Fact]
    public void LensFollowsTheWorldTab()
    {
        var scene = Scene(Bethesda(), new CameraPose(new Vector3(10, 20, 30), Vector3.UnitX, Vector3.UnitZ));
        var motion = WorldSceneCameraPlan.CreateMotionOptions(scene, Vector3.UnitZ);
        var lens = WorldSceneCameraPlan.CreateStartCamera(scene, Vector3.UnitZ, motion, 1).Lens;
        Assert.True(lens.IsPerspective);
        Assert.Equal((float)(Math.PI / 3), lens.VerticalExtent);
        Assert.Equal(16, lens.Near, 1e-3);
        var reach = Vector3.Distance(new Vector3(10, 20, 30), scene.Bounds.Center) + scene.Bounds.Radius;
        Assert.True(lens.Far >= 2 * reach * (1 - 1e-6));
        Assert.True(lens.Far / lens.Near <= 1e6 * (1 + 1e-6));
    }

    /// <summary>A stated lens changes only the field of view when the document already supplies its start pose.</summary>
    [Fact]
    public void StatedFieldOfViewKeepsTheAuthoredStartAndClippingPlanes()
    {
        var original = Scene(Bethesda(), new CameraPose(new Vector3(10, 20, 30), Vector3.UnitX, Vector3.UnitZ));
        var stated = WithFieldOfView(original, .5289f);
        var motion = WorldSceneCameraPlan.CreateMotionOptions(original, Vector3.UnitZ);
        var expected = WorldSceneCameraPlan.CreateStartCamera(original, Vector3.UnitZ, motion, 16f / 9);
        var actual = WorldSceneCameraPlan.CreateStartCamera(stated, Vector3.UnitZ, motion, 16f / 9);

        AssertCameraGeometryEqual(expected, actual);
        Assert.True(actual.Lens.IsPerspective);
        Assert.False(actual.Lens.IsAuthored);
        Assert.Equal(.5289f, actual.Lens.VerticalExtent);
        Assert.Equal(expected.Lens.Near, actual.Lens.Near);
        Assert.Equal(expected.Lens.Far, actual.Lens.Far);
        Assert.Equal(expected.Lens.SourceNear, actual.Lens.SourceNear);
        Assert.Equal(expected.Lens.SourceFar, actual.Lens.SourceFar);
    }

    /// <summary>
    ///     Fallback framing fits every corner through the selected narrow lens; keeping the old wider-lens eye would
    ///     clip at least one corner. The check projects with camera-space dot products, not the framing implementation.
    /// </summary>
    [Fact]
    public void FallbackFramingContainsCornersThroughTheStatedFieldOfView()
    {
        const float fieldOfView = .5289f;
        const float aspect = 16f / 9;
        var original = Scene(Bethesda());
        var stated = WithFieldOfView(original, fieldOfView);
        var motion = WorldSceneCameraPlan.CreateMotionOptions(original, Vector3.UnitZ);
        var wider = WorldSceneCameraPlan.CreateStartCamera(original, Vector3.UnitZ, motion, aspect);
        var actual = WorldSceneCameraPlan.CreateStartCamera(stated, Vector3.UnitZ, motion, aspect);

        Assert.Equal(fieldOfView, actual.Lens.VerticalExtent);
        Assert.Equal(original.Bounds.Center, actual.Pivot);
        Assert.True(actual.Distance > wider.Distance);
        var oldEyeMaximum = 0d;
        for (var index = 0; index < 8; index++)
        {
            var bounds = original.Bounds;
            var corner = new Vector3((index & 1) == 0 ? bounds.Minimum.X : bounds.Maximum.X,
                (index & 2) == 0 ? bounds.Minimum.Y : bounds.Maximum.Y,
                (index & 4) == 0 ? bounds.Minimum.Z : bounds.Maximum.Z);
            var depth = Vector3.Dot(corner - actual.Pose.Position, actual.Pose.Forward);
            Assert.InRange(depth, actual.Lens.Near, actual.Lens.Far);
            Assert.InRange(ProjectedExtent(corner, actual.Pose, fieldOfView, aspect), 0d, 1d);
            oldEyeMaximum = Math.Max(oldEyeMaximum, ProjectedExtent(corner, wider.Pose, fieldOfView, aspect));
        }

        Assert.True(oldEyeMaximum > 1, "The unchanged wide-lens eye must fail the narrow-lens corner control.");
    }

    /// <summary>Explicit null and an omitted field of view produce identical camera and lens values on both paths.</summary>
    /// <param name="hasStartPose">Whether the document declares a start pose instead of using fallback framing.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullFieldOfViewPreservesTheCompleteDefaultCamera(bool hasStartPose)
    {
        var start = hasStartPose
            ? new CameraPose(new Vector3(10, 20, 30), Vector3.UnitX, Vector3.UnitZ)
            : null;
        var original = Scene(Bethesda(), start);
        var explicitNull = WithFieldOfView(original, null);
        var motion = WorldSceneCameraPlan.CreateMotionOptions(original, Vector3.UnitZ);
        var expected = WorldSceneCameraPlan.CreateStartCamera(original, Vector3.UnitZ, motion, 16f / 9);
        var actual = WorldSceneCameraPlan.CreateStartCamera(explicitNull, Vector3.UnitZ, motion, 16f / 9);

        Assert.Null(original.VerticalFieldOfViewRadians);
        Assert.Null(explicitNull.VerticalFieldOfViewRadians);
        AssertCameraGeometryEqual(expected, actual);
        Assert.Equal((float)(Math.PI / 3), actual.Lens.VerticalExtent);
        Assert.Equal(expected.Lens.VerticalExtent, actual.Lens.VerticalExtent);
        Assert.Equal(expected.Lens.IsPerspective, actual.Lens.IsPerspective);
        Assert.Equal(expected.Lens.IsAuthored, actual.Lens.IsAuthored);
        Assert.Equal(expected.Lens.Near, actual.Lens.Near);
        Assert.Equal(expected.Lens.Far, actual.Lens.Far);
        Assert.Equal(expected.Lens.SourceNear, actual.Lens.SourceNear);
        Assert.Equal(expected.Lens.SourceFar, actual.Lens.SourceFar);
        Assert.Equal(expected.Lens.AuthoredFieldOfViewRadians, actual.Lens.AuthoredFieldOfViewRadians);
        Assert.Equal(expected.Lens.AuthoredAspectRatio, actual.Lens.AuthoredAspectRatio);
        Assert.Equal(expected.Lens.AuthoredHorizontalHalfExtent, actual.Lens.AuthoredHorizontalHalfExtent);
        Assert.Equal(expected.Lens.AuthoredVerticalHalfExtent, actual.Lens.AuthoredVerticalHalfExtent);
        Assert.Equal(expected.CreateFrame(1600, 900).ViewProjection, actual.CreateFrame(1600, 900).ViewProjection);
    }

    /// <summary>The light comes mostly from above; for +Y up and a +Z front it is the shared preview's light.</summary>
    [Fact]
    public void LightMatchesTheScenePreview()
    {
        var expected = Vector3.Normalize(new Vector3(-.4f, .8f, -.6f));
        var actual = WorldSceneCameraPlan.ResolveLightDirection(Vector3.UnitY, Vector3.UnitZ);
        Assert.Equal(expected.X, actual.X, 1e-5);
        Assert.Equal(expected.Y, actual.Y, 1e-5);
        Assert.Equal(expected.Z, actual.Z, 1e-5);
    }

    /// <summary>The front follows the map's north, or the world axis least aligned with up without a mapping.</summary>
    [Fact]
    public void FrontFollowsTheMapNorth()
    {
        Assert.Equal(Vector3.UnitY, WorldSceneCameraPlan.ResolveFront(Scene(Bethesda()), Vector3.UnitZ));
        var unmapped = new WorldSceneDocument(new MapCoordinateSpace("w", null, "u"), Vector3.UnitX, Bethesda(),
            new Bounds3(-Vector3.One, Vector3.One));
        Assert.Equal(Vector3.UnitY, WorldSceneCameraPlan.ResolveFront(unmapped, Vector3.UnitX));
        Assert.Equal(Vector3.UnitX, WorldSceneCameraPlan.ResolveFront(unmapped, Vector3.UnitZ));
    }

    /// <summary>
    ///     Element bounds enclose the transformed corners of the instance's local bounds, or one eye height around its
    ///     origin without them.
    /// </summary>
    [Fact]
    public void ElementBoundsEncloseTheTransformedCorners()
    {
        var transform = Matrix4x4.CreateRotationZ(MathF.PI / 2) * Matrix4x4.CreateTranslation(100, 0, 0);
        var bounded = new WorldSceneInstance(1, "m", transform,
            new Bounds3(new Vector3(-1, -2, -3), new Vector3(1, 2, 3)));
        var bounds = WorldSceneCameraPlan.ResolveElementBounds(bounded, 1);
        Assert.Equal(98, bounds.Minimum.X, 1e-4);
        Assert.Equal(102, bounds.Maximum.X, 1e-4);
        Assert.Equal(-1, bounds.Minimum.Y, 1e-4);
        Assert.Equal(1, bounds.Maximum.Y, 1e-4);
        Assert.Equal(-3, bounds.Minimum.Z, 1e-4);
        Assert.Equal(3, bounds.Maximum.Z, 1e-4);
        var bare = new WorldSceneInstance(2, "m", Matrix4x4.CreateTranslation(100, 0, 0));
        var cube = WorldSceneCameraPlan.ResolveElementBounds(bare, .5f);
        Assert.Equal(new Vector3(72, -28, -28), cube.Minimum);
        Assert.Equal(new Vector3(128, 28, 28), cube.Maximum);
        Assert.Throws<ArgumentException>(() => WorldSceneCameraPlan.ResolveElementBounds(default, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldSceneCameraPlan.ResolveElementBounds(bare, 0));
    }

    /// <summary>A start camera needs a positive aspect ratio.</summary>
    [Fact]
    public void StartCameraNeedsAnAspectRatio()
    {
        var scene = Scene(Bethesda());
        var motion = WorldSceneCameraPlan.CreateMotionOptions(scene, Vector3.UnitZ);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldSceneCameraPlan.CreateStartCamera(scene, Vector3.UnitZ, motion, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldSceneCameraPlan.CreateStartCamera(scene, Vector3.UnitZ, motion, float.NaN));
    }

    /// <summary>Copies the test scene's framing inputs while explicitly initializing the optional field of view.</summary>
    /// <param name="source">The scene whose frame and bounds are retained.</param>
    /// <param name="fieldOfView">The stated angle, or null for the default lens.</param>
    /// <returns>The scene with the requested optional angle.</returns>
    private static WorldSceneDocument WithFieldOfView(WorldSceneDocument source, float? fieldOfView)
    {
        return new WorldSceneDocument(source.Coordinates, source.WorldUp, source.Units, source.Bounds)
        {
            StartPose = source.StartPose,
            VerticalFieldOfViewRadians = fieldOfView
        };
    }

    /// <summary>Checks the complete pose, pivot, distance and navigation limits independently of the chosen lens.</summary>
    /// <param name="expected">The original camera.</param>
    /// <param name="actual">The camera built from the optional-angle document.</param>
    private static void AssertCameraGeometryEqual(CameraNavigationState expected, CameraNavigationState actual)
    {
        Assert.Equal(expected.Pose.Position, actual.Pose.Position);
        Assert.Equal(expected.Pose.Forward, actual.Pose.Forward);
        Assert.Equal(expected.Pose.Right, actual.Pose.Right);
        Assert.Equal(expected.Pose.Up, actual.Pose.Up);
        Assert.Equal(expected.Pivot, actual.Pivot);
        Assert.Equal(expected.Distance, actual.Distance);
        Assert.Equal(expected.Limits.MinimumDistance, actual.Limits.MinimumDistance);
        Assert.Equal(expected.Limits.MaximumDistance, actual.Limits.MaximumDistance);
        Assert.Equal(expected.Limits.MinimumOrthographicHeight, actual.Limits.MinimumOrthographicHeight);
        Assert.Equal(expected.Limits.MaximumOrthographicHeight, actual.Limits.MaximumOrthographicHeight);
    }

    /// <summary>Projects a corner into the symmetric perspective frustum using independent scalar geometry.</summary>
    /// <param name="corner">The world-space corner.</param>
    /// <param name="pose">The camera basis and eye.</param>
    /// <param name="fieldOfView">The vertical angular extent.</param>
    /// <param name="aspect">The width-to-height ratio.</param>
    /// <returns>The largest absolute normalized horizontal or vertical extent; values above one are outside.</returns>
    private static double ProjectedExtent(Vector3 corner, CameraPose pose, float fieldOfView, float aspect)
    {
        var delta = corner - pose.Position;
        var depth = Vector3.Dot(delta, pose.Forward);
        Assert.True(depth > 0, "Every tested corner must be in front of the camera.");
        var verticalHalfExtent = depth * Math.Tan(fieldOfView / 2d);
        return Math.Max(Math.Abs(Vector3.Dot(delta, pose.Right)) / (verticalHalfExtent * aspect),
            Math.Abs(Vector3.Dot(delta, pose.Up)) / verticalHalfExtent);
    }

    /// <summary>Creates Bethesda's reverse-engineered units, 128 per 6 feet.</summary>
    /// <returns>The units.</returns>
    private static SceneUnits Bethesda()
    {
        return new SceneUnits(BethesdaMetersPerUnit, SceneValueProvenance.ReverseEngineered);
    }

    /// <summary>Creates a Z-up scene over a north-up map frame, spanning 8,192 units square and 1,024 high.</summary>
    /// <param name="units">The units.</param>
    /// <param name="start">The optional start pose.</param>
    /// <param name="frame">The map frame, by default north-up.</param>
    /// <returns>The scene.</returns>
    private static WorldSceneDocument Scene(SceneUnits units, CameraPose? start = null,
        MapCoordinateSpace? frame = null)
    {
        return new WorldSceneDocument(
            frame ?? new MapCoordinateSpace("w", null, "u", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY),
            Vector3.UnitZ, units, new Bounds3(new Vector3(-4096, -4096, 0), new Vector3(4096, 4096, 1024)))
        {
            StartPose = start
        };
    }
}
