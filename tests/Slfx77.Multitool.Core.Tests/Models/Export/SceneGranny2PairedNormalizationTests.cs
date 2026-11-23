// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks paired native factor residuals without changing the retained norm reference or arithmetic policy.</summary>
public sealed class SceneGranny2PairedNormalizationTests
{
    /// <summary>Nonzero norm error is transported while every possible stored norm retains its actual native factor.</summary>
    /// <param name="precision">The original source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonzeroNormErrorContractsAndContainsEveryAdmittedStoredNorm(SceneGranny2Precision precision)
    {
        var norm = new Node(Bound.Exact(1), Bound.FromBounds(-0d, .125), Bound.FromBounds(-.25, .5),
            1d / 1048576);
        var original = SceneGranny2NormalizationImages.NativePolynomialFactor(norm, precision);

        var refined = SceneGranny2NormalizationImages.RefinePolynomialFactor(norm, original, precision,
            TestContext.Current.CancellationToken);

        Assert.True(refined.Error < original.Error);
        AssertReferenceBits(original, refined);
        var values = StoredNorms(norm);
        Assert.InRange(values.Count, 2, 256);
        foreach (var stored in values)
        {
            AssertPairedResidual(stored, norm.Value, refined.Error, precision);
        }

        // Omitting transport of the prior norm error cannot cover the factor at this domain's far endpoint.
        Assert.True(refined.Error > norm.Error / 4);
    }

    /// <summary>The complete 256-value domain can refine; the next stored value forces unchanged fallback.</summary>
    /// <param name="precision">The original source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ExactEnumerationLimitAdmits256ButRetains257(SceneGranny2Precision precision)
    {
        foreach (var count in new[] { 256, 257 })
        {
            var norm = new Node(Bound.FromBounds(1, Advance(1, count - 1)), Bound.Exact(2), Bound.Exact(-3), 0);
            // A deliberately loose valid allowance makes the enumeration boundary observable in both policies.
            var original = WithLooseError(SceneGranny2NormalizationImages.NativePolynomialFactor(norm, precision));

            var refined = SceneGranny2NormalizationImages.RefinePolynomialFactor(norm, original, precision,
                TestContext.Current.CancellationToken);

            var values = StoredNorms(norm);
            Assert.Equal(count, values.Count);
            AssertReferenceBits(original, refined);
            if (count == 257)
            {
                AssertNodeBits(original, refined);
                continue;
            }

            Assert.True(refined.Error < original.Error);
            var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
            foreach (var stored in values)
            {
                Assert.InRange(SceneGranny2PoseMath.PolynomialNormalizationFactor(stored, arithmetic),
                    refined.LowInclusive, refined.HighInclusive);
            }
        }
    }

    /// <summary>A single stored norm retains both the identity factor and a nonunit native factor without a new store.</summary>
    /// <param name="precision">The original source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SingletonNormRetainsNativeFactorAndReference(SceneGranny2Precision precision)
    {
        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        foreach (var stored in new[] { 1f, .97f })
        {
            var norm = new Node(Bound.Exact(stored), Bound.Exact(-0d), Bound.Exact(2), 0);
            var original = WithLooseError(SceneGranny2NormalizationImages.NativePolynomialFactor(norm, precision));

            var refined = SceneGranny2NormalizationImages.RefinePolynomialFactor(norm, original, precision,
                TestContext.Current.CancellationToken);

            Assert.Single(StoredNorms(norm));
            Assert.True(refined.Error < original.Error);
            AssertReferenceBits(original, refined);
            var actual = SceneGranny2PoseMath.PolynomialNormalizationFactor(stored, arithmetic);
            Assert.InRange(actual, refined.LowInclusive, refined.HighInclusive);
            if (stored < 1)
            {
                Assert.True(actual > 1);
                if (precision == SceneGranny2Precision.Pc53)
                {
                    Assert.NotEqual(actual, (float)actual);
                }
            }
        }
    }

