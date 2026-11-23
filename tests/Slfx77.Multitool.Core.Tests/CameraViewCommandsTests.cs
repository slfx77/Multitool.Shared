using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks observable geometry, source-axis policy and explicit camera limits for native presets.</summary>
public sealed class CameraViewCommandsTests
{
    /// <summary>Switching projection retains actual screen coordinates on the pivot plane and round-trips the eye.</summary>
    [Fact]
    public void ProjectionSwitchPreservesPivotPlaneScale()
    {
        var source = State();
        var orthographic = CameraViewCommands.SetProjection(source, CameraProjection.Orthographic, 1);
        Assert.False(orthographic.Lens.IsPerspective);
        Assert.Equal(source.Pose.Position, orthographic.Pose.Position);
        Assert.Equal(source.Pivot, orthographic.Pivot);
        var point = new Vector3(1, 2, 0);
        Assert.InRange(Vector2.Distance(Project(source, point), Project(orthographic, point)), 0, 0.000001f);
        var restored = CameraViewCommands.SetProjection(orthographic, CameraProjection.Perspective, 1);
        Assert.InRange(Vector3.Distance(source.Pose.Position, restored.Pose.Position), 0, 0.000002f);
        Assert.Equal(source.Lens.Near, restored.Lens.Near);
        Assert.Equal(source.Lens.Far, restored.Lens.Far);
        Assert.Same(source.Limits, restored.Limits);
        Assert.Same(restored, CameraViewCommands.SetProjection(restored, CameraProjection.Perspective, 1));
    }

    /// <summary>Top and bottom are exact poles with finite deliberate roll for both supported document-axis conventions.</summary>
    /// <param name="zUp">Whether this scene uses Z rather than Y as up.</param>
    /// <param name="bottom">Whether to look upward rather than downward.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PolePresetsAreExactAndSupportPan(bool zUp, bool bottom)
    {
        var up = zUp ? Vector3.UnitZ : Vector3.UnitY;
        var front = zUp ? -Vector3.UnitY : Vector3.UnitZ;
        var source = State();
        var view = CameraViewCommands.SetView(source,
            bottom ? CameraNamedView.Bottom : CameraNamedView.Top, up, front);
        Assert.Equal(bottom ? up : -up, view.Pose.Forward);
        Assert.Equal(bottom ? front : -front, view.Pose.Up);
        Assert.Equal(bottom ? -up * 10 : up * 10, view.Pose.Position);
        var panned = CameraNavigation.Pan(view, new Vector2(10, 5), 640, 480);
        Assert.Equal(view.Pose.Forward, panned.Pose.Forward);
        Assert.Equal(view.Pose.Up, panned.Pose.Up);
        _ = panned.CreateFrame(640, 480);
    }

    /// <summary>Axonometric presets use orthographic projection and distinguish equal-axis from Bethesda's trimetric angles.</summary>
    [Fact]
    public void AxonometricPresetsRetainTheirDifferentForeshortening()
    {
        var source = State();
        var iso = CameraViewCommands.SetView(source, CameraNamedView.Isometric, Vector3.UnitY, Vector3.UnitZ);
        var tri = CameraViewCommands.SetView(source, CameraNamedView.Trimetric, Vector3.UnitY, Vector3.UnitZ);
        Assert.False(iso.Lens.IsPerspective);
        Assert.False(tri.Lens.IsPerspective);
        Assert.InRange(Math.Abs(iso.Pose.Forward.X - iso.Pose.Forward.Y), 0, 0.000001f);
        Assert.InRange(Math.Abs(iso.Pose.Forward.X - iso.Pose.Forward.Z), 0, 0.000001f);
        Assert.InRange(Math.Abs(tri.Pose.Forward.Y + .5f), 0, 0.000001f);
        Assert.InRange(Math.Abs(tri.Pose.Forward.Z + .75f), 0, 0.000001f);
        Assert.True(Math.Abs(tri.Pose.Forward.X - tri.Pose.Forward.Y) > .05f);
        Assert.True(Math.Abs(tri.Pose.Forward.Y - tri.Pose.Forward.Z) > .2f);
        Assert.Equal(iso.Lens.VerticalExtent, tri.Lens.VerticalExtent);
        Assert.Equal(source.Pivot, tri.Pivot);
    }

    /// <summary>Framing fits all actual corners at a narrow aspect without replacing projection or caller limits.</summary>
    /// <param name="orthographic">Whether the supplied lens is orthographic.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FramingContainsCurrentBounds(bool orthographic)
    {
        var source = State();
        if (orthographic)
        {
            source = CameraViewCommands.SetProjection(source, CameraProjection.Orthographic, 1);
        }

        var bounds = new Bounds3(new Vector3(5, 6, 7), new Vector3(7, 9, 8));
        var framed = CameraViewCommands.Frame(source, bounds, .4f, .01);
        Assert.Equal(!orthographic, framed.Lens.IsPerspective);
        Assert.Equal(source.Pose.Forward, framed.Pose.Forward);
        Assert.Same(source.Limits, framed.Limits);
        Assert.Equal(bounds.Center, framed.Pivot);
        var matrix = framed.CreateFrame(.4f, 1).ViewProjection;
        for (var index = 0; index < 8; index++)
        {
            var point = new Vector4((index & 1) == 0 ? 5 : 7, (index & 2) == 0 ? 6 : 9,
                (index & 4) == 0 ? 7 : 8, 1);
            var clip = Vector4.Transform(point, matrix);
            Assert.True(clip.W > 0);
            Assert.InRange(clip.X / clip.W, -1f, 1f);
            Assert.InRange(clip.Y / clip.W, -1f, 1f);
            Assert.InRange(clip.Z / clip.W, 0f, 1f);
        }
    }

    /// <summary>Invalid axes, unknown presets and insufficient explicit limits fail without mutating the source.</summary>
    [Fact]
    public void UnsupportedCommandsDoNotWidenLimits()
    {
        var source = new CameraNavigationState(new Vector3(0, 0, 10), Vector3.Zero, Vector3.UnitY,
            CameraLens.Perspective(1, .1f, 100), new CameraNavigationLimits(1, 20, .1f, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraViewCommands.SetProjection(source, CameraProjection.Orthographic, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraViewCommands.SetProjection(source, (CameraProjection)99, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraViewCommands.SetView(source, CameraNamedView.Top, Vector3.UnitY, Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraViewCommands.SetView(source, (CameraNamedView)99, Vector3.UnitY, Vector3.UnitZ));
        Assert.True(source.Lens.IsPerspective);
        Assert.Equal(new Vector3(0, 0, 10), source.Pose.Position);
    }

    /// <summary>Builds an explicitly bounded reference camera in document units.</summary>
    /// <returns>The camera used by independent projection and axis assertions.</returns>
    private static CameraNavigationState State()
    {
        return new CameraNavigationState(new Vector3(0, 0, 10), Vector3.Zero, Vector3.UnitY,
            CameraLens.Perspective(1, .1f, 1000), new CameraNavigationLimits(.01, 10000, .01f, 10000));
    }

    /// <summary>Projects a point using the same public complete frame consumed by native rendering.</summary>
    /// <param name="state">The immutable camera being checked.</param>
    /// <param name="point">The source point.</param>
    /// <returns>Normalized screen coordinates.</returns>
    private static Vector2 Project(CameraNavigationState state, Vector3 point)
    {
        var clip = Vector4.Transform(new Vector4(point, 1), state.CreateFrame(800, 600).ViewProjection);
        return new Vector2(clip.X / clip.W, clip.Y / clip.W);
    }
}
