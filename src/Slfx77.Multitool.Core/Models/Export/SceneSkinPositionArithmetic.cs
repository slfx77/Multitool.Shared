// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Uses the existing scalar error algebra for explicitly declared skin point and blend schedules.</summary>
internal static class SceneSkinPositionArithmetic
{
    internal const double DoubleRoundoff = 1d / 9007199254740992;
    private const double MinimumNormalFloat = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Bounds the exact change between two finite stored weights without widening an unchanged value.</summary>
    /// <param name="source">Original Float32 weight.</param>
    /// <param name="destination">Actual written Float32 weight.</param>
    /// <returns>Zero for identical numeric weights, otherwise an outward absolute difference.</returns>
    internal static double WeightChange(float source, float destination)
    {
        return SignedWeightChange(source, destination).Magnitude();
    }

    /// <summary>Retains the signed exact change between finite stored weights for paired palette coefficients.</summary>
    /// <param name="source">Original Float32 weight.</param>
    /// <param name="destination">Actual written Float32 weight.</param>
    /// <returns>Exact zero for identical weights, otherwise an outward enclosure of destination minus source.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "This compares exact finite stored weights, including equal signed zeros; a tolerance would erase real conversion error.")]
    internal static Bound SignedWeightChange(float source, float destination)
    {
        return source.Equals(destination) ? Bound.Exact(0) : Bound.Exact(destination) - Bound.Exact(source);
    }

    /// <summary>Evaluates the source's ordered binary64 dot; products of two actual Float32 operands are exact in binary64.</summary>
    internal static Scalar SourceDot(ReadOnlySpan<Scalar> point, ReadOnlySpan<Scalar> palette, int axis)
    {
        var value = point[0].Multiply(palette[axis]);
        value = value.Add(point[1].Multiply(palette[4 + axis])).Round(DoubleRoundoff, double.Epsilon);
        value = value.Add(point[2].Multiply(palette[8 + axis])).Round(DoubleRoundoff, double.Epsilon);
        return value.Add(palette[12 + axis]).Round(DoubleRoundoff, double.Epsilon);
    }

    /// <summary>Bounds a binary32 four-term dot under arbitrary association, fused subsets and optional denormal flushing.</summary>
    /// <param name="point">Four exact position lanes, ending in one.</param>
    /// <param name="palette">Sixteen row-major components, or twelve components addressed by stride three.</param>
    /// <param name="axis">Output coordinate.</param>
    /// <param name="stride">Four for a palette, three for a blended matrix.</param>
    internal static Scalar DestinationDot(ReadOnlySpan<Scalar> point, ReadOnlySpan<Scalar> palette, int axis,
        int stride = 4)
    {
        var sum = Scalar.Constant(0);
        double magnitude = 0;
        Span<Scalar> operands = stackalloc Scalar[4];
        for (var row = 0; row < 4; row++)
        {
            operands[row] = palette[row * stride + axis];
            var term = stride == 4
                ? MultiplyStoredFloat(point[row], operands[row])
                : MultiplyFloat(point[row], operands[row]);
            sum = sum.Add(term);
            magnitude = SceneHierarchyArithmetic.Sum(magnitude, Magnitude(term));
        }

        var result = FinishFloatSum(sum, magnitude, 4);
        if (stride == 4)
        {
            // The unchanged generic pass admitted every product and the full sum first. The subset
            // proof charges only new rounding over actual stored operands; inherited operand errors
            // are propagated independently without introducing another reference or execution order.
            var exact = Scalar.Constant(0);
            for (var row = 0; row < 4; row++)
            {
                exact = exact.Add(point[row].Multiply(operands[row]));
            }

            var arithmetic = SceneHierarchyDotArithmetic.EncloseWithinCells(point, operands);
            var candidate = Sum(exact.Error, arithmetic);
            if (double.IsFinite(candidate))
            {
                result = new Scalar(result.Value, result.First, result.Second, Math.Min(result.Error, candidate));
            }
        }

        // Preserve the old finite admission and broad fused-operation profile. Blended matrix operands
        // may remain unrounded; neither this optional dot nor its following weighted reduction must store.
        if (SceneHierarchyFloatImages.TryIntermediateError(point, operands, result, stride == 4, out var error))
        {
            result = new Scalar(result.Value, result.First, result.Second, Math.Min(result.Error, error));
        }

        return result;
    }

