using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-bound focus exchange with explicit scaled planes and immutable camera ownership.</summary>
public sealed class MapFocusCameraTests
{
    /// <summary>Skewed scaled map axes move the camera parallel to the plane without changing its retained height or roll.</summary>
    /// <param name="perspective">Whether the camera uses perspective rather than orthographic projection.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SkewedFocusPreservesCameraHeightAndAppearance(bool perspective)
    {
        var domain = Domain();
        var coordinates = new MapCoordinateSpace("world", "cell", "tiles", new Vector3(10, 20, 30),
            new Vector3(2, 0, 0), new Vector3(1, 3, 0));
        var camera = Camera(new Vector3(15, 26, 37), perspective);
        var selected = new InspectionTarget(domain, 1);
        Assert.True(MapFocus.TryCreate(domain, coordinates, camera, selected, out var original));
        Assert.Equal(new MapPoint(1.5, 2), original.Point);
        Assert.Same(selected, original.SelectedTarget);
        Assert.True(original.TryApplyToCamera(domain, coordinates, camera, out var unchanged));
        Assert.Same(camera, unchanged);
        var destination = new MapFocus(domain, coordinates, new MapPoint(-8, 7), selected);

        Assert.True(destination.TryApplyToCamera(domain, coordinates, camera, out var moved));

        Assert.Equal(new Vector3(1, 41, 37), moved.Pivot);
        Assert.Equal(new Vector3(1, 37, 43), moved.Pose.Position);
        Assert.Equal(camera.Distance, moved.Distance);
        Assert.Equal(camera.Pose.Forward, moved.Pose.Forward);
        Assert.Equal(camera.Pose.Right, moved.Pose.Right);
        Assert.Equal(camera.Pose.Up, moved.Pose.Up);
        Assert.Same(camera.Lens, moved.Lens);
        Assert.Same(camera.Limits, moved.Limits);
        Assert.True(original.TryApplyToCamera(domain, coordinates, moved, out var restored));
        Assert.Equal(camera.Pivot, restored.Pivot);
        Assert.Equal(camera.Pose.Position, restored.Pose.Position);
        Assert.Equal(camera.Pose.Up, restored.Pose.Up);
    }

    /// <summary>Height means signed distance normal to the supplied tilted plane, not a guessed global Z elevation.</summary>
    [Fact]
    public void TiltedPlaneRetainsTheNormalComponent()
    {
        var domain = Domain();
        var origin = new Vector3(10, 20, 30);
        var coordinates = new MapCoordinateSpace("tilted", null, "tiles", origin,
            new Vector3(2, 0, 0), new Vector3(1, 3, 3));
        var camera = Camera(origin + new Vector3(7, 5, 13));
        Assert.True(MapFocus.TryCreate(domain, coordinates, camera, null, out var captured));
        Assert.Equal(new MapPoint(2, 3), captured.Point);
        var destination = new MapFocus(domain, coordinates, new MapPoint(-1, 2));

        Assert.True(destination.TryApplyToCamera(domain, coordinates, camera, out var moved));

        Assert.Equal(origin + new Vector3(0, 2, 10), moved.Pivot);
        var normal = new Vector3(0, -1, 1);
        Assert.Equal(Vector3.Dot(camera.Pivot - origin, normal), Vector3.Dot(moved.Pivot - origin, normal));
        Assert.Equal(Vector3.Dot(camera.Pose.Position - origin, normal),
            Vector3.Dot(moved.Pose.Position - origin, normal));
        Assert.Equal(camera.Pose.Position - camera.Pivot, moved.Pose.Position - moved.Pivot);
        Assert.True(MapFocus.TryCreate(domain, coordinates, moved, null, out var recaptured));
        Assert.Equal(destination.Point, recaptured.Point);
    }

    /// <summary>AWE grid focus preserves its reversed, scaled row/column convention and the camera's existing elevation.</summary>
    [Fact]
    public void AweGridFocusUsesItsExplicitWorldMapping()
    {
        var domain = Domain();
        var coordinates = new MapCoordinateSpace("level", "grid", "tiles", new Vector3(-2048, 2048, 0),
            new Vector3(0, -32, 0), new Vector3(32, 0, 0));
        var camera = Camera(new Vector3(64, -32, 700));
        Assert.True(MapFocus.TryCreate(domain, coordinates, camera, null, out var captured));
        Assert.Equal(new MapPoint(65, 66), captured.Point);
        Assert.True(new MapFocus(domain, coordinates, new MapPoint(64, 64))
            .TryApplyToCamera(domain, coordinates, camera, out var moved));
        Assert.Equal(new Vector3(0, 0, 700), moved.Pivot);
        Assert.Equal(new Vector3(0, -4, 706), moved.Pose.Position);
    }

