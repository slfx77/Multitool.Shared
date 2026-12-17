// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses stored affine dot products with explicit Float32 images for every reduction order.</summary>
/// <remarks>
///     Leaf operands are already finite Float32 values. Each subset admits both exact and stored intermediate
///     results, covering unfused arithmetic and fused subsets. Hierarchy results must store; skin intermediates
///     may retain their raw result and continuous blended operands. Optional denormal input/output flushing is
///     included throughout. Sixteen stack entries give fixed work and storage per dot;
///     the resulting image does not replace the caller's ideal reference, derivatives or finite-domain checks.
/// </remarks>
internal static class SceneHierarchyFloatImages
{
    private const double MinimumNormal = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Bounds a mandatory stored dot image against the complete original exact-real reference.</summary>
    /// <param name="local">Sixteen local references and errors enclosing actual stored Float32 operands.</param>
    /// <param name="parent">Sixteen parent operands including their complete inherited uncertainty.</param>
    /// <param name="row">Local row from zero through three.</param>
    /// <param name="column">Parent column from zero through two.</param>
    /// <param name="reference">Original ideal dot, retained unchanged by the caller.</param>
    /// <param name="error">Receives a finite full-image deviation only when every optional operation is bounded.</param>
    /// <returns>Whether the optional image proof succeeds; false preserves the caller's existing bound.</returns>
    internal static bool TryError(Scalar[] local, Scalar[] parent, int row, int column, Scalar reference,
        out double error)
    {
        Span<Scalar> left = stackalloc Scalar[4];
        Span<Scalar> right = stackalloc Scalar[4];
        for (var lane = 0; lane < 4; lane++)
        {
            left[lane] = local[row * 4 + lane];
            right[lane] = parent[lane * 4 + column];
        }

        return TryDotError(left, right, reference, true, true, out error);
    }

    /// <summary>Retains the actual stored image of one standard affine dot without rebasing its caller's reference.</summary>
    /// <param name="local">Sixteen actual local operand envelopes.</param>
    /// <param name="parent">Sixteen actual parent envelopes.</param>
    /// <param name="row">Local row.</param>
    /// <param name="column">Parent column.</param>
    /// <param name="image">Receives the complete stored result image, including optional denormal flushing.</param>
    /// <returns>False if the optional image proof cannot establish finite stored arithmetic.</returns>
    internal static bool TryImage(SceneAffineMatrixEnvelope local, SceneAffineMatrixEnvelope parent, int row,
        int column, out Bound image)
    {
        image = default;
        Span<Bound> left = stackalloc Bound[4];
        Span<Bound> right = stackalloc Bound[4];
        for (var lane = 0; lane < 4; lane++)
        {
            if (!TryOperand(local.Components[row * 4 + lane], true, out left[lane]) ||
                !TryOperand(parent.Components[lane * 4 + column], true, out right[lane]))
            {
                return false;
            }
        }

        return TryPreparedDotImage(left, right, true, out image);
    }

    /// <summary>Bounds a skin dot while retaining both raw and stored outputs for subsequent fused arithmetic.</summary>
    /// <param name="point">Four position operands known to be stored Float32 values.</param>
    /// <param name="palette">Four complete palette or blended-matrix operands.</param>
    /// <param name="reference">Original ideal dot, including its unchanged derivative fields.</param>
    /// <param name="storedPalette">
    ///     Whether palette operands have an established Float32 boundary; false retains continuous
    ///     blend images.
    /// </param>
    /// <param name="error">Receives the entire optional-output image's deviation from the original reference.</param>
    /// <returns>Whether a finite optional proof exists; false leaves the original skin arithmetic bound in effect.</returns>
    internal static bool TryIntermediateError(ReadOnlySpan<Scalar> point, ReadOnlySpan<Scalar> palette,
        Scalar reference, bool storedPalette, out double error)
    {
        return TryDotError(point, palette, reference, storedPalette, false, out error);
    }

