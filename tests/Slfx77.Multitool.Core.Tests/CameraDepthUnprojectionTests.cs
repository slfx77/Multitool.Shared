using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks rendered-depth recovery against actual projection matrices and independent document-space points.</summary>
public sealed class CameraDepthUnprojectionTests
{
    private static readonly float[] Depths = [0, 0.125f, 0.5f, 0.875f, 1];

    /// <summary>A perspective corner recovers the independently known point after the perspective divide.</summary>
    [Fact]
    public void PerspectiveRecoversKnownOffCenterPoint()
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 2, 1, 11), 2);
        var point = camera.Unproject(new Vector2(1, 0), 0.55f);
        AssertVector(new Vector3(4, 2, -2), point);
        AssertVector(new Vector3(1, 1, 0.55f), Project(camera, point));
        AssertVector(new Vector3(0, 0, -1), camera.Unproject(new Vector2(0.5f), 0));
        AssertVector(new Vector3(0, 0, -11), camera.Unproject(new Vector2(0.5f), 1));
    }

    /// <summary>Orthographic recovery retains the screen-shifted ray origin and the translated camera position.</summary>
    [Fact]
    public void OrthographicRecoversKnownOffCenterTranslatedPoint()
    {
        var pose = new CameraPose(new Vector3(1, 2, 3), -Vector3.UnitZ, Vector3.UnitY);
        var camera = new CameraFrame(pose, CameraLens.Orthographic(6, 2, 20), 2);
        var point = camera.Unproject(new Vector2(0.75f, 0.25f), 0.5f);
        AssertVector(new Vector3(4, 3.5f, -8), point);
        AssertVector(new Vector3(0.5f, 0.5f, 0.5f), Project(camera, point));
        AssertVector(new Vector3(4, 3.5f, 1), camera.Unproject(new Vector2(0.75f, 0.25f), 0));
        AssertVector(new Vector3(4, 3.5f, -17), camera.Unproject(new Vector2(0.75f, 0.25f), 1));
    }

    /// <summary>
    ///     Rolled and translated cameras recover screen coordinates and near/far depths through their exact rendered
    ///     matrix.
    /// </summary>
    /// <param name="perspective">Whether the test uses a perspective divide or an orthographic projection.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RotatedFramesRoundTripScreenCoordinatesAndDepth(bool perspective)
    {
        var pose = CameraPose.LookAt(new Vector3(7, -3, 4), new Vector3(-2, 1, -3), new Vector3(1, 2, 4));
        var lens = perspective ? CameraLens.Perspective(1.2f, 1, 50) : CameraLens.Orthographic(8, 1, 50);
        var camera = new CameraFrame(pose, lens, 1.7f);
        foreach (var depth in Depths)
        {
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
            {
                var position = new Vector2(0.125f + 0.375f * column, 0.125f + 0.375f * row);
                var recovered = camera.Unproject(position, depth);
                AssertVector(new Vector3(2 * position.X - 1, 1 - 2 * position.Y, depth), Project(camera, recovered));
            }
        }
    }

    /// <summary>The actual rounded perspective coefficients determine depth recovery instead of an assumed lens far plane.</summary>
    [Fact]
    public void LargeFarPlaneUsesRenderedFloat32Projection()
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, 1, 10_000_000), 1);
        var point = camera.Unproject(new Vector2(0.5f), 1);
        Assert.NotEqual(-camera.Lens.Far, point.Z);
        Assert.InRange(-point.Z, 8_000_000, 9_000_000);
        AssertVector(new Vector3(0, 0, 1), Project(camera, point));
    }

    /// <summary>Depth lost to finite projection rounding fails explicitly instead of inventing a far-plane point.</summary>
    [Fact]
    public void UnrecoverableRoundedFarEndpointThrows()
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, 1, 10_000_000_000), 1);
        Assert.Equal(-1f, camera.Projection.M33);
        Assert.Throws<ArithmeticException>(() => camera.Unproject(new Vector2(0.5f), 1));
        var lastFiniteDepth = MathF.BitDecrement(1);
        var point = camera.Unproject(new Vector2(0.5f), lastFiniteDepth);
        AssertVector(new Vector3(0, 0, lastFiniteDepth), Project(camera, point));
    }

    /// <summary>Non-finite or out-of-range sampled depths fail before publishing a position.</summary>
    /// <param name="depth">An invalid normalized sample.</param>
    [Theory]
    [InlineData(-0.001f)]
    [InlineData(1.001f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidDepthIsRejected(float depth)
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, 1, 10), 1);
        var failure = Assert.Throws<ArgumentOutOfRangeException>(() => camera.Unproject(new Vector2(0.5f), depth));
        Assert.Equal("depth", failure.ParamName);
    }

    /// <summary>Depth recovery retains the normalized screen-domain checks of the shared ray mapping.</summary>
    /// <param name="x">Invalid horizontal position or a valid value accompanying an invalid vertical position.</param>
    /// <param name="y">Invalid vertical position or a valid value accompanying an invalid horizontal position.</param>
    [Theory]
    [InlineData(float.NaN, 0.5f)]
    [InlineData(0.5f, 1.01f)]
    public void InvalidScreenLocationIsRejected(float x, float y)
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(4, 1, 10), 1);
        var failure = Assert.Throws<ArgumentOutOfRangeException>(() => camera.Unproject(new Vector2(x, y), 0.5f));
        Assert.Equal("position", failure.ParamName);
    }

    /// <summary>
    ///     A recovered raster sample retains explicit provenance distinct from the provider's continuous posed-triangle
    ///     result.
    /// </summary>
    [Fact]
    public void InspectionResultAcceptsRasterProvenanceWithoutReassigningExistingKinds()
    {
        var domain = new InspectionDomain(new object(), 3, new object(), new object(), new object(), 1);
        var target = new InspectionTarget(domain, 0);
        var point = new Vector3(4, 2, -2);
        var result = new InspectionResult(target, InspectionHitKind.RasterizedTriangle,
            position: point, primitiveIndex: 2, triangleIndex: 7);
        Assert.Equal(4, (int)result.Kind);
        Assert.Equal(3, (int)InspectionHitKind.MapMarker);
        Assert.Equal(1, (int)InspectionHitKind.PosedTriangle);
        Assert.Same(target, result.Target);
        Assert.Equal(point, result.Position);
        Assert.Equal(2, result.PrimitiveIndex);
        Assert.Equal(7, result.TriangleIndex);
        Assert.Equal(5, (int)InspectionHitKind.RasterPixel);
        Assert.Throws<ArgumentOutOfRangeException>(() => new InspectionResult(target, (InspectionHitKind)7));
    }

    /// <summary>Projects a recovered world point with the exact row-vector matrix used for drawing.</summary>
    /// <param name="frame">The retained renderer frame.</param>
    /// <param name="position">The recovered document-space point.</param>
    /// <returns>Clip coordinates after the actual homogeneous divide.</returns>
    private static Vector3 Project(CameraFrame frame, Vector3 position)
    {
        var clip = Vector4.Transform(new Vector4(position, 1), frame.ViewProjection);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    /// <summary>Checks independently expected coordinates within the existing finite Float32 camera profile.</summary>
    /// <param name="expected">Independent world or normalized clip coordinates.</param>
    /// <param name="actual">The calculated coordinates.</param>
    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        const float tolerance = 0.00003f;
        Assert.InRange(MathF.Abs(expected.X - actual.X), 0, tolerance);
        Assert.InRange(MathF.Abs(expected.Y - actual.Y), 0, tolerance);
        Assert.InRange(MathF.Abs(expected.Z - actual.Z), 0, tolerance);
    }
}
