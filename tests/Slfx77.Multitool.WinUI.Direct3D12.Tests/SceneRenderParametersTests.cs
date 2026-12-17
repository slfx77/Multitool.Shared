using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins the camera and lighting admission domain, and the normalisation that survives extremes.</summary>
/// <remarks>
///     Everything reaching the shader passes through this constructor, so the values it refuses are as
///     much a part of the contract as the ones it keeps. The normalisation is the subtle half: it
///     divides by the largest component before taking a length, in double, which is what lets a
///     direction of magnitude 1e38 or 1e-38 still produce a unit vector. The obvious implementation -
///     <c>Vector3.Normalize</c> - returns NaN for the first and zero-divides on the second, and a NaN
///     light direction is a silently unlit scene rather than a crash.
/// </remarks>
public sealed class SceneRenderParametersTests
{
    /// <summary>Preserves the camera lens for view-dependent lighting instead of inferring it from a composed matrix.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MaterialViewDirectionUsesTheRetainedCameraLens(bool perspective)
    {
        var pose = new CameraPose(new Vector3(3, 4, 10), -Vector3.UnitZ, Vector3.UnitY);
        var lens = perspective ? CameraLens.Perspective(1, .1f, 100) : CameraLens.Orthographic(8, .1f, 100);
        var camera = new CameraFrame(pose, lens, 1.5f);
        var parameters = new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);

