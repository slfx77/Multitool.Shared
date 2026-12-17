// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks correlated native polynomial component images against independently admitted bounds and actual
///     finalization.
/// </summary>
public sealed class SceneGranny2NormalizedComponentImageTests
{
    /// <summary>
    ///     A complete four-component box contracts independently bounded factors while retaining native rounding and
    ///     contribution sign.
    /// </summary>
    /// <param name="precision">The source operation precision.</param>
    /// <param name="negate">Whether contribution negates the complete raw quaternion.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void CorrelatedComponentsTightenIndependentImageAndEncloseNativeSamples(SceneGranny2Precision precision,
        bool negate)
    {
        var token = TestContext.Current.CancellationToken;
        var signs = negate ? SceneGranny2FrameBounds.NegateRotationSign : SceneGranny2FrameBounds.KeepRotationSign;
        var raw = RawBox();
        var retainedRaw = raw.ToArray();
        var original = IndependentImage(raw, precision, negate);
        var retained = original.ToArray();

        SceneGranny2NormalizedComponentImages.TryContract(raw, precision, signs, original, token);

        Assert.True(original.Sum(lane => lane.High - lane.Low) < .8 * retained.Sum(lane => lane.High - lane.Low));
        for (var lane = 0; lane < original.Length; lane++)
        {
            Assert.InRange(original[lane].Low, retained[lane].Low, retained[lane].High);
            Assert.InRange(original[lane].High, original[lane].Low, retained[lane].High);
        }

        AssertNativeSamples(raw, original, precision, negate);
        AssertImageBits(retainedRaw, raw);
    }

    /// <summary>
    ///     Reciprocal-only domains and boxes straddling either stored-norm threshold retain their complete original
    ///     images.
    /// </summary>
    /// <param name="precision">The original finalization precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void OutsideAndCrossingPolynomialBranchesRetainOriginalEvidence(SceneGranny2Precision precision)
    {
        var lower = MathF.Sqrt(.9f);
        var upper = MathF.Sqrt(1.1f);
        Bound[] scalarDomains =
        [
            Bound.FromBounds(.8f, .9f),
            Bound.FromBounds(MathF.BitDecrement(lower), MathF.BitIncrement(lower)),
            Bound.FromBounds(MathF.BitDecrement(upper), MathF.BitIncrement(upper)),
            Bound.FromBounds(1.1f, 1.2f)
        ];
        foreach (var scalar in scalarDomains)
        {
            Bound[] raw = [Bound.Exact(-0d), Bound.Exact(0), Bound.Exact(0), scalar];
            var original = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
            var retained = original.ToArray();

            SceneGranny2NormalizedComponentImages.TryContract(raw, precision, SceneGranny2FrameBounds.KeepRotationSign,
                original, TestContext.Current.CancellationToken);

            AssertImageBits(retained, original);
        }
    }

    /// <summary>A late disjoint result, nonfinite raw input or unstable sign cannot publish earlier component improvements.</summary>
    [Fact]
    public void UnavailableOptionalEvidenceRetainsEveryOriginalLane()
    {
        var token = TestContext.Current.CancellationToken;
        for (var failure = 0; failure < 4; failure++)
        {
            var raw = RawBox();
            var original = IndependentImage(raw, SceneGranny2Precision.Pc24, false);
            var signs = SceneGranny2FrameBounds.KeepRotationSign;
            var precision = SceneGranny2Precision.Pc24;
            switch (failure)
            {
                case 0: original[3] = Bound.FromBounds(10, 11); break;
                case 1: raw[3] = Bound.Exact(double.NaN); break;
                case 2: signs |= SceneGranny2FrameBounds.NegateRotationSign; break;
                case 3: precision = (SceneGranny2Precision)(-1); break;
            }

            var retained = original.ToArray();

            SceneGranny2NormalizedComponentImages.TryContract(raw, precision, signs, original, token);

            AssertImageBits(retained, original);
        }
    }

    /// <summary>Cancellation propagates before publishing a narrowed image and preserves caller-owned raw and final ranges.</summary>
    [Fact]
    public void CancellationRetainsCompleteCallerEvidence()
    {
        var raw = RawBox();
        var original = IndependentImage(raw, SceneGranny2Precision.Pc53, false);
        var retainedRaw = raw.ToArray();
        var retained = original.ToArray();
        var canceled = new CancellationToken(true);

        var failure = Assert.Throws<OperationCanceledException>(() => SceneGranny2NormalizedComponentImages.TryContract(
            raw, SceneGranny2Precision.Pc53, SceneGranny2FrameBounds.KeepRotationSign, original, canceled));

        Assert.Equal(canceled, failure.CancellationToken);
        AssertImageBits(retained, original);
        AssertImageBits(retainedRaw, raw);
    }

    /// <summary>Both raw and finalized component buffers must describe exactly one four-lane quaternion.</summary>
    /// <param name="rawCount">The supplied raw component count.</param>
    /// <param name="resultCount">The supplied result component count.</param>
    [Theory]
    [InlineData(3, 4)]
    [InlineData(5, 4)]
    [InlineData(4, 3)]
    [InlineData(4, 5)]
    public void InvalidComponentCountsAreRejected(int rawCount, int resultCount)
    {
        var raw = Enumerable.Repeat(Bound.Exact(.5), rawCount).ToArray();
        var original = Enumerable.Repeat(Bound.FromBounds(-1, 1), resultCount).ToArray();
        var retained = original.ToArray();

        Assert.Throws<ArgumentException>(() => SceneGranny2NormalizedComponentImages.TryContract(raw,
            SceneGranny2Precision.Pc24, SceneGranny2FrameBounds.KeepRotationSign, original,
            TestContext.Current.CancellationToken));

        AssertImageBits(retained, original);
    }

    /// <summary>Provides independently chosen signed Float32 ranges whose complete norm remains inside the polynomial branch.</summary>
    /// <returns>A varying four-dimensional source box, much larger than a small enumerated quaternion lattice.</returns>
    private static Bound[] RawBox()
    {
        return
        [
            Bound.FromBounds(-.07f, -.06f), Bound.FromBounds(.62f, .63f),
            Bound.FromBounds(-.13f, -.12f), Bound.FromBounds(.75f, .76f)
        ];
    }

    /// <summary>Admits the original source primitive graph without the optional correlated component or factor refinements.</summary>
    /// <param name="raw">Complete stored source ranges.</param>
    /// <param name="precision">The original native precision.</param>
    /// <param name="negate">The fixed contribution sign.</param>
    /// <returns>The independent native-operation component image.</returns>
    private static Bound[] IndependentImage(Bound[] raw, SceneGranny2Precision precision, bool negate)
    {
        var arithmetic = new SceneGranny2DomainArithmetic(precision, true);
        var q = raw.Select(Domain.FromStoredRange).ToArray();
        var norm = arithmetic.Add(arithmetic.Square(q[2]), arithmetic.Square(q[1]));
        norm = arithmetic.Add(norm, arithmetic.Square(q[0]));
        norm = arithmetic.Add(norm, arithmetic.Square(q[3]));
        var storedNorm = SceneGranny2DomainArithmetic.Store(norm);
        Assert.InRange(storedNorm.Low, .9f, 1.1f);
        Assert.InRange(storedNorm.High, .9f, 1.1f);
        var residual = arithmetic.Subtract(Domain.Exact(3), storedNorm);
        var weighted = arithmetic.Multiply(arithmetic.Square(residual), storedNorm);
        var factor = arithmetic.Multiply(arithmetic.Multiply(arithmetic.Subtract(Domain.Exact(12), weighted), residual),
            Domain.Exact(.0625));
        return q.Select(lane => SceneGranny2DomainArithmetic.Store(arithmetic.Multiply(factor,
            negate ? SceneGranny2DomainArithmetic.Negate(lane) : lane)).Range).ToArray();
    }

    /// <summary>Checks all corners and componentwise midpoints using the unchanged numeric source finalizer.</summary>
    /// <param name="raw">The independent stored source domain.</param>
    /// <param name="image">The completed optional image.</param>
    /// <param name="precision">The original operation precision.</param>
    /// <param name="negate">Whether to negate every source component.</param>
    private static void AssertNativeSamples(Bound[] raw, Bound[] image, SceneGranny2Precision precision, bool negate)
    {
        var token = TestContext.Current.CancellationToken;
        var values = raw.Select(lane => new[]
            { (float)lane.Low, (float)((lane.Low + lane.High) * .5), (float)lane.High }).ToArray();
        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        var sawNormRounding = false;
        foreach (var x in values[0])
        foreach (var y in values[1])
        foreach (var z in values[2])
        foreach (var w in values[3])
        {
            var quaternion = new Quaternion(x, y, z, w);
            var actual =
                SceneGranny2PoseMath.NormalizeAccumulatedRotation(negate ? -quaternion : quaternion, precision, token);
            float[] components = [actual.X, actual.Y, actual.Z, actual.W];
            for (var lane = 0; lane < 4; lane++)
            {
                Assert.InRange(components[lane], image[lane].Low, image[lane].High);
            }

            var referenceNorm = (double)z * z + (double)y * y + (double)x * x + (double)w * w;
            var retainedNorm = arithmetic.Add(arithmetic.Multiply(z, z), arithmetic.Multiply(y, y));
            retainedNorm = arithmetic.Add(retainedNorm, arithmetic.Multiply(x, x));
            retainedNorm = arithmetic.Add(retainedNorm, arithmetic.Multiply(w, w));
            sawNormRounding |= BitConverter.DoubleToInt64Bits(referenceNorm) !=
                               BitConverter.DoubleToInt64Bits((float)retainedNorm);
        }

        Assert.True(sawNormRounding);
    }

    /// <summary>Requires complete fallback and exact retention of signed endpoint bits.</summary>
    /// <param name="expected">The original complete component image.</param>
    /// <param name="actual">The returned caller-owned image.</param>
    private static void AssertImageBits(Bound[] expected, Bound[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Low),
                BitConverter.DoubleToInt64Bits(actual[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].High),
                BitConverter.DoubleToInt64Bits(actual[lane].High));
        }
    }
}
