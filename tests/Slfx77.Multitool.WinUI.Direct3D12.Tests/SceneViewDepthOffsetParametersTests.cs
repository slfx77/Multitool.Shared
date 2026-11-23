// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks camera admission and the shader ABI's projection coefficients at representability boundaries.</summary>
public sealed class SceneViewDepthOffsetParametersTests
{
    /// <summary>Ordinary surfaces remain compatible with matrix-only callers.</summary>
    [Fact]
    public void UndeclaredOffsetDoesNotRequireCamera()
    {
        Assert.Equal(default, SceneViewDepthOffsetParameters.Create(null, null));
    }

    /// <summary>Typed offsets require an explicit camera rather than inferring a projection from an arbitrary matrix.</summary>
    [Fact]
    public void OffsetRefusesMatrixOnlyCamera()
    {
        Assert.Throws<NotSupportedException>(() =>
            SceneViewDepthOffsetParameters.Create(new SceneViewDepthOffset(.9998, -.0002, -.00001), null));
    }

    /// <summary>Finite double terms that overflow or underflow the shader are explicitly refused.</summary>
    /// <param name="scale">Positive source distance scale.</param>
    /// <param name="offset">Source additive distance.</param>
    [Theory]
    [InlineData(double.MaxValue, 0)]
    [InlineData(double.Epsilon, 0)]
    [InlineData(1e-39, 0)]
    [InlineData(1, double.MaxValue)]
    [InlineData(1, 1e-39)]
    [InlineData(1, 1e-300)]
    public void NonrepresentableTermsAreRefused(double scale, double offset)
    {
        Assert.Throws<NotSupportedException>(() => SceneViewDepthOffsetParameters.Create(
            new SceneViewDepthOffset(scale, offset, 0), Frame(true)));
    }

    /// <summary>Forward projection coefficients reproduce independently known near and far depth endpoints.</summary>
    [Fact]
    public void PerspectiveUsesForwardDepthCoefficients()
    {
        var terms = SceneViewDepthOffsetParameters.Create(new SceneViewDepthOffset(1, 0, 0), Frame(true));
        Assert.Equal(1, terms.X);
        Assert.Equal(0, terms.Y);
        Assert.InRange(terms.Z + terms.W / .1, -1e-6, 1e-6);
        Assert.InRange(terms.Z + terms.W / 100, .999999, 1.000001);
    }

    /// <summary>Orthographic normalized adjustment remains independent of perspective distance terms.</summary>
    [Fact]
    public void OrthographicKeepsItsOwnDepthOffset()
    {
        Assert.Equal(new Vector4(1, -.00001f, 0, 0),
            SceneViewDepthOffsetParameters.Create(new SceneViewDepthOffset(.9998, -.0002, -.00001), Frame(false)));
    }

    /// <summary>Creates one coherent forward-depth camera with fixed independent clipping distances.</summary>
    /// <param name="perspective">Whether to use distance division.</param>
    /// <returns>The exact frame used in ABI admission.</returns>
    private static CameraFrame Frame(bool perspective)
    {
        return new CameraFrame(
            new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            perspective ? CameraLens.Perspective(1, .1f, 100) : CameraLens.Orthographic(8, .1f, 100), 1);
    }
}
