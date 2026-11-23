// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks component normalization bounds against independently perturbed source and destination quaternions.</summary>
public sealed class ModelGltfQuaternionComponentErrorsTests
{
    /// <summary>Near-cardinal raw errors remain anisotropic through normalization and skipped destination sanitation.</summary>
    [Fact]
    public void AnisotropicErrorsBoundIndependentSourceAndDestinationSamples()
    {
        var raw = new Quaternion(MathF.ScaleB(1, -12), 0, -MathF.ScaleB(1, -18), 1);
        B[] components = [B.Exact(raw.X), B.Exact(raw.Y), B.Exact(raw.Z), B.Exact(raw.W)];
        var norm = SceneQuaternionGeometry.Norm(components);
        var reference = components.Select(value => value / norm).ToArray();
        var point = NormalizeReal(raw);
        double[] errors = [Math.ScaleB(1, -16), 0, Math.ScaleB(1, -24), Math.ScaleB(1, -18)];
        Assert.True(ModelGltfQuaternionComponentErrors.TryEnclose(reference, norm, errors,
            out var sourceErrors, out var destinationErrors));
        Assert.True(sourceErrors[1] < sourceErrors[0] / 1000);
        Assert.True(sourceErrors[2] < sourceErrors[0] / 100);
        Assert.True(destinationErrors[1] < destinationErrors[0] / 1000);
        var differingConsumersSeen = false;
        for (var mask = 0; mask < 16; mask++)
        {
            // Separate raw perturbations forbid relying on source and destination cancellation.
            var sourceRaw = Perturb(raw, errors, mask);
            var destinationRaw = Perturb(raw, errors, 15 - mask);
            var source = NormalizeSource(sourceRaw);
            var destination = new AffineTransform(Vector3.One, destinationRaw, Vector3.Zero).Rotation;
            Assert.Equal(destinationRaw, destination);
            differingConsumersSeen |= !source.Equals(destination);
            Check(source, point, sourceErrors);
            Check(destination, point, destinationErrors);
        }

        Assert.True(differingConsumersSeen);
    }

    /// <summary>The numeric helper retains real sanitation outcomes below, above and across the existing threshold.</summary>
    /// <param name="amplitude">Unnormalized common quaternion length, outside ordinary source document admission.</param>
    /// <param name="radius">The independent raw W-component perturbation budget.</param>
    /// <param name="expectRaw">Whether some target samples must skip normalization.</param>
    /// <param name="expectNormalized">Whether some target samples must apply normalization.</param>
    [Theory]
    [InlineData(1.00768f, .0000002384185791015625, true, false)]
    [InlineData(1.00770f, .0000002384185791015625, false, true)]
    [InlineData(1.00769f, .000003814697265625, true, true)]
    public void ComponentBoundsRetainConditionalSanitation(float amplitude, double radius,
        bool expectRaw, bool expectNormalized)
    {
        B[] reference = [B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(1)];
        double[] point = [0, 0, 0, 1];
        double[] rawErrors = [Math.ScaleB(1, -20), Math.ScaleB(1, -22), Math.ScaleB(1, -24), radius];
        Assert.True(ModelGltfQuaternionComponentErrors.TryEnclose(reference, B.Exact(amplitude), rawErrors,
            out var sourceErrors, out var destinationErrors));
        var rawSeen = false;
        var normalizedSeen = false;
        var common = new Quaternion(0, 0, 0, amplitude);
        for (var mask = 0; mask < 16; mask++)
        {
            var raw = Perturb(common, rawErrors, mask);
            var destination = new AffineTransform(Vector3.One, raw, Vector3.Zero).Rotation;
            rawSeen |= raw.Equals(destination);
            normalizedSeen |= !raw.Equals(destination);
            Check(NormalizeSource(raw), point, sourceErrors);
            Check(destination, point, destinationErrors);
        }

        Assert.Equal(expectRaw, rawSeen);
        Assert.Equal(expectNormalized, normalizedSeen);
    }

