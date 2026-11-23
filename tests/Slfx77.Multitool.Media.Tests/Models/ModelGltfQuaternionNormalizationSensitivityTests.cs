// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks cancellation inside normalization without equating independently evaluated consumers.</summary>
public sealed class ModelGltfQuaternionNormalizationSensitivityTests
{
    /// <summary>Radial perturbations change the skipped target but scarcely affect the normalized source.</summary>
    /// <param name="axis">The nonzero quaternion component.</param>
    /// <param name="sign">The authored positive or negative direction.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    [InlineData(0, -1)]
    [InlineData(1, -1)]
    [InlineData(2, -1)]
    [InlineData(3, -1)]
    public void RadialErrorsRetainDifferentSourceAndTargetBehavior(int axis, int sign)
    {
        const double radius = 1d / 4096;
        B[] reference = [B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(0)];
        reference[axis] = B.Exact(sign);
        var errors = new double[4];
        errors[axis] = radius;
        Assert.True(ModelGltfQuaternionComponentErrors.TryEnclose(reference, B.Exact(1), errors,
            out var source, out var target));
        Assert.InRange(source[axis], 0, radius / 100);
        Assert.True(target[axis] >= radius);
        for (var sample = -4; sample <= 4; sample++)
        {
            var lanes = new float[4];
            lanes[axis] = sign + (float)(radius * sample / 4);
            var raw = new Quaternion(lanes[0], lanes[1], lanes[2], lanes[3]);
            var normalized = NormalizeSource(raw);
            var sanitized = new AffineTransform(Vector3.One, raw, Vector3.Zero).Rotation;
            Assert.Equal(raw, sanitized);
            Check(normalized, reference, source);
            Check(sanitized, reference, target);
        }
    }

    /// <summary>A moving direction and independent perturbations remain enclosed across every target normalization branch.</summary>
    /// <param name="amplitude">The raw common W component near or away from the target sanitation threshold.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(1.00768f)]
    [InlineData(1.00769f)]
    [InlineData(1.00770f)]
    public void MovingDirectionContainsIndependentNormalizedSamples(float amplitude)
    {
        var common = Enumerable.Range(-4, 9)
            .Select(index => new Quaternion(index / 1024f, -index / 2048f, 1f / 4096, amplitude))
            .ToArray();
        var norms = common.Select(value => SceneQuaternionGeometry.Norm(Components(value))).ToArray();
        var points = common.Select((value, index) => Components(value).Select(lane => lane / norms[index]).ToArray())
            .ToArray();
        var reference = Enumerable.Range(0, 4)
            .Select(lane => B.FromBounds(points.Min(point => point[lane].Low), points.Max(point => point[lane].High)))
            .ToArray();
        var norm = B.FromBounds(norms.Min(value => value.Low), norms.Max(value => value.High));
        double[] errors = [1d / 65536, 1d / 262144, 1d / 1048576, 1d / 262144];
        Assert.True(ModelGltfQuaternionComponentErrors.TryEnclose(reference, norm, errors,
            out var source, out var target));
        for (var index = 0; index < common.Length; index++)
        {
            for (var mask = 0; mask < 16; mask++)
            {
                // Distinct corners ensure a proof cannot assume matching errors in the two consumers.
                var sourceRaw = Perturb(common[index], errors, mask);
                var targetRaw = Perturb(common[index], errors, 15 - mask);
                Check(NormalizeSource(sourceRaw), points[index], source);
                Check(new AffineTransform(Vector3.One, targetRaw, Vector3.Zero).Rotation, points[index], target);
            }
        }
    }

    /// <summary>Executes source binary64 normalization followed by the actual four Float32 stores.</summary>
    /// <param name="value">The independently perturbed stored quaternion.</param>
    /// <returns>The source's normalized stored result.</returns>
    private static Quaternion NormalizeSource(Quaternion value)
    {
        var length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y +
                               (double)value.Z * value.Z + (double)value.W * value.W);
        return new Quaternion((float)(value.X / length), (float)(value.Y / length),
            (float)(value.Z / length), (float)(value.W / length));
    }

    /// <summary>Applies exactly representable independent signed perturbations to the small dyadic fixture components.</summary>
    /// <param name="value">The stored common quaternion.</param>
    /// <param name="errors">Four exact dyadic deviations.</param>
    /// <param name="mask">The sign choice for each deviation.</param>
    /// <returns>The independent raw sample.</returns>
    private static Quaternion Perturb(Quaternion value, double[] errors, int mask)
    {
        return new Quaternion(
            value.X + (float)errors[0] * ((mask & 1) == 0 ? -1 : 1),
            value.Y + (float)errors[1] * ((mask & 2) == 0 ? -1 : 1),
            value.Z + (float)errors[2] * ((mask & 4) == 0 ? -1 : 1),
            value.W + (float)errors[3] * ((mask & 8) == 0 ? -1 : 1));
    }

    /// <summary>Preserves each original stored component as an exact real singleton.</summary>
    /// <param name="value">The stored quaternion.</param>
    /// <returns>The XYZW singleton intervals.</returns>
    private static B[] Components(Quaternion value)
    {
        return [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];
    }

    /// <summary>Checks actual samples against the pointwise reference, not the wider moving-direction box.</summary>
    /// <param name="actual">The independently evaluated consumer result.</param>
    /// <param name="reference">The exact-real reference enclosure for this sample.</param>
    /// <param name="errors">The proved per-lane displacement allowances.</param>
    private static void Check(Quaternion actual, B[] reference, double[] errors)
    {
        float[] lanes = [actual.X, actual.Y, actual.Z, actual.W];
        for (var lane = 0; lane < 4; lane++)
        {
            var allowed = reference[lane] + B.Around(0, errors[lane]);
            Assert.InRange(lanes[lane], allowed.Low, allowed.High);
        }
    }
}
