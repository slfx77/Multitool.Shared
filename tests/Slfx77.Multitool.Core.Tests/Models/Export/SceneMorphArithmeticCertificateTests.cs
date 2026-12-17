// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks correction envelopes against independent scalar binary32/FMA/flush executions.</summary>
public sealed class SceneMorphArithmeticCertificateTests
{
    private static readonly float[] Weights = [-2, .25f, -.3f, 1.5f, -1, .75f, -.5f, 2, -3];

    /// <summary>Actual nine-target reduction schedules, including their zero terms, stay inside the shared certificate.</summary>
    /// <param name="subnormal">Whether a base component requires independent DAZ/FTZ coverage.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StoredNormalEnclosesSignedFusedUnfusedAndFlushedExecution(bool subnormal)
    {
        var normal = subnormal ? new Vector3(float.Epsilon, 1, -float.Epsilon) : new Vector3(.36f, -.48f, .8f);
        var boxes = Weights.Select(value => B.FromBounds(value - .01f, value + .01f)).ToArray();
        var result =
            SceneMorphArithmeticCertificate.EncloseNineLaneNormal(normal, boxes, TestContext.Current.CancellationToken);
        for (var sample = 0; sample < 16; sample++)
        {
            var actualWeights = boxes.Select((box, lane) => (float)(((sample + lane) & 1) == 0 ? box.Low : box.High))
                .ToArray();
            for (var profile = 0; profile < 8; profile++)
            {
                var value = Apply(normal, actualWeights, (profile & 1) != 0, (profile & 2) != 0, (profile & 4) != 0);
                for (var axis = 0; axis < 3; axis++)
                {
                    Assert.InRange(value[axis], result[axis].Low, result[axis].High);
                }
            }
        }
    }

    /// <summary>Both conventional Lerp formulas and fused alternatives retain signed and subnormal weight values.</summary>
    /// <param name="a">First stored weight.</param>
    /// <param name="b">Last stored weight.</param>
    [Theory]
    [InlineData(-.7f, 1.8f)]
    [InlineData(-20f, -1f)]
    [InlineData(float.Epsilon, -float.Epsilon)]
    [InlineData(1e20f, -1e20f)]
    public void LinearWeightContainsIndependentDestinationExecutions(float a, float b)
    {
        var range = SceneMorphArithmeticCertificate.EncloseLinearWeight(a, b, 1, 3, 1.25f, 2.75f,
            TestContext.Current.CancellationToken);
        for (var step = 0; step <= 64; step++)
        {
            var time = 1.25f + 1.5f * step / 64;
            for (var profile = 0; profile < 4; profile++)
            {
                var flush = (profile & 1) != 0;
                var fused = (profile & 2) != 0;
                var amount = Store(Store(time - 1, flush) / 2, flush);
                var left = Store(a, flush);
                var right = Store(b, flush);
                var complement = Store(1 - amount, flush);
                var product = Store(complement * left, flush);
                var weighted =
                    Store(
                        fused ? MathF.FusedMultiplyAdd(amount, right, product) : product + Store(amount * right, flush),
                        flush);
                var difference = Store(right - left, flush);
                var additive =
                    Store(
                        fused
                            ? MathF.FusedMultiplyAdd(difference, amount, left)
                            : left + Store(difference * amount, flush), flush);
                Assert.InRange(weighted, range.Low, range.High);
                Assert.InRange(additive, range.Low, range.High);
            }
        }
    }

    /// <summary>A singleton midpoint remains a useful narrow bound rather than the whole key-value hull.</summary>
    [Fact]
    public void MidpointImageRemainsNarrow()
    {
        var range = SceneMorphArithmeticCertificate.EncloseLinearWeight(2, 6, 1, 3, 2, 2,
            TestContext.Current.CancellationToken);
        Assert.InRange(4d, range.Low, range.High);
        Assert.InRange(range.High - range.Low, 0, .00001);
    }

    /// <summary>Invalid domains, overflow and cancellation cannot return a plausible partial direction image.</summary>
    [Fact]
    public void InvalidInputsAndUnprovedFiniteArithmeticAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var boxes = Enumerable.Repeat(B.Exact(0), 9).ToArray();
        Assert.Throws<ArgumentException>(() =>
            SceneMorphArithmeticCertificate.EncloseNineLaneNormal(Vector3.One, [], token));
        boxes[4] = B.Exact(double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneMorphArithmeticCertificate.EncloseNineLaneNormal(Vector3.One, boxes, token));
        boxes[4] = B.Exact(2);
        Assert.Throws<NotSupportedException>(() =>
            SceneMorphArithmeticCertificate.EncloseNineLaneNormal(new Vector3(1, float.MaxValue, 1), boxes, token));
        Assert.Throws<NotSupportedException>(() => SceneMorphArithmeticCertificate.EncloseLinearWeight(0, 1, 0,
            MathF.ScaleB(1, -127), 0, MathF.ScaleB(1, -127), token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneMorphArithmeticCertificate.EncloseLinearWeight(0, 1, 2, 1, 1, 2, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneMorphArithmeticCertificate.EncloseNineLaneNormal(Vector3.One, boxes, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneMorphArithmeticCertificate.EncloseLinearWeight(0, 1, 0, 1, 0, 1, cancellation.Token));
    }

    /// <summary>Executes all nine stored target contributions with independently selected scalar rounding policies.</summary>
    /// <param name="normal">Stored base normal.</param>
    /// <param name="weights">Stored signed weights.</param>
    /// <param name="fused">Uses fused multiply-add when true.</param>
    /// <param name="flush">Flushes subnormal inputs/results.</param>
    /// <param name="reverse">Visits targets in reverse order.</param>
    /// <returns>The actual scalar destination result.</returns>
    private static Vector3 Apply(Vector3 normal, float[] weights, bool fused, bool flush, bool reverse)
    {
        var result = normal;
        for (var step = 0; step < 9; step++)
        {
            var target = reverse ? 8 - step : step;
            for (var axis = 0; axis < 3; axis++)
            {
                var delta = Store(target % 3 == axis ? normal[target / 3] : 0, flush);
                var weight = Store(weights[target], flush);
                var before = Store(result[axis], flush);
                result[axis] =
                    Store(fused ? MathF.FusedMultiplyAdd(delta, weight, before) : before + Store(delta * weight, flush),
                        flush);
            }
        }

        return result;
    }

    /// <summary>Models an explicit native Float32 store with optional FTZ/DAZ for independent test executions.</summary>
    /// <param name="value">The rounded scalar value.</param>
    /// <param name="flush">Whether subnormal values become zero.</param>
    /// <returns>The profile's actual stored scalar.</returns>
    private static float Store(float value, bool flush)
    {
        return flush && float.IsSubnormal(value) ? 0 : value;
    }
}
