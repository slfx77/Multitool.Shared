using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Independent camera basis, clip-space and ray checks for the portable native-viewer frame.</summary>
public sealed class CameraFrameTests
{
    /// <summary>Checks known right-handed Y-up coordinates and Direct3D near/far depths.</summary>
    [Fact]
    public void PerspectiveProjectsKnownPointsAndClippingPlanes()
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 2, 1, 11), 2);
        AssertVector(new Vector3(1, 1, 0.55f), Project(camera, new Vector3(4, 2, -2)));
        AssertVector(new Vector3(-1, -1, 0.55f), Project(camera, new Vector3(-4, -2, -2)));
        AssertVector(Vector3.Zero, Project(camera, new Vector3(0, 0, -1)));
        AssertVector(new Vector3(0, 0, 1), Project(camera, new Vector3(0, 0, -11)));
        Assert.Equal(Vector3.UnitX, camera.Pose.Right);
        Assert.Equal(Vector3.UnitY, camera.Pose.Up);
    }

    /// <summary>Checks a Z-up camera without an implicit axis swap or a forced game orientation.</summary>
    [Fact]
    public void ZUpPosePreservesDocumentCoordinates()
    {
        var pose = CameraPose.LookAt(new Vector3(0, -10, 0), Vector3.Zero, Vector3.UnitZ);
        var camera = new CameraFrame(pose, CameraLens.Orthographic(4, 1, 21), 2);
        Assert.Equal(Vector3.UnitY, pose.Forward);
        Assert.Equal(Vector3.UnitX, pose.Right);
        Assert.Equal(Vector3.UnitZ, pose.Up);
        AssertVector(new Vector3(1, 1, 0.45f), Project(camera, new Vector3(4, 0, 2)));
        AssertVector(new Vector3(0, 0, 0), Project(camera, new Vector3(0, -9, 0)));
        AssertVector(new Vector3(0, 0, 1), Project(camera, new Vector3(0, 11, 0)));
    }

    /// <summary>Checks perspective ray offsets and clipped distance against an independent 3-4-5 triangle.</summary>
    [Fact]
    public void PerspectiveRayUsesActualViewportAndClippingDistance()
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 2, 2, 12), 0.75f);
        var center = camera.CreateRay(new Vector2(0.5f));
        AssertVector(-Vector3.UnitZ, center.Direction);
        Assert.Equal(2, center.MinimumDistance, 5);
        Assert.Equal(12, center.MaximumDistance, 5);
        var edge = camera.CreateRay(new Vector2(1, 0.5f));
        AssertVector(new Vector3(0.6f, 0, -0.8f), edge.Direction);
        Assert.Equal(2.5, edge.MinimumDistance, 5);
        Assert.Equal(15, edge.MaximumDistance, 4);
        Assert.Equal(Vector3.Zero, edge.Origin);
    }

    /// <summary>Checks parallel rays, shifted origins and top-left viewport orientation for orthographic views.</summary>
    [Fact]
    public void OrthographicRaysHaveParallelDirectionsAndOffsetOrigins()
    {
        var pose = new CameraPose(new Vector3(1, 2, 3), -Vector3.UnitZ, Vector3.UnitY);
        var frame = new CameraFrame(pose, CameraLens.Orthographic(6, 2, 20), 2);
        var topLeft = frame.CreateRay(Vector2.Zero);
        var bottomRight = frame.CreateRay(Vector2.One);
        AssertVector(new Vector3(-5, 5, 3), topLeft.Origin);
        AssertVector(new Vector3(7, -1, 3), bottomRight.Origin);
        AssertVector(-Vector3.UnitZ, topLeft.Direction);
        Assert.Equal(topLeft.Direction, bottomRight.Direction);
        Assert.Equal(2, topLeft.MinimumDistance);
        Assert.Equal(20, topLeft.MaximumDistance);
    }

    /// <summary>Checks ray and matrix agreement after roll, translation and non-axis-aligned orientation.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RaysProjectBackToTheirViewportLocations(bool perspective)
    {
        var pose = CameraPose.LookAt(new Vector3(7, -3, 4), new Vector3(-2, 1, -3), new Vector3(1, 2, 4));
        var lens = perspective ? CameraLens.Perspective(1.2f, 1, 50) : CameraLens.Orthographic(8, 1, 50);
        var camera = new CameraFrame(pose, lens, 1.7f);
        for (var row = 0; row <= 4; row++)
        for (var column = 0; column <= 4; column++)
        {
            var position = new Vector2(column / 4f, row / 4f);
            var ray = camera.CreateRay(position);
            var near = Project(camera, ray.Origin + ray.Direction * (float)ray.MinimumDistance);
            var far = Project(camera, ray.Origin + ray.Direction * (float)ray.MaximumDistance);
            var expectedX = column / 2f - 1;
            var expectedY = 1 - row / 2f;
            AssertVector(new Vector3(expectedX, expectedY, 0), near, 0.00002f);
            AssertVector(new Vector3(expectedX, expectedY, 1), far, 0.00002f);
        }
    }

    /// <summary>Checks aspect changes retain the supplied pose and alter only horizontal lens scale.</summary>
    [Fact]
    public void AspectChangeRetainsPoseAndVerticalScale()
    {
        var pose = new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY);
        var lens = CameraLens.Perspective(1, 0.1f, 100);
        var square = new CameraFrame(pose, lens, 1);
        var wide = new CameraFrame(pose, lens, 2);
        Assert.Same(pose, wide.Pose);
        Assert.Same(lens, wide.Lens);
        Assert.Equal(square.View, wide.View);
        Assert.Equal(square.Projection.M22, wide.Projection.M22);
        Assert.Equal(square.Projection.M11 / 2, wide.Projection.M11);
    }

    /// <summary>Checks finite vector normalization across the Float32 exponent range and large endpoint differences.</summary>
    [Fact]
    public void BasisNormalizationDoesNotOverflowOrUnderflowWithInputScale()
    {
        var huge = new CameraPose(Vector3.Zero, new Vector3(0, 0, -float.MaxValue), new Vector3(0, float.MaxValue, 0));
        var tiny = new CameraPose(Vector3.Zero, new Vector3(0, 0, -float.Epsilon), new Vector3(0, float.Epsilon, 0));
        Assert.Equal(-Vector3.UnitZ, huge.Forward);
        Assert.Equal(huge.Forward, tiny.Forward);
        Assert.Equal(Vector3.UnitX, tiny.Right);
        var opposite = CameraPose.LookAt(new Vector3(float.MaxValue, 0, 0),
            new Vector3(-float.MaxValue, 0, 0), Vector3.UnitY);
        Assert.Equal(-Vector3.UnitX, opposite.Forward);
        Assert.Equal(-Vector3.UnitZ, opposite.Right);
    }

    /// <summary>Retains roll from an endpoint difference whose small component rounds out of the unit forward vector.</summary>
    [Fact]
    public void LookAtEstablishesRollBeforeRoundingItsForwardDirection()
    {
        var pose = CameraPose.LookAt(new Vector3(1e20f, float.Epsilon, 0),
            new Vector3(-1e20f, 0, 0), Vector3.UnitX);
        Assert.Equal(-Vector3.UnitX, pose.Forward);
        Assert.Equal(Vector3.UnitZ, pose.Right);
        Assert.Equal(-Vector3.UnitY, pose.Up);
    }

    /// <summary>
    ///     Checks that undefined camera bases fail explicitly instead of returning NaNs or selecting an arbitrary up
    ///     axis.
    /// </summary>
    [Fact]
    public void UndefinedBasisIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraPose(Vector3.Zero, Vector3.Zero, Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraPose(Vector3.Zero, Vector3.UnitY, Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraPose(Vector3.Zero, Vector3.UnitY, -Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CameraPose(new Vector3(float.NaN), Vector3.UnitZ, Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraPose.LookAt(Vector3.One, Vector3.One, Vector3.UnitY));
    }

    /// <summary>Checks invalid lens distances, viewport sizes and unrepresentable projection scales.</summary>
    [Fact]
    public void InvalidOrUnrepresentableLensesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.Perspective(0, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.Perspective(MathF.PI, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.Orthographic(0, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.Orthographic(1, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.Orthographic(1, 10, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.Orthographic(1, 1, float.PositiveInfinity));
        var pose = new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);
        var lens = CameraLens.Orthographic(1, 1, 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraFrame(pose, lens, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraFrame(pose, lens, float.NaN));
        Assert.Throws<ArithmeticException>(() =>
            new CameraFrame(pose, CameraLens.Orthographic(float.MaxValue, 1, 10), 2));
        Assert.Throws<ArithmeticException>(() =>
            new CameraFrame(pose, CameraLens.Orthographic(float.MaxValue, 1, 10), 1));
        Assert.Throws<ArithmeticException>(() =>
            new CameraFrame(pose, CameraLens.Orthographic(float.Epsilon, 1, 10), 1));
    }

    /// <summary>Checks normalized viewport bounds before ray creation.</summary>
    [Fact]
    public void InvalidRayLocationsAreRejected()
    {
        var frame = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, 1, 10), 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => frame.CreateRay(new Vector2(-float.Epsilon, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => frame.CreateRay(new Vector2(0, 1.01f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => frame.CreateRay(new Vector2(float.NaN, 0)));
    }

    /// <summary>Applies the actual renderer matrix and homogeneous divide to one world-space point.</summary>
    /// <param name="frame">Frame under test.</param>
    /// <param name="position">Known world-space test point.</param>
    /// <returns>Normalized clip coordinates, with depth in the Direct3D zero-to-one range.</returns>
    private static Vector3 Project(CameraFrame frame, Vector3 position)
    {
        var clip = Vector4.Transform(new Vector4(position, 1), frame.ViewProjection);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    /// <summary>Compares rounded Float32 coordinates against independently calculated expected values.</summary>
    /// <param name="expected">Expected vector.</param>
    /// <param name="actual">Calculated vector.</param>
    /// <param name="tolerance">Absolute per-component error admitted for Float32 composition.</param>
    private static void AssertVector(Vector3 expected, Vector3 actual, float tolerance = 0.000001f)
    {
        Assert.InRange(MathF.Abs(expected.X - actual.X), 0, tolerance);
        Assert.InRange(MathF.Abs(expected.Y - actual.Y), 0, tolerance);
        Assert.InRange(MathF.Abs(expected.Z - actual.Z), 0, tolerance);
    }
}
