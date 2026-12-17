// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Shares native rounding allowances and conservative intersections for already admitted Granny 2 images.</summary>
/// <remarks>
///     These constant-time helpers do not replace source-domain admission or choose a source expression.
///     Callers supply the original operation graph and an independently justified equivalent reference.
/// </remarks>
internal static class SceneGranny2ImageRefinement
{
    private const double Binary64Unit = 1d / 9007199254740992;
    private const double Pc24Unit = 1d / 16777216;

    /// <summary>Seeds an actual rounded value as the reference input without recharging its preceding source execution.</summary>
    /// <param name="value">An admitted actual value image.</param>
    /// <returns>A value-only node with no derivatives or prior execution error.</returns>
    internal static Node ExactImage(Bound value)
    {
        return new Node(value, Bound.Exact(0), Bound.Exact(0), 0);
    }

    /// <summary>Accounts for binary64 evaluation followed, in PC24, by the separately rounded 24-bit significand.</summary>
    /// <param name="value">The exact-real operation and all preceding carried losses.</param>
    /// <param name="precision">The original native precision policy.</param>
    /// <returns>A finite operation enclosure with both applicable rounding steps included.</returns>
    /// <exception cref="NotSupportedException">The optional arithmetic allowance is not finite.</exception>
    /// <remarks>
    ///     PC24 retains the binary64 exponent. Its original graph has already rejected nonzero binary64
    ///     subnormal intermediates, so the significand-only rounding needs no Float32 underflow allowance.
    ///     The binary64 operation still retains its own gradual-underflow allowance in either precision.
    ///     After finite admission, the complete binary64 runtime interval supplies a monotone PC24 result image.
    ///     Its distance from the unchanged ideal reference can tighten the generic error without altering derivatives.
    ///     Unavailable endpoint arithmetic retains the original allowance; this never replaces original-domain admission.
    /// </remarks>
    internal static Node Round(Node value, SceneGranny2Precision precision)
    {
        var binary64 = value.Round(Binary64Unit, double.Epsilon);
        var result = precision == SceneGranny2Precision.Pc24 ? binary64.Round(Pc24Unit, 0) : binary64;
        result.RequireFinite();
        if (precision != SceneGranny2Precision.Pc24)
        {
            return result;
        }

        var low = binary64.LowInclusive;
        var high = binary64.HighInclusive;
        // Outward bounds around zero can be binary64 subnormals even after the actual source
        // execution was admitted. The optional PC24 endpoint kernel rejects these values;
        // retain the same fallback directly instead of throwing for each zero-valued operation.
        if (double.IsSubnormal(low) || double.IsSubnormal(high))
        {
            return result;
        }

        try
        {
            var arithmetic = new SceneGrannyCurveArithmetic(true);
            var image = Bound.FromBounds(arithmetic.Round(low), arithmetic.Round(high));
            var error = (image - value.Value).Magnitude();
            return new Node(value.Value, value.First, value.Second, Math.Min(result.Error, error));
        }
        catch (ArithmeticException)
        {
            return result;
        }
    }

    /// <summary>
    ///     Retains an exact Float32 store of an explicitly precision-rounded native register when its full range proves
    ///     representability.
    /// </summary>
    /// <param name="value">
    ///     The completed result of Round at the supplied precision, never an unrounded node inferred from its
    ///     endpoints.
    /// </param>
    /// <param name="precision">The original operation precision that produced this register.</param>
    /// <returns>The original admitted store, optionally with the unchanged incoming runtime error as a second bound.</returns>
    /// <remarks>
    ///     Original store admission always runs first. A PC24 register has at most 24 significand bits; every such
    ///     value within either normal Float32 half-line, or exactly zero, is already representable by Float32.
    ///     Its store therefore adds no error. The full widened runtime range must establish that premise, including
    ///     incoming error; ideal endpoints alone are insufficient. PC53, subnormal, zero-crossing and overflowing
    ///     domains retain the complete original store proof. This constant-time refinement changes no reference,
    ///     derivatives, native operation, store, rounding mode or domain admission, and allocates no retained state.
    /// </remarks>
    internal static Node StoreRoundedRegister(Node value, SceneGranny2Precision precision)
    {
        var original = value.StoreFloat32();
        if (precision != SceneGranny2Precision.Pc24 || !original.IsFinite || !value.IsFinite)
        {
            return original;
        }

        const double minimumNormal = 1.1754943508222875E-38;
        var zero = value.Error.Equals(0d) && value.Value.Low.Equals(0d) && value.Value.High.Equals(0d);
        var low = value.LowInclusive;
        var high = value.HighInclusive;
        var normal = (low >= minimumNormal && high <= float.MaxValue) ||
                     (low >= -float.MaxValue && high <= -minimumNormal);
        if (!zero && !normal)
        {
            return original;
        }

        return new Node(value.Value, value.First, value.Second, Math.Min(original.Error, value.Error));
    }

    /// <summary>
    ///     Intersects independently proved images without changing the original discrete source grid or tied endpoint
    ///     bits.
    /// </summary>
    /// <param name="original">The original admitted operation image.</param>
    /// <param name="reference">An equivalent exact-real expression enclosing the same source inputs.</param>
    /// <param name="error">The complete original subgraph's rounding allowance relative to that expression.</param>
    /// <returns>The tighter finite image, or the original when optional enclosure arithmetic cannot prove an intersection.</returns>
    internal static Domain Intersect(Domain original, Bound reference, double error)
    {
        var candidate = reference + Bound.Around(0, error);
        if (!double.IsFinite(candidate.Low) || !double.IsFinite(candidate.High))
        {
            return original;
        }

        var low = candidate.Low > original.Low ? candidate.Low : original.Low;
        var high = candidate.High < original.High ? candidate.High : original.High;
        return low <= high ? new Domain(Bound.FromBounds(low, high), original.QuantumExponent) : original;
    }
}
