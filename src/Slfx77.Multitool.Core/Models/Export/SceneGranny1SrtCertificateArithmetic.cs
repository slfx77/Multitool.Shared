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
    internal static Node Add(Node first, Node second) => Round(first.Add(second));

    /// <summary>Subtracts in binary64, rejecting nonfinite intermediate enclosures.</summary>
    /// <param name="first">The minuend and its carried runtime error.</param>
    /// <param name="second">The subtrahend and its carried runtime error.</param>
    /// <returns>The enclosed rounded difference.</returns>
    internal static Node Subtract(Node first, Node second) => Round(first.Subtract(second));

    /// <summary>Multiplies in binary64 without fusing the following sum or adding a Float32 store.</summary>
    /// <param name="first">The first operand and its carried runtime error.</param>
    /// <param name="second">The second operand and its carried runtime error.</param>
    /// <returns>The enclosed rounded product.</returns>
    internal static Node Multiply(Node first, Node second) => Round(first.Multiply(second));

    /// <summary>Divides by an exact retained binary64 constant, with no zero-divisor substitution.</summary>
    /// <param name="value">The numerator's reference and runtime envelope.</param>
    /// <param name="divisor">The actual finite nonzero source-knot difference.</param>
    /// <returns>The enclosing quotient and derivatives in the same source-time domain.</returns>
    [SuppressMessage("Sonar", "S1244", Justification = "Only an exactly zero source divisor is forbidden; no epsilon policy is inferred.")]
    internal static Node Divide(Node value, double divisor)
    {
        if (!double.IsFinite(divisor) || divisor == 0)
            throw new NotSupportedException("A Granny SRT certificate requires a finite nonzero source divisor.");
        var positive = Bound.Exact(Math.Abs(divisor));
        var sign = Bound.Exact(divisor < 0 ? -1 : 1);
        return Round(new Node((value.Value / positive) * sign, (value.First / positive) * sign,
            (value.Second / positive) * sign, (Bound.Exact(value.Error) / positive).High));
    }

    /// <summary>Charges exactly one declared Float32 storage boundary after its separately charged arithmetic.</summary>
    /// <param name="value">The un-stored reference and preceding runtime error.</param>
    /// <returns>The finite stored result envelope.</returns>
    internal static Node Store(Node value)
    {
        var result = value.StoreFloat32();
        result.RequireFinite();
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
