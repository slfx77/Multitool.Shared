// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks two-node affine reconstruction without assuming a particular SVD axis order or sign convention.</summary>
public sealed class ModelGltfAffineFactorizationTests
{
    /// <summary>Actual off-diagonal shear survives composition of the returned child and parent TRS matrices.</summary>
    [Fact]
    public void ReconstructsActualShear()
    {
        var source = Shear();
        source.Translation = new Vector3(4, -7, 11);
        AssertFactorization(source);
    }

    /// <summary>Rotations on both sides of unequal scale retain their noncommuting affine result.</summary>
    [Fact]
    public void ReconstructsRotatedUnequalScale()
    {
        var source = Matrix4x4.CreateRotationX(0.6f) * Matrix4x4.CreateScale(2, 0.5f, 3) *
                     Matrix4x4.CreateRotationY(-0.45f) * Matrix4x4.CreateTranslation(-3, 2, 0.125f);
        AssertFactorization(source);
    }

    /// <summary>Reflection is retained through signed scale without requiring a particular factor to carry the sign.</summary>
    [Fact]
    public void ReconstructsReflectionWithoutChangingHandedness()
    {
        var source = Matrix4x4.CreateScale(-2, 0.5f, 3) * Shear();
        var (child, parent, _) = AssertFactorization(source);
        Assert.True(source.GetDeterminant() < 0);
        var scaleDeterminant = (double)child.Scale.X * child.Scale.Y * child.Scale.Z *
                               parent.Scale.X * parent.Scale.Y * parent.Scale.Z;
        Assert.True(scaleDeterminant < 0);
    }

    /// <summary>Translation remains in the row-vector affine result, including negative and fractional components.</summary>
    [Fact]
    public void ReconstructsPureTranslation()
    {
        var source = Matrix4x4.CreateTranslation(-1024.125f, 32.5f, 0.00390625f);
        var (child, parent, _) = AssertFactorization(source);
        var actual = child.ToMatrix() * parent.ToMatrix();
        Assert.InRange(Vector3.Distance(source.Translation, actual.Translation), 0, 0.0001f);
    }

    /// <summary>Repeated calls on identical input produce identical stored components and the same measured residual.</summary>
    [Fact]
    public void RepeatedFactorizationIsDeterministic()
    {
        var source = Shear() * Matrix4x4.CreateRotationZ(0.75f);
        var expected = AssertFactorization(source);
        for (var iteration = 0; iteration < 4; iteration++)
        {
            Assert.True(
                ModelGltfAffineFactorization.TryFactor(source, out var child, out var parent, out var residual));
            Assert.Equal(expected.Child, child);
            Assert.Equal(expected.Parent, parent);
            Assert.Equal(expected.Error, residual);
        }
    }

    /// <summary>Zero scale and linearly dependent rows reject decomposition instead of inventing an invertible factor.</summary>
    [Fact]
    public void RejectsSingularMatrices()
    {
        Assert.False(ModelGltfAffineFactorization.TryFactor(default, out _, out _, out _));
        Assert.False(ModelGltfAffineFactorization.TryFactor(Matrix4x4.CreateScale(1, 0, 1), out _, out _, out _));
        var dependent = Matrix4x4.Identity;
        dependent.M21 = 1;
        dependent.M22 = 0;
        Assert.False(ModelGltfAffineFactorization.TryFactor(dependent, out _, out _, out _));
    }

    /// <summary>Perspective terms and nonunit homogeneous coordinates remain outside the affine contract.</summary>
    [Fact]
    public void RejectsProjectiveMatrices()
    {
        var perspective = Matrix4x4.Identity;
        perspective.M14 = 0.01f;
        Assert.False(ModelGltfAffineFactorization.TryFactor(perspective, out _, out _, out _));
        perspective = Matrix4x4.Identity;
        perspective.M44 = 2;
        Assert.False(ModelGltfAffineFactorization.TryFactor(perspective, out _, out _, out _));
    }

