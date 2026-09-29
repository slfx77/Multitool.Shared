using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies focus translation without reframing, roll changes or widened navigation limits.</summary>
public sealed class CameraRecenterTests
{
    /// <summary>Moving an explicit pivot preserves the complete rolled camera and its projection settings.</summary>
    /// <param name="perspective">Whether the source uses a perspective lens.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RecenterPreservesDisplacementBasisAndLens(bool perspective)
    {
        var pivot = new Vector3(2, 3, 4);
        var eye = new Vector3(7, -3, 12);
        var lens = perspective ? CameraLens.Perspective(1.2f, .25f, 500) : CameraLens.Orthographic(19, .25f, 500);
        var limits = new CameraNavigationLimits(1, 100, 2, 30);
        var state = new CameraNavigationState(eye, pivot, new Vector3(1, 2, 3), lens, limits);
        var destination = new Vector3(-40, 50, 70);

        var moved = CameraNavigation.Recenter(state, destination);

        Assert.Equal(destination, moved.Pivot);
        Assert.Equal(destination + (eye - pivot), moved.Pose.Position);
        Assert.Equal(state.Distance, moved.Distance);
        Assert.Equal(state.Pose.Forward, moved.Pose.Forward);
        Assert.Equal(state.Pose.Right, moved.Pose.Right);
        Assert.Equal(state.Pose.Up, moved.Pose.Up);
        Assert.Same(lens, moved.Lens);
        Assert.Same(limits, moved.Limits);
        Assert.Equal(state.Lens.Near, moved.Lens.Near);
        Assert.Equal(state.Lens.Far, moved.Lens.Far);
        Assert.Equal(state.Lens.VerticalExtent, moved.Lens.VerticalExtent);
        Assert.Equal(pivot, state.Pivot);
        Assert.Equal(eye, state.Pose.Position);
        var restored = CameraNavigation.Recenter(moved, pivot);
        Assert.Equal(eye, restored.Pose.Position);
        Assert.Equal(state.Pose.Up, restored.Pose.Up);
    }

    /// <summary>Unchanged focus retains the same object and rejects invalid coordinates before translation.</summary>
    [Fact]
    public void IdentityRecenterRetainsTheOriginalState()
    {
        var state = State();
        Assert.Same(state, CameraNavigation.Recenter(state, state.Pivot));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigation.Recenter(state, new Vector3(float.NaN)));
        Assert.Throws<ArgumentNullException>(() => CameraNavigation.Recenter(null!, Vector3.Zero));
    }

    /// <summary>A destination unable to represent the existing separation fails instead of widening exact limits.</summary>
    [Fact]
    public void UnrepresentableTranslationDoesNotWidenDistanceBounds()
    {
        var state = new CameraNavigationState(Vector3.UnitZ, Vector3.Zero, Vector3.UnitY,
            CameraLens.Perspective(1, .1f, 100), new CameraNavigationLimits(1, 1, 1, 100));
        Assert.Throws<ArithmeticException>(() => CameraNavigation.Recenter(state, new Vector3(0, 0, float.MaxValue)));
        Assert.Equal(Vector3.Zero, state.Pivot);
        Assert.Equal(Vector3.UnitZ, state.Pose.Position);
        Assert.Equal(1, state.Distance);
    }

    /// <summary>Finite destination pivots cannot conceal overflow in the retained eye displacement.</summary>
    [Fact]
    public void EyeOverflowFailsWithoutChangingTheSource()
    {
        var state = new CameraNavigationState(new Vector3(float.MaxValue, 0, 0), Vector3.Zero, Vector3.UnitZ,
            CameraLens.Perspective(1, .1f, 100), new CameraNavigationLimits(1, double.MaxValue, 1, 100));
        Assert.Throws<ArithmeticException>(() => CameraNavigation.Recenter(state, new Vector3(float.MaxValue, 0, 0)));
        Assert.Equal(Vector3.Zero, state.Pivot);
        Assert.Equal(float.MaxValue, state.Pose.Position.X);
    }

    /// <summary>Creates a finite translated camera with an explicit authored pivot.</summary>
    private static CameraNavigationState State()
    {
        return new CameraNavigationState(new Vector3(3, 4, 12), new Vector3(3, 4, 4),
            Vector3.UnitY, CameraLens.Perspective(1, .1f, 100), new CameraNavigationLimits(1, 100, 1, 100));
    }
}
