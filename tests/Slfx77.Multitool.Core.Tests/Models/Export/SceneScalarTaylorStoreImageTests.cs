// SPDX-License-Identifier: 0BSD

using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks stored runtime images without replacing the smooth Taylor reference or its derivatives.</summary>
public sealed class SceneScalarTaylorStoreImageTests
{
    /// <summary>A complete rounding cell removes excess store error while retaining nonzero reference derivatives.</summary>
    [Fact]
    public void OneRoundingCellTightensOnlyTheRuntimeError()
    {
        var radius = Math.ScaleB(1d, -30);
        var source = new Node(Bound.FromBounds(1 - radius, 1 + radius), Bound.Exact(2), Bound.Exact(-3), radius);
        var original = source.Round(Node.Float32RoundingUnit, Node.Float32SubnormalUnit);

        var stored = source.StoreFloat32();

        stored.RequireFinite();
        AssertReferenceUnchanged(source, stored);
        Assert.True(stored.Error < original.Error / 16);
        Assert.InRange(stored.Error, radius, 2 * radius);
        AssertRoundedSamples(source, stored);
    }

    /// <summary>A constant ideal value cannot erase carried uncertainty that reaches several stored values.</summary>
    [Fact]
    public void CarriedErrorAcrossRoundingCellsRemainsRepresented()
    {
        var carried = Math.ScaleB(1d, -22);
        var source = new Node(Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), carried);

        var stored = source.StoreFloat32();