    /// <summary>Charges one correctly rounded binary32 product and optional input/output denormal flushing.</summary>
    internal static Scalar MultiplyFloat(Scalar first, Scalar second)
    {
        var value = first.Multiply(second);
        var left = Magnitude(first);
        var right = Magnitude(second);
        var inputLoss = Sum(Product(MinimumNormalFloat, Sum(left, right)),
            Product(MinimumNormalFloat, MinimumNormalFloat));
        var error = Sum(inputLoss, Sum(Product(Scalar.Float32RoundingUnit,
            Sum(Product(left, right), inputLoss)), MinimumNormalFloat));
        var result = new Scalar(value.Value, value.First, value.Second, Sum(value.Error, error));
        RequireFloat(result);
        return result;
    }

    /// <summary>Retains exact zero and signed-unit products when both actual operands are stored Float32 values.</summary>
    /// <param name="first">First stored operand, with its complete reference and conversion error.</param>
    /// <param name="second">Second stored operand, with the same storage premise.</param>
    /// <returns>The original finite product proof, optionally refined by exact copying, negation or zero.</returns>
    /// <remarks>
    ///     All original overflow checks run first. Signed-unit multiplication introduces no normal rounding;
    ///     input and output denormal flushing remain covered. This must not be used for an unrounded fused intermediate.
    /// </remarks>
    internal static Scalar MultiplyStoredFloat(Scalar first, Scalar second)
    {
        var original = MultiplyFloat(first, second);
        if (SceneHierarchyArithmetic.IsRuntimeConstant(first, 0) ||
            SceneHierarchyArithmetic.IsRuntimeConstant(second, 0))
        {
            return new Scalar(original.Value, original.First, original.Second,
                Math.Min(original.Error, original.Value.Magnitude()));
        }

        if (!SceneHierarchyArithmetic.IsRuntimeConstant(first, 1) &&
            !SceneHierarchyArithmetic.IsRuntimeConstant(first, -1) &&
            !SceneHierarchyArithmetic.IsRuntimeConstant(second, 1) &&
            !SceneHierarchyArithmetic.IsRuntimeConstant(second, -1))
        {
            return original;
        }

        var exactProduct = first.Multiply(second);
        return new Scalar(original.Value, original.First, original.Second,
            Math.Min(original.Error, Sum(exactProduct.Error, 2 * MinimumNormalFloat)));
    }

    /// <summary>Bounds every association of a completed term sum without allocating or storing its individual terms.</summary>
    /// <param name="sum">Exact-real sum with all operand, multiplication and conversion errors.</param>
    /// <param name="magnitude">Sum of every actual term magnitude, including its already propagated errors.</param>
    /// <param name="count">Number of terms, including zero slots that a destination may evaluate or skip.</param>
    internal static Scalar FinishFloatSum(Scalar sum, double magnitude, int count)
    {
        double rounding = 0;
        // gamma bounds arbitrary reduction orders in O(1); the numerator covers at most count additions,
        // including an implementation that begins with zero. Every addition may flush two inputs and its output.
        var operations = Math.Max(0, count);
        var product = Bound.Exact(operations) * Bound.Exact(Scalar.Float32RoundingUnit);
        if (!(product.High < 1))
        {
            throw new NotSupportedException("The skin reduction exceeds its finite arithmetic domain.");
        }

        if (operations > 0)
        {
            var absolute = Bound.Exact(operations) * Bound.Exact(3 * MinimumNormalFloat);
            rounding = ((product * Bound.Exact(magnitude) + absolute) / (Bound.Exact(1) - product)).High;
        }

        RequireFloatMagnitude(Sum(magnitude, rounding));
        var result = new Scalar(sum.Value, sum.First, sum.Second, Sum(sum.Error, rounding));
        RequireFloat(result);
        return result;
    }