    /// <summary>Crossing either branch threshold or losing finite source evidence retains every original node field.</summary>
    /// <param name="precision">The original source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void BranchCrossingsAndUnavailableInputsRetainOriginalEvidence(SceneGranny2Precision precision)
    {
        var zero = Bound.Exact(0);
        Node[] unavailable =
        [
            new(Bound.FromBounds(MathF.BitDecrement(.9f), .9f), zero, zero, 0),
            new(Bound.FromBounds(1.1f, MathF.BitIncrement(1.1f)), zero, zero, 0),
            new(Bound.Exact(.9f), zero, zero, 1d / 1048576),
            new(Bound.Exact(1.1f), zero, zero, 1d / 1048576),
            new(Bound.Exact(.8f), zero, zero, 0),
            new(Bound.Exact(1.2f), zero, zero, 0),
            new(Bound.Exact(double.NaN), zero, zero, 0),
            new(Bound.Exact(1), zero, zero, double.PositiveInfinity)
        ];
        var original =
            WithLooseError(SceneGranny2NormalizationImages.NativePolynomialFactor(Node.Constant(1), precision));
        foreach (var norm in unavailable)
        {
            var refined = SceneGranny2NormalizationImages.RefinePolynomialFactor(norm, original, precision,
                TestContext.Current.CancellationToken);
            AssertNodeBits(original, refined);
        }

        var invalidPrecision = SceneGranny2NormalizationImages.RefinePolynomialFactor(Node.Constant(1), original,
            (SceneGranny2Precision)(-1), TestContext.Current.CancellationToken);
        AssertNodeBits(original, invalidPrecision);
    }

    /// <summary>Cancellation propagates with its original token before a replacement factor can be published.</summary>
    [Fact]
    public void CancellationDoesNotReplaceCallerEvidence()
    {
        var norm = new Node(Bound.Exact(1), Bound.Exact(1), Bound.Exact(-2), 1d / 1048576);
        var original = SceneGranny2NormalizationImages.NativePolynomialFactor(norm, SceneGranny2Precision.Pc24);
        var published = original;
        var canceled = new CancellationToken(true);

        var failure = Assert.Throws<OperationCanceledException>(() =>
        {
            published = SceneGranny2NormalizationImages.RefinePolynomialFactor(norm, original,
                SceneGranny2Precision.Pc24, canceled);
        });

        Assert.Equal(canceled, failure.CancellationToken);
        AssertNodeBits(original, published);
    }

    /// <summary>The paired factor and its original final stores enclose actual signed native quaternion finalization.</summary>
    /// <param name="precision">The original source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void PairedFactorPreservesActualSourceQuaternionFinalization(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var quaternion = new Quaternion(-.063f, .625f, -.125f, .77f);
        float[] components = [quaternion.X, quaternion.Y, quaternion.Z, quaternion.W];
        var raw = components.Select(value => Node.Constant(value)).ToArray();
        var norm = Round(Round(raw[2].Multiply(raw[2]), precision)
            .Add(Round(raw[1].Multiply(raw[1]), precision)), precision);
        norm = Round(norm.Add(Round(raw[0].Multiply(raw[0]), precision)), precision);
        norm = Round(norm.Add(Round(raw[3].Multiply(raw[3]), precision)), precision).StoreFloat32();
        var original = SceneGranny2NormalizationImages.NativePolynomialFactor(norm, precision);

        var refined = SceneGranny2NormalizationImages.RefinePolynomialFactor(norm, original, precision, token);

