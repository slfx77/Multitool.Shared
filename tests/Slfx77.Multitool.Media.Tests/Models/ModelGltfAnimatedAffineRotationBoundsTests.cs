// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks coupled helper curvature against independent interpolation while retaining ordinary refusal boundaries.</summary>
public sealed class ModelGltfAnimatedAffineRotationBoundsTests
{
    /// <summary>Opposite helper arcs cancel even with changing uniform scale and equivalent stored quaternion signs.</summary>
    /// <param name="changingScale">Whether the scalar identity part changes linearly.</param>
    /// <param name="oppositeSign">Whether the parent endpoint uses the equivalent negative quaternion.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CounterRotationRetainsOnlyEndpointError(bool changingScale, bool oppositeSign)
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .8f);
        var inverse = Quaternion.Conjugate(rotation);
        if (oppositeSign)
        {
            inverse = -inverse;
        }

        var first = Endpoint(0, Child(Quaternion.Identity), Parent(Quaternion.Identity, new Vector3(2)));
        var last = Endpoint(1, Child(rotation), Parent(inverse, new Vector3(changingScale ? 3 : 2)) with
        {
            Translation = new Vector3(1, -2, 3)
        });

        Assert.True(ModelGltfAnimatedAffineRotationBounds.TryBound(first, last, out var curvature));
        Assert.InRange(curvature, 0, 1e-10);
        var error = Certificate(first, last);
        Assert.InRange(error, Math.Max(first.MaximumError, last.MaximumError),
            Math.Max(first.MaximumError, last.MaximumError) + 1e-9);
        Assert.InRange(MaximumSampleError(first, last), 0, error);
    }

    /// <summary>Noncommuting initial frames distinguish the child's right increment from the parent's left increment.</summary>
    [Fact]
    public void CounterRotationUsesOneIntermediateFrame()
    {
        var child = Quaternion.CreateFromAxisAngle(Vector3.UnitX, .4f);
        var parent = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -.7f);
        var increment = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .8f);
        var first = Endpoint(0, Child(child), Parent(parent, new Vector3(1.7f)));
        // Hamilton products reverse row-matrix order: U1=U0*R, V1=R^-1*V0.
        var last = Endpoint(1, Child(increment * child),
            Parent(parent * Quaternion.Conjugate(increment), new Vector3(1.7f)));

        Assert.True(ModelGltfAnimatedAffineRotationBounds.TryBound(first, last, out var curvature));
        Assert.InRange(curvature, 0, .0001);
        Assert.InRange(MaximumSampleError(first, last), 0, Certificate(first, last));
    }

    /// <summary>Opposite rotations cannot erase an actual anisotropic scale residual or its linear change.</summary>
    [Fact]
    public void AnisotropicResidualRemainsInTheBound()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1.1f);
        var first = Endpoint(0, Child(Quaternion.Identity),
            Parent(Quaternion.Identity, new Vector3(1, 1.003f, 1.007f)));
        var last = Endpoint(1, Child(rotation),
            Parent(Quaternion.Conjugate(rotation), new Vector3(1.01f, 1.005f, .999f)));

        Assert.True(ModelGltfAnimatedAffineRotationBounds.TryBound(first, last, out var curvature));
        Assert.InRange(curvature, .0001, 1);
        var sampled = MaximumSampleError(first, last);
        Assert.True(sampled > .00001);
        Assert.InRange(sampled, 0, Certificate(first, last));
    }

    /// <summary>A distant third scale cannot charge an equal-axis rotation, while a perturbed pair still retains its loss.</summary>
    /// <param name="perturbPair">Whether the rotating pair has a small nonzero and changing scale difference.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PartialDegeneratePairRetainsItsAxisCorrespondence(bool perturbPair)
    {
        var difference = perturbPair ? .00001f : 0;
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .8f);
        var first = Endpoint(0, Child(Quaternion.Identity),
            Parent(Quaternion.Identity, new Vector3(1, 1 + difference, 7)));
        var last = Endpoint(1, Child(rotation),
            Parent(Quaternion.Conjugate(rotation), new Vector3(1, 1 + 2 * difference, 9)));

        Assert.True(ModelGltfAnimatedAffineRotationBounds.TryBound(first, last, out var curvature));
        var sampled = MaximumSampleError(first, last);
        if (perturbPair)
        {
            Assert.InRange(curvature, .000001, .001);
            Assert.True(sampled > .0000001);
        }
        else
        {
            Assert.InRange(curvature, 0, 1e-10);
        }

        Assert.InRange(sampled, 0, Certificate(first, last));
    }

    /// <summary>A small combined physical rotation remains nonzero and has quadratic rather than gauge-speed curvature.</summary>
    [Fact]
    public void SmallCombinedRotationHasItsOwnCurvature()
    {
        var first = Endpoint(0, Child(Quaternion.Identity), Parent(Quaternion.Identity, Vector3.One));
        var last = Endpoint(1, Child(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .8f)),
            Parent(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -.799f), Vector3.One));

        Assert.True(ModelGltfAnimatedAffineRotationBounds.TryBound(first, last, out var curvature));
        Assert.InRange(curvature, .0000005, .000002);
        var sampled = MaximumSampleError(first, last);
        Assert.True(sampled > .00000001);
        Assert.InRange(sampled, 0, Certificate(first, last));
    }

    /// <summary>The reduced polynomial handles a proved near-half-turn while exact hemisphere ambiguity still refuses.</summary>
    /// <param name="ambiguous">Whether the endpoint has an exactly orthogonal quaternion and two possible shortest arcs.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HemisphereBoundaryRetainsExistingRefusal(bool ambiguous)
    {
        var rotation = new Quaternion(1, 0, 0, ambiguous ? 0 : .0001f);
        var first = Endpoint(0, Child(Quaternion.Identity), Parent(Quaternion.Identity, Vector3.One));
        var last = Endpoint(1, Child(rotation), Parent(Quaternion.Conjugate(rotation), Vector3.One));

        var bounded = ModelGltfAnimatedAffineRotationBounds.TryBound(first, last, out var curvature);
        Assert.Equal(!ambiguous, bounded);
        if (ambiguous)
        {
            Assert.False(ModelGltfAnimatedAffineCertificate.TryBound(first, last, false, out _, out _, out _));
            Assert.True(ModelGltfAnimatedAffineCertificate.TryBoundBridge(first, last, out _, out _, out _));
        }
        else
        {
            Assert.InRange(curvature, 0, 1e-8);
            Assert.InRange(MaximumSampleError(first, last), 0, Certificate(first, last));
        }
    }

    /// <summary>The optional certificate does not apply its rotation-only child premise to another factor shape.</summary>
    [Fact]
    public void NonRotationChildCannotUseTheCoupledBound()
    {
        var first = Endpoint(0, Child(Quaternion.Identity) with { Scale = new Vector3(2) },
            Parent(Quaternion.Identity, Vector3.One));
        Assert.False(ModelGltfAnimatedAffineRotationBounds.TryBound(first, first, out _));
    }

    /// <summary>Creates the admitted rotation-only child shape.</summary>
    private static SceneTrs Child(Quaternion rotation)
    {
        return new SceneTrs(Vector3.Zero, rotation, Vector3.One);
    }

    /// <summary>Creates a signed-scale parent without source or shader claims.</summary>
    private static SceneTrs Parent(Quaternion rotation, Vector3 scale)
    {
        return new SceneTrs(Vector3.Zero, rotation, scale);
    }

    /// <summary>Keeps a stored matrix reference and charges its complete normalized-factor reconstruction error.</summary>
    private static ModelGltfAnimatedAffineEndpoint Endpoint(float seconds, SceneTrs child, SceneTrs parent)
    {
        var matrix = child.ToMatrix() * parent.ToMatrix();
        var reference = new SceneClockInterval[16];
        for (var lane = 0; lane < reference.Length; lane++)
        {
            reference[lane] = SceneClockInterval.Exact(matrix[lane / 4, lane % 4]);
        }

        var error = ModelGltfAnimatedAffineCertificate.EndpointError(child, parent, reference);
        return new ModelGltfAnimatedAffineEndpoint(seconds, child, parent, reference, error);
    }

    /// <summary>Requires the existing complete certificate and returns its unchanged absolute error domain.</summary>
    private static double Certificate(ModelGltfAnimatedAffineEndpoint first, ModelGltfAnimatedAffineEndpoint last)
    {
        Assert.True(ModelGltfAnimatedAffineCertificate.TryBound(first, last, false, out var error, out _, out _));
        return error;
    }

    /// <summary>Checks regression samples independently; these samples do not replace the analytic interval certificate.</summary>
    private static double MaximumSampleError(ModelGltfAnimatedAffineEndpoint first,
        ModelGltfAnimatedAffineEndpoint last)
    {
        var maximum = 0d;
        for (var sample = 0; sample <= 32; sample++)
        {
            var amount = sample / 32d;
            var actual = Multiply(Ideal(first.Child, last.Child, amount), Ideal(first.Parent, last.Parent, amount));
            for (var lane = 0; lane < actual.Length; lane++)
            {
                var expected = (1 - amount) * first.Reference[lane].Low + amount * last.Reference[lane].Low;
                maximum = Math.Max(maximum, Math.Abs(actual[lane] - expected));
            }
        }

        return maximum;
    }

    /// <summary>Evaluates normalized shortest-arc interpolation with independent binary64 trigonometry.</summary>
    private static double[] Ideal(SceneTrs first, SceneTrs last, double amount)
    {
        var a = Unit(first.Rotation);
        var b = Unit(last.Rotation);
        var dot = a.Zip(b, static (left, right) => left * right).Sum();
        if (dot < 0)
        {
            for (var lane = 0; lane < b.Length; lane++)
            {
                b[lane] = -b[lane];
            }

            dot = -dot;
        }

        var angle = Math.Acos(Math.Clamp(dot, 0, 1));
        var leftWeight = angle < 1e-12 ? 1 - amount : Math.Sin((1 - amount) * angle) / Math.Sin(angle);
        var rightWeight = angle < 1e-12 ? amount : Math.Sin(amount * angle) / Math.Sin(angle);
        var quaternion = a.Zip(b, (left, right) => leftWeight * left + rightWeight * right).ToArray();
        var length = Math.Sqrt(quaternion.Sum(static value => value * value));
        for (var lane = 0; lane < quaternion.Length; lane++)
        {
            quaternion[lane] /= length;
        }

        var x = quaternion[0];
        var y = quaternion[1];
        var z = quaternion[2];
        var w = quaternion[3];
        double[] matrix =
        [
            1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0,
            2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
            2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0, 0, 0, 0, 1
        ];
        for (var row = 0; row < 3; row++)
        {
            var scale = (1 - amount) * first.Scale[row] + amount * last.Scale[row];
            for (var column = 0; column < 3; column++)
            {
                matrix[row * 4 + column] *= scale;
            }

            matrix[12 + row] = (1 - amount) * first.Translation[row] + amount * last.Translation[row];
        }

        return matrix;
    }

    /// <summary>Normalizes only the emitted test factors in binary64.</summary>
    private static double[] Unit(Quaternion value)
    {
        double[] result = [value.X, value.Y, value.Z, value.W];
        var length = Math.Sqrt(result.Sum(static lane => lane * lane));
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] /= length;
        }

        return result;
    }

    /// <summary>Multiplies all sixteen row-vector matrix components independently from production interval code.</summary>
    private static double[] Multiply(double[] first, double[] last)
    {
        var result = new double[16];
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        for (var inner = 0; inner < 4; inner++)
        {
            result[row * 4 + column] += first[row * 4 + inner] * last[inner * 4 + column];
        }

        return result;
    }
}
