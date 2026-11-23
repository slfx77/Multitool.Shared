using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks authored projection geometry, exact source retention, and explicit Float32 profile limits.</summary>
public sealed class AuthoredCameraLensTests
{
    /// <summary>Known crop boundaries fill wide, tall and matching viewports without changing world-space pixel scale.</summary>
    /// <param name="perspective">Whether the authored lens uses a perspective divide.</param>
    /// <param name="aspect">Allocated viewport width divided by height.</param>
    /// <param name="horizontalBoundary">Visible positive horizontal boundary at the selected forward distance.</param>
    /// <param name="verticalBoundary">Visible positive vertical boundary at the selected forward distance.</param>
    [Theory]
    [InlineData(true, 4f, 4f, 1f)]
    [InlineData(true, 0.5f, 1f, 2f)]
    [InlineData(true, 2f, 4f, 2f)]
    [InlineData(false, 4f, 4f, 1f)]
    [InlineData(false, 0.5f, 1f, 2f)]
    [InlineData(false, 2f, 4f, 2f)]
    public void AuthoredAspectCropsUniformly(bool perspective, float aspect, float horizontalBoundary,
        float verticalBoundary)
    {
        var lens = perspective
            ? CameraLens.AuthoredPerspective(Math.PI / 2, 1, 11, 2)
            : CameraLens.AuthoredOrthographic(4, 2, 0, 11);
        var frame = Frame(lens, aspect);
        var corner = Project(frame, new Vector3(horizontalBoundary, verticalBoundary, -2));
        AssertClose(1, corner.X);
        AssertClose(1, corner.Y);
        var opposite = Project(frame, new Vector3(-horizontalBoundary, -verticalBoundary, -2));
        AssertClose(-1, opposite.X);
        AssertClose(-1, opposite.Y);
        var cornerRay = frame.CreateRay(new Vector2(1, 0));
        var cornerDistance = (-2 - cornerRay.Origin.Z) / cornerRay.Direction.Z;
        AssertVector(new Vector3(horizontalBoundary, verticalBoundary, -2),
            cornerRay.Origin + cornerRay.Direction * cornerDistance);

        const double pixelHeight = 200;
        var horizontalPixelDistance = Project(frame, new Vector3(0.25f, 0, -2)).X * aspect * pixelHeight / 2;
        var verticalPixelDistance = Project(frame, new Vector3(0, 0.25f, -2)).Y * pixelHeight / 2;
        AssertClose(horizontalPixelDistance, verticalPixelDistance);
        Assert.False(frame.ProjectionReversesOrientation);
    }

    /// <summary>An omitted authored perspective aspect follows the viewport while retaining the vertical field of view.</summary>
    /// <param name="aspect">Allocated viewport width divided by height.</param>
    [Theory]
    [InlineData(0.5f)]
    [InlineData(2f)]
    [InlineData(4f)]
    public void OmittedAspectUsesViewport(float aspect)
    {
        var lens = CameraLens.AuthoredPerspective(Math.PI / 2, 1, 11);
        var frame = Frame(lens, aspect);
        Assert.Null(lens.AuthoredAspectRatio);
        var corner = Project(frame, new Vector3(2 * aspect, 2, -2));
        AssertClose(1, corner.X);
        AssertClose(1, corner.Y);
    }

    /// <summary>Signed orthographic axes survive cropping, ray construction and depth recovery with a zero near plane.</summary>
    /// <param name="horizontalSign">Authored horizontal axis orientation.</param>
    /// <param name="verticalSign">Authored vertical axis orientation.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, -1)]
    public void SignedOrthographicAxesPreserveRayAndDepthMapping(int horizontalSign, int verticalSign)
    {
        var frame = Frame(CameraLens.AuthoredOrthographic(4 * horizontalSign, 2 * verticalSign, 0, 9), 3);
        var position = new Vector2(0.75f, 0.25f);
        var ray = frame.CreateRay(position);
        var expectedOrigin = new Vector3(2 * horizontalSign, 2f / 3 * verticalSign, 0);
        AssertVector(expectedOrigin, ray.Origin);
        Assert.Equal(-Vector3.UnitZ, ray.Direction);
        Assert.Equal(0, ray.MinimumDistance);
        Assert.Equal(9, ray.MaximumDistance);
        Assert.Equal(horizontalSign != verticalSign, frame.ProjectionReversesOrientation);
        AssertVector(expectedOrigin, frame.Unproject(position, 0));

        foreach (var depth in new[] { 0f, 0.375f, 1f })
        {
            var recovered = frame.Unproject(position, depth);
            AssertVector(new Vector3(expectedOrigin.X, expectedOrigin.Y, -9 * depth), recovered);
            AssertVector(new Vector3(0.5f, 0.5f, depth), Project(frame, recovered));
        }
    }

