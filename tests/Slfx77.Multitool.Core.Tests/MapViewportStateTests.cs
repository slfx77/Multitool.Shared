using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies map navigation conventions independently of a native drawing backend.</summary>
public sealed class MapViewportStateTests
{
    /// <summary>Cursor-anchored zoom preserves map coordinates at arbitrary screen positions and clamp boundaries.</summary>
    [Theory]
    [InlineData(1.15)]
    [InlineData(.1)]
    [InlineData(1e30)]
    [InlineData(1e-30)]
    public void ZoomKeepsCursorAnchor(double factor)
    {
        var view = new MapViewportState(new MapPoint(-512, 123), 2.5, 800, 500);
        var cursor = new MapPoint(137, 412);
        var before = view.ToMap(cursor);
        var after = view.ZoomAt(cursor, factor).ToMap(cursor);
        Assert.Equal(before.X, after.X, 7);
        Assert.Equal(before.Y, after.Y, 7);
    }

    /// <summary>Resize leaves the exact world center and scale intact while moving its screen position.</summary>
    [Fact]
    public void ResizePreservesCenterAndScale()
    {
        var original = new MapViewportState(new MapPoint(-300, -400), .5, 400, 200);
        var resized = original.Resize(1600, 900);
        Assert.Equal(original.Center, resized.Center);
        Assert.Equal(original.Scale, resized.Scale);
        Assert.Equal(new MapPoint(800, 450), resized.ToScreen(original.Center));
    }

    /// <summary>Positive pointer displacement moves displayed content right and down without reversing map coordinates.</summary>
    [Fact]
    public void PanMovesContentInPointerDirection()
    {
        var view = new MapViewportState(new MapPoint(-30, 40), 2, 600, 400);
        var point = new MapPoint(-90, -30);
        var before = view.ToScreen(point);
        var after = view.Pan(31, -17).ToScreen(point);
        Assert.Equal(new MapPoint(before.X + 31, before.Y - 17), after);
    }

    /// <summary>Negative bounds fit using the occupied extent and the standard visible margin.</summary>
    [Fact]
    public void FitUsesBoundsCenterAndMargin()
    {
        var bounds = new MapRectangle(-200, -400, 100, 200);
        var view = MapViewportState.Fit(bounds, 800, 600);
        Assert.Equal(new MapPoint(-150, -300), view.Center);
        Assert.Equal(2.7, view.Scale);
        Assert.Equal(new MapPoint(400, 300), view.ToScreen(bounds.Center));
        Assert.Equal(view.Center, view.Frame(bounds).Center);
    }

    /// <summary>Malformed dimensions, transforms, and uninitialized bounds fail before native rendering.</summary>
    [Fact]
    public void InvalidViewportInputsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewportState(default, 0, 100, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewportState(default, 1, double.NaN, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewportState(new MapPoint(double.PositiveInfinity, 0), 1, 100, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapViewportState.Fit(default, 100, 100));
        var view = new MapViewportState(default, 1, 100, 100);
        Assert.Throws<ArgumentOutOfRangeException>(() => view.ZoomAt(default, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.ZoomAt(default, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.Resize(0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.ToScreen(new MapPoint(double.NaN, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.ToMap(new MapPoint(0, double.PositiveInfinity)));
    }

    /// <summary>Inclusive culling preserves touching tiles while invalid and overflowed extents are rejected.</summary>
    [Fact]
    public void RectangleEdgesAndAdmissionAreExplicit()
    {
        var bounds = new MapRectangle(-10, -20, 10, 20);
        Assert.True(bounds.Contains(new MapPoint(0, 0)));
        Assert.True(bounds.Intersects(new MapRectangle(0, 0, 2, 2)));
        Assert.False(bounds.Intersects(new MapRectangle(1, 1, 2, 2)));
        Assert.False(default(MapRectangle).Contains(default));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRectangle(0, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRectangle(double.MaxValue, 0, double.MaxValue, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRectangle(1e100, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRectangle(0, double.NaN, 1, 1));
    }
}
