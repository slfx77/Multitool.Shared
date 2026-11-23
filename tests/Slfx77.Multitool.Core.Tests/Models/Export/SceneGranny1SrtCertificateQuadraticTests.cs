// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks coefficient correlation against independent real polynomial values and unchanged source execution.</summary>
public sealed class SceneGranny1SrtCertificateQuadraticTests
{
    /// <summary>Common offsets do not multiply coefficient uncertainty by unrelated control magnitudes.</summary>
    /// <param name="first">The earlier control, including signed values.</param>
    /// <param name="middle">The preceding control.</param>
    /// <param name="last">The selected control.</param>
    [Theory]
    [InlineData(1024, 1024.125, 1024.25)]
    [InlineData(-1024, -1024.125, -1024.25)]
    [InlineData(1024, 1024, 1024)]
    public void CorrelatedCoefficientErrorsPreserveReferenceAndOriginalSchedule(double first, double middle,
        double last)
    {
        var mix = new Node(Node.Enclose(.2, .8), Bound.Exact(2), Bound.Exact(-2), 1e-4);
        var current = new Node(Node.Enclose(.05, .5), Bound.Exact(1), Bound.Exact(1), 2e-4);
        var original = Store(Add(Add(Multiply(Subtract(Node.Constant(1), mix), Node.Constant(first)),
            Multiply(Subtract(mix, current), Node.Constant(middle))), Multiply(current, Node.Constant(last))));
        var proof = SceneGranny1SrtCertificateQuadratic.Refine(mix, current, first, middle, last, original);
        Assert.Equal(original.Value, proof.Value);
        Assert.Equal(original.First, proof.First);
        Assert.Equal(original.Second, proof.Second);
        Assert.True(proof.Error < original.Error / 16);
        for (var index = 0; index <= 32; index++)
        {
            var parameter = index / 32d;
            var idealMix = .2 + .6 * parameter;
            var idealCurrent = .05 + .45 * parameter;
            var expected = first + idealMix * (middle - first) + idealCurrent * (last - middle);
            for (var sign = -1; sign <= 1; sign += 2)
            {
                var actualMix = idealMix + sign * mix.Error;
                var actualCurrent = idealCurrent - sign * current.Error;
                var actual = (float)((1 - actualMix) * first + (actualMix - actualCurrent) * middle +
                                     actualCurrent * last);
                Assert.InRange(Math.Abs(actual - expected), 0, proof.Error);
            }
        }
    }

    /// <summary>The native padded prefix retains every control while its independent ideal quadratic stays enclosed.</summary>
    [Fact]
    public void PaddedPrefixEnclosesRealPolynomialWithAllIntermediateStores()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, 1, 2];
        float[] controls = [2048, -2048, .75f, 2048.25f, -2048.125f, -.875f, 2049, -2049, .5f];
        var source = new SceneGrannyCurve(2, 3, times, controls, 2);
        const float start = .125f, stop = .875f;
        Span<Node> proof = stackalloc Node[3];
        SceneGranny1SrtCertificateCurve.Enclose(source, start, stop,
            SceneGranny1SrtCertificateTime.Enclose(start, stop), proof);
        Span<float> actual = stackalloc float[3];
        for (var index = 0; index <= 97; index++)
        {
            var seconds = start + ((double)stop - start) * index / 97;
            SceneGranny1CurveSampler.Sample(source, seconds, actual, token);
            // Earlier and preceding prefix controls are the same; only the selected coefficient t*t/2 remains.
            var coefficient = seconds * seconds / 2;
            for (var lane = 0; lane < actual.Length; lane++)
            {
                var expected = controls[lane] + coefficient * (controls[3 + lane] - (double)controls[lane]);
                Assert.InRange(Math.Abs(actual[lane] - expected), 0, proof[lane].Error);
                Assert.InRange(actual[lane], proof[lane].LowInclusive, proof[lane].HighInclusive);
            }
        }

        Assert.Equal(times, source.Times);
        Assert.Equal(controls, source.ControlPoints);
    }
}
