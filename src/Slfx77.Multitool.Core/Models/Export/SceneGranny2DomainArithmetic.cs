// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Value = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Uses the existing native range operations while tracking their discrete source domain.</summary>
/// <remarks>
///     The strict mode proves that no interior PC24 operation can produce a rejected nonzero binary64 subnormal.
///     Other finite-range, divisor, square-root and storage checks remain in the original range implementation.
///     Non-strict mode retains its successful-value contract, enabling both public APIs to share one expression graph.
///     All arithmetic nodes have constant time and auxiliary space; no control arrays or sampled grids are allocated.
/// </remarks>
internal readonly struct SceneGranny2DomainArithmetic
{
    private const double MinimumNormal = 2.2250738585072014e-308;
    private readonly SceneGranny2BoundArithmetic _ranges;
    private readonly bool _requireDefinedDomain;
    private readonly bool _pc24;
    private readonly int _fractionBits;

    /// <summary>Retains the original precision and whether every intermediate must have a proved complete domain.</summary>
    /// <param name="precision">The qualified source significand policy.</param>
    /// <param name="requireDefinedDomain">True to refuse intervals whose entire discrete domain cannot be proved valid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The precision is unknown.</exception>
    internal SceneGranny2DomainArithmetic(SceneGranny2Precision precision, bool requireDefinedDomain)
    {
        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        _ranges = new SceneGranny2BoundArithmetic(precision);
        _pc24 = precision == SceneGranny2Precision.Pc24;
        _fractionBits = _pc24 ? 23 : 52;
        _requireDefinedDomain = requireDefinedDomain;
    }

    /// <summary>Adds ranges and retains the finest input grid through exact cancellation and separate rounding.</summary>
    /// <param name="first">First already admitted source operand.</param>
    /// <param name="second">Second operand.</param>
    /// <returns>The original rounded sum image and its output grid.</returns>
    internal Value Add(Value first, Value second)
    {
        var range = _ranges.Add(first.Range, second.Range);
        var quantum = CommonQuantum(first, second);
        return Complete(range, quantum, quantum);
    }

    /// <summary>Subtracts ranges without assuming cancellation cannot create a very small nonzero result.</summary>
    /// <param name="first">The admitted minuend.</param>
    /// <param name="second">The admitted subtrahend.</param>
    /// <returns>The original difference image and shared input grid after rounding.</returns>
    internal Value Subtract(Value first, Value second)
    {
        var range = _ranges.Subtract(first.Range, second.Range);
        var quantum = CommonQuantum(first, second);
        return Complete(range, quantum, quantum);
    }

    /// <summary>Multiplies source grids while retaining all original corner operations and their failures.</summary>
    /// <param name="first">First admitted factor.</param>
    /// <param name="second">Second admitted factor.</param>
    /// <returns>The native product image with the product lattice.</returns>
    internal Value Multiply(Value first, Value second)
    {
        var range = _ranges.Multiply(first.Range, second.Range);
        var quantum = first.QuantumExponent + second.QuantumExponent;
        return Complete(range, quantum, quantum);
    }

    /// <summary>Squares the correlated operand without treating opposite endpoint signs as independent factors.</summary>
    /// <param name="value">The already admitted source value.</param>
    /// <returns>The original self-product image with a doubled grid exponent.</returns>
    internal Value Square(Value value)
    {
        var range = _ranges.Square(value.Range);
        var quantum = 2 * value.QuantumExponent;
        return Complete(range, quantum, quantum);
    }

    /// <summary>Bounds quotient magnitude before deriving the selected precision's output grid.</summary>
    /// <param name="numerator">The admitted numerator, possibly zero.</param>
    /// <param name="denominator">The admitted divisor range, which must exclude zero.</param>
    /// <returns>The original quotient image and a precision-derived dyadic grid.</returns>
    /// <exception cref="NotSupportedException">A divisor contains zero or the whole PC24 domain cannot be proved safe.</exception>
    internal Value Divide(Value numerator, Value denominator)
    {
        var range = _ranges.Divide(numerator.Range, denominator.Range);
        if (numerator.IsZero)
        {
            return new Value(range, 0);
        }

        // |denominator| < 2^upper. The exponent may be 1024; do not construct that power as a double.
        var upper = Math.ILogB(denominator.Range.Magnitude()) + 1;
        var lower = NonzeroLowerPower(numerator) - upper;
        return Complete(range, lower - _fractionBits, lower);
    }

    /// <summary>Bounds the normal square root of each nonnegative finite binary64 input.</summary>
    /// <param name="value">The already admitted nonnegative operand.</param>
    /// <returns>The native square-root image with a precision-derived grid.</returns>
    /// <remarks>A positive binary64 input is at least 2^-1074, so its square root is at least 2^-537.</remarks>
    internal Value SquareRoot(Value value)
    {
        var range = _ranges.SquareRoot(value.Range);
        if (value.IsZero)
        {
            return new Value(range, 0);
        }

        var lower = (int)Math.Floor(NonzeroLowerPower(value) / 2d);
        return Complete(range, lower - _fractionBits, -537);
    }

    /// <summary>Executes the actual finite Float32 store and restores its discrete grid.</summary>
    /// <param name="value">The fully evaluated pre-store source value.</param>
    /// <returns>The original stored image; prior coarse grids remain valid.</returns>
    /// <exception cref="ArithmeticException">An endpoint cannot be stored as a finite Float32 scalar.</exception>
    internal static Value Store(Value value)
    {
        var range = SceneGranny2BoundArithmetic.Store(value.Range);
        return new Value(range, IsZero(range) ? 0 : Math.Max(value.QuantumExponent, -149));
    }

    /// <summary>Negates an already admitted range exactly, with no new source rounding operation.</summary>
    /// <param name="value">The source range with its existing grid.</param>
    /// <returns>The sign-reversed range with unchanged grid metadata.</returns>
    internal static Value Negate(Value value)
    {
        return new Value(SceneGranny2BoundArithmetic.Negate(value.Range), value.QuantumExponent);
    }

    /// <summary>Unions admitted branch outcomes without selecting an unproved branch or imposing new precision.</summary>
    /// <param name="first">One admitted branch image.</param>
    /// <param name="second">The other admitted image.</param>
    /// <returns>The existing range union and the finest nonzero branch grid.</returns>
    internal static Value Union(Value first, Value second)
    {
        return new Value(SceneGranny2BoundArithmetic.Union(first.Range, second.Range), CommonQuantum(first, second));
    }

    /// <summary>Admits each primitive before publishing its rounded image and precision-derived grid.</summary>
    /// <param name="range">Successful extrema from the existing monotone or corner calculation.</param>
    /// <param name="quantum">A proved output grid, before applying the rounded format's universal floor.</param>
    /// <param name="nonzeroLowerPower">A lower power-of-two magnitude for any nonzero exact primitive result.</param>
    /// <returns>The original image with valid metadata for the next expression node.</returns>
    /// <exception cref="NotSupportedException">Interior PC24 binary64-subnormal arithmetic cannot be excluded.</exception>
    /// <remarks>
    ///     Zero-only or sign-separated successful endpoint images prove safety independently of the lattice.
    ///     This is valid only after every ancestor operation has been admitted; later zero stores cannot excuse a failure.
    /// </remarks>
    private Value Complete(Bound range, int quantum, int nonzeroLowerPower)
    {
        var zero = IsZero(range);
        var minimum = MinimumAbsolute(range);
        if (_requireDefinedDomain && _pc24 && nonzeroLowerPower < -1022 && !zero && minimum < MinimumNormal)
        {
            throw new NotSupportedException(
                "The Granny 2 source interval cannot exclude rejected interior PC24 subnormal arithmetic.");
        }

        if (zero)
        {
            return new Value(range, 0);
        }

        var outputQuantum = Math.Max(quantum, _pc24 ? -1045 : -1074);
        if (minimum > 0)
        {
            outputQuantum = Math.Max(outputQuantum, Math.ILogB(minimum) - _fractionBits);
        }

        return new Value(range, outputQuantum);
    }

    /// <summary>Finds a valid nonzero magnitude floor from the input grid and any separated range.</summary>
    /// <param name="value">An admitted nonzero-capable operand.</param>
    /// <returns>An exponent L for which every nonzero operand has magnitude at least 2^L.</returns>
    private static int NonzeroLowerPower(Value value)
    {
        var minimum = MinimumAbsolute(value.Range);
        return minimum > 0 ? Math.Max(value.QuantumExponent, Math.ILogB(minimum)) : value.QuantumExponent;
    }

    /// <summary>Retains a common grid for addition or branch union without letting exact zero degrade it.</summary>
    /// <param name="first">First admitted range.</param>
    /// <param name="second">Second admitted range.</param>
    /// <returns>The nonzero operand's grid or the minimum exponent of both grids.</returns>
    private static int CommonQuantum(Value first, Value second)
    {
        if (first.IsZero)
        {
            return second.QuantumExponent;
        }

        return second.IsZero ? first.QuantumExponent : Math.Min(first.QuantumExponent, second.QuantumExponent);
    }

    /// <summary>Finds a magnitude separated from zero, or zero when the hull can cross it.</summary>
    /// <param name="range">A finite ordered interval.</param>
    /// <returns>The smallest possible magnitude in the interval.</returns>
    private static double MinimumAbsolute(Bound range)
    {
        if (range.Low > 0)
        {
            return range.Low;
        }

        return range.High < 0 ? -range.High : 0;
    }

    /// <summary>Recognizes a zero-only image without discarding either endpoint's sign bit.</summary>
    /// <param name="range">The existing rounded operation image.</param>
    /// <returns>True when every attainable numeric value must be zero.</returns>
    private static bool IsZero(Bound range)
    {
        return range.Low.Equals(0d) && range.High.Equals(0d);
    }
}