    /// <summary>
    ///     A missing perspective far plane remains infinite, while finite depth samples still recover actual rendered
    ///     positions.
    /// </summary>
    [Fact]
    public void InfinitePerspectiveDoesNotInventAFarPlane()
    {
        const double near = 0.123456789012345;
        var lens = CameraLens.AuthoredPerspective(1.23456789012345, near);
        var frame = Frame(lens, 1.25f);
        Assert.Null(lens.SourceFar);
        Assert.True(float.IsPositiveInfinity(lens.Far));
        Assert.Equal(-1f, frame.Projection.M33);
        Assert.Equal((float)-near, frame.Projection.M43);
        var cornerRay = frame.CreateRay(Vector2.Zero);
        Assert.True(double.IsPositiveInfinity(cornerRay.MaximumDistance));
        AssertClose(near / -cornerRay.Direction.Z, cornerRay.MinimumDistance);
        Assert.Throws<ArithmeticException>(() => frame.Unproject(new Vector2(0.5f), 1));

        var position = new Vector2(0.125f, 0.875f);
        var recovered = frame.Unproject(position, 0.5f);
        AssertVector(new Vector3(-0.75f, -0.75f, 0.5f), Project(frame, recovered));
        AssertClose(-2 * (float)near, recovered.Z);
    }

    /// <summary>
    ///     Authored fields retain the exact supplied doubles independently of compatibility rounding and viewport
    ///     cropping.
    /// </summary>
    [Fact]
    public void SourceValuesRemainExact()
    {
        const double fieldOfView = 1.23456789012345;
        const double near = 0.123456789012345;
        const double far = 987.654321098765;
        const double aspect = 1.77777777777777;
        var perspective = CameraLens.AuthoredPerspective(fieldOfView, near, far, aspect);
        _ = Frame(perspective, 3);
        Assert.True(perspective.IsAuthored);
        Assert.True(perspective.IsPerspective);
        Assert.Equal(fieldOfView, perspective.AuthoredFieldOfViewRadians);
        Assert.Equal(aspect, perspective.AuthoredAspectRatio);
        Assert.Equal(near, perspective.SourceNear);
        Assert.Equal(far, perspective.SourceFar);
        Assert.Equal((float)fieldOfView, perspective.VerticalExtent);
        Assert.Equal((float)near, perspective.Near);
        Assert.Equal((float)far, perspective.Far);
        Assert.NotEqual(near, perspective.Near);
        Assert.Null(perspective.AuthoredHorizontalHalfExtent);
        Assert.Null(perspective.AuthoredVerticalHalfExtent);

        const double horizontal = -4.123456789012345;
        const double vertical = 2.345678901234567;
        var orthographic = CameraLens.AuthoredOrthographic(horizontal, vertical, near, far);
        _ = Frame(orthographic, 0.5f);
        Assert.True(orthographic.IsAuthored);
        Assert.False(orthographic.IsPerspective);
        Assert.Equal(horizontal, orthographic.AuthoredHorizontalHalfExtent);
        Assert.Equal(vertical, orthographic.AuthoredVerticalHalfExtent);
        Assert.Equal(near, orthographic.SourceNear);
        Assert.Equal(far, orthographic.SourceFar);
        Assert.Equal((float)(2 * vertical), orthographic.VerticalExtent);
        Assert.Null(orthographic.AuthoredFieldOfViewRadians);
        Assert.Null(orthographic.AuthoredAspectRatio);
    }