    /// <summary>Encloses one four-product expression with explicit operand and result storage premises.</summary>
    /// <param name="leftOperands">Four stored Float32 operands.</param>
    /// <param name="rightOperands">Four stored or continuous intermediate operands.</param>
    /// <param name="reference">The unchanged ideal dot.</param>
    /// <param name="storedRight">Whether right operands may be restricted to the Float32 lattice.</param>
    /// <param name="storedResult">Whether the final dot must store before any subsequent arithmetic.</param>
    /// <param name="error">Receives a complete finite image difference.</param>
    /// <returns>False on invalid widths, empty operand domains or nonfinite optional arithmetic.</returns>
    private static bool TryDotError(ReadOnlySpan<Scalar> leftOperands, ReadOnlySpan<Scalar> rightOperands,
        Scalar reference, bool storedRight, bool storedResult, out double error)
    {
        error = 0;
        if (!reference.IsFinite ||
            !TryDotImage(leftOperands, rightOperands, storedRight, storedResult, out var image))
        {
            return false;
        }

        error = (image - reference.Value).Magnitude();
        return double.IsFinite(error);
    }

    /// <summary>
    ///     Evaluates the existing fixed-size image graph once, independently of the caller's reference/error
    ///     representation.
    /// </summary>
    /// <param name="leftOperands">Four stored operand envelopes.</param>
    /// <param name="rightOperands">Four matching operand envelopes.</param>
    /// <param name="storedRight">Whether the right operands have a Float32 boundary.</param>
    /// <param name="storedResult">Whether the completed result has a Float32 boundary.</param>
    /// <param name="image">Receives the actual result image without symmetric expansion.</param>
    /// <returns>False for invalid widths or an unproved finite image.</returns>
    private static bool TryDotImage(ReadOnlySpan<Scalar> leftOperands, ReadOnlySpan<Scalar> rightOperands,
        bool storedRight, bool storedResult, out Bound image)
    {
        image = default;
        if (leftOperands.Length != 4 || rightOperands.Length != 4)
        {
            return false;
        }

        Span<Bound> left = stackalloc Bound[4];
        Span<Bound> right = stackalloc Bound[4];
        for (var lane = 0; lane < 4; lane++)
        {
            if (!TryOperand(leftOperands[lane], true, out left[lane]) ||
                !TryOperand(rightOperands[lane], storedRight, out right[lane]))
            {
                return false;
            }
        }

        return TryPreparedDotImage(left, right, storedResult, out image);
    }

