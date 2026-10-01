// SPDX-License-Identifier: 0BSD

using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds hierarchy amplification and source/destination parent arithmetic over a complete local-envelope window.</summary>
/// <remarks>
/// Local conversion evidence is supplied by the writer, including destination local evaluation, clock and storage errors.
/// A common exact-real original hierarchy avoids subtracting unrelated broad motion envelopes. Destination helper factors
/// execute in their actual chain order; their extra products and inherited errors are charged. The destination arithmetic
/// profile uses round-to-nearest binary32 products/additions, arbitrary association or fused subsets, and optional FTZ/DAZ.
/// An optional output context preserves source document-world grouping while charging the actual destination root edge.
/// It does not infer the correctness of a supplied basis/root conversion, nor certify an arbitrary viewer, skinning,
/// constraints, blending, inverse binds or pixel fidelity.
/// Callers must account for those operations separately and disclose this profile with the result.
/// Time is O(nodes * factors), bounded by 65,536 nodes and sixteen factors per node; retained and working space are O(nodes).
/// </remarks>
public static class SceneHierarchyArithmeticCertificate
{
    /// <summary>Maximum original node count admitted before allocating traversal and result arrays.</summary>
    public const int MaximumNodes = 65_536;
    /// <summary>Maximum executed replacement factors for each original local transform.</summary>
    public const int MaximumFactorsPerNode = 16;

