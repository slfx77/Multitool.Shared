// SPDX-License-Identifier: 0BSD

using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains inverse-bind cancellation in position error while charging every original skin arithmetic schedule.</summary>
/// <remarks>The original certificate has already checked all inputs and finite ranges. This optional second pass
/// does not change its reference, palette execution, weights, grouping, direction map or output transform.
/// It evaluates arithmetic-only losses over actual palette domains, separately from inherited world errors
/// contracted through the exact-real bind-space point. Work is O(influences), with fixed stack storage.</remarks>
internal static class SceneSkinPositionRefinement
{
    /// <summary>Publishes smaller component errors only after complete correlated and arithmetic evidence succeeds.</summary>
    /// <param name="palette">Completed original palette and optional per-joint bind evidence.</param>
    /// <param name="indices">Validated ordered influence identities, including duplicates.</param>
    /// <param name="sourceWeights">Validated original weights.</param>
    /// <param name="writtenWeights">Validated destination weights; arithmetic uses these actual values.</param>
    /// <param name="point">Four exact stored point lanes or coordinate intervals, with homogeneous one.</param>
    /// <param name="weightErrors">Existing complete per-axis weight-conversion allowances.</param>
    /// <param name="sourceErrors">Original source errors; only reduced after successful completion.</param>
    /// <param name="destinationErrors">Original destination errors covering both execution groupings.</param>
    /// <param name="token">Cancellation per influence and before publication.</param>
    /// <exception cref="OperationCanceledException">The supplied token requests cancellation before publication.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S107", Justification =
        "The validated input spans and independent source, destination and weight error domains remain explicit and borrowed.")]
    internal static void Refine(SceneSkinPositionPalette palette, ReadOnlySpan<int> indices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> writtenWeights, ReadOnlySpan<Scalar> point,
        ReadOnlySpan<double> weightErrors, Span<double> sourceErrors, Span<double> destinationErrors,
        CancellationToken token)
    {
        Span<Scalar> source = stackalloc Scalar[3];
        Span<Scalar> destination = stackalloc Scalar[3];
        Span<Scalar> matrix = stackalloc Scalar[12];
        Span<Scalar> sourcePalette = stackalloc Scalar[16];
        Span<Scalar> destinationPalette = stackalloc Scalar[16];
        Span<double> sourceInherited = stackalloc double[3];
        Span<double> destinationInherited = stackalloc double[3];
        Span<double> pointMagnitudes = stackalloc double[3];
        Span<double> matrixMagnitudes = stackalloc double[12];
        source.Clear(); destination.Clear(); matrix.Clear();
        sourceInherited.Clear(); destinationInherited.Clear(); pointMagnitudes.Clear(); matrixMagnitudes.Clear();
        try
        {
            for (var slot = 0; slot < indices.Length; slot++)
            {
                token.ThrowIfCancellationRequested();
                var sourceWeight = sourceWeights[slot];
                // The original pass already validated this identity and all palette/point arithmetic.
                // An unchanged zero slot contributes no product; final reductions still charge the full slot count.
                if (sourceWeight.Equals(0f) && writtenWeights[slot].Equals(0f)) continue;
                var joint = palette.Joint(indices[slot]);
                if (joint.BindError is not { } bind) return;
                RuntimeOperands(joint.Source, sourcePalette);
                RuntimeOperands(joint.Destination, destinationPalette);
                var writtenWeight = Scalar.Constant(writtenWeights[slot]);
                for (var axis = 0; axis < 3; axis++)
                {
                    if (!sourceWeight.Equals(0f))
                    {
                        sourceInherited[axis] = Arithmetic.Sum(sourceInherited[axis],
                            Arithmetic.Product(Math.Abs((double)sourceWeight), bind.SourceError(point, axis)));
                        destinationInherited[axis] = Arithmetic.Sum(destinationInherited[axis],
                            Arithmetic.Product(Math.Abs((double)sourceWeight), bind.DestinationError(point, axis)));
                        var value = Arithmetic.SourceDot(point, sourcePalette, axis).Multiply(Scalar.Constant(sourceWeight))
                            .Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                        source[axis] = source[axis].Add(value).Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                    }
                    var term = Arithmetic.MultiplyFloat(Arithmetic.DestinationDot(point, destinationPalette, axis), writtenWeight);
                    destination[axis] = destination[axis].Add(term);
                    pointMagnitudes[axis] = Arithmetic.Sum(pointMagnitudes[axis], Arithmetic.Magnitude(term));
                }
                for (var row = 0; row < 4; row++)
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var lane = row * 3 + axis;
                        var term = Arithmetic.MultiplyStoredFloat(destinationPalette[row * 4 + axis], writtenWeight);
                        matrix[lane] = matrix[lane].Add(term);
                        matrixMagnitudes[lane] = Arithmetic.Sum(matrixMagnitudes[lane], Arithmetic.Magnitude(term));
                    }
            }
            for (var axis = 0; axis < 3; axis++)
            {
                source[axis] = source[axis].StoreFloat32();
                Arithmetic.RequireFloat(source[axis]);
                sourceInherited[axis] = Arithmetic.Sum(sourceInherited[axis], source[axis].Error);
                destination[axis] = Arithmetic.FinishFloatSum(destination[axis], pointMagnitudes[axis], indices.Length);
            }
            for (var lane = 0; lane < matrix.Length; lane++)
                matrix[lane] = Arithmetic.FinishFloatSum(matrix[lane], matrixMagnitudes[lane], indices.Length);
            Span<double> refinedSource = stackalloc double[3];
            Span<double> refinedDestination = stackalloc double[3];
            for (var axis = 0; axis < 3; axis++)
            {
                refinedSource[axis] = sourceInherited[axis];
                if (palette.Output is { } output)
                {
                    refinedSource[axis] = 0;
                    for (var lane = 0; lane < 3; lane++)
                        refinedSource[axis] = Arithmetic.Sum(refinedSource[axis], Arithmetic.Product(sourceInherited[lane],
                            output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude()));
                }
                var grouped = Arithmetic.DestinationDot(point, matrix, axis, 3);
                var rounding = Math.Max(destination[axis].Error, grouped.Error);
                refinedDestination[axis] = Arithmetic.Sum(destinationInherited[axis], Arithmetic.Sum(weightErrors[axis], rounding));
                if (!double.IsFinite(refinedSource[axis]) || !double.IsFinite(refinedDestination[axis])) return;
            }
            token.ThrowIfCancellationRequested();
            for (var axis = 0; axis < 3; axis++)
            {
                sourceErrors[axis] = Math.Min(sourceErrors[axis], refinedSource[axis]);
                destinationErrors[axis] = Math.Min(destinationErrors[axis], refinedDestination[axis]);
            }
        }
        catch (NotSupportedException)
        {
            // Optional arithmetic failure cannot revoke the already completed original proof.
        }
    }

    /// <summary>Uses the full actual palette domain as the reference for an arithmetic-only pass.</summary>
    /// <param name="original">Completed original palette references with all inherited and palette errors.</param>
    /// <param name="runtime">Sixteen reused stack lanes receiving actual envelopes with zero carried error.</param>
    /// <remarks>This resets only the error accounting, not the possible operand values. It is never published
    /// as a replacement for the original exact-real comparison reference.</remarks>
    private static void RuntimeOperands(ReadOnlySpan<Scalar> original, Span<Scalar> runtime)
    {
        for (var lane = 0; lane < original.Length; lane++)
        {
            var value = original[lane];
            var image = value.Error <= 0 ? value.Value : Bound.FromBounds(value.LowInclusive, value.HighInclusive);
            runtime[lane] = new Scalar(image, default, default, 0);
        }
    }
}