    /// <summary>Runs the one fixed-size DP after actual operand intervals and storage boundaries have been established.</summary>
    /// <param name="leftOperands">Four prepared actual operand intervals.</param>
    /// <param name="rightOperands">Their matching intervals.</param>
    /// <param name="storedResult">Whether the final result must store.</param>
    /// <param name="image">The complete actual result image.</param>
    /// <returns>False only when finite optional arithmetic cannot be proved.</returns>
    private static bool TryPreparedDotImage(ReadOnlySpan<Bound> leftOperands, ReadOnlySpan<Bound> rightOperands,
        bool storedResult, out Bound image)
    {
        image = default;
        Span<Bound> images = stackalloc Bound[16];
        images.Clear();
        try
        {
            for (var lane = 0; lane < 4; lane++)
            {
                images[1 << lane] = Optional(leftOperands[lane] * rightOperands[lane]);
            }

            for (var mask = 1; mask < 16; mask++)
            {
                if ((mask & (mask - 1)) == 0)
                {
                    continue;
                }

                var initialized = false;
                for (var left = (mask - 1) & mask; left > 0; left = (left - 1) & mask)
                {
                    var right = mask ^ left;
                    if (right == 0 || left > right)
                    {
                        continue;
                    }

                    var candidate = Optional(Flush(images[left]) + Flush(images[right]));
                    images[mask] = initialized ? Hull(images[mask], candidate) : candidate;
                    initialized = true;
                }
            }

            image = storedResult ? Store(images[15]) : images[15];
            return double.IsFinite(image.Low) && double.IsFinite(image.High);
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Retains a complete operand image, restricting only established stored leaves to the Float32 lattice.</summary>
    /// <param name="value">Complete reference and inherited error for an actual operand.</param>
    /// <param name="stored">Whether the operand has a guaranteed Float32 storage boundary.</param>
    /// <param name="image">Receives all admitted values and possible denormal zero.</param>
    /// <returns>False if the envelope is nonfinite or a required stored-operand lattice is empty.</returns>
    private static bool TryOperand(Scalar value, bool stored, out Bound image)
    {
        image = default;
        if (!value.IsFinite)
        {
            return false;
        }

        return TryOperand(Bound.FromBounds(value.LowInclusive, value.HighInclusive), stored, out image);
    }

    /// <summary>Uses an already completed actual hull directly, avoiding a second symmetric-reference expansion.</summary>
    /// <param name="value">The complete actual interval, without a separate error term.</param>
    /// <param name="stored">Whether actual values belong to the Float32 lattice.</param>
    /// <param name="image">The admitted operand image including optional input flushing.</param>
    /// <returns>Whether a finite nonempty operand domain exists.</returns>
    private static bool TryOperand(Bound value, bool stored, out Bound image)
    {
        image = default;
        var low = value.Low;
        var high = value.High;
        if (!double.IsFinite(low) || !double.IsFinite(high))
        {
            return false;
        }

        if (!stored)
        {
            image = Flush(Bound.FromBounds(low, high));
            return true;
        }

        if (!TryStoredRange(value, out var first, out var last))
        {
            return false;
        }

        image = Flush(Bound.FromBounds(first, last));
        return true;
    }

    /// <summary>Finds the finite Float32 values contained in a complete operand interval before input flushing.</summary>
    /// <param name="value">The original unflushed operand image; the caller establishes its stored-value premise.</param>
    /// <param name="first">The least contained Float32 value, or zero on failure.</param>
    /// <param name="last">The greatest contained Float32 value, or zero on failure.</param>
    /// <returns>Whether the finite interval contains at least one stored numeric value.</returns>
    /// <remarks>
    ///     Only established stored leaves may use this restriction. Raw fused intermediates remain continuous.
    ///     This helper adds no zero for DAZ: callers retain their original unflushed reference and account for flushing
    ///     separately. Signed zeros are the same numeric value. Work and storage are constant.
    /// </remarks>
    internal static bool TryStoredRange(Bound value, out float first, out float last)
    {
        first = last = 0;
        var low = value.Low;
        var high = value.High;
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
        {
            return false;
        }

        var minimum = (float)low;
        var maximum = (float)high;
        if (minimum < low)
        {
            minimum = MathF.BitIncrement(minimum);
        }

        if (maximum > high)
        {
            maximum = MathF.BitDecrement(maximum);
        }

        if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || maximum < minimum)
        {
            return false;
        }

        first = minimum;
        last = maximum;
        return true;
    }

    /// <summary>Retains exact and rounded intermediates without restricting a fused real value to the Float32 lattice.</summary>
    /// <param name="value">Full exact operation image over prior execution choices.</param>
    /// <returns>A hull containing both execution alternatives and possible output flushing.</returns>
    private static Bound Optional(Bound value)
    {
        return Hull(value, Store(value));
    }

    /// <summary>Applies monotone nearest Float32 rounding and permits a stored subnormal to flush.</summary>
    /// <param name="value">Complete real input domain, including all preceding rounding alternatives.</param>
    /// <returns>Exact Float32 endpoint images with the optional zero image included.</returns>
    /// <exception cref="NotSupportedException">An input or stored endpoint is nonfinite.</exception>
    private static Bound Store(Bound value)
    {
        var low = (float)value.Low;
        var high = (float)value.High;
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || !float.IsFinite(low) ||
            !float.IsFinite(high))
        {
            throw new NotSupportedException("Hierarchy dot arithmetic has no finite stored Float32 image.");
        }

        return Flush(Bound.FromBounds(low, high));
    }

    /// <summary>Includes zero when the interval intersects the subnormal range, preserving all unflushed values.</summary>
    /// <param name="value">An input, intermediate or stored result interval.</param>
    /// <returns>The same interval or its hull with zero; normal values are never discarded.</returns>
    private static Bound Flush(Bound value)
    {
        return value.Low < MinimumNormal && value.High > -MinimumNormal
            ? Hull(value, Bound.Exact(0))
            : value;
    }

    /// <summary>Combines independently enclosed alternatives without arithmetic widening.</summary>
    /// <param name="first">First finite image.</param>
    /// <param name="second">Second finite image.</param>
    /// <returns>The smallest closed interval containing both alternatives.</returns>
    private static Bound Hull(Bound first, Bound second)
    {
        return Bound.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
    }
}
