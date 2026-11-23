// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Value = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks discrete-domain admission where finite endpoint arithmetic alone is insufficient.</summary>
public sealed class SceneGranny2DomainArithmeticTests
{
    /// <summary>Small cancellation and squared interiors remain rejected even when every range endpoint succeeds.</summary>
    [Fact]
    public void InteriorSubnormalResultsCannotHideBehindSuccessfulExtrema()
    {
        var strict = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, true);
        var loose = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, false);
        var tiny = new Value(Bound.FromBounds(0, Math.ScaleB(1, -500)), -520);
        Assert.True(loose.Square(tiny).High > 0);
        Assert.Throws<NotSupportedException>(() => strict.Square(tiny));

        var normal = Math.ScaleB(1, -1022);
        var values = new Value(Bound.FromBounds(normal, 2 * normal), -1045);
        Assert.Equal(0, loose.Subtract(values, Value.Exact(normal)).Low);
        Assert.Throws<NotSupportedException>(() => strict.Subtract(values, Value.Exact(normal)));
        // This admitted grid actually contains the interior pair whose difference fails native PC24.
        var arithmetic = new SceneGrannyCurveArithmetic(true);
        Assert.Throws<ArithmeticException>(() => arithmetic.Subtract(normal + Math.ScaleB(1, -1045), normal));
    }

    /// <summary>A separated result can prove safety even when the operand grid alone is too fine.</summary>
    [Fact]
    public void SeparatedRangesAdmitNormalResultsWithoutInventingEndpointGrids()
    {
        var strict = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, true);
        var values = new Value(Bound.FromBounds(Math.ScaleB(1, -300), Math.ScaleB(1, -299)), -520);
        var squared = strict.Square(values);
        Assert.Equal(Math.ScaleB(1, -600), squared.Low);
        Assert.Equal(Math.ScaleB(1, -598), squared.High);
        var normal = Math.ScaleB(1, -1022);
        Assert.Equal(normal, strict.Divide(Value.Exact(normal), Value.Exact(1)).Low);
    }

    /// <summary>Division-specific admission retains tiny interior failures independently of the square operation.</summary>
    [Fact]
    public void DivisionCannotHideSubnormalInteriorBetweenZeroAndNormalExtrema()
    {
        var numerator = Value.StoredRange(0, MathF.ScaleB(1, -100));
        var denominator = Value.Exact(Math.ScaleB(1, 900));
        var strict = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, true);
        var pc53 = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc53, true);
        Assert.Throws<NotSupportedException>(() => strict.Divide(numerator, denominator));
        var allowed = pc53.Divide(numerator, denominator);
        Assert.Equal(0, allowed.Low);
        Assert.Equal(Math.ScaleB(1, -1000), allowed.High);
        var actual = new SceneGrannyCurveArithmetic(false).Divide(float.Epsilon, denominator.Low);
        Assert.Equal(Math.ScaleB(1, -1049), actual);
        Assert.InRange(actual, allowed.Low, allowed.High);
    }

    /// <summary>Underflow entirely to zero is valid, and the minimum binary64 input has a normal square root.</summary>
    [Fact]
    public void ExactZeroUnderflowAndSubnormalSquareRootRemainValid()
    {
        var strict = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, true);
        var epsilon = Value.Exact(double.Epsilon);
        Assert.True(strict.Multiply(epsilon, epsilon).IsZero);
        Assert.Equal(Math.ScaleB(1, -537), strict.SquareRoot(epsilon).Low);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(strict.SquareRoot(Value.Exact(-0d)).Low));
        Assert.Throws<NotSupportedException>(() => strict.Divide(Value.Exact(0), Value.Exact(0)));
    }

    /// <summary>Exact constants and nonarithmetic sign/branch operations keep their finer binary64 grid.</summary>
    [Fact]
    public void ConstantsAndBranchOperationsDoNotAcquireRoundedPrecisionPrematurely()
    {
        var epsilon = Value.Exact(double.Epsilon);
        Assert.Equal(-1074, epsilon.QuantumExponent);
        var negative = SceneGranny2DomainArithmetic.Negate(epsilon);
        Assert.Equal(-double.Epsilon, negative.Low);
        Assert.Equal(-1074, negative.QuantumExponent);
        var union = SceneGranny2DomainArithmetic.Union(epsilon, Value.Exact(0));
        Assert.Equal(-1074, union.QuantumExponent);
        Assert.Equal(0, union.Low);
        Assert.Equal(double.Epsilon, union.High);
        Assert.Throws<ArgumentException>(() => Value.FromStoredRange(Bound.Exact(double.Epsilon)));
    }

    /// <summary>
    ///     Stored metadata retains zero signs and permits actual Float32 subnormals without treating them as binary64
    ///     failures.
    /// </summary>
    [Fact]
    public void StoredGridsAndSignedZerosPreserveOriginalFormats()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var values = Value.StoredRange(negativeZero, 0);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(values.Low));
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(values.High));
        var stored = SceneGranny2DomainArithmetic.Store(Value.Exact(float.Epsilon));
        Assert.Equal(float.Epsilon, stored.Low);
        Assert.Equal(-149, stored.QuantumExponent);
        Assert.Equal(float.Epsilon, Value.FromStoredRange(stored.Range).Low);
        Assert.Throws<ArgumentOutOfRangeException>(() => Value.Exact(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Value.StoredRange(1, 0));
    }
}
