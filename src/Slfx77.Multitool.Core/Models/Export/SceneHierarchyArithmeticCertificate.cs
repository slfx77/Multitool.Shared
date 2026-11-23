// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds hierarchy amplification and source/destination parent arithmetic over a complete local-envelope window.</summary>
/// <remarks>
///     Local conversion evidence is supplied by the writer, including destination local evaluation, clock and storage
///     errors.
///     A common exact-real original hierarchy avoids subtracting unrelated broad motion envelopes. Destination helper
///     factors
///     execute in their actual chain order; their extra products and inherited errors are charged. The destination
///     arithmetic
///     profile uses round-to-nearest binary32 products/additions, arbitrary association or fused subsets, and optional
///     FTZ/DAZ.
///     An optional output context preserves source document-world grouping while charging the actual destination root
///     edge.
///     It does not infer the correctness of a supplied basis/root conversion, nor certify an arbitrary viewer, skinning,
///     constraints, blending, inverse binds or pixel fidelity.
///     Callers must account for those operations separately and disclose this profile with the result.
///     The stored-world entry point instead treats supplied source matrices as completed authoritative snapshots;
///     it performs no source hierarchy arithmetic and does not reconstruct their original local transforms.
///     Time is O(nodes * factors), bounded by 65,536 nodes and sixteen factors per node; retained and working space are
///     O(nodes).
/// </remarks>
public static class SceneHierarchyArithmeticCertificate
{
    /// <summary>Maximum original node count admitted before allocating traversal and result arrays.</summary>
    public const int MaximumNodes = 65_536;

    /// <summary>Maximum executed replacement factors for each original local transform.</summary>
    public const int MaximumFactorsPerNode = 16;

    /// <summary>Bounds an ordinary destination hierarchy against exact, already evaluated Float32 source worlds.</summary>
    /// <param name="sourceWorlds">Authoritative finite affine source matrices in document space, in original node order.</param>
    /// <param name="destinationNodes">Matching original identities with destination parents and executed local factors.</param>
    /// <param name="outputTransform">Optional ideal source post-transform and actual executed destination root.</param>
    /// <param name="cancellationToken">
    ///     Cancels before allocation, while copying, at each traversal step and before
    ///     publication.
    /// </param>
    /// <returns>Immutable per-node evidence with exact source snapshots and complete destination matrix differences.</returns>
    /// <exception cref="ArgumentNullException">A list is null.</exception>
    /// <exception cref="ArgumentException">Counts differ, a source world is invalid, or a node, parent or cycle is invalid.</exception>
    /// <exception cref="NotSupportedException">The node budget or finite destination arithmetic cannot be admitted.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication of the complete result.</exception>
    /// <remarks>
    ///     Source worlds are snapshots, not local factors: their generation, node correspondence and constancy
    ///     throughout the claimed phase are caller premises. Zero source matrix error means these stored values are the
    ///     reference; it does not claim their generating arithmetic was exact. Source points and directions still require
    ///     their own evaluation certificates. The ideal output transform applies after the source snapshot, while the
    ///     actual destination root participates in every root's executed product. Its complete runtime envelope includes
    ///     root storage and evaluation uncertainty. No source-parent recurrence or animated correlation is inferred.
    ///     Work is O(nodes * factors), space is O(nodes), and no recursive traversal or partial result is used.
    ///     Input lists must not be concurrently mutated during their bounded snapshot copy.
    /// </remarks>
    public static IReadOnlyList<SceneHierarchyNodeError> EncloseStoredWorlds(IReadOnlyList<Matrix4x4> sourceWorlds,
        IReadOnlyList<SceneHierarchyDestinationNode> destinationNodes,
        SceneHierarchyOutputTransform? outputTransform = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceWorlds);
        ArgumentNullException.ThrowIfNull(destinationNodes);
        cancellationToken.ThrowIfCancellationRequested();
        if (sourceWorlds.Count != destinationNodes.Count)
        {
            throw new ArgumentException("Stored source worlds must match every destination node.",
                nameof(destinationNodes));
        }

        if (sourceWorlds.Count > MaximumNodes)
        {
            throw new NotSupportedException("Stored-world certification exceeds the node budget.");
        }

        var worlds = new SceneAffineMatrixEnvelope[sourceWorlds.Count];
        for (var index = 0; index < worlds.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            worlds[index] = SceneAffineMatrixEnvelope.FromMatrix(sourceWorlds[index]);
        }

