// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete PC24 sampler images against retained hand-rotation data and original admission boundaries.</summary>
public sealed class SceneGranny2SamplerImageTests
{
    /// <summary>The original quadratic hand curve narrows W while enclosing independently sampled source times.</summary>
    [Fact]
    public void DefinedHandCurveRetainsSamplesAndStrictlyNarrowsW()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = HandCurve();
        var times = curve.Times.ToArray();
        var controls = curve.ControlPoints.ToArray();
        const float start = 3.1044087E-11f;
        const float stop = 3.7252906E-11f;
        Bound[] legacy = [default, default, default, default, Bound.Exact(73)];
        var defined = legacy.ToArray();

        SceneGranny2CurveBounds.EncloseQuaternion(curve, start, stop, SceneGranny2Precision.Pc24, legacy, token);
        SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, start, stop, SceneGranny2Precision.Pc24, defined,
            token);

        Assert.Equal(0.3409635126590729, defined[3].Low);
        Assert.Equal(defined[3].Low, defined[3].High);
        Assert.True(defined[3].Low > legacy[3].Low);
        Assert.True(defined[3].High < legacy[3].High);
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.InRange(defined[lane].Low, legacy[lane].Low, legacy[lane].High);
            Assert.InRange(defined[lane].High, legacy[lane].Low, legacy[lane].High);
        }

        for (var sample = 0; sample <= 128; sample++)
        {
            var seconds = (float)(start + ((double)stop - start) * sample / 128);
            AssertContained(SceneGranny2QuaternionSampler.Sample(curve, seconds, SceneGranny2Precision.Pc24, token),
                defined);
        }

        Assert.Equal(Bound.Exact(73), defined[4]);
        Assert.Equal(Bound.Exact(73), legacy[4]);
        Assert.Equal(times, curve.Times);
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>
    ///     All four independently enumerated register tuples survive contraction with their captured W bits and proved
    ///     grids.
    /// </summary>
    [Fact]
    public void CompleteHandRegisterImageContainsEveryNativeTuple()
    {
        var blended = HandRegisters();
        var inputBefore = blended.ToArray();
        var original = HandOriginal();
        var before = original.ToArray();

        SceneGranny2SamplerImages.TryContract(blended, SceneGranny2Precision.Pc24, original,
            TestContext.Current.CancellationToken);

        var bounds = original.Select(lane => lane.Range).ToArray();
        var distinct = new HashSet<Quaternion>();
        foreach (var y in new[] { 0.09607294946908951, 0.0960729569196701 })
        {
            foreach (var w in new[] { 0.3409635126590729, 0.34096354246139526 })
            {
                double[] point = [0.9346492886543274, y, 0.030734598636627197, w];
                var actual = SceneGranny2QuaternionSampler.Normalize(point, new SceneGrannyCurveArithmetic(true));
                AssertContained(actual, bounds);
                Assert.Equal(0x3eae92c5, BitConverter.SingleToInt32Bits(actual.W));
                distinct.Add(actual);
            }
        }

        Assert.Equal(4, distinct.Count);
        Assert.Equal(0.3409635126590729, original[3].Low);
        Assert.Equal(original[3].Low, original[3].High);
        Assert.True(original[3].Low > before[3].Low);
        Assert.True(original[3].High < before[3].High);
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.InRange(original[lane].Low, before[lane].Low, before[lane].High);
            Assert.InRange(original[lane].High, before[lane].Low, before[lane].High);
            Assert.Equal(before[lane].QuantumExponent, original[lane].QuantumExponent);
        }

        Assert.Equal(inputBefore, blended);
    }

    /// <summary>The original root's non-stored W hull admits all 140 signed-zero/register tuples without adding a store.</summary>
    /// <param name="negativeW">Also checks inward restriction on the negative normal half-line.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FractionalNormalWEndpointsRetainTheCompleteOriginalRootImage(bool negativeW)
    {
        var token = TestContext.Current.CancellationToken;
        const double first = 0.7343582548239592;
        const double last = 0.7343586049935457;
        Domain[] blended =
        [
            Domain.Exact(0), Domain.Exact(0),
            Domain.StoredRange(-0.6787620782852173f, -0.6787617206573486f),
            new Domain(negativeW ? Bound.FromBounds(-last, -first) : Bound.FromBounds(first, last), -24)
        ];
        var inputBefore = blended.ToArray();
        var original = IndependentSamplerImage(blended);
        var before = original.ToArray();
        var raw = blended.Select(lane => lane.Range).ToArray();
        Assert.False(SceneStoredQuaternionDomain.TryCreate(raw, new uint[4], new int[4], out _));
        Assert.True(SceneHierarchyFloatImages.TryStoredRange(raw[3], out var firstW, out var lastW));
        Assert.True(firstW > raw[3].Low);
        Assert.True(lastW < raw[3].High);
        raw[3] = Bound.FromBounds(firstW, lastW);
        Assert.True(SceneStoredQuaternionDomain.TryCreate(raw, new uint[4], new int[4], out var tuples));
        Assert.Equal(140, tuples);
        Assert.Equal(256, SceneStoredQuaternionDomain.MaximumTuples);

        // Independently visit the complete known 2*2*7*5 domain. Both signed zeros belong to
        // the existing preflight; no actual clock is sampled and no arbitrary tuple is omitted.
        var zValues = StoredValues(-0.6787620782852173f, 7);
        var wValues = StoredValues(0.7343583106994629f, 5);
        var image = new Bound[4];
        var ordinal = 0;
        foreach (var x in new[] { -0d, 0d })
        foreach (var y in new[] { -0d, 0d })
        foreach (var z in zValues)
        foreach (var w in wValues)
        {
            token.ThrowIfCancellationRequested();
            var actual = SceneGranny2QuaternionSampler.Normalize([x, y, z, negativeW ? -w : w],
                new SceneGrannyCurveArithmetic(true));
            float[] lanes = [actual.X, actual.Y, actual.Z, actual.W];
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                image[lane] = ordinal == 0
                    ? Bound.Exact(lanes[lane])
                    : Bound.FromBounds(
                        Math.Min(image[lane].Low, lanes[lane]), Math.Max(image[lane].High, lanes[lane]));
            }

            ordinal++;
        }

        Assert.Equal(tuples, ordinal);

        SceneGranny2SamplerImages.TryContract(blended, SceneGranny2Precision.Pc24, original, token);

        for (var lane = 0; lane < 4; lane++)
        {
            Assert.Equal(image[lane].Low, original[lane].Low);
            Assert.Equal(image[lane].High, original[lane].High);
        }

        Assert.True(original[2].High - original[2].Low < before[2].High - before[2].Low);
        AssertIntersectionAndStoredEndpoints(before, original);
        Assert.Equal(inputBefore, blended);
    }

    /// <summary>Unsupported retained-register domains preserve every prior lane.</summary>
    /// <param name="reason">The source-domain prerequisite intentionally outside the optional image contract.</param>
    [Theory]
    [InlineData("pc53")]
    [InlineData("subnormal-w")]
    [InlineData("wide-exponent-w")]
    [InlineData("cross-zero-w")]
    public void UnsupportedImagePreservesOriginal(string reason)
    {
        var blended = HandRegisters();
        var precision = SceneGranny2Precision.Pc24;
        switch (reason)
        {
            case "pc53":
                precision = SceneGranny2Precision.Pc53;
                break;
            case "subnormal-w":
                blended[3] = Domain.Exact(float.Epsilon);
                break;
            case "wide-exponent-w":
                blended[3] = Domain.Exact((double)float.MaxValue * 2);
                break;
            case "cross-zero-w":
                blended[3] = Domain.StoredRange(-float.Epsilon, float.Epsilon);
                break;
        }

        var original = BroadOriginal();
        var before = original.ToArray();
        var inputBefore = blended.ToArray();

        SceneGranny2SamplerImages.TryContract(blended, precision, original, TestContext.Current.CancellationToken);

        Assert.Equal(before, original);
        Assert.Equal(inputBefore, blended);
    }

    /// <summary>Exact zero W remains eligible without losing the prior signed-zero endpoints during intersection.</summary>
    [Fact]
    public void ExactZeroWIsAdmittedAndPreservesTiedEndpointSigns()
    {
        Domain[] blended = [Domain.Exact(.5), Domain.Exact(.25), Domain.Exact(.125), Domain.Exact(0)];
        var original = BroadOriginal();
        original[3] = new Domain(Bound.FromBounds(-0d, 0d), -149);

        SceneGranny2SamplerImages.TryContract(blended, SceneGranny2Precision.Pc24, original,
            TestContext.Current.CancellationToken);

        Assert.Equal(Bound.Exact(.66796875), original[0].Range);
        Assert.Equal(Bound.Exact(.333984375), original[1].Range);
        Assert.Equal(Bound.Exact(.1669921875), original[2].Range);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(original[3].Low));
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(original[3].High));
        Assert.Equal(-149, original[3].QuantumExponent);
    }

    /// <summary>A disjoint last-lane intersection cannot publish already computed contractions of earlier lanes.</summary>
    [Fact]
    public void EmptyIntersectionLeavesAllLanesUnchanged()
    {
        var original = BroadOriginal();
        original[3] = Domain.Exact(17);
        var before = original.ToArray();

        SceneGranny2SamplerImages.TryContract(HandRegisters(), SceneGranny2Precision.Pc24, original,
            TestContext.Current.CancellationToken);

        Assert.Equal(before, original);
    }

    /// <summary>Cancellation preserves both optional-image output and the public curve destination.</summary>
    [Fact]
    public void CanceledImageAndCurveLeaveDestinationsUnchanged()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var original = HandOriginal();
        var before = original.ToArray();
        Bound[] destination = [Bound.Exact(71), Bound.Exact(72), Bound.Exact(73), Bound.Exact(74)];
        var destinationBefore = destination.ToArray();

        Assert.Throws<OperationCanceledException>(() => SceneGranny2SamplerImages.TryContract(HandRegisters(),
            SceneGranny2Precision.Pc24, original, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2CurveBounds.EncloseQuaternionDefined(HandCurve(),
            3.1044087E-11f, 3.7252906E-11f, SceneGranny2Precision.Pc24, destination, cancellation.Token));

        Assert.Equal(before, original);
        Assert.Equal(destinationBefore, destination);
    }

    /// <summary>Optional normalization contraction cannot bypass a failure in the original defined source graph.</summary>
    [Fact]
    public void UnsafeOriginalNormalizationStillRejectsAtomically()
    {
        var token = TestContext.Current.CancellationToken;
        var duration = MathF.ScaleB(1, 73);
        var curve = new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
        Bound[] destination = [Bound.Exact(71), Bound.Exact(72), Bound.Exact(73), Bound.Exact(74)];
        var before = destination.ToArray();

        Assert.Throws<ArithmeticException>(() => SceneGranny2QuaternionSampler.Sample(curve, float.Epsilon,
            SceneGranny2Precision.Pc24, token));
        var error = Record.Exception(() => SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, 0,
            MathF.ScaleB(1, -100), SceneGranny2Precision.Pc24, destination, token));

        Assert.NotNull(error);
        Assert.True(error is NotSupportedException or ArithmeticException, error.ToString());
        Assert.Equal(before, destination);
    }

    /// <summary>A fixed-size polynomial proof contracts a domain beyond the unchanged tuple cap and retains every output.</summary>
    [Fact]
    public void PolynomialImageBeyondTupleCapContainsAll289NativeOutputs()
    {
        var zValues = StoredValues(-.6787619f, 17);
        var wValues = StoredValues(.73435843f, 17);
        Domain[] blended =
        [
            Domain.Exact(0), Domain.Exact(0),
            Domain.StoredRange(zValues[0], zValues[^1]), Domain.StoredRange(wValues[0], wValues[^1])
        ];
        var inputBefore = blended.ToArray();
        var original = IndependentSamplerImage(blended);
        var before = original.ToArray();
        Assert.Equal(256, SceneStoredQuaternionDomain.MaximumTuples);
        Assert.False(SceneStoredQuaternionDomain.TryCreate(blended.Select(lane => lane.Range).ToArray(),
            new uint[4], new int[4], out _));

        SceneGranny2SamplerImages.TryContract(blended, SceneGranny2Precision.Pc24, original,
            TestContext.Current.CancellationToken);

        var bounds = original.Select(lane => lane.Range).ToArray();
        foreach (var z in zValues)
        foreach (var w in wValues)
        {
            AssertContained(SceneGranny2QuaternionSampler.Normalize([0d, 0d, z, w],
                new SceneGrannyCurveArithmetic(true)), bounds);
        }

        Assert.True(original[2].High - original[2].Low < before[2].High - before[2].Low);
        Assert.True(original[3].High - original[3].Low < before[3].High - before[3].Low);
        AssertIntersectionAndStoredEndpoints(before, original);
        Assert.Equal(inputBefore, blended);
    }

    /// <summary>The cubic reference lies below one, but native norm/factor/product rounding returns exactly one.</summary>
    [Fact]
    public void PolynomialImageRetainsNativeRoundingAtStationaryAxis()
    {
        var xValues = StoredValues(BitConverter.Int32BitsToSingle(0x3f800100), 17);
        var yValues = StoredValues(1e-8f, 17);
        Domain[] blended =
        [
            Domain.StoredRange(xValues[0], xValues[^1]),
            Domain.StoredRange(yValues[0], yValues[^1]), Domain.Exact(0), Domain.Exact(0)
        ];
        var original = IndependentSamplerImage(blended);
        var before = original.ToArray();
        Assert.False(SceneStoredQuaternionDomain.TryCreate(blended.Select(lane => lane.Range).ToArray(),
            new uint[4], new int[4], out _));
        // The exact-real X polynomial decreases with both positive inputs on this domain.
        var firstX = (double)xValues[0];
        var firstY = (double)yValues[0];
        var referenceMaximum = firstX * (3 - firstX * firstX - firstY * firstY) * .5;
        Assert.True(referenceMaximum < 1 - 1e-10);

        SceneGranny2SamplerImages.TryContract(blended, SceneGranny2Precision.Pc24, original,
            TestContext.Current.CancellationToken);

        var bounds = original.Select(lane => lane.Range).ToArray();
        foreach (var x in xValues)
        foreach (var y in yValues)
        {
            var actual = SceneGranny2QuaternionSampler.Normalize([x, y, 0d, 0d], new SceneGrannyCurveArithmetic(true));
            Assert.Equal(1f, actual.X);
            AssertContained(actual, bounds);
        }

        Assert.True(original[0].High - original[0].Low < before[0].High - before[0].Low);
        AssertIntersectionAndStoredEndpoints(before, original);
    }

    /// <summary>The retained original hand keys exercise the exact v161 attribution window without changing source time.</summary>
    [Fact]
    public void OriginalHandAtAttributionWindowRetainsSamplesAndContracts()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = HandCurve();
        var controls = curve.ControlPoints.ToArray();
        var first = BitConverter.Int32BitsToSingle(824432395);
        var last = BitConverter.Int32BitsToSingle(826221965);
        var independent = new Bound[4];
        var defined = new Bound[4];
        SceneGranny2CurveBounds.EncloseQuaternion(curve, first, last, SceneGranny2Precision.Pc24, independent, token);
        SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, first, last, SceneGranny2Precision.Pc24, defined,
            token);

        Assert.True(Enumerable.Range(0, 4).Any(lane =>
            defined[lane].High - defined[lane].Low < independent[lane].High - independent[lane].Low));
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.InRange(defined[lane].Low, independent[lane].Low, independent[lane].High);
            Assert.InRange(defined[lane].High, independent[lane].Low, independent[lane].High);
            Assert.Equal(defined[lane].Low, (double)(float)defined[lane].Low);
            Assert.Equal(defined[lane].High, (double)(float)defined[lane].High);
        }

        for (var sample = 0; sample <= 128; sample++)
        {
            var seconds = (float)(first + ((double)last - first) * sample / 128);
            AssertContained(SceneGranny2QuaternionSampler.Sample(curve, seconds, SceneGranny2Precision.Pc24, token),
                defined);
        }

        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>A disjoint final polynomial lane cannot publish tighter earlier lanes when tuple enumeration is unavailable.</summary>
    [Fact]
    public void PolynomialDisjointFinalLanePreservesDestinationBeyondTupleCap()
    {
        var zValues = StoredValues(-.6787619f, 17);
        var wValues = StoredValues(.73435843f, 17);
        Domain[] blended =
        [
            Domain.Exact(0), Domain.Exact(0),
            Domain.StoredRange(zValues[0], zValues[^1]), Domain.StoredRange(wValues[0], wValues[^1])
        ];
        var original = BroadOriginal();
        original[3] = Domain.Exact(17);
        var before = original.ToArray();

        SceneGranny2SamplerImages.TryContract(blended, SceneGranny2Precision.Pc24, original,
            TestContext.Current.CancellationToken);

        Assert.Equal(before, original);
    }

    /// <summary>Builds the existing independent interval baseline using the admitted original sampler schedule.</summary>
    /// <param name="blended">The original PC24 interpolation-register ranges.</param>
    /// <returns>Four stored images after complete original domain admission.</returns>
    private static Domain[] IndependentSamplerImage(Domain[] blended)
    {
        var arithmetic = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, true);
        var stored = blended.Select(SceneGranny2DomainArithmetic.Store).ToArray();
        var norm = arithmetic.Add(arithmetic.Square(stored[0]), arithmetic.Square(stored[1]));
        norm = arithmetic.Add(norm, arithmetic.Square(stored[2]));
        norm = arithmetic.Add(norm, arithmetic.Square(blended[3]));
        var factor = arithmetic.Multiply(arithmetic.Subtract(Domain.Exact(3), norm), Domain.Exact(.5));
        return stored.Select(lane => SceneGranny2DomainArithmetic.Store(arithmetic.Multiply(factor, lane))).ToArray();
    }

    /// <summary>Returns a complete small consecutive set of independently enumerable Float32 inputs.</summary>
    /// <param name="first">The first stored input.</param>
    /// <param name="count">The positive number of consecutive values.</param>
    /// <returns>All stored values without gaps or sampling.</returns>
    private static float[] StoredValues(float first, int count)
    {
        var values = new float[count];
        values[0] = first;
        for (var index = 1; index < values.Length; index++)
        {
            values[index] = MathF.BitIncrement(values[index - 1]);
        }

        return values;
    }

    /// <summary>Checks monotone contraction, unchanged operation grids and the final stored-endpoint contract.</summary>
    /// <param name="before">Original admitted sampler images.</param>
    /// <param name="after">The complete optional contraction.</param>
    private static void AssertIntersectionAndStoredEndpoints(Domain[] before, Domain[] after)
    {
        for (var lane = 0; lane < before.Length; lane++)
        {
            Assert.InRange(after[lane].Low, before[lane].Low, before[lane].High);
            Assert.InRange(after[lane].High, before[lane].Low, before[lane].High);
            Assert.Equal(before[lane].QuantumExponent, after[lane].QuantumExponent);
            Assert.Equal(after[lane].Low, (double)(float)after[lane].Low);
            Assert.Equal(after[lane].High, (double)(float)after[lane].High);
        }
    }

    /// <summary>Recreates the original first three distinct hand keys needed by the retained first source interval.</summary>
    /// <returns>The degree-two source curve before boundary padding or sign alignment.</returns>
    private static SceneGrannyCurve HandCurve()
    {
        // Retained source-hand-4 original curve bits, rather than its gathered [first, first, second] controls.
        int[] times = [0, 0x3ada740f, 0x3d06c5fa];
        int[] controls =
        [
            0x3f6f452d, 0x3dc4c1e6, 0x3cfbc720, 0x3eae92c6,
            0x3f6f4442, 0x3dc4f00e, 0x3cfce3e5, 0x3eae931b,
            0x3f6f2f06, 0x3dc8f9bd, 0x3d0af01b, 0x3eae98da
        ];
        return new SceneGrannyCurve(2, 4, Array.ConvertAll(times, BitConverter.Int32BitsToSingle),
            Array.ConvertAll(controls, BitConverter.Int32BitsToSingle), 4);
    }

    /// <summary>Returns the four admitted PC24 registers from the historical hand window before normalization.</summary>
    /// <returns>The captured ranges and proved operation grids, containing four complete register tuples.</returns>
    private static Domain[] HandRegisters()
    {
        return
        [
            new Domain(Bound.Exact(.9346492886543274), -24),
            new Domain(Bound.FromBounds(.09607294946908951, .0960729569196701), -27),
            new Domain(Bound.Exact(.030734598636627197), -29),
            new Domain(Bound.FromBounds(.3409635126590729, .34096354246139526), -25)
        ];
    }

    /// <summary>Returns the independently retained interval result before recovering normalization correlation.</summary>
    /// <returns>The original hand sampler bounds with valid dyadic grids.</returns>
    private static Domain[] HandOriginal()
    {
        return
        [
            new Domain(Bound.FromBounds(.9346492290496826, .9346492886543274), -24),
            new Domain(Bound.FromBounds(.09607294201850891, .0960729569196701), -27),
            new Domain(Bound.FromBounds(.030734596773982048, .030734598636627197), -29),
            new Domain(Bound.FromBounds(.3409634828567505, .34096354246139526), -25)
        ];
    }

    /// <summary>Provides visibly varying prior evidence for optional-image fallback and intersection checks.</summary>
    /// <returns>Four independent finite output ranges with Float32 grids.</returns>
    private static Domain[] BroadOriginal()
    {
        return
        [
            Domain.StoredRange(-2, 2), Domain.StoredRange(-2, 2), Domain.StoredRange(-2, 2), Domain.StoredRange(-2, 2)
        ];
    }

    /// <summary>Checks all actual sampler components against a complete four-lane enclosure.</summary>
    /// <param name="actual">A quaternion returned by the unchanged native sampler or normalization kernel.</param>
    /// <param name="bounds">The complete result containing the sampled value.</param>
    private static void AssertContained(Quaternion actual, Bound[] bounds)
    {
        Assert.InRange(actual.X, bounds[0].Low, bounds[0].High);
        Assert.InRange(actual.Y, bounds[1].Low, bounds[1].High);
        Assert.InRange(actual.Z, bounds[2].Low, bounds[2].High);
        Assert.InRange(actual.W, bounds[3].Low, bounds[3].High);
    }
}