    /// <summary>Invalid authored domains and source values lost by Float32 conversion fail at the factory boundary.</summary>
    [Fact]
    public void InvalidOrUnrepresentableSourceValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(Math.PI, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(double.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(double.Epsilon, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(1, double.Epsilon));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(1, 1, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(1, 1, double.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredPerspective(1, 1, 10, 0));
        Assert.Equal(double.Epsilon, CameraLens.AuthoredPerspective(1, 1, 10, double.Epsilon).AuthoredAspectRatio);
        Assert.Equal(double.MaxValue, CameraLens.AuthoredPerspective(1, 1, 10, double.MaxValue).AuthoredAspectRatio);
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(0, 1, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(1, 0, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(double.NaN, 1, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(double.Epsilon, 1, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(1, float.MaxValue, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(1, 1, -1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(1, 1, 10, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraLens.AuthoredOrthographic(1, 1, 0, double.MaxValue));
    }

    /// <summary>Finite source fields cannot silently produce infinite, zeroed or subnormal required shader coefficients.</summary>
    [Fact]
    public void UnrepresentableProjectionCoefficientsAreRejected()
    {
        var tinyField = CameraLens.AuthoredPerspective(float.Epsilon, 1, 10);
        var tinyAspect = CameraLens.AuthoredPerspective(1, 1, 10, double.Epsilon);
        var tinyNear = CameraLens.AuthoredPerspective(1, float.Epsilon, 1);
        var overflowingDepth = CameraLens.AuthoredPerspective(1, 0.75 * float.MaxValue, float.MaxValue);
        var tinyHorizontalScale = CameraLens.AuthoredOrthographic(float.MaxValue, 1, 0, 10);
        var tinyDepthScale = CameraLens.AuthoredOrthographic(1, 1, 0, float.MaxValue);
        Assert.Throws<ArithmeticException>(() => Frame(tinyField, 1));
        Assert.Throws<ArithmeticException>(() => Frame(tinyAspect, 1));
        Assert.Throws<ArithmeticException>(() => Frame(tinyNear, 1));
        Assert.Throws<ArithmeticException>(() => Frame(overflowingDepth, 1));
        Assert.Throws<ArithmeticException>(() => Frame(tinyHorizontalScale, float.MaxValue));
        Assert.Throws<ArithmeticException>(() => Frame(tinyDepthScale, 1));
    }

    /// <summary>Creates a frame whose document axes directly express independent expected projection coordinates.</summary>
    /// <param name="lens">Lens under test.</param>
    /// <param name="aspect">Allocated viewport width divided by height.</param>
    /// <returns>An origin-centered camera looking along negative Z with positive Y up.</returns>
    private static CameraFrame Frame(CameraLens lens, float aspect)
    {
        return new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY), lens, aspect);
    }

    /// <summary>Projects a known document point using the actual renderer matrix and homogeneous divide.</summary>
    /// <param name="frame">Camera containing the retained projection.</param>
    /// <param name="point">Independent document-space point.</param>
    /// <returns>Normalized clip coordinates including Direct3D depth.</returns>
    private static Vector3 Project(CameraFrame frame, Vector3 point)
    {
        var clip = Vector4.Transform(new Vector4(point, 1), frame.ViewProjection);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    /// <summary>Checks an independent vector expectation with the camera's existing Float32 rounding tolerance.</summary>
    /// <param name="expected">Expected coordinates.</param>
    /// <param name="actual">Calculated coordinates.</param>
    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        AssertClose(expected.X, actual.X);
        AssertClose(expected.Y, actual.Y);
        AssertClose(expected.Z, actual.Z);
    }

    /// <summary>Compares scalar geometry within the retained camera tests' finite Float32 tolerance.</summary>
    /// <param name="expected">Independent expected value.</param>
    /// <param name="actual">Calculated value.</param>
    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(Math.Abs(expected - actual), 0, 0.00003);
    }
}