        Assert.Equal(perspective, parameters.IsPerspective);
        Assert.Same(camera, parameters.Camera);
        Assert.Equal(camera.ViewProjection, parameters.ViewProjection);
        Assert.Equal(pose.Position, parameters.Eye);
        Assert.Equal(pose.Forward, parameters.Forward);
    }

    /// <summary>Builds parameters with one field overridden, leaving the rest valid.</summary>
    private static SceneRenderParameters Build(
        Matrix4x4? viewProjection = null, Vector3? eye = null, Vector3? forward = null,
        Vector3? background = null, Vector3? lightDirection = null, float lightIntensity = 1f,
        Vector3? ambient = null)
    {
        return new SceneRenderParameters(
            viewProjection ?? Matrix4x4.Identity, eye ?? Vector3.Zero, forward ?? Vector3.UnitZ,
            background ?? Vector3.Zero, lightDirection ?? -Vector3.UnitZ, lightIntensity,
            ambient ?? Vector3.Zero);
    }

    /// <summary>Forward and light vectors at the supplied finite magnitudes normalize to unit length.</summary>
    /// <param name="magnitude">A component magnitude covering ordinary, very large and very small vectors.</param>
    [Theory]
    [InlineData(1e38f)]
    [InlineData(3e38f)]
    [InlineData(1e-38f)]
    [InlineData(1e-30f)]
    [InlineData(1f)]
    public void ADirectionOfAnyFiniteMagnitudeNormalisesToUnitLength(float magnitude)
    {
        // Squaring 3e38 overflows float to infinity, and squaring 1e-38 underflows to zero. Either
        // one makes a naive length calculation produce NaN or a division by zero, and a NaN
        // direction reaches the shader as an unlit surface rather than as an error.
        var forward = Build(forward: new Vector3(magnitude, 0f, 0f)).Forward;
        var light = Build(lightDirection: new Vector3(0f, magnitude, magnitude)).LightDirectionAndIntensity;

        Assert.Equal(1f, forward.Length(), 5);
        Assert.Equal(1f, new Vector3(light.X, light.Y, light.Z).Length(), 5);
    }

    /// <summary>Normalizing a large diagonal preserves equal components and the expected unit-vector value.</summary>
    [Fact]
    public void ADiagonalDirectionKeepsItsComponentsEqualAfterNormalising()
    {
        // Scaling by the largest component before normalising must not skew the direction itself.
        var forward = Build(forward: new Vector3(2e38f, 2e38f, 0f)).Forward;

        Assert.Equal(forward.X, forward.Y, 5);
        Assert.Equal(0.70710678f, forward.X, 5);
    }

    /// <summary>Both forward and light directions reject the supplied zero or nonfinite vector.</summary>
    /// <param name="x">Direction X component.</param>
    /// <param name="y">Direction Y component.</param>
    /// <param name="z">Direction Z component.</param>
    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(float.NaN, 0f, 0f)]
    [InlineData(float.PositiveInfinity, 0f, 0f)]
    [InlineData(0f, float.NegativeInfinity, 0f)]
    public void AZeroOrNonfiniteDirectionIsRefused(float x, float y, float z)
    {
        var bad = new Vector3(x, y, z);

        Assert.Throws<ArgumentOutOfRangeException>(() => Build(forward: bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(lightDirection: bad));
    }

    /// <summary>Out-of-range or nonfinite background components are rejected.</summary>
    /// <param name="r">Linear red component.</param>
    /// <param name="g">Linear green component.</param>
    /// <param name="b">Linear blue component.</param>
    [Theory]
    [InlineData(-0.001f, 0f, 0f)]
    [InlineData(0f, 1.001f, 0f)]
    [InlineData(0f, 0f, float.NaN)]
    public void ABackgroundOutsideTheUnitIntervalIsRefused(float r, float g, float b)
    {
        // The native target stays opaque and the background is written as linear RGB, so a value
        // outside zero to one is a caller error rather than something to clamp silently.
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(background: new Vector3(r, g, b)));
    }

    /// <summary>Black and white are accepted exactly at the background-color interval endpoints.</summary>
    [Fact]
    public void TheUnitIntervalEndpointsAreAccepted()
    {
        Assert.Equal(Vector3.Zero, Build(background: Vector3.Zero).Background);
        Assert.Equal(Vector3.One, Build(background: Vector3.One).Background);
    }

    /// <summary>Negative or nonfinite direct-light intensity is rejected.</summary>
    /// <param name="intensity">The invalid intensity supplied to the parameter constructor.</param>
    [Theory]
    [InlineData(-0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void ANegativeOrNonfiniteLightIntensityIsRefused(float intensity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(lightIntensity: intensity));
    }

    /// <summary>Ambient radiance above one is retained while a negative component is rejected.</summary>
    [Fact]
    public void AmbientMayExceedOneButMayNotGoNegative()
    {
        // Ambient is linear radiance rather than a display colour, so it has no upper bound; only
        // negative light is meaningless.
        Assert.Equal(4f, Build(ambient: new Vector3(4f, 0f, 0f)).Ambient.X);
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(ambient: new Vector3(-0.1f, 0f, 0f)));
    }

    /// <summary>A NaN matrix entry or eye-position component is rejected.</summary>
    [Fact]
    public void ANonfiniteMatrixOrEyeIsRefused()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M33 = float.NaN;

        Assert.Throws<ArgumentOutOfRangeException>(() => Build(matrix));
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(eye: new Vector3(0f, float.NaN, 0f)));
    }

    /// <summary>Shader-facing vectors pack light intensity into W and ambient RGB with a zero W component.</summary>
    [Fact]
    public void IntensityRidesInTheDirectionsFourthComponentAndAmbientsIsZero()
    {
        // Both are packed for the constant buffer, so the packing is part of the contract the shader
        // reads; swapping them would light the scene by its ambient term and tint it by intensity.
        var parameters = Build(lightIntensity: 2.5f, ambient: new Vector3(0.1f, 0.2f, 0.3f));

        Assert.Equal(2.5f, parameters.LightDirectionAndIntensity.W);
        Assert.Equal(0f, parameters.Ambient.W);
        Assert.Equal(new Vector4(0.1f, 0.2f, 0.3f, 0f), parameters.Ambient);
    }

    /// <summary>Eye position is retained exactly instead of being treated as a direction.</summary>
    [Fact]
    public void TheEyeIsKeptExactlyRatherThanNormalised()
    {
        // Only the two directions are normalised. The eye is a position and is used to measure
        // transparent depth, so rescaling it would move every blended draw.
        var eye = new Vector3(3f, -4f, 12f);

        Assert.Equal(eye, Build(eye: eye).Eye);
    }
}