    /// <summary>Certifies the supplied common parameter window without recursion, sampling or modifying the source graph.</summary>
    /// <param name="nodes">Original identities, local envelopes, proved conversion deltas and explicit factor chains.</param>
    /// <param name="cancellationToken">Cancels before allocation and at every bounded node/factor step.</param>
    /// <returns>Immutable per-original-node matrix bounds, in input order.</returns>
    /// <exception cref="ArgumentException">A node, parent reference or hierarchy cycle is invalid.</exception>
    /// <exception cref="NotSupportedException">The node budget or a finite arithmetic enclosure cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    public static IReadOnlyList<SceneHierarchyNodeError> Enclose(IReadOnlyList<SceneHierarchyConversionNode> nodes,
        CancellationToken cancellationToken = default) => Enclose(nodes, null, cancellationToken);

    /// <summary>Compares completed source document-world arithmetic with a destination hierarchy under an actual output root.</summary>
    /// <param name="nodes">Original node identities and proved local conversion contracts.</param>
    /// <param name="outputTransform">Ideal source post-transform and actual destination root evidence; null retains the original API exactly.</param>
    /// <param name="cancellationToken">Cancels every bounded node and factor step.</param>
    /// <returns>Document-space source evidence plus comparison-space reference, source and destination errors in input order.</returns>
    /// <exception cref="ArgumentException">A node, parent reference or hierarchy cycle is invalid.</exception>
    /// <exception cref="NotSupportedException">A count or finite arithmetic bound is inadmissible.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    /// <remarks>An explicit identity output context still represents an executed destination root edge. Source output
    /// conversion is ideal exact-real multiplication after source document-world composition, with no extra source
    /// rounding or synthetic source parent. Any desired source output-runtime arithmetic needs a separate certificate.</remarks>
    public static IReadOnlyList<SceneHierarchyNodeError> Enclose(IReadOnlyList<SceneHierarchyConversionNode> nodes,
        SceneHierarchyOutputTransform? outputTransform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        cancellationToken.ThrowIfCancellationRequested();
        if (nodes.Count > MaximumNodes) throw new NotSupportedException("Hierarchy certification exceeds the node budget.");
        var source = new SceneHierarchyConversionNode[nodes.Count];
        for (var index = 0; index < source.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = nodes[index] ?? throw new ArgumentException("A hierarchy node is null.", nameof(nodes));
            if (node.ParentIndex is { } parent && (parent < 0 || parent >= source.Length))
                throw new ArgumentException("A hierarchy parent is outside the original node array.", nameof(nodes));
            source[index] = node;
        }
        var results = new SceneHierarchyNodeError[source.Length];
        var state = new byte[source.Length];
        var stack = new int[source.Length];
        for (var index = 0; index < source.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (state[index] == 2) continue;
            var cursor = index;
            var depth = 0;
            while (state[cursor] != 2)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (state[cursor] == 1) throw new ArgumentException("A hierarchy contains a parent cycle.", nameof(nodes));
                state[cursor] = 1;
                stack[depth++] = cursor;
                if (source[cursor].ParentIndex is not { } parent) break;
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

    /// <summary>Keeps the original source hierarchy separate from output-space destination propagation and actual factor products.</summary>
    /// <param name="node">The original local source and target factor contract.</param>
    /// <param name="parent">Its already completed original parent, or null.</param>
    /// <param name="output">Optional ideal source post-transform and actual destination-root evidence.</param>
    /// <param name="token">Cancels before each bounded factor operation.</param>
    /// <returns>Document-space source state and comparison-space source/destination bounds.</returns>
    private static SceneHierarchyNodeError EncloseNode(SceneHierarchyConversionNode node, SceneHierarchyNodeError? parent,
        SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        var local = SceneHierarchyArithmetic.Nodes(node.SourceLocal);
        SceneHierarchyArithmetic.RequireFloatMatrix(local);
        var referenceParent = parent is null ? SceneHierarchyArithmetic.Identity() : SceneHierarchyArithmetic.Nodes(parent.SourceDocumentWorld);
        var documentReference = parent is null ? local : SceneHierarchyArithmetic.ExactProduct(local, referenceParent);
        var source = local;
        var sourceRuntime = node.SourceLocal;
        if (parent is not null)
        {
            var sourceParent = SceneHierarchyArithmetic.Nodes(parent.SourceDocumentWorld, parent.SourceDocumentArithmeticErrors);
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
        if (parent is not null) converted = SceneHierarchyArithmetic.ExactProduct(converted,
            SceneHierarchyArithmetic.Nodes(parent.ReferenceWorld, parent.DestinationErrors));
        else if (output is not null) converted = SceneHierarchyArithmetic.ExactProduct(converted,
            SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform, output.MaximumRootComponentErrors));

        // Start with the actual destination parent as an error-free envelope. This pass counts only rounding inside
        // this node's factor chain; inherited errors and local approximation were already propagated above.
        Scalar[]? factorWorld = parent is null ? null : RuntimeEnvelope(parent);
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
                factorWorld = SceneHierarchyArithmetic.FloatProduct(next, factorWorld,
                    node.DestinationFactors[factor], factorRuntime!, out factorRuntime);
        }
        var destinationErrors = SceneHierarchyArithmetic.Errors(converted);
        for (var index = 0; index < destinationErrors.Length; index++)
        {
            destinationErrors[index] = SceneHierarchyArithmetic.Sum(destinationErrors[index], factorWorld![index].Error);
            new Scalar(reference[index].Value, default, default, destinationErrors[index]).RequireFinite();
        }
        var referenceWorld = output is null ? sourceDocumentWorld : SceneHierarchyArithmetic.Envelope(reference);
        var destinationRuntime = SceneHierarchyArithmetic.RuntimeEnvelope(
            SceneHierarchyArithmetic.Nodes(referenceWorld, destinationErrors), factorRuntime);
        // All original finite checks have succeeded. This independent whole-image distance may tighten a
        // symmetric error but never replaces the common reference or the actual factor execution schedule.
        for (var index = 0; index < destinationErrors.Length; index++)
            destinationErrors[index] = Math.Min(destinationErrors[index],
                (destinationRuntime.Components[index] - referenceWorld.Components[index]).Magnitude());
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
            result[index] = new Scalar(error <= 0 ? value : SceneScalarTaylorNode.Enclose(
                Math.BitDecrement(value.Low - error), Math.BitIncrement(value.High + error)), default, default, 0);
        }
        SceneHierarchyArithmetic.RequireFloatMatrix(result);
        return result;
    }
}