    /// <summary>Refines normal reduction rounding when validated written weights prove some terms exactly zero.</summary>
    /// <param name="sum">The original reference sum with every operand, product and conversion error retained.</param>
    /// <param name="magnitude">The original sum of term magnitudes, including inherited errors.</param>
    /// <param name="count">All retained slots, including zero-weight identities and evaluated zero products.</param>
    /// <param name="activeCount">Number of written weights that are not exactly zero; subnormal weights count as active.</param>
    /// <returns>The original proof with an optionally smaller normal rounding allowance.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The active count is negative or exceeds the full count.</exception>
    /// <exception cref="NotSupportedException">Original full-count arithmetic or finite admission fails.</exception>
    /// <remarks>
    ///     Full-count admission runs first. Zero-only subtrees contribute exact zero; adding zero to
    ///     a stored normal result is exact. At most activeCount normal roundings remain, including a possible
    ///     final store for a fused intermediate. Every original input/output flushing allowance is retained,
    ///     even for zero slots. The caller must prove zero terms from validated actual weights, not from
    ///     cancellation, small magnitudes, or source weights that differ from their written counterparts.
    ///     Work and auxiliary storage are constant.
    /// </remarks>
    internal static Scalar FinishSparseFloatSum(Scalar sum, double magnitude, int count, int activeCount)
    {
        if (activeCount < 0 || activeCount > count)
        {
            throw new ArgumentOutOfRangeException(nameof(activeCount));
        }

        var original = FinishFloatSum(sum, magnitude, count);
        if (activeCount == count)
        {
            return original;
        }

        var product = Bound.Exact(activeCount) * Bound.Exact(Scalar.Float32RoundingUnit);
        var absolute = Bound.Exact(count) * Bound.Exact(3 * MinimumNormalFloat);
        var rounding = ((product * Bound.Exact(magnitude) + absolute) / (Bound.Exact(1) - product)).High;
        return new Scalar(original.Value, original.First, original.Second,
            Math.Min(original.Error, Sum(sum.Error, rounding)));
    }

    /// <summary>Retains one completed stored-palette dot without charging redundant normal unit-weight operations.</summary>
    /// <param name="dot">
    ///     The completed DestinationDot over actual stored palette operands, including any carried operand
    ///     errors.
    /// </param>
    /// <param name="count">All validated influence slots, including unchanged zero-weight identities.</param>
    /// <returns>The dot error plus unit-copy flushing and the original full-slot reduction flushing allowance.</returns>
    /// <exception cref="NotSupportedException">The supplied dot or full-count arithmetic cannot be proved finite.</exception>
    /// <remarks>
    ///     The caller must first complete both original finite grouping proofs and establish exactly one matching
    ///     source/written +1 weight with every other weight exactly zero. A destination-only caller instead establishes
    ///     that premise for its written weights and retains its independent source proof. A weighted matrix then retains each
    ///     stored
    ///     palette component or its flushed subnormal zero; DestinationDot already covers both operand choices.
    ///     Weighted-point multiplication by one and zero additions require no further normal rounding: a stored dot
    ///     stays stored, and a fused raw dot requires only the final store already covered by DestinationDot.
    ///     Possible unit-copy input/output flushing and every original reduction slot remain charged. This does not
    ///     apply to arbitrary single nonzero weights, a source comparison with changed weights, or an unqualified continuous
    ///     matrix operand.
    ///     Work and auxiliary storage are constant; source arithmetic and every carried dot error are not changed.
    /// </remarks>
    internal static double SingleUnitInfluenceError(Scalar dot, int count)
    {
        if (count is < 1 or > SceneSkinPositionCertificate.MaximumInfluences)
        {
            throw new NotSupportedException("Single-unit skin refinement requires a validated influence count.");
        }

        RequireFloat(dot);
        var flushing = FinishSparseFloatSum(Scalar.Constant(0), 0, count, 1).Error;
        return Sum(dot.Error, Sum(2 * MinimumNormalFloat, flushing));
    }

    /// <summary>Bounds actual magnitude relative to the common exact-real reference.</summary>
    internal static double Magnitude(Scalar value)
    {
        return Sum(value.Value.Magnitude(), value.Error);
    }

    /// <summary>Adds nonnegative error bounds with exact-zero handling.</summary>
    internal static double Sum(double first, double second)
    {
        return SceneHierarchyArithmetic.Sum(first, second);
    }

    /// <summary>Multiplies nonnegative bounds outward without introducing noise for an exact zero.</summary>
    internal static double Product(double first, double second)
    {
        return first <= 0 || second <= 0 ? 0 : (Bound.Exact(first) * Bound.Exact(second)).High;
    }

    /// <summary>Rejects a possibly nonfinite scalar or actual binary32 result.</summary>
    internal static void RequireFloat(Scalar value)
    {
        value.RequireFinite();
        RequireFloatMagnitude(Magnitude(value));
    }

    /// <summary>Rejects possible finite-range overflow before publishing a destination certificate.</summary>
    private static void RequireFloatMagnitude(double value)
    {
        if (!double.IsFinite(value) || value > float.MaxValue)
        {
            throw new NotSupportedException("Skin position arithmetic has no finite binary32 enclosure.");
        }
    }
}
