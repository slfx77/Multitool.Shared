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
        SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, start, stop, SceneGranny2Precision.Pc24, defined, token);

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
            var seconds = (float)((double)start + ((double)stop - start) * sample / 128);
            AssertContained(SceneGranny2QuaternionSampler.Sample(curve, seconds, SceneGranny2Precision.Pc24, token), defined);
        }
        Assert.Equal(Bound.Exact(73), defined[4]);
        Assert.Equal(Bound.Exact(73), legacy[4]);
        Assert.Equal(times, curve.Times);
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>All four independently enumerated register tuples survive contraction with their captured W bits and proved grids.</summary>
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

    /// <summary>Unsupported retained-register domains and excessive complete products preserve every prior lane.</summary>
    /// <param name="reason">The source-domain prerequisite intentionally outside the optional image contract.</param>
    [Theory]
    [InlineData("pc53")]
    [InlineData("subnormal-w")]
    [InlineData("wide-exponent-w")]
    [InlineData("cross-zero-w")]
    [InlineData("tuple-cap")]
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
            case "tuple-cap":
                blended[0] = Domain.StoredRange(1, BitConverter.Int32BitsToSingle(0x3f800100));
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

    /// <summary>Recreates the original first three distinct hand keys needed by the retained first source interval.</summary>
    /// <returns>The degree-two source curve before boundary padding or sign alignment.</returns>
    private static SceneGrannyCurve HandCurve()
    {
        // Retained source-hand-4 original curve bits, rather than its gathered [first, first, second] controls.
        int[] times = [0, 0x3ada740f, 0x3d06c5fa];
        int[] controls = [0x3f6f452d, 0x3dc4c1e6, 0x3cfbc720, 0x3eae92c6,
            0x3f6f4442, 0x3dc4f00e, 0x3cfce3e5, 0x3eae931b,
            0x3f6f2f06, 0x3dc8f9bd, 0x3d0af01b, 0x3eae98da];
        return new SceneGrannyCurve(2, 4, Array.ConvertAll(times, BitConverter.Int32BitsToSingle),
            Array.ConvertAll(controls, BitConverter.Int32BitsToSingle), 4);
    }

    /// <summary>Returns the four admitted PC24 registers from the historical hand window before normalization.</summary>
    /// <returns>The captured ranges and proved operation grids, containing four complete register tuples.</returns>
    private static Domain[] HandRegisters() =>
    [
        new(Bound.Exact(.9346492886543274), -24),
        new(Bound.FromBounds(.09607294946908951, .0960729569196701), -27),
        new(Bound.Exact(.030734598636627197), -29),
        new(Bound.FromBounds(.3409635126590729, .34096354246139526), -25)
    ];

    /// <summary>Returns the independently retained interval result before recovering normalization correlation.</summary>
    /// <returns>The original hand sampler bounds with valid dyadic grids.</returns>
    private static Domain[] HandOriginal() =>
    [
        new(Bound.FromBounds(.9346492290496826, .9346492886543274), -24),
        new(Bound.FromBounds(.09607294201850891, .0960729569196701), -27),
        new(Bound.FromBounds(.030734596773982048, .030734598636627197), -29),
        new(Bound.FromBounds(.3409634828567505, .34096354246139526), -25)
    ];

    /// <summary>Provides visibly varying prior evidence for optional-image fallback and intersection checks.</summary>
    /// <returns>Four independent finite output ranges with Float32 grids.</returns>
    private static Domain[] BroadOriginal() =>
        [Domain.StoredRange(-2, 2), Domain.StoredRange(-2, 2), Domain.StoredRange(-2, 2), Domain.StoredRange(-2, 2)];

    /// <summary>Checks all actual sampler components against a complete four-lane enclosure.</summary>
    /// <param name="actual">A quaternion returned by the unchanged native sampler or normalization kernel.</param>
    /// <param name="bounds">The complete result containing the sampled value.</param>
    private static void AssertContained(Quaternion actual, Bound[] bounds)
    {
        Assert.InRange((double)actual.X, bounds[0].Low, bounds[0].High);
        Assert.InRange((double)actual.Y, bounds[1].Low, bounds[1].High);
        Assert.InRange((double)actual.Z, bounds[2].Low, bounds[2].High);
        Assert.InRange((double)actual.W, bounds[3].Low, bounds[3].High);
    }
}
