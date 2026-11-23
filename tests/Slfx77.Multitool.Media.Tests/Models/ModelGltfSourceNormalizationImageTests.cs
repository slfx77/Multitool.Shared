// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks dependency-aware source normalization against independently executed stored-input cases.</summary>
public sealed class ModelGltfSourceNormalizationImageTests
{
    /// <summary>Signed extrema retain corner and interior executions, including a component crossing zero.</summary>
    /// <param name="negate">Reflects the entire box to exercise both signs of the extrema selection.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BroadSignedBoxesRetainCornersAndInteriorValues(bool negate)
    {
        B[] raw = [B.FromBounds(.5, .75), B.FromBounds(-.5, -.25), B.FromBounds(-.125, .125), B.FromBounds(.5, 1)];
        if (negate)
        {
            for (var lane = 0; lane < raw.Length; lane++)
            {
                raw[lane] = B.FromBounds(-raw[lane].High, -raw[lane].Low);
            }
        }

        Assert.True(ModelGltfSourceNormalizationImages.TryEnclose(raw, out var images));
        var original = IndependentBox(raw);
        Assert.Contains(Enumerable.Range(0, 4), lane =>
            images[lane].High - images[lane].Low < original[lane].High - original[lane].Low);
        for (var sample = 0; sample < 81; sample++)
        {
            var code = sample;
            var values = new float[4];
            for (var lane = 0; lane < values.Length; lane++)
            {
                var fraction = code % 3;
                code /= 3;
                values[lane] = (float)(raw[lane].Low + (raw[lane].High - raw[lane].Low) * fraction / 2);
            }

            Check(values, images);
        }
    }

    /// <summary>Exactly zero lanes and binary64-safe extreme Float32 norm magnitudes remain covered.</summary>
    /// <param name="magnitude">An ordinary, minimum-subnormal or maximum-finite stored input magnitude.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(float.Epsilon)]
    [InlineData(float.MaxValue)]
    public void AxesAndExtremeStoredInputsRemainEnclosed(float magnitude)
    {
        ReadOnlySpan<float> signs = [-1, 1];
        foreach (var sign in signs)
        {
            var value = sign * magnitude;
            B[] axis = [B.Exact(value), B.Exact(0), B.Exact(0), B.Exact(0)];
            Assert.True(ModelGltfSourceNormalizationImages.TryEnclose(axis, out var images));
            Assert.Equal(sign, images[0].Low);
            Assert.Equal(sign, images[0].High);
            for (var lane = 1; lane < 4; lane++)
            {
                Assert.Equal(0, images[lane].Low);
                Assert.Equal(0, images[lane].High);
            }

            float[] diagonal = [value, -value, value, -value];
            var raw = diagonal.Select(static component => B.Exact(component)).ToArray();
            Assert.True(ModelGltfSourceNormalizationImages.TryEnclose(raw, out images));
            Check(diagonal, images);
        }
    }

    /// <summary>Every Float32 lattice point in a small changing box includes its actual final rounding result.</summary>
    /// <param name="negative">Reflects selected components while retaining a zero-crossing lane.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdjacentStoredInputsRetainEveryNormalizationResult(bool negative)
    {
        float[] centers = [.6f, .8f, .00769f, 0];
        if (negative)
        {
            centers[0] = -centers[0];
            centers[2] = -centers[2];
        }

        var raw = centers.Select(static value => B.FromBounds(Advance(value, -2), Advance(value, 2))).ToArray();
        Assert.True(ModelGltfSourceNormalizationImages.TryEnclose(raw, out var images));
        for (var sample = 0; sample < 625; sample++)
        {
            var code = sample;
            var values = new float[4];
            for (var lane = 0; lane < values.Length; lane++)
            {
                values[lane] = Advance(centers[lane], code % 5 - 2);
                code /= 5;
            }

            Check(values, images);
        }
    }

    /// <summary>Unsupported input premises publish no optional candidate, including boxes containing the zero quaternion.</summary>
    [Fact]
    public void UnsupportedBoxesKeepOptionalEvidenceUnavailable()
    {
        B[][] boxes =
        [
            [],
            [B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(0)],
            [B.FromBounds(-1, 1), B.FromBounds(-1, 1), B.Exact(0), B.Exact(0)],
            [B.Exact(.1d), B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(double.PositiveInfinity), B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(double.NaN), B.Exact(1), B.Exact(0), B.Exact(0)]
        ];
        foreach (var raw in boxes)
        {
            Assert.False(ModelGltfSourceNormalizationImages.TryEnclose(raw, out var images));
            Assert.Empty(images);
        }

        Assert.False(ModelGltfHierarchyRotationImages.TryEnclose((0, 1), (.25f, .5f),
            default, default, out var source, out var destination));
        Assert.Empty(source);
        Assert.Empty(destination);
    }

    /// <summary>Actual ordinary sampling remains enclosed after source refinement with destination normalization retained.</summary>
    [Fact]
    public void OrdinaryWeightedSamplingRetainsBothRuntimePolicies()
    {
        var first = new Quaternion(.6f, .8f, .0001f, 0);
        var last = new Quaternion(.60001f, .79999f, .0002f, 0);
        Assert.True(ModelGltfHierarchyRotationImages.TryEnclose((0, 1), (.25f, .75f), first, last,
            out var source, out var destination));
        for (var sample = 0; sample <= 16; sample++)
        {
            var amount = .25f + sample / 32f;
            var raw = Quaternion.Slerp(first, last, amount);
            float[] values = [raw.X, raw.Y, raw.Z, raw.W];
            Check(values, source);
            // These approximately unit raw samples skip the independently retained destination sanitation.
            for (var lane = 0; lane < values.Length; lane++)
            {
                Assert.InRange(values[lane], destination[lane].Low, destination[lane].High);
            }
        }
    }

    /// <summary>Executes the source's ordered binary64 norm and four actual Float32 stores independently of the image proof.</summary>
    /// <param name="raw">One actual stored XYZW quaternion.</param>
    /// <param name="images">Four complete image bounds.</param>
    private static void Check(float[] raw, B[] images)
    {
        var length = Math.Sqrt((double)raw[0] * raw[0] + (double)raw[1] * raw[1] +
                               (double)raw[2] * raw[2] + (double)raw[3] * raw[3]);
        Assert.True(double.IsFinite(length) && length > 0);
        for (var lane = 0; lane < raw.Length; lane++)
        {
            Assert.InRange((float)(raw[lane] / length), images[lane].Low, images[lane].High);
        }
    }

    /// <summary>Retains the original numerator-independent denominator box for a strict-width regression comparison.</summary>
    /// <param name="raw">Four nonzero-norm component boxes.</param>
    /// <returns>The original stored interval expression.</returns>
    private static B[] IndependentBox(B[] raw)
    {
        var length = (raw[0].Square() + raw[1].Square() + raw[2].Square() + raw[3].Square()).Sqrt();
        return raw.Select(component => ModelGltfHeldQuaternionImages.Store(component / length)).ToArray();
    }

    /// <summary>Moves through a bounded Float32 lattice without assuming constant real spacing.</summary>
    /// <param name="value">Starting stored value.</param>
    /// <param name="count">Signed number of adjacent values.</param>
    /// <returns>The selected representable value.</returns>
    private static float Advance(float value, int count)
    {
        for (var step = 0; step < Math.Abs(count); step++)
        {
            value = count < 0 ? MathF.BitDecrement(value) : MathF.BitIncrement(value);
        }

        return value;
    }
}
