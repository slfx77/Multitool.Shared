// SPDX-License-Identifier: 0BSD

using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Propagates optional actual source-to-destination hierarchy differences without discarding their shared parent
///     dependency.
/// </summary>
/// <remarks>
///     For source local S, exact destination factor product D and actual parent worlds, the exact-real difference is
///     (D-S)*destinationParent + S*(destinationParent-sourceParent*idealOutput). The original local conversion claim
///     and the parent's direct comparison bound enclose these two terms. Independent source node arithmetic and
///     destination factor-chain arithmetic remain separate losses; no rounded source/target operation is canceled.
///     Difference matrices retain a zero affine border in ordinary error arrays, never affine matrix envelopes.
///     Work and temporary storage are O(1) per node after the existing bounded destination factor chain is complete.
/// </remarks>
internal static class SceneHierarchyComparison
{
    /// <summary>Builds direct component bounds only after the original hierarchy and factor arithmetic have succeeded.</summary>
    /// <param name="node">Original actual source local and exact destination-factor conversion contract.</param>
    /// <param name="parent">Completed parent evidence, or null for an original root.</param>
    /// <param name="output">Original ideal source post-transform and actual destination-root contract, or null.</param>
    /// <param name="destinationArithmetic">
    ///     Completed factor-world scalars whose errors contain only this node's executed
    ///     factor-chain rounding.
    /// </param>
    /// <param name="sourceRuntime">Actual stored source world image before ideal output conversion.</param>
    /// <param name="destinationRuntime">Actual stored destination world image in comparison space.</param>
    /// <param name="token">Cancellation before source arithmetic, per row and before publication.</param>
    /// <returns>Sixteen finite direct bounds, or null when optional arithmetic cannot be proved.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>
    ///     The caller retains all original reference-relative errors and finite admission. The returned array
    ///     may only refine their combined comparison; it does not authorize a different arithmetic profile or output space.
    /// </remarks>
    internal static double[]? TryEnclose(SceneHierarchyConversionNode node, SceneHierarchyNodeError? parent,
        SceneHierarchyOutputTransform? output, ReadOnlySpan<Scalar> destinationArithmetic,
        SceneAffineMatrixEnvelope sourceRuntime, SceneAffineMatrixEnvelope destinationRuntime, CancellationToken token)
    {
        return TryEnclose(node, parent, output, destinationArithmetic, sourceRuntime, destinationRuntime, token, out _);
    }

    /// <summary>Also retains the local part of the same recurrence for later exact-real point contraction.</summary>
    /// <param name="node">Original actual source local and its unchanged conversion contract.</param>
    /// <param name="parent">Completed parent evidence, or null for an original root.</param>
    /// <param name="output">The phase's ideal source and actual destination output context.</param>
    /// <param name="destinationArithmetic">This node's independently executed factor-chain arithmetic.</param>
    /// <param name="sourceRuntime">Actual stored source world image before output conversion.</param>
    /// <param name="destinationRuntime">Actual stored destination world image in comparison space.</param>
    /// <param name="token">Cancellation before arithmetic, per row and before publication.</param>
    /// <param name="pointComparison">
    ///     Optional immutable bounded parent chain; unavailable evidence leaves the original
    ///     comparison intact.
    /// </param>
    /// <returns>The unchanged direct matrix comparison bounds, or null if their optional arithmetic is unavailable.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>
    ///     Node-local conversion and both independently executed rounding losses remain charged. The new
    ///     evidence only defers multiplication by the source local until the actual bind-space point is known.
    /// </remarks>
    internal static double[]? TryEnclose(SceneHierarchyConversionNode node, SceneHierarchyNodeError? parent,
        SceneHierarchyOutputTransform? output, ReadOnlySpan<Scalar> destinationArithmetic,
        SceneAffineMatrixEnvelope sourceRuntime, SceneAffineMatrixEnvelope destinationRuntime, CancellationToken token,
        out SceneHierarchyPointComparison? pointComparison)
    {
        pointComparison = null;
        token.ThrowIfCancellationRequested();
        try
        {
            var sourceArithmetic = SourceArithmetic(node, parent, token);
            SceneAffineMatrixEnvelope? parentRuntime = null;
            IReadOnlyList<double>? parentComparison = null;
            if (parent is not null)
            {
                parentRuntime = parent.DestinationRuntimeWorld;
                parentComparison = parent.RuntimeComparisonErrors;
            }
            else if (output is not null)
            {
                parentRuntime = output.ActualDestinationRoot;
                parentComparison = output.MaximumRootComponentErrors;
            }

            var result = new double[16];
            Span<double> localContributions = stackalloc double[16];
            localContributions.Clear();
            for (var row = 0; row < 4; row++)
            {
                token.ThrowIfCancellationRequested();
                for (var column = 0; column < 3; column++)
                {
                    var index = row * 4 + column;
                    var inherited = node.MaximumLocalComponentErrors[index];
                    var localContribution = inherited;
                    if (parentRuntime is not null)
                    {
                        inherited = 0;
                        localContribution = 0;
                        for (var lane = 0; lane < 4; lane++)
                        {
                            var localDifference = SceneHierarchyArithmetic.Product(
                                node.MaximumLocalComponentErrors[row * 4 + lane],
                                parentRuntime.Components[lane * 4 + column].Magnitude());
                            var parentDifference = SceneHierarchyArithmetic.Product(
                                node.SourceLocal.Components[row * 4 + lane].Magnitude(),
                                parentComparison![lane * 4 + column]);
                            inherited = SceneHierarchyArithmetic.Sum(inherited,
                                SceneHierarchyArithmetic.Sum(localDifference, parentDifference));
                            localContribution = SceneHierarchyArithmetic.Sum(localContribution, localDifference);
                        }
                    }

                    var sourceError = SourceError(sourceArithmetic, output, row, column);
                    result[index] = SceneHierarchyArithmetic.Sum(inherited,
                        SceneHierarchyArithmetic.Sum(sourceError, destinationArithmetic[index].Error));
                    if (!double.IsFinite(result[index]))
                    {
                        return null;
                    }

                    localContributions[index] = SceneHierarchyArithmetic.Sum(localContribution,
                        SceneHierarchyArithmetic.Sum(sourceError, destinationArithmetic[index].Error));
                }
            }

            RefineImages(result, sourceRuntime, destinationRuntime, output);
            token.ThrowIfCancellationRequested();
            pointComparison =
                SceneHierarchyPointComparison.TryCreate(node.SourceLocal, parent, output, localContributions);
            token.ThrowIfCancellationRequested();
            return result;
        }
        catch (NotSupportedException)
        {
            // The original hierarchy remains usable when this independent comparison is unavailable.
            return null;
        }
    }