        Assert.True(norm.Error > 0);
        Assert.InRange(StoredNorms(norm).Count, 1, 256);
        Assert.InRange(refined.Error, 0, original.Error);
        AssertReferenceBits(original, refined);
        foreach (var negate in new[] { false, true })
        {
            var actual =
                SceneGranny2PoseMath.NormalizeAccumulatedRotation(negate ? -quaternion : quaternion, precision, token);
            float[] result = [actual.X, actual.Y, actual.Z, actual.W];
            for (var lane = 0; lane < components.Length; lane++)
            {
                var component = Node.Constant(negate ? -components[lane] : components[lane]);
                var output = Round(refined.Multiply(component), precision).StoreFloat32();
                Assert.True(output.IsFinite);
                Assert.InRange(result[lane], output.LowInclusive, output.HighInclusive);
            }
        }
    }

    /// <summary>
    ///     Independently encloses the exact-real centered polynomial in expanded powers rather than the production Horner
    ///     form.
    /// </summary>
    /// <param name="norm">The original ideal squared-norm reference.</param>
    /// <returns>An outward polynomial image.</returns>
    private static Bound ReferencePolynomial(Bound norm)
    {
        var delta = norm - Bound.Exact(1);
        var squared = delta.Square();
        return Bound.Exact(1) + Bound.Exact(-.5) * delta + Bound.Exact(.375) * squared +
               Bound.Exact(-.3125) * squared * delta + Bound.Exact(.0625) * squared.Square();
    }

    /// <summary>Checks an actual source factor against an independently enclosed polynomial residual.</summary>
    /// <param name="stored">One actual Float32 norm.</param>
    /// <param name="reference">Its possible original ideal reference.</param>
    /// <param name="error">The complete paired error, including prior norm transport.</param>
    /// <param name="precision">The native policy.</param>
    private static void AssertPairedResidual(float stored, Bound reference, double error,
        SceneGranny2Precision precision)
    {
        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        var actual = SceneGranny2PoseMath.PolynomialNormalizationFactor(stored, arithmetic);
        var residual = Bound.Exact(actual) - ReferencePolynomial(reference);
        Assert.InRange(residual.Low, -error, error);
        Assert.InRange(residual.High, -error, error);
    }

    /// <summary>Enumerates every stored value in a small runtime hull independently of the production domain mapper.</summary>
    /// <param name="norm">The complete admitted norm graph.</param>
    /// <returns>The ordered complete stored norm list.</returns>
    private static List<float> StoredNorms(Node norm)
    {
        var low = (float)norm.LowInclusive;
        var high = (float)norm.HighInclusive;
        Assert.True(float.IsFinite(low) && float.IsFinite(high) && low <= high);
        var values = new List<float>();
        for (var value = low; value <= high; value = MathF.BitIncrement(value))
        {
            values.Add(value);
            Assert.True(values.Count <= 257, "The test fixture must remain a complete bounded stored domain.");
        }

        return values;
    }

    /// <summary>Constructs an exact positive Float32 cardinality boundary without a decimal tolerance.</summary>
    /// <param name="value">The first stored value.</param>
    /// <param name="count">The number of adjacent increments.</param>
    /// <returns>The exact stored endpoint.</returns>
    private static float Advance(float value, int count)
    {
        for (var index = 0; index < count; index++)
        {
            value = MathF.BitIncrement(value);
        }

        return value;
    }

    /// <summary>Widens only an already valid error to distinguish optional admission from no-op fallback.</summary>
    /// <param name="factor">The original admitted native factor.</param>
    /// <returns>The same reference with a loose valid error.</returns>
    private static Node WithLooseError(Node factor)
    {
        return new Node(factor.Value, factor.First, factor.Second, Math.Max(factor.Error, .001));
    }

    /// <summary>Checks that optional refinement changes neither the value reference nor either derivative.</summary>
    /// <param name="expected">The original factor.</param>
    /// <param name="actual">The returned factor.</param>
    private static void AssertReferenceBits(Node expected, Node actual)
    {
        AssertIntervalBits(expected.Value, actual.Value);
        AssertIntervalBits(expected.First, actual.First);
        AssertIntervalBits(expected.Second, actual.Second);
    }

    /// <summary>Checks complete unchanged fallback or cancellation evidence.</summary>
    /// <param name="expected">The original factor.</param>
    /// <param name="actual">The returned factor.</param>
    private static void AssertNodeBits(Node expected, Node actual)
    {
        AssertReferenceBits(expected, actual);
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Error), BitConverter.DoubleToInt64Bits(actual.Error));
    }

    /// <summary>Retains exact endpoint encodings, including the sign of zero.</summary>
    /// <param name="expected">The original interval.</param>
    /// <param name="actual">The returned interval.</param>
    private static void AssertIntervalBits(Bound expected, Bound actual)
    {
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Low), BitConverter.DoubleToInt64Bits(actual.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.High), BitConverter.DoubleToInt64Bits(actual.High));
    }
}
