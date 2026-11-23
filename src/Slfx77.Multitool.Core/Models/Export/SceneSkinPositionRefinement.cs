// SPDX-License-Identifier: 0BSD

using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains inverse-bind cancellation in position error while charging every original skin arithmetic schedule.</summary>
/// <remarks>
///     The original certificate has already checked all inputs and finite ranges. This optional second pass
///     does not change its reference, palette execution, weights, grouping, direction map or output transform.
///     It evaluates arithmetic-only losses over actual palette domains, separately from inherited world errors
///     contracted through the exact-real bind-space point. An independent actual-palette comparison may also
///     tighten the combined displacement without changing either reference-relative error. A sole unchanged positive-unit
///     influence may contract the source comparison once for all three axes. Each active influence may also contract
///     separately owned destination-reference evidence. Work is O(influences * bounded hierarchy depth),
///     with fixed stack storage and at most three newly allocated comparison bounds.
/// </remarks>
internal static class SceneSkinPositionRefinement
{
    /// <summary>Publishes smaller component errors only after complete correlated and arithmetic evidence succeeds.</summary>
    /// <param name="influences">Owned ordered influences, exact phase and completed arithmetic-only matrix.</param>
    /// <param name="point">Four exact stored point lanes or coordinate intervals, with homogeneous one.</param>
    /// <param name="weightErrors">Existing complete per-axis weight-conversion allowances.</param>
    /// <param name="sourceErrors">Original source errors; only reduced after successful completion.</param>
    /// <param name="destinationErrors">Original destination errors covering both execution groupings.</param>
    /// <param name="token">Cancellation per influence and before publication.</param>
    /// <returns>Optional independently proved combined axis bounds, or null when this refinement is unsupported.</returns>
    /// <exception cref="OperationCanceledException">The supplied token requests cancellation before publication.</exception>
    internal static double[]? Refine(SceneSkinPositionInfluences influences, ReadOnlySpan<Scalar> point,
        ReadOnlySpan<double> weightErrors, Span<double> sourceErrors, Span<double> destinationErrors,
        CancellationToken token)
    {
        return Refine(influences, point, weightErrors, sourceErrors, destinationErrors, out _, token);
    }

