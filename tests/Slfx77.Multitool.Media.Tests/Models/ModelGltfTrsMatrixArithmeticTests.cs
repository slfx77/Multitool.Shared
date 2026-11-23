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
    /// <summary>
    ///     Exact held controls retain raw amplitude and enclose independently executed product, grouping and fused
    ///     schedules.
    /// </summary>
    [Fact]
    public void HeldQuaternionImagesEncloseNativeScalarAndFusedMatrices()
    {
        Quaternion[] controls =
        [
            Quaternion.Identity, new(-1, 0, 0, 0), new(.3f, -.4f, .2f, .8f),
            new(.5f, .5f, .5f, .5f), new(.01f, .02f, 1.75f, .5f),
            new(0, 0, MathF.Sqrt(.5f), MathF.Sqrt(.5f)), new(-3e-14f, 2e-14f, -4e-14f, 1),
            new(float.Epsilon, MathF.ScaleB(1, -75), MathF.ScaleB(1, -74), 1)
        ];
        foreach (var q in controls)
        {
            B[] values = [B.Exact(q.X), B.Exact(q.Y), B.Exact(q.Z), B.Exact(q.W)];
            Assert.True(ModelGltfHeldQuaternionImages.TryErrors(values, out var imageErrors));
            var errors =
                ModelGltfTrsMatrixArithmetic.RotationErrors(values, 0, SceneQuaternionGeometry.Norm(values).High);
            var polynomial = ModelGltfTrsMatrixArithmetic.Matrix(values);
            Matrix4x4[] executed =
                [Matrix4x4.CreateFromQuaternion(q), ScalarMatrix(q), FusedMatrix(q), ProductFirstMatrix(q)];
            foreach (var matrix in executed)
            {
                for (var row = 0; row < 3; row++)
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    var enclosure = polynomial[lane] + B.Around(0, errors[lane]);
                    Assert.InRange(matrix[row, column], enclosure.Low, enclosure.High);
                    enclosure = polynomial[lane] + B.Around(0, imageErrors[lane]);
                    Assert.InRange(matrix[row, column], enclosure.Low, enclosure.High);
                }
            }
        }
    }

    /// <summary>Near-identity diagonals store as exactly one; upstream uncertainty still disables this held-input refinement.</summary>
    [Fact]
    public void HeldNearIdentityDiagonalsAvoidAUnitMagnitudeRoundingCharge()
    {
        B[] values = [B.Exact(-3e-14f), B.Exact(2e-14f), B.Exact(-4e-14f), B.Exact(1)];
        var norm = SceneQuaternionGeometry.Norm(values).High;
        var exact = ModelGltfTrsMatrixArithmetic.RotationErrors(values, 0, norm);
        var uncertain = ModelGltfTrsMatrixArithmetic.RotationErrors(values, .0001, norm);
        foreach (var lane in new[] { 0, 5, 10 })
        {
            // Every omitted square is below 1e-26. The enclosure retains binary64 outward arithmetic,
            // but a binary32 unit-scale error would be fictitious for these exact held components.
            Assert.InRange(exact[lane], 0, 1e-12);
            Assert.True(uncertain[lane] > 1e-8);
        }
    }

    /// <summary>Doubling after a subnormal product and doubling before that product retain different valid stored images.</summary>
    [Fact]
    public void SubnormalProductsDoNotAssumeRoundingCommutesWithDoubling()
    {
        var tiny = MathF.ScaleB(1, -75);
        var q = new Quaternion(tiny, tiny, 0, 1);
        var products = ProductFirstMatrix(q);
        var components = ScalarMatrix(q);
        Assert.Equal(0, products.M12);
        Assert.Equal(float.Epsilon, components.M12);
        B[] values = [B.Exact(q.X), B.Exact(q.Y), B.Exact(q.Z), B.Exact(q.W)];
        var errors = ModelGltfTrsMatrixArithmetic.RotationErrors(values, 0, SceneQuaternionGeometry.Norm(values).High);
        var enclosure = ModelGltfTrsMatrixArithmetic.Matrix(values)[1] + B.Around(0, errors[1]);
        Assert.InRange(products.M12, enclosure.Low, enclosure.High);
        Assert.InRange(components.M12, enclosure.Low, enclosure.High);
    }

    /// <summary>Two half-subnormal products can both vanish before doubling, leaving a full two-subnormal displacement.</summary>
    /// <param name="sign">Reverses both small components to cover positive and negative doubled stores.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void DoubledSubnormalProductStoresRetainBothIndependentLosses(float sign)
    {
        var q = new Quaternion(.5f, sign * float.Epsilon, .5f, sign * float.Epsilon);
        var productFirst = ProductFirstMatrix(q);
        var componentFirst = ScalarMatrix(q);
        Assert.Equal(0, productFirst.M12);
        Assert.Equal(sign * 2 * float.Epsilon, componentFirst.M12);
        B[] reference = [B.Exact(q.X), B.Exact(q.Y), B.Exact(q.Z), B.Exact(q.W)];
        var norm = SceneQuaternionGeometry.Norm(reference).High;
        var scalarErrors = ModelGltfTrsMatrixArithmetic.RotationErrors(reference, 0, norm);
        var componentErrors = ModelGltfTrsMatrixArithmetic.RotationComponentErrors(reference, [0, 0, 0, 0], norm);
        var polynomial = ModelGltfTrsMatrixArithmetic.Matrix(reference);
        Assert.InRange(sign * 2d * float.Epsilon, polynomial[1].Low, polynomial[1].High);
        Matrix4x4[] schedules = [Matrix4x4.CreateFromQuaternion(q), componentFirst, FusedMatrix(q), productFirst];
        foreach (var actual in schedules)
        {
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    var scalar = polynomial[lane] + B.Around(0, scalarErrors[lane]);
                    var component = polynomial[lane] + B.Around(0, componentErrors[lane]);
                    Assert.InRange(actual[row, column], scalar.Low, scalar.High);
                    Assert.InRange(actual[row, column], component.Low, component.High);
                }
            }
        }
    }

    /// <summary>Large uncertainty on one component does not become an equal perturbation of every near-cardinal matrix lane.</summary>
    [Fact]
    public void AnisotropicComponentErrorsEncloseIndependentMatrixSchedules()
    {
        var q = new Quaternion(MathF.ScaleB(1, -15), -MathF.ScaleB(1, -22), MathF.ScaleB(1, -25), 1);
        double[] inputErrors = [Math.ScaleB(1, -10), Math.ScaleB(1, -24), Math.ScaleB(1, -27), Math.ScaleB(1, -16)];
        B[] reference = [B.Exact(q.X), B.Exact(q.Y), B.Exact(q.Z), B.Exact(q.W)];
        var norm = SceneQuaternionGeometry.Norm(reference).High;
        var errors = ModelGltfTrsMatrixArithmetic.RotationComponentErrors(reference, inputErrors, norm);
        var isotropic = ModelGltfTrsMatrixArithmetic.RotationErrors(reference,
            SceneQuaternionGeometry.Norm(inputErrors.Select(B.Exact).ToArray()).High, norm);
        Assert.True(errors[0] < isotropic[0] / 4,
            "The X diagonal is independent of the dominant X and W perturbations.");
        var polynomial = ModelGltfTrsMatrixArithmetic.Matrix(reference);
        for (var mask = 0; mask < 16; mask++)
        {
            var actual = new Quaternion(q.X + (float)inputErrors[0] * ((mask & 1) == 0 ? -1 : 1),
                q.Y + (float)inputErrors[1] * ((mask & 2) == 0 ? -1 : 1),
                q.Z + (float)inputErrors[2] * ((mask & 4) == 0 ? -1 : 1),
                q.W + (float)inputErrors[3] * ((mask & 8) == 0 ? -1 : 1));
            Matrix4x4[] schedules =
            [
                Matrix4x4.CreateFromQuaternion(actual), ScalarMatrix(actual),
                FusedMatrix(actual), ProductFirstMatrix(actual)
            ];
            foreach (var matrix in schedules)
            {
                for (var row = 0; row < 3; row++)
                {
                    for (var column = 0; column < 3; column++)
                    {
                        var lane = row * 4 + column;
                        var enclosure = polynomial[lane] + B.Around(0, errors[lane]);
                        Assert.InRange(matrix[row, column], enclosure.Low, enclosure.High);
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Unknown domains, non-stored values and nonfinite optional images leave the conservative caller proof
    ///     available.
    /// </summary>
    [Fact]
    public void OptionalImageProofRejectsUnqualifiedInputs()
    {
        B[][] invalid =
        [
            [], [B.Exact(0), B.Exact(0), B.Exact(1)],
            [B.FromBounds(0, .001), B.Exact(0), B.Exact(0), B.Exact(1)],
            [B.Exact(.1), B.Exact(0), B.Exact(0), B.Exact(1)],
            [B.Exact(double.NaN), B.Exact(0), B.Exact(0), B.Exact(1)],
            [B.Exact(float.MaxValue), B.Exact(float.MaxValue), B.Exact(0), B.Exact(1)]
        ];
        foreach (var values in invalid)
        {
            Assert.False(ModelGltfHeldQuaternionImages.TryErrors(values, out var errors));
            Assert.Empty(errors);
        }
    }

    /// <summary>Nonunit and perturbed quaternion operands retain all nine lane bounds under reflected and ordinary scale.</summary>
    /// <param name="perturbation">Actual source-to-runtime component change; the certificate receives its Euclidean norm.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.00001f)]
    public void PolynomialAndDiagonalScaleEncloseActualFloat32Schedules(float perturbation)
    {
        Quaternion[] references =
        [
            Quaternion.Identity, new(.3f, -.4f, .2f, .8f), new(.5f, .5f, .5f, .5f),
            new(.01f, .02f, 1.75f, .5f), new(float.Epsilon, MathF.ScaleB(1, -74), MathF.ScaleB(1, -70), 1)
        ];
        foreach (var reference in references)
        {
            var actual = new Quaternion(reference.X + perturbation, reference.Y - perturbation,
                reference.Z + perturbation / 2, reference.W - perturbation / 4);
            B[] values = [B.Exact(reference.X), B.Exact(reference.Y), B.Exact(reference.Z), B.Exact(reference.W)];
            B[] differences =
            [
                B.Exact(actual.X) - values[0], B.Exact(actual.Y) - values[1],
                B.Exact(actual.Z) - values[2], B.Exact(actual.W) - values[3]
            ];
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
                        var bound = ModelGltfTrsMatrixArithmetic.ScaleError(polynomial[lane], B.Exact(scale[row]),
                            errors[lane], 0);
                        var expected = polynomial[lane] * B.Exact(scale[row]) + B.Around(0, bound);
                        Assert.InRange(native[row, column], expected.Low, expected.High);
                        Assert.InRange(scalar[row, column], expected.Low, expected.High);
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

    /// <summary>
    ///     A near-zero quarter-turn lane uses its own polynomial magnitude while retaining perturbation and native
    ///     arithmetic.
    /// </summary>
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
                    Assert.InRange(matrix[row, column], enclosure.Low, enclosure.High);
                }
            }
        }
    }

    /// <summary>Executes independently fused product/sum and reverse diagonal-subtraction schedules.</summary>
    /// <param name="q">The unchanged raw quaternion, including any nonunit perturbation.</param>
    /// <returns>The numerical row-vector quaternion matrix for this actual Float32 schedule.</returns>
    private static Matrix4x4 FusedMatrix(Quaternion q)
    {
        return new Matrix4x4(
            MathF.FusedMultiplyAdd(-2 * q.Y, q.Y, MathF.FusedMultiplyAdd(-2 * q.Z, q.Z, 1)),
            MathF.FusedMultiplyAdd(2 * q.X, q.Y, 2 * q.Z * q.W), MathF.FusedMultiplyAdd(2 * q.X, q.Z, -2 * q.Y * q.W),
            0,
            MathF.FusedMultiplyAdd(2 * q.X, q.Y, -2 * q.Z * q.W),
            MathF.FusedMultiplyAdd(-2 * q.X, q.X, MathF.FusedMultiplyAdd(-2 * q.Z, q.Z, 1)),
            MathF.FusedMultiplyAdd(2 * q.Y, q.Z, 2 * q.X * q.W), 0,
            MathF.FusedMultiplyAdd(2 * q.X, q.Z, 2 * q.Y * q.W), MathF.FusedMultiplyAdd(2 * q.Y, q.Z, -2 * q.X * q.W),
            MathF.FusedMultiplyAdd(-2 * q.X, q.X, MathF.FusedMultiplyAdd(-2 * q.Y, q.Y, 1)), 0,
            0, 0, 0, 1);
    }

    /// <summary>Executes the separate-product, sequential-subtraction quaternion formula independently of the certificate.</summary>
    private static Matrix4x4 ScalarMatrix(Quaternion q)
    {
        return new Matrix4x4(
            1 - 2 * q.Y * q.Y - 2 * q.Z * q.Z, 2 * q.X * q.Y + 2 * q.Z * q.W, 2 * q.X * q.Z - 2 * q.Y * q.W, 0,
            2 * q.X * q.Y - 2 * q.Z * q.W, 1 - 2 * q.X * q.X - 2 * q.Z * q.Z, 2 * q.Y * q.Z + 2 * q.X * q.W, 0,
            2 * q.X * q.Z + 2 * q.Y * q.W, 2 * q.Y * q.Z - 2 * q.X * q.W, 1 - 2 * q.X * q.X - 2 * q.Y * q.Y, 0,
            0, 0, 0, 1);
    }

    /// <summary>Executes product-first quaternion construction with explicit binary32 product and sum stores.</summary>
    /// <param name="q">The unchanged raw control; no normalization is performed.</param>
    /// <returns>The matrix after doubling the stored product sums.</returns>
    private static Matrix4x4 ProductFirstMatrix(Quaternion q)
    {
        var xx = q.X * q.X;
        var yy = q.Y * q.Y;
        var zz = q.Z * q.Z;
        var xy = q.X * q.Y;
        var xz = q.X * q.Z;
        var yz = q.Y * q.Z;
        var xw = q.X * q.W;
        var yw = q.Y * q.W;
        var zw = q.Z * q.W;
        return new Matrix4x4(1 - 2 * (yy + zz), 2 * (xy + zw), 2 * (xz - yw), 0,
            2 * (xy - zw), 1 - 2 * (xx + zz), 2 * (yz + xw), 0,
            2 * (xz + yw), 2 * (yz - xw), 1 - 2 * (xx + yy), 0,
            0, 0, 0, 1);
    }
}