    /// <summary>Nonfinite linear or translation components fail explicitly before usable TRS output is reported.</summary>
    /// <param name="value">The nonfinite source component being rejected.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void RejectsNonfiniteComponents(float value)
    {
        var linear = Matrix4x4.Identity;
        linear.M23 = value;
        Assert.False(ModelGltfAffineFactorization.TryFactor(linear, out _, out _, out _));
        var translation = Matrix4x4.Identity;
        translation.M41 = value;
        Assert.False(ModelGltfAffineFactorization.TryFactor(translation, out _, out _, out _));
    }

    /// <summary>Checks valid TRS factors, float32 matrix reconstruction and the independently recomputed double residual.</summary>
    /// <param name="source">The finite invertible affine fixture.</param>
    /// <returns>The factors and their reported element error without reordering their axes or signs.</returns>
    private static (SceneTrs Child, SceneTrs Parent, double Error) AssertFactorization(Matrix4x4 source)
    {
        var original = source;
        Assert.True(ModelGltfAffineFactorization.TryFactor(source, out var child, out var parent, out var reported));
        AssertValidTrs(child);
        AssertValidTrs(parent);
        Assert.True(double.IsFinite(reported));
        Assert.True(reported >= 0);
        Assert.Equal(original, source);
        var expected = Elements(source);
        var left = Elements(child.ToMatrix());
        var right = Elements(parent.ToMatrix());
        var storedProduct = Elements(child.ToMatrix() * parent.ToMatrix());
        double measured = 0;
        var tolerance = 0.00002 * Math.Max(1, expected.Max(static component => Math.Abs(component)));
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                double product = 0;
                for (var inner = 0; inner < 4; inner++)
                {
                    product += left[row * 4 + inner] * right[inner * 4 + column];
                }

                var index = row * 4 + column;
                measured = Math.Max(measured, Math.Abs(product - expected[index]));
                Assert.InRange(Math.Abs(storedProduct[index] - expected[index]), 0, tolerance);
            }
        }

        Assert.Equal(measured, reported, 12);
        Assert.InRange(reported, 0, tolerance);
        return (child, parent, reported);
    }

    /// <summary>Requires finite translation/scale, nonzero scales and a normalized stored quaternion for each returned TRS.</summary>
    /// <param name="value">One returned factor, whose scale signs and rotation axes are intentionally unrestricted.</param>
    private static void AssertValidTrs(SceneTrs value)
    {
        Assert.True(float.IsFinite(value.Translation.X) && float.IsFinite(value.Translation.Y) &&
                    float.IsFinite(value.Translation.Z));
        Assert.True(float.IsFinite(value.Scale.X) && float.IsFinite(value.Scale.Y) && float.IsFinite(value.Scale.Z));
        Assert.NotEqual(0, value.Scale.X);
        Assert.NotEqual(0, value.Scale.Y);
        Assert.NotEqual(0, value.Scale.Z);
        Assert.True(float.IsFinite(value.Rotation.X) && float.IsFinite(value.Rotation.Y) &&
                    float.IsFinite(value.Rotation.Z) && float.IsFinite(value.Rotation.W));
        Assert.InRange(value.Rotation.LengthSquared(), 0.99999f, 1.00001f);
        Assert.All(Elements(value.ToMatrix()), static component => Assert.True(double.IsFinite(component)));
    }

    /// <summary>Creates an invertible nonorthogonal linear transform with independent off-diagonal terms.</summary>
    /// <returns>The explicit row-vector shear used by reconstruction and determinism cases.</returns>
    private static Matrix4x4 Shear()
    {
        var result = Matrix4x4.Identity;
        result.M12 = 0.35f;
        result.M23 = -0.2f;
        result.M31 = 0.1f;
        return result;
    }

    /// <summary>Promotes the exact stored float32 matrix elements into independent double values in row-major order.</summary>
    /// <param name="matrix">The typed source, reconstructed or factor matrix.</param>
    /// <returns>Sixteen promoted components without matrix multiplication or decomposition.</returns>
    private static double[] Elements(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