    /// <summary>Refines as above and copies the terms behind the destination bound for diagnostics.</summary>
    /// <param name="influences">Owned ordered influences, exact phase and completed arithmetic-only matrix.</param>
    /// <param name="point">Four exact stored point lanes or coordinate intervals, with homogeneous one.</param>
    /// <param name="weightErrors">Existing complete per-axis weight-conversion allowances.</param>
    /// <param name="sourceErrors">Original source errors; only reduced after successful completion.</param>
    /// <param name="destinationErrors">Original destination errors covering both execution groupings.</param>
    /// <param name="attribution">
    ///     Receives the original bound and slot identities, plus every refined term once refinement
    ///     completes.
    /// </param>
    /// <param name="token">Cancellation per influence and before publication.</param>
    /// <returns>Optional independently proved combined axis bounds, or null when this refinement is unsupported.</returns>
    /// <exception cref="OperationCanceledException">The supplied token requests cancellation before publication.</exception>
    /// <remarks>
    ///     The attribution adds no arithmetic to any published value: it copies locals the proof already evaluated,
    ///     before the per-axis minima are taken, and is returned rather than retained.
    /// </remarks>
    internal static double[]? Refine(SceneSkinPositionInfluences influences, ReadOnlySpan<Scalar> point,
        ReadOnlySpan<double> weightErrors, Span<double> sourceErrors, Span<double> destinationErrors,
        out SceneSkinDestinationAttribution attribution, CancellationToken token)
    {
        attribution = SceneSkinDestinationAttribution.Start(influences, destinationErrors);
        if (!influences.HasRefinementMatrix)
        {
            return null;
        }

        var palette = influences.Palette;
        var indices = influences.JointIndices;
        var sourceWeights = influences.SourceWeights;
        var writtenWeights = influences.DestinationWeights;
        Span<Scalar> source = stackalloc Scalar[3];
        Span<Scalar> destination = stackalloc Scalar[3];
        Span<Scalar> sourcePalette = stackalloc Scalar[16];
        Span<Scalar> destinationPalette = stackalloc Scalar[16];
        Span<double> sourceInherited = stackalloc double[3];
        Span<double> destinationInherited = stackalloc double[3];
        Span<double> jointDestination = stackalloc double[3];
        Span<double> pointMagnitudes = stackalloc double[3];
        Span<double> singleUnitErrors = stackalloc double[3];
        Span<double> singleUnitComparison = stackalloc double[3];
        Span<Bound> comparisonCoefficients = stackalloc Bound[12];
        Span<double> hierarchySum = stackalloc double[3];
        Span<double> paletteSum = stackalloc double[3];
        Span<int> singleUnitCuts = stackalloc int[3];
        source.Clear();
        destination.Clear();
        sourceInherited.Clear();
        destinationInherited.Clear();
        pointMagnitudes.Clear();
        comparisonCoefficients.Clear();
        hierarchySum.Clear();
        paletteSum.Clear();
        singleUnitErrors.Clear();
        singleUnitCuts.Fill(-2);
        var activeCount = 0;
        var singleUnitSlot = -1;
        var contractedSlots = 0;
        var singleUnitHierarchyAttribution = default(SceneHierarchyPointAttribution);
        try
        {
            for (var slot = 0; slot < indices.Length; slot++)
            {
                token.ThrowIfCancellationRequested();
                var sourceWeight = sourceWeights[slot];
                // The original pass already validated this identity and all palette/point arithmetic.
                // An unchanged zero slot contributes no product; admission and flushing still charge every slot.
                if (sourceWeight.Equals(0f) && writtenWeights[slot].Equals(0f))
                {
                    continue;
                }

                singleUnitSlot = singleUnitSlot == -1 && sourceWeight.Equals(1f) && writtenWeights[slot].Equals(1f)
                    ? slot
                    : -2;
                if (!writtenWeights[slot].Equals(0f))
                {
                    activeCount++;
                }

                var joint = palette.Joint(indices[slot]);
                if (joint.BindError is not { } bind)
                {
                    return null;
                }

                bind.DestinationErrors(point, palette.Output, jointDestination, out var split, token);
                if (split.ContractionUsed.Any)
                {
                    contractedSlots++;
                }

                if (singleUnitSlot == slot)
                {
                    singleUnitCuts[0] = split.CutDepth.X;
                    singleUnitCuts[1] = split.CutDepth.Y;
                    singleUnitCuts[2] = split.CutDepth.Z;
                    singleUnitHierarchyAttribution = split.HierarchyAttribution;
                }

                SceneSkinInfluencePreparation.RuntimeOperands(joint.SourceRuntime, sourcePalette);
                SceneSkinInfluencePreparation.RuntimeOperands(joint.DestinationRuntime, destinationPalette);
                SceneSkinPositionComparison.Accumulate(comparisonCoefficients, joint, sourceWeight,
                    writtenWeights[slot], palette.Output);
                var writtenWeight = Scalar.Constant(writtenWeights[slot]);
                for (var axis = 0; axis < 3; axis++)
                {
                    if (!sourceWeight.Equals(0f))
                    {
                        var magnitude = Math.Abs((double)sourceWeight);
                        sourceInherited[axis] = Arithmetic.Sum(sourceInherited[axis],
                            Arithmetic.Product(magnitude, bind.SourceError(point, axis)));
                        destinationInherited[axis] = Arithmetic.Sum(destinationInherited[axis],
                            Arithmetic.Product(magnitude, jointDestination[axis]));
                        hierarchySum[axis] = Arithmetic.Sum(hierarchySum[axis],
                            Arithmetic.Product(magnitude, split.SelectedHierarchy(axis)));
                        paletteSum[axis] = Arithmetic.Sum(paletteSum[axis],
                            Arithmetic.Product(magnitude, split.PaletteRoundoff[axis]));
                        var value = Arithmetic.SourceDot(point, sourcePalette, axis)
                            .Multiply(Scalar.Constant(sourceWeight))
                            .Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                        source[axis] = source[axis].Add(value).Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                    }

                    var dot = Arithmetic.DestinationDot(point, destinationPalette, axis);
                    if (singleUnitSlot == slot)
                    {
                        singleUnitErrors[axis] = Arithmetic.SingleUnitInfluenceError(dot, indices.Length);
                    }

                    var term = Arithmetic.MultiplyFloat(dot, writtenWeight);
                    destination[axis] = destination[axis].Add(term);
                    pointMagnitudes[axis] = Arithmetic.Sum(pointMagnitudes[axis], Arithmetic.Magnitude(term));
                }
            }

            for (var axis = 0; axis < 3; axis++)
            {
                source[axis] = source[axis].StoreFloat32();
                Arithmetic.RequireFloat(source[axis]);
                sourceInherited[axis] = Arithmetic.Sum(sourceInherited[axis], source[axis].Error);
                destination[axis] = Arithmetic.FinishSparseFloatSum(destination[axis], pointMagnitudes[axis],
                    indices.Length, activeCount);
            }

            Span<double> refinedSource = stackalloc double[3];
            Span<double> refinedDestination = stackalloc double[3];
            Span<double> destinationArithmetic = stackalloc double[3];
            Span<double> weightedRounding = stackalloc double[3];
            Span<double> groupedRounding = stackalloc double[3];
            Span<int> roundingSources = stackalloc int[3];
            for (var axis = 0; axis < 3; axis++)
            {
                refinedSource[axis] = sourceInherited[axis];
                if (palette.Output is { } output)
                {
                    refinedSource[axis] = 0;
                    for (var lane = 0; lane < 3; lane++)
                    {
                        refinedSource[axis] = Arithmetic.Sum(refinedSource[axis], Arithmetic.Product(
                            sourceInherited[lane],
                            output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude()));
                    }
                }

                var grouped = Arithmetic.DestinationDot(point, influences.RefinementMatrix, axis, 3);
                var rounding = Math.Max(destination[axis].Error, grouped.Error);
                weightedRounding[axis] = destination[axis].Error;
                groupedRounding[axis] = grouped.Error;
                roundingSources[axis] = destination[axis].Error >= grouped.Error ? 0 : 1;
                // Both complete grouping proofs and their finite admission ran above. A sole unchanged +1
                // influence reduces both executions to this stored-palette dot, including its final store.
                if (singleUnitSlot >= 0)
                {
                    if (singleUnitErrors[axis] < rounding)
                    {
                        roundingSources[axis] = 2;
                    }

                    rounding = Math.Min(rounding, singleUnitErrors[axis]);
                }

                destinationArithmetic[axis] = rounding;
                refinedDestination[axis] = Arithmetic.Sum(destinationInherited[axis],
                    Arithmetic.Sum(weightErrors[axis], rounding));
                if (!double.IsFinite(refinedSource[axis]) || !double.IsFinite(refinedDestination[axis]))
                {
                    return null;
                }
            }

            var comparison = SceneSkinPositionComparison.Enclose(comparisonCoefficients, point, source,
                destinationArithmetic, palette.Output);
            if (singleUnitSlot >= 0)
            {
                palette.Joint(indices[singleUnitSlot]).BindError!.ComparisonErrors(point, palette.Output,
                    singleUnitComparison, token);
                var finite = true;
                for (var axis = 0; axis < 3; axis++)
                {
                    // The bind-space comparison already includes inherited joint and palette losses.
                    // Add only independently executed point arithmetic, including the source's final store.
                    var sourceArithmetic =
                        SceneSkinPositionComparison.SourceArithmeticError(source, axis, palette.Output);
                    singleUnitComparison[axis] = Arithmetic.Sum(singleUnitComparison[axis],
                        Arithmetic.Sum(sourceArithmetic, destinationArithmetic[axis]));
                    finite &= double.IsFinite(singleUnitComparison[axis]);
                }

                if (finite)
                {
                    comparison ??= singleUnitComparison.ToArray();
                    for (var axis = 0; axis < 3; axis++)
                    {
                        comparison[axis] = Math.Min(comparison[axis], singleUnitComparison[axis]);
                    }
                }
            }

            token.ThrowIfCancellationRequested();
            attribution = attribution.Complete(new SceneSkinRefinementTerms
            {
                HasSingleUnitInfluence = singleUnitSlot >= 0,
                Refined = SceneAxisTriple.From(refinedDestination),
                Inherited = SceneAxisTriple.From(destinationInherited),
                Hierarchy = SceneAxisTriple.From(hierarchySum),
                Palette = SceneAxisTriple.From(paletteSum),
                ContractedSlots = contractedSlots,
                SingleUnitCutDepth = SceneAxisIndices.From(singleUnitCuts),
                SingleUnitHierarchyAttribution = singleUnitSlot >= 0 ? singleUnitHierarchyAttribution : default,
                WeightConversion = SceneAxisTriple.From(weightErrors),
                WeightedPointRounding = SceneAxisTriple.From(weightedRounding),
                GroupedMatrixRounding = SceneAxisTriple.From(groupedRounding),
                SingleUnitRounding = SceneAxisTriple.From(singleUnitErrors),
                PointRounding = SceneAxisTriple.From(destinationArithmetic),
                PointRoundingSource = SceneAxisIndices.From(roundingSources)
            });
            for (var axis = 0; axis < 3; axis++)
            {
                sourceErrors[axis] = Math.Min(sourceErrors[axis], refinedSource[axis]);
                destinationErrors[axis] = Math.Min(destinationErrors[axis], refinedDestination[axis]);
            }

            return comparison;
        }
        catch (NotSupportedException)
        {
            // Optional arithmetic failure cannot revoke the already completed original proof.
            return null;
        }
    }
}
