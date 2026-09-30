// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks the shared matrix arithmetic certificate against independent native and scalar operation schedules.</summary>
public sealed class ModelGltfTrsMatrixArithmeticTests
{
    /// <summary>Nonunit and perturbed quaternion operands retain all nine lane bounds under reflected and ordinary scale.</summary>
    /// <param name="perturbation">Actual source-to-runtime component change; the certificate receives its Euclidean norm.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.00001f)]
    public void PolynomialAndDiagonalScaleEncloseActualFloat32Schedules(float perturbation)
    {
        Quaternion[] references = [Quaternion.Identity, new(.3f, -.4f, .2f, .8f), new(.5f, .5f, .5f, .5f),
            new(.01f, .02f, 1.75f, .5f), new(float.Epsilon, MathF.ScaleB(1, -74), MathF.ScaleB(1, -70), 1)];
        foreach (var reference in references)
        {
            var actual = new Quaternion(reference.X + perturbation, reference.Y - perturbation,
                reference.Z + perturbation / 2, reference.W - perturbation / 4);
            B[] values = [B.Exact(reference.X), B.Exact(reference.Y), B.Exact(reference.Z), B.Exact(reference.W)];
            B[] differences = [B.Exact(actual.X) - values[0], B.Exact(actual.Y) - values[1],
                B.Exact(actual.Z) - values[2], B.Exact(actual.W) - values[3]];
            var errors = ModelGltfTrsMatrixArithmetic.RotationErrors(values,
                SceneQuaternionGeometry.Norm(differences).High, SceneQuaternionGeometry.Norm(values).High);
            var polynomial = ModelGltfTrsMatrixArithmetic.Matrix(values);
            foreach (var scale in new[] { Vector3.One, new Vector3(-1, .75f, 0), new Vector3(1.25f, -2, .5f) })
            {
                var native = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(actual);
                var scalar = Matrix4x4.CreateScale(scale) * ScalarMatrix(actual);
                for (var row = 0; row < 3; row++)
                {
                    for (var column = 0; column < 3; column++)
                    {
                        var lane = row * 4 + column;
                        var bound = ModelGltfTrsMatrixArithmetic.ScaleError(polynomial[lane], B.Exact(scale[row]), errors[lane], 0);
                        var expected = polynomial[lane] * B.Exact(scale[row]) + B.Around(0, bound);
                        Assert.InRange((double)native[row, column], expected.Low, expected.High);
                        Assert.InRange((double)scalar[row, column], expected.Low, expected.High);
                    }
                }
            }
        }
    }

    /// <summary>Exact zero and signed-unit diagonal products add no rounding while preserving existing input uncertainty.</summary>
    [Fact]
    public void ExactDiagonalProductsDoNotChargeImaginaryZeroAdditions()
    {
        var rotation = B.FromBounds(-.75, .875);
        Assert.Equal(0, ModelGltfTrsMatrixArithmetic.ScaleError(rotation, B.Exact(0), .0001, 0));
        Assert.Equal(.0001, ModelGltfTrsMatrixArithmetic.ScaleError(rotation, B.Exact(1), .0001, 0));
        Assert.Equal(.0001, ModelGltfTrsMatrixArithmetic.ScaleError(rotation, B.Exact(-1), .0001, 0));
    }

    /// <summary>A near-zero quarter-turn lane uses its own polynomial magnitude while retaining perturbation and native arithmetic.</summary>
    /// <param name="perturbation">The actual retained-quaternion displacement used by the independent schedules.</param>
    /// <param name="maximumBound">A regression ceiling separating the complete bound from the former generic unit-lane charge.</param>
    [Theory]
    [InlineData(0f, .000000125)]
    [InlineData(.000001f, .000007)]
    public void QuarterTurnPolynomialBoundsIncludePerturbationAndFusedSchedules(float perturbation, double maximumBound)
    {
        var component = MathF.Sqrt(.5f);
        var reference = new Quaternion(0, 0, component, component);
        var actual = new Quaternion(0, 0, component + perturbation, component - perturbation);
        B[] values = [B.Exact(0), B.Exact(0), B.Exact(reference.Z), B.Exact(reference.W)];
        B[] delta = [B.Exact(0), B.Exact(0), B.Exact(actual.Z) - values[2], B.Exact(actual.W) - values[3]];
        var errors = ModelGltfTrsMatrixArithmetic.RotationErrors(values,
            SceneQuaternionGeometry.Norm(delta).High, SceneQuaternionGeometry.Norm(values).High);
        var polynomial = ModelGltfTrsMatrixArithmetic.Matrix(values);
        Assert.InRange(polynomial[0].Magnitude(), 0, .00000004);
        Assert.InRange(errors[0], 0, maximumBound);
        Matrix4x4[] executed = [Matrix4x4.CreateFromQuaternion(actual), ScalarMatrix(actual), FusedMatrix(actual)];
        foreach (var matrix in executed)
        {
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    var enclosure = polynomial[lane] + B.Around(0, errors[lane]);
                    Assert.InRange((double)matrix[row, column], enclosure.Low, enclosure.High);
                }
            }
        }
    }

    /// <summary>Executes independently fused product/sum and reverse diagonal-subtraction schedules.</summary>
    /// <param name="q">The unchanged raw quaternion, including any nonunit perturbation.</param>
    /// <returns>The numerical row-vector quaternion matrix for this actual Float32 schedule.</returns>
    private static Matrix4x4 FusedMatrix(Quaternion q) => new(
        MathF.FusedMultiplyAdd(-2 * q.Y, q.Y, MathF.FusedMultiplyAdd(-2 * q.Z, q.Z, 1)),
        MathF.FusedMultiplyAdd(2 * q.X, q.Y, 2 * q.Z * q.W), MathF.FusedMultiplyAdd(2 * q.X, q.Z, -2 * q.Y * q.W), 0,
        MathF.FusedMultiplyAdd(2 * q.X, q.Y, -2 * q.Z * q.W),
        MathF.FusedMultiplyAdd(-2 * q.X, q.X, MathF.FusedMultiplyAdd(-2 * q.Z, q.Z, 1)),
        MathF.FusedMultiplyAdd(2 * q.Y, q.Z, 2 * q.X * q.W), 0,
        MathF.FusedMultiplyAdd(2 * q.X, q.Z, 2 * q.Y * q.W), MathF.FusedMultiplyAdd(2 * q.Y, q.Z, -2 * q.X * q.W),
        MathF.FusedMultiplyAdd(-2 * q.X, q.X, MathF.FusedMultiplyAdd(-2 * q.Y, q.Y, 1)), 0,
        0, 0, 0, 1);

    /// <summary>Executes the separate-product, sequential-subtraction quaternion formula independently of the certificate.</summary>
    private static Matrix4x4 ScalarMatrix(Quaternion q) => new(
        1 - 2 * q.Y * q.Y - 2 * q.Z * q.Z, 2 * q.X * q.Y + 2 * q.Z * q.W, 2 * q.X * q.Z - 2 * q.Y * q.W, 0,
        2 * q.X * q.Y - 2 * q.Z * q.W, 1 - 2 * q.X * q.X - 2 * q.Z * q.Z, 2 * q.Y * q.Z + 2 * q.X * q.W, 0,
        2 * q.X * q.Z + 2 * q.Y * q.W, 2 * q.Y * q.Z - 2 * q.X * q.W, 1 - 2 * q.X * q.X - 2 * q.Y * q.Y, 0,
        0, 0, 0, 1);
}