    /// <summary>Malformed data and norms outside the finite raw profile produce no partial optional evidence.</summary>
    [Fact]
    public void InvalidInputsLeaveBothOutputsEmpty()
    {
        B[] identity = [B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(1)];
        (B[] Reference, B Norm, double[] Errors)[] cases =
        [
            ([], B.Exact(1), [0, 0, 0, 0]),
            (identity, B.Exact(1), [0, 0, 0]),
            (identity, B.Exact(1), [-.001, 0, 0, 0]),
            (identity, B.Exact(1), [0, double.NaN, 0, 0]),
            (identity, B.Exact(1), [0, 0, double.PositiveInfinity, 0]),
            (identity, B.Exact(0), [0, 0, 0, 0]),
            (identity, B.Exact(double.PositiveInfinity), [0, 0, 0, 0]),
            (identity, B.Exact(1d / 64), [0, 0, 0, 0]),
            (identity, B.Exact(4), [.001, 0, 0, 0]),
            ([B.Exact(double.NaN), B.Exact(0), B.Exact(0), B.Exact(1)], B.Exact(1), [0, 0, 0, 0])
        ];
        foreach (var item in cases)
        {
            Assert.False(ModelGltfQuaternionComponentErrors.TryEnclose(item.Reference, item.Norm, item.Errors,
                out var source, out var destination));
            Assert.Empty(source);
            Assert.Empty(destination);
        }
    }

    /// <summary>Creates a stored quaternion at one corner of independently qualified component deviations.</summary>
    /// <param name="value">The common raw quaternion.</param>
    /// <param name="errors">Four exact power-of-two deviations.</param>
    /// <param name="mask">The positive or negative choice for each component.</param>
    /// <returns>The actual stored perturbed quaternion.</returns>
    private static Quaternion Perturb(Quaternion value, double[] errors, int mask)
    {
        return new Quaternion(
            value.X + (float)errors[0] * ((mask & 1) == 0 ? -1 : 1),
            value.Y + (float)errors[1] * ((mask & 2) == 0 ? -1 : 1),
            value.Z + (float)errors[2] * ((mask & 4) == 0 ? -1 : 1),
            value.W + (float)errors[3] * ((mask & 8) == 0 ? -1 : 1));
    }

    /// <summary>Computes a pointwise normalized reference in binary64 without normalizing either actual raw sample first.</summary>
    /// <param name="value">One stored common raw quaternion.</param>
    /// <returns>Four normalized XYZW components.</returns>
    private static double[] NormalizeReal(Quaternion value)
    {
        var length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y +
                               (double)value.Z * value.Z + (double)value.W * value.W);
        return [value.X / length, value.Y / length, value.Z / length, value.W / length];
    }

    /// <summary>Executes the source's binary64 normalization and four final Float32 stores.</summary>
    /// <param name="raw">One actually perturbed raw quaternion.</param>
    /// <returns>The stored source rotation.</returns>
    private static Quaternion NormalizeSource(Quaternion raw)
    {
        var normalized = NormalizeReal(raw);
        return new Quaternion((float)normalized[0], (float)normalized[1], (float)normalized[2], (float)normalized[3]);
    }

    /// <summary>Compares actual component displacement to each independently reported error.</summary>
    /// <param name="actual">The stored source or pinned destination rotation.</param>
    /// <param name="reference">The common pointwise normalized reference.</param>
    /// <param name="errors">Four component bounds.</param>
    private static void Check(Quaternion actual, double[] reference, double[] errors)
    {
        float[] values = [actual.X, actual.Y, actual.Z, actual.W];
        Assert.Equal(4, errors.Length);
        for (var lane = 0; lane < values.Length; lane++)
        {
            var distance = Math.Abs(values[lane] - reference[lane]);
            Assert.True(double.IsFinite(errors[lane]) && distance <= errors[lane],
                $"Quaternion component {lane}: actual displacement {distance:R} exceeds {errors[lane]:R}.");
        }
    }
}
