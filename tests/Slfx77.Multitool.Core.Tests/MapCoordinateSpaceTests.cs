using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies explicit game-coordinate mappings without introducing a universal map axis convention.</summary>
public sealed class MapCoordinateSpaceTests
{
    /// <summary>Pure 2D images do not acquire fabricated world coordinates.</summary>
    [Fact]
    public void UnmappedPixelsStayTwoDimensional()
    {
        var coordinates = new MapCoordinateSpace("scene", null, "pixels");
        Assert.False(coordinates.HasWorldMapping);
        Assert.False(coordinates.TryToWorld(default, out _));
        Assert.False(coordinates.TryFromWorld(Vector3.Zero, out _));
    }

    /// <summary>The AWE grid maps columns toward negative world Y and rows toward positive world X at 32 units per tile.</summary>
    [Fact]
    public void AweGridPreservesAxisScaleOriginAndHeightProjection()
    {
        var coordinates = new MapCoordinateSpace("level", "grid", "tiles", new Vector3(-2048, 2048, 0),
            new Vector3(0, -32, 0), new Vector3(32, 0, 0));
        Assert.True(coordinates.TryToWorld(new MapPoint(65, 66), out var world));
        Assert.Equal(new Vector3(64, -32, 0), world);
        Assert.True(coordinates.TryFromWorld(world + new Vector3(0, 0, 700), out var point));
        Assert.Equal(new MapPoint(65, 66), point);
        Assert.Equal(new Vector3(0, -32, 0), coordinates.HorizontalAxis);
    }

    /// <summary>An affine map may use nonorthogonal axes; inverse projection still recovers its coordinates.</summary>
    [Fact]
    public void SkewedAxesRoundTripWithoutNormalization()
    {
        var coordinates = new MapCoordinateSpace("world", null, "authored", new Vector3(10, 20, 30),
            new Vector3(2, 0, 0), new Vector3(1, 3, 0));
        Assert.True(coordinates.TryToWorld(new MapPoint(-8, 7), out var world));
        Assert.Equal(new Vector3(1, 41, 30), world);
        Assert.True(coordinates.TryFromWorld(world, out var point));
        Assert.Equal(new MapPoint(-8, 7), point);
    }

    /// <summary>Incomplete, dependent, and non-finite mappings fail admission instead of silently guessing a plane.</summary>
    [Fact]
    public void InvalidCoordinateMappingsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new MapCoordinateSpace("world", null, "units", Vector3.Zero));
        Assert.Throws<ArgumentException>(() =>
            new MapCoordinateSpace("world", null, "units", Vector3.Zero, Vector3.UnitX, Vector3.UnitX * 2));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapCoordinateSpace("world", null, "units", new Vector3(float.NaN), Vector3.UnitX, Vector3.UnitY));
        var coordinates = new MapCoordinateSpace("world", null, "units", Vector3.Zero, Vector3.UnitX, Vector3.UnitY);
        Assert.False(coordinates.TryToWorld(new MapPoint(double.MaxValue, 0), out _));
        Assert.False(coordinates.TryFromWorld(new Vector3(float.NaN), out _));
    }
}
