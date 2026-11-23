// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks original numeric curve outputs, row partitioning and atomic failure before publication.</summary>
public sealed class SceneGranny2NumericSamplerTests
{
    private static readonly float[] UnchangedOutput = [8, 9, 10, 11];

    /// <summary>Reads bounded synthetic source/control bit patterns and independently captured native outputs.</summary>
    /// <returns>One source and expected result per native sample, including the exact precision and source time.</returns>
    public static IEnumerable<object[]> NativeSamples()
    {
        using var stream = typeof(SceneGranny2NumericSamplerTests).Assembly.GetManifestResourceStream(
                               "Slfx77.Multitool.Core.Tests.Models.SceneGranny2NumericSamples.json")
                           ?? throw new InvalidOperationException("The native numeric fixture resource is missing.");
        using var document = JsonDocument.Parse(stream);
        foreach (var fixture in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            var name = fixture.GetProperty("name").GetString()!;
            var precision = Enum.Parse<SceneGranny2Precision>(fixture.GetProperty("precision").GetString()!);
            var width = fixture.GetProperty("dimensions").GetInt32();
            var degree = fixture.GetProperty("degree").GetInt32();
            var knots = ReadBits(fixture.GetProperty("knots"));
            var controls = ReadBits(fixture.GetProperty("controls"));
            foreach (var sample in fixture.GetProperty("samples").EnumerateArray())
            {
                yield return
                [
                    name, precision, width, degree, knots, controls,
                    sample.GetProperty("time").GetInt32(), ReadBits(sample.GetProperty("expected"))
                ];
            }
        }
    }

    /// <summary>
    ///     Original raw width-three and width-nine samples retain every output bit when scale rows share their source
    ///     domain.
    /// </summary>
    /// <param name="name">The descriptive native fixture identity.</param>
    /// <param name="precision">The captured source arithmetic precision.</param>
    /// <param name="width">Three position lanes or nine complete scale/shear lanes.</param>
    /// <param name="degree">The original polynomial degree.</param>
    /// <param name="knots">Original Float32 knot bits.</param>
    /// <param name="controls">Original control-major Float32 component bits.</param>
    /// <param name="time">The exact source time bits.</param>
    /// <param name="expected">Independently captured output bits, in original lane order.</param>
    [Theory]
    [MemberData(nameof(NativeSamples))]
    public void OriginalNumericSamplesMatchNativeBits(string name, SceneGranny2Precision precision, int width,
        int degree, int[] knots, int[] controls, int time, int[] expected)
    {
        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.True(width is 3 or 9);
        var times = Array.ConvertAll(knots, BitConverter.Int32BitsToSingle);
        var actual = new int[width];
        for (var row = 0; row < width / 3; row++)
        {
            var rowControls = new float[times.Length * 3];
            for (var control = 0; control < times.Length; control++)
            {
                for (var lane = 0; lane < 3; lane++)
                {
                    rowControls[control * 3 + lane] =
                        BitConverter.Int32BitsToSingle(controls[control * width + row * 3 + lane]);
                }
            }

            var duration = degree == 2 && times.Length > 1 ? times[^1] : 0;
            var curve = new SceneGrannyCurve(degree, 3, times, rowControls, duration);
            var result = new float[] { 99, 99, 99, 101 };
            SceneGranny2NumericSampler.Sample(curve, BitConverter.Int32BitsToSingle(time), precision, result,
                TestContext.Current.CancellationToken);
            Assert.Equal(101f, result[3]);
            for (var lane = 0; lane < 3; lane++)
            {
                actual[row * 3 + lane] = BitConverter.SingleToInt32Bits(result[lane]);
            }
        }

        Assert.Equal(expected, actual);
    }

    /// <summary>An invalid denominator does not replace caller-owned output with partial or held values.</summary>
    [Fact]
    public void InvalidDivisorPreservesDestination()
    {
        var curve = new SceneGrannyCurve(1, 3, [0, 0], [1, 2, 3, 4, 5, 6]);
        var result = new float[] { 8, 9, 10, 11 };
        Assert.Throws<ArithmeticException>(() => SceneGranny2NumericSampler.Sample(curve, 0,
            SceneGranny2Precision.Pc53, result, TestContext.Current.CancellationToken));
        Assert.Equal(UnchangedOutput, result);
    }

    /// <summary>Domain, size and cancellation failures are observed before modifying the destination.</summary>
    [Fact]
    public void InvalidInputsAndCancellationPreserveDestination()
    {
        var curve = new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 4, 5, 6]);
        var result = new float[] { 8, 9, 10, 11 };
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => SceneGranny2NumericSampler.Sample(null!, 0,
            SceneGranny2Precision.Pc53, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2NumericSampler.Sample(curve, -1,
            SceneGranny2Precision.Pc53, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2NumericSampler.Sample(curve, float.NaN,
            SceneGranny2Precision.Pc53, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2NumericSampler.Sample(curve, 0,
            (SceneGranny2Precision)(-1), result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2NumericSampler.Sample(curve, 0,
            SceneGranny2Precision.Pc53, result.AsSpan(0, 2), token));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2NumericSampler.Sample(curve, .5f,
            SceneGranny2Precision.Pc53, result, new CancellationToken(true)));
        Assert.Equal(UnchangedOutput, result);
    }

    /// <summary>Copies exact signed integer lane encodings from the bounded embedded fixture.</summary>
    /// <param name="array">A JSON array of Float32 bit patterns.</param>
    /// <returns>The retained scalar bit patterns in source order.</returns>
    private static int[] ReadBits(JsonElement array)
    {
        var values = new int[array.GetArrayLength()];
        var index = 0;
        foreach (var value in array.EnumerateArray())
        {
            values[index++] = value.GetInt32();
        }

        return values;
    }
}
