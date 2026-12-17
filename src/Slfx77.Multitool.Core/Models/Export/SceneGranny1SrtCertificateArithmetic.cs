// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Applies the qualified binary64 and Float32-store schedule to the existing scalar Taylor arithmetic.</summary>
internal static class SceneGranny1SrtCertificateArithmetic
{
    private const double Binary64Unit = 1d / 9007199254740992;

    /// <summary>Adds in binary64, rejecting nonfinite intermediate enclosures.</summary>
    /// <param name="first">The first operand and its carried runtime error.</param>
    /// <param name="second">The second operand and its carried runtime error.</param>
    /// <returns>The enclosed rounded sum.</returns>
    internal static Node Add(Node first, Node second)
    {
        return Round(first.Add(second));
    }

    /// <summary>Subtracts in binary64, rejecting nonfinite intermediate enclosures.</summary>
    /// <param name="first">The minuend and its carried runtime error.</param>
    /// <param name="second">The subtrahend and its carried runtime error.</param>
    /// <returns>The enclosed rounded difference.</returns>
    internal static Node Subtract(Node first, Node second)
    {
        return Round(first.Subtract(second));
    }

    /// <summary>Multiplies in binary64 without fusing the following sum or adding a Float32 store.</summary>
    /// <param name="first">The first operand and its carried runtime error.</param>
    /// <param name="second">The second operand and its carried runtime error.</param>
    /// <returns>The enclosed rounded product.</returns>
    internal static Node Multiply(Node first, Node second)
    {
        return Round(first.Multiply(second));
    }

    /// <summary>Divides by an exact retained binary64 constant, with no zero-divisor substitution.</summary>
    /// <param name="value">The numerator's reference and runtime envelope.</param>
    /// <param name="divisor">The actual finite nonzero source-knot difference.</param>
    /// <returns>The enclosing quotient and derivatives in the same source-time domain.</returns>
    [SuppressMessage("Sonar", "S1244",
        Justification = "Only an exactly zero source divisor is forbidden; no epsilon policy is inferred.")]
    internal static Node Divide(Node value, double divisor)
    {
        if (!double.IsFinite(divisor) || divisor == 0)
        {
            throw new NotSupportedException("A Granny SRT certificate requires a finite nonzero source divisor.");
        }

        var positive = Bound.Exact(Math.Abs(divisor));
        var sign = Bound.Exact(divisor < 0 ? -1 : 1);
        return Round(new Node(value.Value / positive * sign, value.First / positive * sign,
            value.Second / positive * sign, (Bound.Exact(value.Error) / positive).High));
    }

    /// <summary>Bounds one Float32 store, retaining a unique rounded image when the complete runtime input proves it.</summary>
    /// <param name="value">The un-stored reference and preceding runtime error.</param>
    /// <returns>The unchanged reference and derivatives with a finite stored-result error allowance.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only equal rounded interval endpoints prove one Float32 numeric image; an epsilon could erase a real storage transition.")]
    internal static Node Store(Node value)
    {
        var result = value.StoreFloat32();
        result.RequireFinite();
        // A fixed binade's half spacing is an absolute round-to-nearest bound. Unlike u*|x|,
        // it does not grow across that binade or charge a full subnormal when half suffices.
        // Include every carried input error when choosing the maximum spacing.
        var noise = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(value.LowInclusive, value.HighInclusive);
        var storedError = (Bound.Exact(value.Error) + Bound.Exact(noise)).High;
        result = new Node(result.Value, result.First, result.Second, Math.Min(result.Error, storedError));
        var low = (float)value.LowInclusive;
        var high = (float)value.HighInclusive;
        if (low == high)
        {
            // The generic store above has already proved finite input and finite endpoint images. Monotone
            // round-to-nearest then sends the entire runtime interval, including every preceding arithmetic
            // error, to this same Float32 value. Its distance from the original reference encloses the complete
            // stored error; do not retain fictitious independent relative noise after that contraction.
            // Reference derivatives remain those of the unrounded expression. Signed zero is numerically
            // identical in this component-error proof, which does not certify sign-bit preservation.
            var error = (Bound.Exact(low) - value.Value).Magnitude();
            if (double.IsFinite(error))
            {
                return new Node(result.Value, result.First, result.Second, Math.Min(result.Error, error));
            }
        }

        return result;
    }

    /// <summary>Charges one binary64 operation with gradual-underflow allowance before a later operation can hide overflow.</summary>
    /// <param name="value">The reference and propagated operand error before this operation's rounding.</param>
    /// <returns>A finite enclosed rounded result.</returns>
    private static Node Round(Node value)
    {
        var result = value.Round(Binary64Unit, double.Epsilon);
        result.RequireFinite();
        return result;
    }
}
