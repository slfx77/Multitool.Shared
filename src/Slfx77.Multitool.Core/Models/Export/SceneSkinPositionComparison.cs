// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Compares actual skin palettes before applying their shared input point.</summary>
/// <remarks>
///     The exact-real coefficient matrix is the sum of written-weight destination palettes minus source-weight
///     source palettes after ideal output conversion. Actual palette images already include hierarchy and palette
///     evaluation. Independently evaluated point, weight and reduction arithmetic remains a separate allowance.
///     Interval operands may vary independently: equal or overlapping images do not establish equal executions.
///     Accumulation takes O(influences) work with twelve caller-owned intervals; final point work and storage are O(1).
///     This optional comparison does not replace reference-relative errors, finite admission or weight reporting.
/// </remarks>
internal static class SceneSkinPositionComparison
{
    /// <summary>Adds one exact-real weighted palette difference without evaluating or rounding a skin point.</summary>
    /// <param name="coefficients">Twelve row-major comparison-space coefficients, initially exact zero.</param>
    /// <param name="joint">Actual stored source and destination palette images for the same phase.</param>
    /// <param name="sourceWeight">Exact finite source weight, including negative or zero values.</param>
    /// <param name="writtenWeight">Exact finite written weight for the same unchanged slot.</param>
    /// <param name="output">The already admitted ideal linear source post-transform, or null.</param>
    /// <remarks>
    ///     Regrouping applies only to an exact-real comparison expression. Source point rounding still
    ///     precedes ideal output conversion; the final comparison separately charges that full arithmetic loss.
    /// </remarks>
    internal static void Accumulate(Span<Bound> coefficients, SceneSkinPositionJoint joint,
        float sourceWeight, float writtenWeight, SceneHierarchyOutputTransform? output)
    {
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            var source = Bound.Exact(0);
            if (!sourceWeight.Equals(0f))
            {
                if (output is null)
                {
                    source = joint.SourceRuntime.Components[row * 4 + axis];
                }
                else
                {
                    for (var lane = 0; lane < 3; lane++)
                    {
                        source = Add(source, Multiply(joint.SourceRuntime.Components[row * 4 + lane],
                            output.IdealSourceTransform.Components[lane * 4 + axis]));
                    }
                }
            }

            var destination = joint.DestinationRuntime.Components[row * 4 + axis];
            var difference = Multiply(destination, Bound.Exact(writtenWeight)) -
                             Multiply(source, Bound.Exact(sourceWeight));
            if (joint.RuntimeComparisonErrors is { } comparison && !sourceWeight.Equals(0f))
            {
                var radius = comparison[row * 4 + axis];
                var delta = Bound.FromBounds(-radius, radius);
                var weightChange = Arithmetic.SignedWeightChange(sourceWeight, writtenWeight);
                // Both forms preserve the shared palette value even when stored weights differ.
                difference = Intersect(difference,
                    Add(Multiply(delta, Bound.Exact(writtenWeight)), Multiply(source, weightChange)));
                difference = Intersect(difference,
                    Add(Multiply(delta, Bound.Exact(sourceWeight)), Multiply(destination, weightChange)));
            }

            var index = row * 3 + axis;
            coefficients[index] = Add(coefficients[index], difference);
        }
    }

    /// <summary>Bounds the shared-point coefficient difference plus both independent execution losses.</summary>
    /// <param name="coefficients">Completed twelve-lane exact-real palette difference enclosure.</param>
    /// <param name="point">Four unchanged zero-error input coordinates, ending in homogeneous one.</param>
    /// <param name="sourceArithmetic">Three source arithmetic-only results, including their final Float32 stores.</param>
    /// <param name="destinationArithmetic">Three arithmetic-only allowances covering both destination groupings.</param>
    /// <param name="output">Ideal linear conversion applied after the rounded source skin point.</param>
    /// <returns>Three finite complete displacement bounds, or null when optional comparison evidence is unbounded.</returns>
    /// <remarks>
    ///     The same point multiplies the combined coefficient matrix even for a position box. Source and
    ///     destination palette images and their execution roundings are not assumed to cancel.
    /// </remarks>
    internal static double[]? Enclose(ReadOnlySpan<Bound> coefficients, ReadOnlySpan<Scalar> point,
        ReadOnlySpan<Scalar> sourceArithmetic, ReadOnlySpan<double> destinationArithmetic,
        SceneHierarchyOutputTransform? output)
    {
        var result = new double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var difference = Bound.Exact(0);
            for (var row = 0; row < 4; row++)
            {
                difference = Add(difference, Multiply(point[row].Value, coefficients[row * 3 + axis]));
            }

            if (!double.IsFinite(difference.Low) || !double.IsFinite(difference.High))
            {
                return null;
            }

            var sourceError = SourceArithmeticError(sourceArithmetic, axis, output);
            result[axis] = Arithmetic.Sum(difference.Magnitude(),
                Arithmetic.Sum(sourceError, destinationArithmetic[axis]));
            if (!double.IsFinite(result[axis]))
            {
                return null;
            }
        }

        return result;
    }

    /// <summary>Moves an independently rounded and stored source skin point's arithmetic allowance into comparison space.</summary>
    /// <param name="sourceArithmetic">Three document-space arithmetic-only results, including their Float32 stores.</param>
    /// <param name="axis">Comparison-space output column.</param>
    /// <param name="output">Ideal linear source post-transform, or null for identity.</param>
    /// <returns>The unchanged source arithmetic allowance after ideal output conversion.</returns>
    internal static double SourceArithmeticError(ReadOnlySpan<Scalar> sourceArithmetic, int axis,
        SceneHierarchyOutputTransform? output)
    {
        if (output is null)
        {
            return sourceArithmetic[axis].Error;
        }

        var result = 0d;
        for (var lane = 0; lane < 3; lane++)
        {
            result = Arithmetic.Sum(result, Arithmetic.Product(sourceArithmetic[lane].Error,
                output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude()));
        }

        return result;
    }

    /// <summary>Adds independent interval operands while retaining a structurally exact zero identity.</summary>
    /// <param name="first">First exact-real enclosure.</param>
    /// <param name="second">Second exact-real enclosure.</param>
    /// <returns>The outward sum, without widening an unchanged operand when the other is exactly zero.</returns>
    private static Bound Add(Bound first, Bound second)
    {
        if (first.Magnitude().Equals(0d))
        {
            return second;
        }

        return second.Magnitude().Equals(0d) ? first : first + second;
    }

    /// <summary>Multiplies independent interval operands with exact-zero preservation.</summary>
    /// <param name="first">First exact-real enclosure.</param>
    /// <param name="second">Second exact-real enclosure.</param>
    /// <returns>The outward product, or exact zero when a complete operand is structurally zero.</returns>
    private static Bound Multiply(Bound first, Bound second)
    {
        return first.Magnitude().Equals(0d) || second.Magnitude().Equals(0d) ? Bound.Exact(0) : first * second;
    }

    /// <summary>Intersects optional evidence only when it is finite and overlaps the original valid enclosure.</summary>
    /// <param name="original">Existing actual weighted-palette difference.</param>
    /// <param name="candidate">Independent same-time difference for the identical coefficient.</param>
    /// <returns>The valid overlap, or the unchanged original when the optional evidence is unavailable.</returns>
    private static Bound Intersect(Bound original, Bound candidate)
    {
        if (!double.IsFinite(candidate.Low) || !double.IsFinite(candidate.High))
        {
            return original;
        }

        var low = Math.Max(original.Low, candidate.Low);
        var high = Math.Min(original.High, candidate.High);
        return low <= high ? Bound.FromBounds(low, high) : original;
    }
}
