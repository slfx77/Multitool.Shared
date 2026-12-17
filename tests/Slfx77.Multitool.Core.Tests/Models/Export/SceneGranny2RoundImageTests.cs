// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks native PC24 image contraction while preserving binary64 evaluation and the smooth reference graph.</summary>
public sealed class SceneGranny2RoundImageTests
{
    private const double Binary64Unit = 1d / 9007199254740992;

    /// <summary>One PC24 rounding cell tightens error even when its exponent is outside the Float32 storage domain.</summary>
    /// <param name="exponent">The retained binary64 exponent of the native register value.</param>
    [Theory]
    [InlineData(-500)]
    [InlineData(0)]
    [InlineData(500)]
    public void SameCellRetainsNativeExponentAndReferenceDerivatives(int exponent)
    {
        var center = Math.ScaleB(1d, exponent);
        var radius = Math.ScaleB(1d, exponent - 30);
        var source = new Node(Bound.FromBounds(center - radius, center + radius),
            Bound.Exact(2 * center), Bound.Exact(-3 * center), radius);
        var original = source.Round(Binary64Unit, double.Epsilon).Round(Node.Float32RoundingUnit, 0);

        var actual = SceneGranny2ImageRefinement.Round(source, SceneGranny2Precision.Pc24);

        actual.RequireFinite();
        AssertReferenceUnchanged(source, actual);
        Assert.True(actual.Error < original.Error / 16);
        Assert.InRange(actual.Error, radius, 2 * radius);
        AssertNativeSamples(source, actual);
        if (exponent < -149)
        {
            Assert.Equal(0f, (float)center);
        }

        if (exponent > 127)
        {
            Assert.Equal(float.PositiveInfinity, (float)center);
        }
    }

    /// <summary>Carried error reaching adjacent PC24 cells cannot disappear around an exactly representable reference.</summary>
    [Fact]
    public void CarriedUncertaintyAcrossCellsRemainsBounded()
    {
        var carried = Math.ScaleB(1d, -22);
        var source = new Node(Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), carried);

        var actual = SceneGranny2ImageRefinement.Round(source, SceneGranny2Precision.Pc24);

        AssertReferenceUnchanged(source, actual);
        Assert.InRange(actual.Error, carried,
            source.Round(Binary64Unit, double.Epsilon).Round(Node.Float32RoundingUnit, 0).Error);
        AssertNativeSamples(source, actual);
    }

    /// <summary>The completed binary64 allowance can cross a PC24 midpoint that the preceding interval does not cross.</summary>
    /// <param name="negative">Reflects the complete midpoint case to check the negative rounding order.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pc24ImageIncludesTheCompletedBinary64Step(bool negative)
    {
        var midpoint = (1d + MathF.BitIncrement(1f)) * .5;
        var reference = Math.BitDecrement(midpoint);
        if (negative)
        {
            reference = -reference;
        }

        var source = new Node(Bound.Exact(reference), Bound.Exact(2), Bound.Exact(-1), 0);
        var binary64 = source.Round(Binary64Unit, double.Epsilon);
        var arithmetic = new SceneGrannyCurveArithmetic(true);
        Assert.Equal(arithmetic.Round(source.LowInclusive), arithmetic.Round(source.HighInclusive));
        var first = arithmetic.Round(binary64.LowInclusive);
        var last = arithmetic.Round(binary64.HighInclusive);
        Assert.NotEqual(first, last);

        var actual = SceneGranny2ImageRefinement.Round(source, SceneGranny2Precision.Pc24);

        AssertReferenceUnchanged(source, actual);
        Assert.InRange(Math.Abs(first - reference), 0, actual.Error);
        Assert.InRange(Math.Abs(last - reference), 0, actual.Error);
        Assert.True(actual.Error > Math.Abs(arithmetic.Round(reference) - reference));
    }

    /// <summary>Unusable optional endpoint images retain the generic bound, and original nonfinite admission still fails.</summary>
    [Fact]
    public void SubnormalEndpointSlackFallsBackWithoutChangingDomainAdmission()
    {
        var arithmetic = new SceneGrannyCurveArithmetic(true);
        foreach (var value in new[] { 0d, BitConverter.Int64BitsToDouble(long.MinValue), Math.ScaleB(1d, -1022) })
        {
            var source = Node.Constant(value);
            var binary64 = source.Round(Binary64Unit, double.Epsilon);
            var original = binary64.Round(Node.Float32RoundingUnit, 0);
            original.RequireFinite();
            Assert.Throws<ArithmeticException>(() => arithmetic.Round(binary64.LowInclusive));

            var actual = SceneGranny2ImageRefinement.Round(source, SceneGranny2Precision.Pc24);

            AssertReferenceUnchanged(source, actual);
            Assert.Equal(BitConverter.DoubleToInt64Bits(original.Error), BitConverter.DoubleToInt64Bits(actual.Error));
            Assert.InRange(Math.Abs(arithmetic.Round(value) - value), 0, actual.Error);
        }

        Assert.Throws<NotSupportedException>(() =>
            SceneGranny2ImageRefinement.Round(Node.Constant(double.MaxValue), SceneGranny2Precision.Pc24));
        var unbounded = new Node(Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), double.PositiveInfinity);
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny2ImageRefinement.Round(unbounded, SceneGranny2Precision.Pc24));
    }

    /// <summary>PC53 retains exactly its existing binary64 rounding schedule, including its valid subnormal domain.</summary>
    [Fact]
    public void Pc53ResultRemainsUnchanged()
    {
        Node[] sources =
        [
            new(Bound.FromBounds(-3, 7), Bound.Exact(2), Bound.Exact(-1), .01),
            Node.Constant(double.Epsilon), Node.Constant(BitConverter.Int64BitsToDouble(long.MinValue)),
            Node.Constant(Math.ScaleB(1d, 500))
        ];
        foreach (var source in sources)
        {
            var expected = source.Round(Binary64Unit, double.Epsilon);
            var actual = SceneGranny2ImageRefinement.Round(source, SceneGranny2Precision.Pc53);
            AssertReferenceUnchanged(expected, actual);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Error), BitConverter.DoubleToInt64Bits(actual.Error));
        }
    }

    /// <summary>Compares bounded reference/error combinations with actual separately executed native additions.</summary>
    /// <param name="source">Reference and inherited error before this operation.</param>
    /// <param name="actual">Post-operation error relative to the same ideal reference.</param>
    private static void AssertNativeSamples(Node source, Node actual)
    {
        var arithmetic = new SceneGrannyCurveArithmetic(true);
        for (var sample = 0; sample <= 8; sample++)
        {
            var reference = source.Value.Low + (source.Value.High - source.Value.Low) * (sample / 8d);
            foreach (var offset in new[] { -source.Error, 0, source.Error })
            {
                Assert.InRange(Math.Abs(arithmetic.Add(reference, offset) - reference), 0, actual.Error);
            }
        }
    }

    /// <summary>Requires bit-identical values and derivatives so independently evaluated phases retain one ideal graph.</summary>
    /// <param name="source">The original smooth reference.</param>
    /// <param name="actual">The refined error owner.</param>
    private static void AssertReferenceUnchanged(Node source, Node actual)
    {
        foreach (var (expected, observed) in new[]
                     { (source.Value, actual.Value), (source.First, actual.First), (source.Second, actual.Second) })
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Low), BitConverter.DoubleToInt64Bits(observed.Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.High), BitConverter.DoubleToInt64Bits(observed.High));
        }
    }
}