    /// <summary>Evaluates only this node's source matrix arithmetic over actual stored operands, with inherited errors reset.</summary>
    /// <param name="node">Actual local source matrix and its declared parent-composition policy.</param>
    /// <param name="parent">Completed source parent image; null roots execute no source parent product.</param>
    /// <param name="token">Cancellation before the fixed-size product.</param>
    /// <returns>Arithmetic-only source scalars, or null when the source root performs no product.</returns>
    /// <exception cref="NotSupportedException">
    ///     The original native or standard finite arithmetic profile cannot enclose the
    ///     optional actual domain.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before evaluation.</exception>
    private static Scalar[]? SourceArithmetic(SceneHierarchyConversionNode node, SceneHierarchyNodeError? parent,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (parent is null)
        {
            return null;
        }

        var local = SceneHierarchyArithmetic.Nodes(node.SourceLocal);
        var actualParent = SceneHierarchyArithmetic.Nodes(parent.SourceDocumentRuntimeWorld);
        if (node.SourceWorldComposition == SceneWorldComposition.Granny1Pc53)
        {
            return SceneHierarchyArithmetic.NativeProduct(local, actualParent);
        }

        return SceneHierarchyArithmetic.FloatProduct(local, actualParent);
    }

    /// <summary>Applies the ideal output only after source node arithmetic, without moving it into the source parent chain.</summary>
    /// <param name="arithmetic">Node-only source arithmetic, or null for a root with no source parent multiplication.</param>
    /// <param name="output">The unchanged ideal output transform, or null.</param>
    /// <param name="row">Source matrix row.</param>
    /// <param name="column">Comparison-space output column.</param>
    /// <returns>The transformed source arithmetic bound, including exact zero when no source operation occurred.</returns>
    private static double SourceError(Scalar[]? arithmetic, SceneHierarchyOutputTransform? output, int row, int column)
    {
        if (arithmetic is null)
        {
            return 0;
        }

        if (output is null)
        {
            return arithmetic[row * 4 + column].Error;
        }

        double result = 0;
        for (var lane = 0; lane < 4; lane++)
        {
            result = SceneHierarchyArithmetic.Sum(result, SceneHierarchyArithmetic.Product(
                arithmetic[row * 4 + lane].Error,
                output.IdealSourceTransform.Components[lane * 4 + column].Magnitude()));
        }

        return result;
    }

    /// <summary>
    ///     Intersects the recurrence with an independent actual-image difference without identifying separate runtime
    ///     executions.
    /// </summary>
    /// <param name="comparison">Finite recurrence bounds to refine independently by lane.</param>
    /// <param name="sourceRuntime">Actual source document-space world image.</param>
    /// <param name="destinationRuntime">Actual destination comparison-space world image.</param>
    /// <param name="output">Ideal post-transform applied to the completed source matrix, or null.</param>
    /// <remarks>Broad moving images may give no improvement. A failed optional image keeps the valid recurrence.</remarks>
    private static void RefineImages(double[] comparison, SceneAffineMatrixEnvelope sourceRuntime,
        SceneAffineMatrixEnvelope destinationRuntime, SceneHierarchyOutputTransform? output)
    {
        try
        {
            if (output is not null)
            {
                sourceRuntime = SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
                    SceneHierarchyArithmetic.Nodes(sourceRuntime),
                    SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform)));
            }

            for (var index = 0; index < comparison.Length; index++)
            {
                var difference = (destinationRuntime.Components[index] - sourceRuntime.Components[index]).Magnitude();
                if (double.IsFinite(difference))
                {
                    comparison[index] = Math.Min(comparison[index], difference);
                }
            }
        }
        catch (NotSupportedException)
        {
            // The recurrence is independently valid; image subtraction is not required for its publication.
        }
    }
}
