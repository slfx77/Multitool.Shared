// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses stored affine dot products with explicit Float32 images for every reduction order.</summary>
/// <remarks>
/// Leaf operands are already finite Float32 values. Each subset admits both exact and stored intermediate
/// results, covering unfused arithmetic and fused subsets. Only the final result must store. Optional denormal
/// input/output flushing is included throughout. Sixteen stack entries give fixed work and storage per dot;
/// the resulting image does not replace the caller's ideal reference, derivatives or finite-domain checks.
/// </remarks>
internal static class SceneHierarchyFloatImages
{
    private const double MinimumNormal = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Bounds a mandatory stored dot image against the complete original exact-real reference.</summary>
    /// <param name="local">Sixteen local references and errors enclosing actual stored Float32 operands.</param>
    /// <param name="parent">Sixteen parent operands including their complete inherited uncertainty.</param>
    /// <param name="row">Local row from zero through three.</param><param name="column">Parent column from zero through two.</param>
    /// <param name="reference">Original ideal dot, retained unchanged by the caller.</param>
    /// <param name="error">Receives a finite full-image deviation only when every optional operation is bounded.</param>
    /// <returns>Whether the optional image proof succeeds; false preserves the caller's existing bound.</returns>
    internal static bool TryError(Scalar[] local, Scalar[] parent, int row, int column, Scalar reference, out double error)
    {
        error = 0;
        if (!reference.IsFinite) return false;
        Span<Bound> images = stackalloc Bound[16];
        images.Clear();
        try
        {
            for (var lane = 0; lane < 4; lane++)
            {
                if (!TryOperand(local[row * 4 + lane], out var left) ||
                    !TryOperand(parent[lane * 4 + column], out var right)) return false;
                images[1 << lane] = Optional(left * right);
            }
            for (var mask = 1; mask < 16; mask++)
            {
                if ((mask & (mask - 1)) == 0) continue;
                var initialized = false;
                for (var left = (mask - 1) & mask; left > 0; left = (left - 1) & mask)
                {
                    var right = mask ^ left;
                    if (right == 0 || left > right) continue;
                    var candidate = Optional(Flush(images[left]) + Flush(images[right]));
                    images[mask] = initialized ? Hull(images[mask], candidate) : candidate;
                    initialized = true;
                }
            }
            var difference = Store(images[15]) - reference.Value;
            error = difference.Magnitude();
            return double.IsFinite(error);
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Restricts only a stored leaf to its admitted Float32 lattice, then includes input flushing.</summary>
    /// <param name="value">Complete reference and inherited error for an actual stored operand.</param>
    /// <param name="image">Receives all admitted Float32 values and possible denormal zero.</param>
    /// <returns>False if the finite envelope admits no finite Float32 operand.</returns>
    private static bool TryOperand(Scalar value, out Bound image)
    {
        image = default;
        if (!value.IsFinite) return false;
        var low = value.LowInclusive;
        var high = value.HighInclusive;
        if (!double.IsFinite(low) || !double.IsFinite(high)) return false;
        var first = (float)low;
        var last = (float)high;
        if (first < low) first = MathF.BitIncrement(first);
        if (last > high) last = MathF.BitDecrement(last);
        if (!float.IsFinite(first) || !float.IsFinite(last) || last < first) return false;
        image = Flush(Bound.FromBounds(first, last));
        return true;
    }

    /// <summary>Retains exact and rounded intermediates without restricting a fused real value to the Float32 lattice.</summary>
    /// <param name="value">Full exact operation image over prior execution choices.</param>
    /// <returns>A hull containing both execution alternatives and possible output flushing.</returns>
    private static Bound Optional(Bound value) => Hull(value, Store(value));

    /// <summary>Applies monotone nearest Float32 rounding and permits a stored subnormal to flush.</summary>
    /// <param name="value">Complete real input domain, including all preceding rounding alternatives.</param>
    /// <returns>Exact Float32 endpoint images with the optional zero image included.</returns>
    /// <exception cref="NotSupportedException">An input or stored endpoint is nonfinite.</exception>
    private static Bound Store(Bound value)
    {
        var low = (float)value.Low;
        var high = (float)value.High;
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || !float.IsFinite(low) || !float.IsFinite(high))
            throw new NotSupportedException("Hierarchy dot arithmetic has no finite stored Float32 image.");
        return Flush(Bound.FromBounds(low, high));
    }

    /// <summary>Includes zero when the interval intersects the subnormal range, preserving all unflushed values.</summary>
    /// <param name="value">An input, intermediate or stored result interval.</param>
    /// <returns>The same interval or its hull with zero; normal values are never discarded.</returns>
    private static Bound Flush(Bound value) => value.Low < MinimumNormal && value.High > -MinimumNormal
        ? Hull(value, Bound.Exact(0)) : value;

    /// <summary>Combines independently enclosed alternatives without arithmetic widening.</summary>
    /// <param name="first">First finite image.</param><param name="second">Second finite image.</param>
    /// <returns>The smallest closed interval containing both alternatives.</returns>
    private static Bound Hull(Bound first, Bound second) =>
        Bound.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
}