        AssertReferenceUnchanged(source, stored);
        Assert.True((float)(1 - carried) < 1f);
        Assert.True((float)(1 + carried) > 1f);
        Assert.InRange(stored.Error, carried,
            source.Round(Node.Float32RoundingUnit, Node.Float32SubnormalUnit).Error);
        AssertRoundedSamples(source, stored);
    }

    /// <summary>Exact binary32 midpoints retain ties-to-even and gradual underflow for both signs.</summary>
    /// <param name="positiveLowerBits">The positive lower neighbor, including zero and the first subnormal.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(0x3f800000)]
    [InlineData(0x3f800001)]
    public void MidpointsRetainBothNeighborCellsAndTheActualEvenResult(int positiveLowerBits)
    {
        var lower = BitConverter.Int32BitsToSingle(positiveLowerBits);
        var upper = MathF.BitIncrement(lower);
        var positiveMidpoint = ((double)lower + upper) * .5;
        var evenBits = (positiveLowerBits & 1) == 0 ? positiveLowerBits : positiveLowerBits + 1;
        foreach (var negative in new[] { false, true })
        {
            var midpoint = negative ? -positiveMidpoint : positiveMidpoint;
            var expectedBits = negative ? evenBits | int.MinValue : evenBits;
            Assert.Equal(expectedBits, BitConverter.SingleToInt32Bits((float)midpoint));
            var source = new Node(Bound.Exact(midpoint), Bound.Exact(3), Bound.Exact(-2), 0);

            var stored = source.StoreFloat32();

            stored.RequireFinite();
            AssertReferenceUnchanged(source, stored);
            foreach (var register in new[] { Math.BitDecrement(midpoint), midpoint, Math.BitIncrement(midpoint) })
                Assert.InRange(Math.Abs((double)(float)register - midpoint), 0, stored.Error);
            if (positiveLowerBits < 2)
                Assert.InRange(stored.Error, .5d * float.Epsilon, .75d * float.Epsilon);
        }
    }

    /// <summary>A broad image keeps the existing bound, signed-zero references survive, and overflow stays inadmissible.</summary>
    [Fact]
    public void BroadAndBoundaryDomainsPreserveOriginalAdmission()
    {
        var broad = new Node(Bound.FromBounds(-128, 256), Bound.Exact(1), Bound.Exact(0), .01);
        var stored = broad.StoreFloat32();
        AssertReferenceUnchanged(broad, stored);
        Assert.InRange(stored.Error, 0, broad.Round(Node.Float32RoundingUnit, Node.Float32SubnormalUnit).Error);
        AssertRoundedSamples(broad, stored);
        foreach (var zero in new[] { 0d, BitConverter.Int64BitsToDouble(long.MinValue) })
        {
            var source = Node.Constant(zero);
            var converted = source.StoreFloat32();
            converted.RequireFinite();
            AssertReferenceUnchanged(source, converted);
            Assert.InRange(0d, converted.LowInclusive, converted.HighInclusive);
            Assert.Equal(BitConverter.DoubleToInt64Bits(zero) < 0 ? int.MinValue : 0,
                BitConverter.SingleToInt32Bits((float)zero));
        }
        Node.Constant(float.MaxValue).StoreFloat32().RequireFinite();
        var radius = ((double)float.MaxValue - MathF.BitDecrement(float.MaxValue)) * .5;
        var atOverflow = new Node(Bound.Exact(float.MaxValue), Bound.Exact(0), Bound.Exact(0), radius).StoreFloat32();
        Assert.False(atOverflow.IsFinite);
        Assert.Throws<NotSupportedException>(() => atOverflow.RequireFinite());
        Assert.False(Node.Constant(2d * float.MaxValue).StoreFloat32().IsFinite);
        Assert.False(new Node(Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), double.NaN).StoreFloat32().IsFinite);
    }

    /// <summary>Unequal endpoint contractions preserve one quadratic reference across all three Taylor phases.</summary>
    [Fact]
    public void FullAndEndpointPhasesRetainTheSameIdealPolynomial()
    {
        // f(t) = 1 + beta*t². Its terminal value lies one quarter ulp above a representable Float32.
        var beta = 5 * Math.ScaleB(1d, -25);
        var carried = Math.ScaleB(1d, -30);
        var second = Bound.Exact(2 * beta);
        var full = new Node(Bound.FromBounds(1, 1 + beta), Bound.FromBounds(0, 2 * beta), second, carried);
        var first = new Node(Bound.Exact(1), Bound.Exact(0), second, carried);
        var last = new Node(Bound.Exact(1 + beta), Bound.Exact(2 * beta), second, carried);

        var fullStored = full.StoreFloat32();
        var firstStored = first.StoreFloat32();
        var lastStored = last.StoreFloat32();

        AssertReferenceUnchanged(full, fullStored);
        AssertReferenceUnchanged(first, firstStored);
        AssertReferenceUnchanged(last, lastStored);
        Assert.True(firstStored.Error < lastStored.Error);
        Assert.InRange(firstStored.Error, 0, 1e-12);
        Assert.NotEqual((double)(float)(1 + beta), lastStored.Value.Low);
        AssertRoundedSamples(first, firstStored);
        AssertRoundedSamples(last, lastStored);
        for (var step = 0; step <= 16; step++)
        {
            var time = step / 16d;
            var value = 1 + beta * time * time;
            Assert.InRange(value, fullStored.Value.Low, fullStored.Value.High);
            Assert.InRange(2 * beta * time, fullStored.First.Low, fullStored.First.High);
            Assert.InRange(2 * beta, fullStored.Second.Low, fullStored.Second.High);
            foreach (var offset in new[] { -carried, 0, carried })
                Assert.InRange(Math.Abs((double)(float)(value + offset) - value), 0, fullStored.Error);
        }
    }

    /// <summary>Checks independently executed Float32 stores at a bounded grid of reference values and carried errors.</summary>
    /// <param name="source">Complete pre-store reference and runtime uncertainty.</param>
    /// <param name="stored">Candidate retaining an absolute error relative to that same reference.</param>
    private static void AssertRoundedSamples(Node source, Node stored)
    {
        for (var sample = 0; sample <= 8; sample++)
        {
            var reference = source.Value.Low + (source.Value.High - source.Value.Low) * (sample / 8d);
            foreach (var offset in new[] { -source.Error, 0, source.Error })
                Assert.InRange(Math.Abs((double)(float)(reference + offset) - reference), 0, stored.Error);
        }
    }

    /// <summary>Requires bit-identical ideal value and derivative bounds, including signed-zero endpoints.</summary>
    /// <param name="source">The original smooth Taylor graph.</param><param name="stored">The stored runtime enclosure.</param>
    private static void AssertReferenceUnchanged(Node source, Node stored)
    {
        AssertIntervalBits(source.Value, stored.Value);
        AssertIntervalBits(source.First, stored.First);
        AssertIntervalBits(source.Second, stored.Second);
    }

    /// <summary>Compares both interval endpoints without conflating the two signed-zero bit patterns.</summary>
    /// <param name="expected">Original reference interval.</param><param name="actual">Returned reference interval.</param>
    private static void AssertIntervalBits(Bound expected, Bound actual)
    {
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Low), BitConverter.DoubleToInt64Bits(actual.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.High), BitConverter.DoubleToInt64Bits(actual.High));
    }
}