    /// <summary>Equal domain fields cannot restore focus after any source or occurrence-map rebinding.</summary>
    [Fact]
    public void RecreatedDomainAndGenerationRejectStaleFocusAndSelection()
    {
        var domain = Domain();
        var duplicate = new InspectionDomain(domain.SourceIdentity, domain.SourceGeneration, domain.CatalogIdentity,
            domain.ProviderIdentity, domain.GranularityIdentity, domain.TargetCount);
        var replacement = new InspectionDomain(domain.SourceIdentity, domain.SourceGeneration + 1,
            domain.CatalogIdentity,
            domain.ProviderIdentity, domain.GranularityIdentity, domain.TargetCount);
        var coordinates = Coordinates();
        var camera = Camera(Vector3.Zero);
        var focus = new MapFocus(domain, coordinates, new MapPoint(2, 3));
        foreach (var stale in new[] { duplicate, replacement })
        {
            Assert.False(focus.IsCompatibleWith(stale, coordinates));
            Assert.False(focus.TryApplyToCamera(stale, coordinates, camera, out var rejected));
            Assert.Same(camera, rejected);
            Assert.False(MapFocus.TryCreate(domain, coordinates, camera, new InspectionTarget(stale, 0),
                out var captured));
            Assert.Null(captured);
        }

        Assert.True(focus.IsCompatibleWith(domain, Coordinates()));
    }

    /// <summary>World, cell, unit, origin and axis changes cannot silently reinterpret the same numeric focus.</summary>
    [Fact]
    public void CoordinateIdentityChangesRetainTheOriginalCamera()
    {
        var domain = Domain();
        var camera = Camera(Vector3.Zero);
        var focus = new MapFocus(domain, Coordinates(), new MapPoint(2, 3));
        MapCoordinateSpace[] alternatives =
        [
            new("other", "cell", "units", Vector3.Zero, Vector3.UnitX, Vector3.UnitY),
            new("world", "other", "units", Vector3.Zero, Vector3.UnitX, Vector3.UnitY),
            new("world", "cell", "meters", Vector3.Zero, Vector3.UnitX, Vector3.UnitY),
            new("world", "cell", "units", Vector3.One, Vector3.UnitX, Vector3.UnitY),
            new("world", "cell", "units", Vector3.Zero, Vector3.UnitX * 2, Vector3.UnitY),
            new("world", "cell", "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY)
        ];
        foreach (var coordinates in alternatives)
        {
            Assert.False(focus.TryApplyToCamera(domain, coordinates, camera, out var rejected));
            Assert.Same(camera, rejected);
        }
    }

    /// <summary>Pure image maps have no inferred world plane, and overflowing focus leaves the camera untouched.</summary>
    [Fact]
    public void MissingMappingAndOverflowFailWithoutChangingState()
    {
        var domain = Domain();
        var camera = Camera(Vector3.Zero);
        var pixels = new MapCoordinateSpace("scene", null, "pixels");
        Assert.False(MapFocus.TryCreate(domain, pixels, camera, null, out var captured));
        Assert.Null(captured);
        Assert.False(
            new MapFocus(domain, pixels, new MapPoint(2, 3)).TryApplyToCamera(domain, pixels, camera,
                out var unmapped));
        Assert.Same(camera, unmapped);
        var coordinates = Coordinates();
        Assert.False(new MapFocus(domain, coordinates, new MapPoint(double.MaxValue, 3))
            .TryApplyToCamera(domain, coordinates, camera, out var overflow));
        Assert.Same(camera, overflow);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapFocus(domain, coordinates, new MapPoint(double.NaN, 0)));
    }

    /// <summary>Even a representable pivot is rejected if the existing bounded camera cannot accompany it.</summary>
    [Fact]
    public void CameraRepresentationFailureReturnsTheSameCamera()
    {
        var domain = Domain();
        var coordinates = new MapCoordinateSpace("world", null, "units", Vector3.Zero, Vector3.UnitZ, Vector3.UnitX);
        var camera = new CameraNavigationState(Vector3.UnitZ, Vector3.Zero, Vector3.UnitY,
            CameraLens.Perspective(1, .1f, 100), new CameraNavigationLimits(1, 1, 1, 100));
        var focus = new MapFocus(domain, coordinates, new MapPoint(float.MaxValue, 0));
        Assert.False(focus.TryApplyToCamera(domain, coordinates, camera, out var rejected));
        Assert.Same(camera, rejected);
    }

    /// <summary>Creates a rolled camera above an explicit pivot with retained perspective or orthographic clipping.</summary>
    private static CameraNavigationState Camera(Vector3 pivot, bool perspective = false)
    {
        return new CameraNavigationState(pivot + new Vector3(0, -4, 6), pivot, new Vector3(1, 2, 3),
            perspective ? CameraLens.Perspective(1.1f, .25f, 1000) : CameraLens.Orthographic(17, .25f, 1000),
            new CameraNavigationLimits(1, 100, 1, 100));
    }

    /// <summary>Creates the same explicit frame values without conflating separate source-domain objects.</summary>
    private static MapCoordinateSpace Coordinates()
    {
        return new MapCoordinateSpace("world", "cell", "units", Vector3.Zero, Vector3.UnitX, Vector3.UnitY);
    }

    /// <summary>Creates a source binding containing distinct selectable occurrences for identity tests.</summary>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 7, new object(), new object(), new object(), 2);
    }
}