        return EncloseSourceWorlds(worlds, destinationNodes, outputTransform, cancellationToken);
    }

    /// <summary>Compares an ordinary destination hierarchy with already enclosed source world outputs.</summary>
    /// <param name="sourceWorlds">Complete source runtime ranges in original node order and document space.</param>
    /// <param name="destinationNodes">Matching destination identities, parents and executed local factor ranges.</param>
    /// <param name="outputTransform">Optional ideal source post-transform and actual executed destination root.</param>
    /// <param name="cancellationToken">Cancels bounded copying, traversal and publication.</param>
    /// <returns>Immutable source-reference and destination-difference evidence in original node order.</returns>
    /// <exception cref="ArgumentNullException">A list is null.</exception>
    /// <exception cref="ArgumentException">Counts, null entries, parent indices or cycles are invalid.</exception>
    /// <exception cref="NotSupportedException">The node budget or finite Float32 matrix domain cannot be admitted.</exception>
    /// <exception cref="OperationCanceledException">No partial evidence is published.</exception>
    /// <remarks>
    ///     Source generation, clock correspondence and whole-domain definedness are caller premises.
    ///     Source arithmetic is already enclosed, so zero additional source error does not imply ideal arithmetic.
    ///     Independent box subtraction is conservative and can require narrower synchronized windows. No local
    ///     source recurrence or correlation is manufactured. Work is O(nodes * factors), space O(nodes), with
    ///     the existing node/factor budgets. Input collections must remain stable during the snapshot copy.
    /// </remarks>
    public static IReadOnlyList<SceneHierarchyNodeError> EncloseSourceWorlds(
        IReadOnlyList<SceneAffineMatrixEnvelope> sourceWorlds,
        IReadOnlyList<SceneHierarchyDestinationNode> destinationNodes,
        SceneHierarchyOutputTransform? outputTransform = null, CancellationToken cancellationToken = default)
    {
        return EncloseSourceWorlds(sourceWorlds, destinationNodes, true, outputTransform, cancellationToken);
    }

    /// <summary>Completes the same matrix proof while optionally omitting unused point-contraction evidence.</summary>
    /// <param name="sourceWorlds">Authoritative source runtime ranges over the complete common window.</param>
    /// <param name="destinationNodes">Matching destination identities and executed local factors.</param>
    /// <param name="includePointComparison">Whether to construct the optional destination point recurrence.</param>
    /// <param name="outputTransform">The same ideal source and executed destination output context.</param>
    /// <param name="cancellationToken">Cancels admission, traversal and completed publication.</param>
    /// <returns>The unchanged matrix/source/runtime bounds, with no point recurrence when omitted.</returns>
    /// <exception cref="ArgumentNullException">A list is null.</exception>
    /// <exception cref="ArgumentException">Counts, entries, parents or cycles are invalid.</exception>
    /// <exception cref="NotSupportedException">The original node or finite arithmetic admission fails.</exception>
    /// <exception cref="OperationCanceledException">No partial result is published.</exception>
    /// <remarks>
    ///     Omitting the optional recurrence never changes source arithmetic, matrix errors or runtime
    ///     images. Callers that need rigid or skin point contraction must retain it. The existing overload always
    ///     includes it. This controls preparation work, not an alternative arithmetic or fidelity policy.
    /// </remarks>
    public static IReadOnlyList<SceneHierarchyNodeError> EncloseSourceWorlds(
        IReadOnlyList<SceneAffineMatrixEnvelope> sourceWorlds,
        IReadOnlyList<SceneHierarchyDestinationNode> destinationNodes, bool includePointComparison,
        SceneHierarchyOutputTransform? outputTransform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sourceWorlds);
        ArgumentNullException.ThrowIfNull(destinationNodes);
        cancellationToken.ThrowIfCancellationRequested();
        if (sourceWorlds.Count != destinationNodes.Count)
        {
            throw new ArgumentException("Source world ranges must match every destination node.",
                nameof(destinationNodes));
        }

        if (sourceWorlds.Count > MaximumNodes)
        {
            throw new NotSupportedException("Source-world certification exceeds the node budget.");
        }

        var worlds = new SceneAffineMatrixEnvelope[sourceWorlds.Count];
        var nodes = new SceneHierarchyDestinationNode[worlds.Length];
        for (var index = 0; index < worlds.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            worlds[index] = sourceWorlds[index] ??
                            throw new ArgumentException("A source world range is null.", nameof(sourceWorlds));
            SceneHierarchyArithmetic.RequireFloatMatrix(SceneHierarchyArithmetic.Nodes(worlds[index]));
            var node = destinationNodes[index] ??
                       throw new ArgumentException("A destination hierarchy node is null.", nameof(destinationNodes));
            if (node.ParentIndex is { } parent && (parent < 0 || parent >= worlds.Length))
            {
                throw new ArgumentException("A destination parent is outside the original node array.",
                    nameof(destinationNodes));
            }

            nodes[index] = node;
        }

        var results = new SceneHierarchyNodeError[worlds.Length];
        var state = new byte[worlds.Length];
        var stack = new int[worlds.Length];
        for (var index = 0; index < worlds.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (state[index] == 2)
            {
                continue;
            }

            var cursor = index;
            var depth = 0;
            while (state[cursor] != 2)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (state[cursor] == 1)
                {
                    throw new ArgumentException("A destination hierarchy contains a parent cycle.",
                        nameof(destinationNodes));
                }

                state[cursor] = 1;
                stack[depth++] = cursor;
                if (nodes[cursor].ParentIndex is not { } parent)
                {
                    break;
                }

                cursor = parent;
            }

            while (depth > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var current = stack[--depth];
                var node = nodes[current];
                results[current] = EncloseSourceWorldNode(worlds[current], node,
                    node.ParentIndex is { } parent ? results[parent] : null, outputTransform,
                    includePointComparison, cancellationToken);
                state[current] = 2;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Array.AsReadOnly(results);
    }

    /// <summary>Executes only the destination factor schedule and compares its runtime image with the source world range.</summary>
    /// <param name="sourceWorld">A completed source-runtime range, never recomposed from another node.</param>
    /// <param name="node">The actual destination factor chain.</param>
    /// <param name="parent">Completed destination-parent evidence, or null for a root.</param>
    /// <param name="output">Ideal source output and actual destination root, or null.</param>
    /// <param name="includePointComparison">Whether the caller will consume the optional point recurrence.</param>
    /// <param name="token">Cancellation before each factor and before returning completed evidence.</param>
    /// <returns>Complete finite matrix bounds without a source-local point recurrence.</returns>
    private static SceneHierarchyNodeError EncloseSourceWorldNode(SceneAffineMatrixEnvelope sourceWorld,
        SceneHierarchyDestinationNode node, SceneHierarchyNodeError? parent,
        SceneHierarchyOutputTransform? output, bool includePointComparison, CancellationToken token)
    {
        var reference = sourceWorld;
        if (output is not null)
        {
            reference = SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
                SceneHierarchyArithmetic.Nodes(sourceWorld),
                SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform)));
        }

        var runtime = parent?.DestinationRuntimeWorld ?? output?.ActualDestinationRoot;
        var factors = runtime is null ? null : SceneHierarchyArithmetic.Nodes(runtime);
        if (factors is not null)
        {
            SceneHierarchyArithmetic.RequireFloatMatrix(factors);
        }

        for (var index = node.DestinationFactors.Count - 1; index >= 0; index--)
        {
            token.ThrowIfCancellationRequested();
            var nextRuntime = node.DestinationFactors[index];
            var next = SceneHierarchyArithmetic.Nodes(nextRuntime);
            SceneHierarchyArithmetic.RequireFloatMatrix(next);
            if (factors is null)
            {
                factors = next;
                runtime = nextRuntime;
            }
            else
            {
                factors = SceneHierarchyArithmetic.FloatProduct(next, factors, nextRuntime, runtime!, out runtime);
            }
        }

        var errors = new double[16];
        for (var lane = 0; lane < errors.Length; lane++)
        {
            if ((lane & 3) == 3)
            {
                continue;
            }

            errors[lane] = (runtime!.Components[lane] - reference.Components[lane]).Magnitude();
            new Scalar(reference.Components[lane], default, default, errors[lane]).RequireFinite();
        }

        token.ThrowIfCancellationRequested();
        var sourceErrors = new double[16];
        var point = includePointComparison
            ? DestinationPointComparison(reference, node, parent, output, factors!, token)
            : null;
        return new SceneHierarchyNodeError(reference, sourceErrors, errors, sourceWorld, sourceErrors,
            sourceWorld, runtime!)
        {
            DestinationPointComparison =
                point?.WithCompletedDestinationComparison(reference, runtime!, output, errors, sourceWorld)
        };
    }

    /// <summary>
    ///     Contracts destination rounding through actual local factors while retaining authoritative source-world
    ///     references.
    /// </summary>
    /// <param name="reference">The unchanged current source-world reference in comparison space.</param>
    /// <param name="node">The original complete destination factor chain.</param>
    /// <param name="parent">Completed parent evidence.</param>
    /// <param name="outputTransform">The identical ideal and actual output-root context.</param>
    /// <param name="completed">Original factor execution whose errors contain only new products over the actual parent image.</param>
    /// <param name="token">Cancels local folding and optional publication.</param>
    /// <returns>Optional evidence for D−S = (L*S_parent−S+roundoff) + L*(D_parent−S_parent).</returns>
    /// <remarks>
    ///     All original matrix admission has already completed. One fixed-size local image and two
    ///     sixteen-lane arrays per node remain bounded by MaximumNodes; query depth is independently capped. The
    ///     existing local-contribution array may retain executed rounding separately only after the original full
    ///     component bounds have been admitted and exact reconstruction from the immutable owners is verified.
    /// </remarks>
    private static SceneHierarchyPointComparison? DestinationPointComparison(SceneAffineMatrixEnvelope reference,
        SceneHierarchyDestinationNode node, SceneHierarchyNodeError? parent,
        SceneHierarchyOutputTransform? outputTransform,
        Scalar[] completed, CancellationToken token)
    {
        if (parent is not null && (parent.DestinationPointComparison is not { } previous ||
                                   previous.Depth >= SceneHierarchyPointComparison.MaximumDepth ||
                                   !previous.MatchesDestinationReference(parent.ReferenceWorld, outputTransform)))
        {
            return null;
        }

        try
        {
            var local = SceneHierarchyArithmetic.Nodes(node.DestinationFactors[^1]);
            for (var index = node.DestinationFactors.Count - 2; index >= 0; index--)
            {
                token.ThrowIfCancellationRequested();
                local = SceneHierarchyArithmetic.ExactProduct(
                    SceneHierarchyArithmetic.Nodes(node.DestinationFactors[index]), local);
            }

            var parentReference = parent?.ReferenceWorld ?? outputTransform?.IdealSourceTransform;
            var ideal = parentReference is null
                ? local
                : SceneHierarchyArithmetic.ExactProduct(local,
                    SceneHierarchyArithmetic.Nodes(parentReference));
            Span<double> contributions = stackalloc double[16];
            Span<double> roundoff = stackalloc double[16];
            contributions.Clear();
            roundoff.Clear();
            for (var lane = 0; lane < contributions.Length; lane++)
            {
                if ((lane & 3) == 3)
                {
                    continue;
                }

                contributions[lane] = SceneHierarchyArithmetic.Sum(
                    (ideal[lane].Value - reference.Components[lane]).Magnitude(), completed[lane].Error);
                roundoff[lane] = completed[lane].Error;
            }

            token.ThrowIfCancellationRequested();
            return SceneHierarchyPointComparison.TryCreateDestination(reference,
                SceneHierarchyArithmetic.Envelope(local),
                parent, outputTransform, contributions, roundoff,
                (node.DestinationFactors.Count == 1 ? node.DestinationFactors[0].TrsPointEvidence : null,
                    SceneTrsFactorPointEvidence.TryCreate(node.DestinationFactors)));
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Certifies the supplied common parameter window without recursion, sampling or modifying the source graph.</summary>
    /// <param name="nodes">Original identities, local envelopes, proved conversion deltas and explicit factor chains.</param>
    /// <param name="cancellationToken">Cancels before allocation and at every bounded node/factor step.</param>
    /// <returns>Immutable per-original-node matrix bounds, in input order.</returns>
    /// <exception cref="ArgumentException">A node, parent reference or hierarchy cycle is invalid.</exception>
    /// <exception cref="NotSupportedException">The node budget or a finite arithmetic enclosure cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    public static IReadOnlyList<SceneHierarchyNodeError> Enclose(IReadOnlyList<SceneHierarchyConversionNode> nodes,
        CancellationToken cancellationToken = default)
    {
        return Enclose(nodes, null, cancellationToken);
    }

    /// <summary>Compares completed source document-world arithmetic with a destination hierarchy under an actual output root.</summary>
    /// <param name="nodes">Original node identities and proved local conversion contracts.</param>
    /// <param name="outputTransform">
    ///     Ideal source post-transform and actual destination root evidence; null retains the
    ///     original API exactly.
    /// </param>
    /// <param name="cancellationToken">Cancels every bounded node and factor step.</param>
    /// <returns>Document-space source evidence plus comparison-space reference, source and destination errors in input order.</returns>
    /// <exception cref="ArgumentException">A node, parent reference or hierarchy cycle is invalid.</exception>
    /// <exception cref="NotSupportedException">A count or finite arithmetic bound is inadmissible.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    /// <remarks>
    ///     An explicit identity output context still represents an executed destination root edge. Source output
    ///     conversion is ideal exact-real multiplication after source document-world composition, with no extra source
    ///     rounding or synthetic source parent. Any desired source output-runtime arithmetic needs a separate certificate.
    /// </remarks>
    public static IReadOnlyList<SceneHierarchyNodeError> Enclose(IReadOnlyList<SceneHierarchyConversionNode> nodes,
        SceneHierarchyOutputTransform? outputTransform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        cancellationToken.ThrowIfCancellationRequested();
        if (nodes.Count > MaximumNodes)
        {
            throw new NotSupportedException("Hierarchy certification exceeds the node budget.");
        }

        var source = new SceneHierarchyConversionNode[nodes.Count];
        for (var index = 0; index < source.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = nodes[index] ?? throw new ArgumentException("A hierarchy node is null.", nameof(nodes));
            if (node.ParentIndex is { } parent && (parent < 0 || parent >= source.Length))
            {
                throw new ArgumentException("A hierarchy parent is outside the original node array.", nameof(nodes));
            }

            source[index] = node;
        }

        var results = new SceneHierarchyNodeError[source.Length];
        var state = new byte[source.Length];
        var stack = new int[source.Length];
        for (var index = 0; index < source.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (state[index] == 2)
            {
                continue;
            }

            var cursor = index;
            var depth = 0;
            while (state[cursor] != 2)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (state[cursor] == 1)
                {
                    throw new ArgumentException("A hierarchy contains a parent cycle.", nameof(nodes));
                }

                state[cursor] = 1;
                stack[depth++] = cursor;
                if (source[cursor].ParentIndex is not { } parent)
                {
                    break;
                }

                cursor = parent;
            }

            while (depth > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var current = stack[--depth];
                var node = source[current];
                results[current] = EncloseNode(node, node.ParentIndex is { } parent ? results[parent] : null,
                    outputTransform, cancellationToken);
                state[current] = 2;
            }
        }

        return Array.AsReadOnly(results);
    }

    /// <summary>
    ///     Keeps the original source hierarchy separate from output-space destination propagation and actual factor
    ///     products.
    /// </summary>
    /// <param name="node">The original local source and target factor contract.</param>
    /// <param name="parent">Its already completed original parent, or null.</param>
    /// <param name="output">Optional ideal source post-transform and actual destination-root evidence.</param>
    /// <param name="token">Cancels before each bounded factor operation.</param>
    /// <returns>Document-space source state and comparison-space source/destination bounds.</returns>
    private static SceneHierarchyNodeError EncloseNode(SceneHierarchyConversionNode node,
        SceneHierarchyNodeError? parent,
        SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        var local = SceneHierarchyArithmetic.Nodes(node.SourceLocal);
        SceneHierarchyArithmetic.RequireFloatMatrix(local);
        var referenceParent = parent is null
            ? SceneHierarchyArithmetic.Identity()
            : SceneHierarchyArithmetic.Nodes(parent.SourceDocumentWorld);
        var documentReference = parent is null ? local : SceneHierarchyArithmetic.ExactProduct(local, referenceParent);
        var source = local;
        var sourceRuntime = node.SourceLocal;
        if (parent is not null)
        {
            var sourceParent =
                SceneHierarchyArithmetic.Nodes(parent.SourceDocumentWorld, parent.SourceDocumentArithmeticErrors);
            source = node.SourceWorldComposition == SceneWorldComposition.Granny1Pc53
                ? SceneHierarchyArithmetic.NativeProduct(local, sourceParent, node.SourceLocal,
                    parent.SourceDocumentRuntimeWorld, out sourceRuntime)
                : SceneHierarchyArithmetic.FloatProduct(local, sourceParent, node.SourceLocal,
                    parent.SourceDocumentRuntimeWorld, out sourceRuntime);
        }

        var sourceDocumentWorld = SceneHierarchyArithmetic.Envelope(documentReference);
        var sourceDocumentErrors = SceneHierarchyArithmetic.Errors(source);
        var reference = documentReference;
        var sourceErrors = sourceDocumentErrors;
        if (output is not null)
        {
            var ideal = SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform);
            reference = SceneHierarchyArithmetic.ExactProduct(documentReference, ideal);
            // Ideal output conversion performs no runtime operation. With no carried source deviation its error is
            // identically zero; generic outward 0 + 0 and 0 * magnitude bounds must not invent a runtime charge.
            if (sourceDocumentErrors.Any(static error => error > 0))
            {
                var sourceOutput = SceneHierarchyArithmetic.ExactProduct(
                    SceneHierarchyArithmetic.Nodes(sourceDocumentWorld, sourceDocumentErrors), ideal);
                sourceErrors = SceneHierarchyArithmetic.Errors(sourceOutput);
            }
        }

        var converted = SceneHierarchyArithmetic.Nodes(node.SourceLocal, node.MaximumLocalComponentErrors);
        if (parent is not null)
        {
            converted = SceneHierarchyArithmetic.ExactProduct(converted,
                SceneHierarchyArithmetic.Nodes(parent.ReferenceWorld, parent.DestinationErrors));
        }
        else if (output is not null)
        {
            converted = SceneHierarchyArithmetic.ExactProduct(converted,
                SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform, output.MaximumRootComponentErrors));
        }

        // Start with the actual destination parent as an error-free envelope. This pass counts only rounding inside
        // this node's factor chain; inherited errors and local approximation were already propagated above.
        var factorWorld = parent is null ? null : RuntimeEnvelope(parent);
        var factorRuntime = parent?.DestinationRuntimeWorld;
        if (parent is null && output is not null)
        {
            factorWorld = SceneHierarchyArithmetic.Nodes(output.ActualDestinationRoot);
            SceneHierarchyArithmetic.RequireFloatMatrix(factorWorld);
            factorRuntime = output.ActualDestinationRoot;
        }

        for (var factor = node.DestinationFactors.Count - 1; factor >= 0; factor--)
        {
            token.ThrowIfCancellationRequested();
            var next = SceneHierarchyArithmetic.Nodes(node.DestinationFactors[factor]);
            SceneHierarchyArithmetic.RequireFloatMatrix(next);
            if (factorWorld is null)
            {
                factorWorld = next;
                factorRuntime = node.DestinationFactors[factor];
            }
            else
            {
                factorWorld = SceneHierarchyArithmetic.FloatProduct(next, factorWorld,
                    node.DestinationFactors[factor], factorRuntime!, out factorRuntime);
            }
        }

        var destinationErrors = SceneHierarchyArithmetic.Errors(converted);
        for (var index = 0; index < destinationErrors.Length; index++)
        {
            destinationErrors[index] =
                SceneHierarchyArithmetic.Sum(destinationErrors[index], factorWorld![index].Error);
            new Scalar(reference[index].Value, default, default, destinationErrors[index]).RequireFinite();
        }

        var referenceWorld = output is null ? sourceDocumentWorld : SceneHierarchyArithmetic.Envelope(reference);
        var destinationRuntime = SceneHierarchyArithmetic.RuntimeEnvelope(
            SceneHierarchyArithmetic.Nodes(referenceWorld, destinationErrors), factorRuntime);
        // All original finite checks have succeeded. This independent whole-image distance may tighten a
        // symmetric error but never replaces the common reference or the actual factor execution schedule.
        for (var index = 0; index < destinationErrors.Length; index++)
        {
            destinationErrors[index] = Math.Min(destinationErrors[index],
                (destinationRuntime.Components[index] - referenceWorld.Components[index]).Magnitude());
        }

        var comparison = SceneHierarchyComparison.TryEnclose(node, parent, output, factorWorld!,
            sourceRuntime, destinationRuntime, token, out var pointComparison);
        return new SceneHierarchyNodeError(referenceWorld, sourceErrors, destinationErrors,
            sourceDocumentWorld, sourceDocumentErrors, sourceRuntime, destinationRuntime, comparison, pointComparison);
    }

    /// <summary>Encloses the actual destination parent while resetting error accounting for the local rounding-only pass.</summary>
    private static Scalar[] RuntimeEnvelope(SceneHierarchyNodeError parent)
    {
        var result = new Scalar[16];
        for (var index = 0; index < result.Length; index++)
        {
            var value = parent.ReferenceWorld.Components[index];
            var error = parent.DestinationErrors[index];
            result[index] = new Scalar(error <= 0
                ? value
                : SceneScalarTaylorNode.Enclose(
                    Math.BitDecrement(value.Low - error), Math.BitIncrement(value.High + error)), default, default, 0);
        }

        SceneHierarchyArithmetic.RequireFloatMatrix(result);
        return result;
    }
}
