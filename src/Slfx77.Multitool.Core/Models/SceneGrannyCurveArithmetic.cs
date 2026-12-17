// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Executes separate finite curve operations with explicit significand rounding and Float32 stores.</summary>
internal readonly struct SceneGrannyCurveArithmetic
{
    private readonly bool _singleSignificand;

    /// <summary>Records whether each operation requires a 24-bit significand instead of binary64 arithmetic.</summary>
    /// <param name="singleSignificand">True for PC24; false for PC53.</param>
    internal SceneGrannyCurveArithmetic(bool singleSignificand)
    {
        _singleSignificand = singleSignificand;
    }

    /// <summary>Adds finite operands and applies the selected operation precision.</summary>
    /// <param name="left">First operand.</param>
    /// <param name="right">Second operand.</param>
    /// <returns>The finite rounded sum.</returns>
    internal double Add(double left, double right)
    {
        return Round(left + right);
    }

    /// <summary>Subtracts finite operands and applies the selected operation precision.</summary>
    /// <param name="left">Minuend.</param>
    /// <param name="right">Subtrahend.</param>
    /// <returns>The finite rounded difference.</returns>
    internal double Subtract(double left, double right)
    {
        return Round(left - right);
    }

    /// <summary>Multiplies finite operands without fusing a subsequent addition.</summary>
    /// <param name="left">First factor.</param>
    /// <param name="right">Second factor.</param>
    /// <returns>The finite rounded product.</returns>
    internal double Multiply(double left, double right)
    {
        return Round(left * right);
    }

    /// <summary>Computes a square root and applies the selected significand precision without a Float32 store.</summary>
    /// <param name="value">The finite nonnegative retained norm.</param>
    /// <returns>The finite rounded square root, retaining its intermediate exponent.</returns>
    /// <exception cref="ArithmeticException">The operand is negative or the result is outside the supported domain.</exception>
    internal double SquareRoot(double value)
    {
        return Round(Math.Sqrt(value));
    }

    /// <summary>Divides without substituting a held value or epsilon for a zero divisor.</summary>
    /// <param name="numerator">The finite numerator.</param>
    /// <param name="denominator">The exact required divisor.</param>
    /// <returns>The finite rounded quotient.</returns>
    /// <exception cref="ArithmeticException">The divisor is zero or the result cannot be represented.</exception>
    [SuppressMessage("Sonar", "S1244",
        Justification = "Native division requires an exact nonzero divisor; an epsilon changes the curve.")]
    internal double Divide(double numerator, double denominator)
    {
        if (denominator == 0)
        {
            throw new ArithmeticException("Granny curve requires a nonzero knot divisor.");
        }

        return Round(numerator / denominator);
    }

    /// <summary>Performs the separately specified Float32 memory store, retaining finite subnormals and signed zero.</summary>
    /// <param name="value">The finite register value before the store.</param>
    /// <returns>The finite stored scalar.</returns>
    /// <exception cref="ArithmeticException">The value cannot be stored as a finite Float32 scalar.</exception>
    internal static float Store(double value)
    {
        var stored = (float)value;
        if (!float.IsFinite(stored))
        {
            throw new ArithmeticException("Granny curve storage is not finite.");
        }

        return stored;
    }

    /// <summary>Rounds a significand without prematurely narrowing the intermediate exponent to Float32.</summary>
    /// <param name="value">The ordered binary64 operation result.</param>
    /// <returns>A finite PC24 or PC53 result, preserving the sign of zero.</returns>
    /// <exception cref="ArithmeticException">A result is nonfinite or a nonzero PC24 intermediate is binary64-subnormal.</exception>
    /// <remarks>
    ///     Time and auxiliary space are constant. PC24 rounds the discarded 29 bits using ties to even;
    ///     it therefore retains very small or large intermediate exponents until an explicit Float32 store.
    /// </remarks>
    internal double Round(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArithmeticException("Granny curve arithmetic is not finite.");
        }

        if (!_singleSignificand)
        {
            return value;
        }

        var bits = BitConverter.DoubleToUInt64Bits(value);
        const ulong sign = 0x8000000000000000;
        var magnitude = bits & ~sign;
        if (magnitude == 0)
        {
            return value;
        }

        if ((magnitude & 0x7ff0000000000000) == 0)
        {
            throw new ArithmeticException("Granny curve intermediate exceeds the portable exponent domain.");
        }

        const ulong remainderMask = (1UL << 29) - 1;
        const ulong half = 1UL << 28;
        var retained = magnitude >> 29;
        var remainder = magnitude & remainderMask;
        if (remainder > half || (remainder == half && (retained & 1) != 0))
        {
            retained++;
        }

        var result = BitConverter.UInt64BitsToDouble((bits & sign) | (retained << 29));
        if (!double.IsFinite(result))
        {
            throw new ArithmeticException("Granny curve rounding is not finite.");
        }

        return result;
    }
}
