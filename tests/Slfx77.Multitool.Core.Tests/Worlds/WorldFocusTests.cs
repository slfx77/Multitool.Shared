// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks 2D/3D focus transfer between a map and a scene that share a frame but not an inspection domain.</summary>
public sealed class WorldFocusTests
{
    /// <summary>
    ///     The eye anchor captures where a flying camera stands and moves it there, keeping its height, view direction
    ///     and eye-to-pivot offset; the moved camera captures back to the same map point.
    /// </summary>
    /// <remarks>Control: the pivot anchor captures (100, -300), the point the camera looks at, not (100, -200).</remarks>
    [Fact]
    public void EyeAnchorRoundTripsThroughTheMapAndKeepsHeight()
    {
        var map = Map(Frame());
        var camera = Camera();
        Assert.True(WorldFocus.TryCapture(map, Frame(), camera, WorldFocusAnchor.Eye, null, out var standing));
        Assert.Equal(new MapPoint(100, -200), standing.Point);
        Assert.Same(map.Domain, standing.Domain);
        Assert.True(WorldFocus.TryCapture(map, Frame(), camera, WorldFocusAnchor.Pivot, null, out var looking));
        Assert.Equal(new MapPoint(100, -300), looking.Point);

        var destination = new MapFocus(map.Domain, map.Coordinates, new MapPoint(-50, -1000));
        Assert.True(WorldFocus.TryApply(destination, Frame(), camera, WorldFocusAnchor.Eye, out var moved));

        Assert.Equal(new Vector3(-50, 1000, 700), moved.Pose.Position);
        Assert.Equal(new Vector3(-50, 1100, 650), moved.Pivot);
        Assert.Equal(camera.Pose.Forward, moved.Pose.Forward);
        Assert.Equal(camera.Pose.Up, moved.Pose.Up);
        Assert.Same(camera.Lens, moved.Lens);
        Assert.True(WorldFocus.TryCapture(map, Frame(), moved, WorldFocusAnchor.Eye, null, out var back));
        Assert.Equal(destination.Point, back.Point);
        Assert.True(WorldFocus.TryApply(standing, Frame(), camera, WorldFocusAnchor.Eye, out var unchanged));
        Assert.Same(camera, unchanged);
    }

    /// <summary>The pivot anchor moves the camera exactly as a same-domain map focus does.</summary>
    [Fact]
    public void PivotAnchorMatchesMapFocusApply()
    {
        var map = Map(Frame());
        var camera = Camera();
        var focus = new MapFocus(map.Domain, map.Coordinates, new MapPoint(30, -40));
        Assert.True(focus.TryApplyToCamera(map.Domain, map.Coordinates, camera, out var expected));
        Assert.True(WorldFocus.TryApply(focus, Frame(), camera, WorldFocusAnchor.Pivot, out var actual));
        Assert.Equal(expected.Pivot, actual.Pivot);
        Assert.Equal(expected.Pose.Position, actual.Pose.Position);
        Assert.Equal(new Vector3(30, 40, 650), actual.Pivot);
    }

    /// <summary>Another frame, an unmapped frame or a selection from another domain is refused without side effects.</summary>
    [Fact]
    public void DifferentFramesAndForeignSelectionsAreRejected()
    {
        var map = Map(Frame());
        var camera = Camera();
        var otherCell = new MapCoordinateSpace("wrld", "cell", "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);
        Assert.False(WorldFocus.TryCapture(map, otherCell, camera, WorldFocusAnchor.Eye, null, out var none));
        Assert.Null(none);
        var foreign = new InspectionTarget(Domain(), 0);
        Assert.False(WorldFocus.TryCapture(map, Frame(), camera, WorldFocusAnchor.Eye, foreign, out _));
        var own = new InspectionTarget(map.Domain, 0);
        Assert.True(WorldFocus.TryCapture(map, Frame(), camera, WorldFocusAnchor.Eye, own, out var selected));
        Assert.Same(own, selected.SelectedTarget);
        var focus = new MapFocus(map.Domain, map.Coordinates, new MapPoint(0, 0));
        Assert.False(WorldFocus.TryApply(focus, otherCell, camera, WorldFocusAnchor.Eye, out var kept));
        Assert.Same(camera, kept);
        var unmapped = new MapCoordinateSpace("wrld", null, "units");
        Assert.False(WorldFocus.TryCapture(Map(unmapped), unmapped, camera, WorldFocusAnchor.Eye, null, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldFocus.TryApply(focus, Frame(), camera, (WorldFocusAnchor)7, out _));
    }

    /// <summary>Creates the north-up frame of a Z-up world: map X = world X, map Y = -world Y.</summary>
    /// <returns>A new, equal-framed coordinate space.</returns>
    private static MapCoordinateSpace Frame()
    {
        return new MapCoordinateSpace("wrld", null, "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);
    }

    /// <summary>Creates a map document in its own inspection domain.</summary>
    /// <param name="coordinates">The map frame.</param>
    /// <returns>A map document.</returns>
    private static MapDocument Map(MapCoordinateSpace coordinates)
    {
        return new MapDocument(Domain(), coordinates, new MapRectangle(-4096, -4096, 8192, 8192), []);
    }

    /// <summary>Creates a camera standing at (100, 200, 700) looking north and down at (100, 300, 650).</summary>
    /// <returns>A camera.</returns>
    private static CameraNavigationState Camera()
    {
        return new CameraNavigationState(new Vector3(100, 200, 700), new Vector3(100, 300, 650), Vector3.UnitZ,
            CameraLens.Perspective(1.1f, .25f, 100_000), new CameraNavigationLimits(1, 1000, 1, 100));
    }

    /// <summary>Creates a distinct inspection domain with one target.</summary>
    /// <returns>A domain.</returns>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 3, new object(), new object(), new object(), 1);
    }
}
