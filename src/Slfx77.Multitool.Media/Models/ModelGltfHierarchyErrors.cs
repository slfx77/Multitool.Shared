// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains transactional per-node maxima so an abandoned broad proof cannot contaminate narrower evidence.</summary>
internal sealed class ModelGltfHierarchyErrors(int count)
{
    /// <summary>The exception data key that marks a refusal as an exceeded allowance, not a structural failure.</summary>
    internal const string AllowanceDataKey = "Slfx77.Multitool.Media.HierarchyAllowance";

    internal double[] Matrices { get; } = new double[count];
    internal double[] Rigid { get; } = new double[count];
    internal double[] Skin { get; } = new double[count];
    internal double[] Directions { get; } = new double[count];

    /// <summary>Clears reusable scratch arrays before a new independent proof attempt.</summary>
    internal void Clear()
    {
        Array.Clear(Matrices);
        Array.Clear(Rigid);
        Array.Clear(Skin);
        Array.Clear(Directions);
    }

    /// <summary>Propagates the exact selected hierarchy and complete geometry for one time window.</summary>
    /// <param name="geometry">Prepared selected geometry in compact node order.</param>
    /// <param name="nodes">Complete local hierarchy evidence for this independent attempt.</param>
    /// <param name="output">The unchanged source and destination output context.</param>
    /// <param name="token">Cancels hierarchy and geometry traversal.</param>
    internal void Accumulate(ModelGltfHierarchyGeometry geometry, SceneHierarchyConversionNode[] nodes,
        SceneHierarchyOutputTransform output, CancellationToken token)
    {
        AccumulateChecked(geometry, nodes, output, null, token);
    }

    /// <summary>Propagates hierarchy and geometry while allowing an already excessive node bound to end the attempt early.</summary>
    /// <param name="geometry">Prepared selected geometry, retaining its existing traversal order.</param>
    /// <param name="nodes">Complete local hierarchy evidence for this independent attempt.</param>
    /// <param name="output">The unchanged source and destination output context.</param>
    /// <param name="token">Cancels hierarchy and geometry traversal.</param>
    /// <param name="validateNode">Optional synchronous admission check after geometry updates the indicated compact node.</param>
    /// <remarks>
    ///     A callback failure leaves partial scratch evidence for the caller to discard; no admitted result is merged
    ///     here.
    /// </remarks>
    internal void AccumulateChecked(ModelGltfHierarchyGeometry geometry, SceneHierarchyConversionNode[] nodes,
        SceneHierarchyOutputTransform output, Action<int>? validateNode, CancellationToken token)
    {
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        for (var index = 0; index < nodes.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            Matrices[index] = proof[index].MaximumAbsoluteComponentError;
        }

        geometry.AccumulateChecked(proof, output, Rigid, Skin, Directions, validateNode, token);
    }

    /// <summary>Admits a completed window only under the original output-position and angular allowances.</summary>
    /// <param name="indices">Original node identities corresponding to the completed error buffers.</param>
    /// <param name="options">Output scaling used by the unchanged displacement allowance.</param>
    /// <param name="token">Cancels between node checks.</param>
    /// <param name="animationIndex">The original clip index, or minus one for the independently checked rest pose.</param>
    /// <param name="window">The retained source-time window, or null for the complete phase.</param>
    /// <exception cref="NotSupportedException">
    ///     A bound is nonfinite or exceeds its allowance; the message identifies the
    ///     phase.
    /// </exception>
    internal void RequireWithinLimit(int[] indices, ModelConvertOptions options, CancellationToken token,
        int animationIndex = -1, (float First, float Last)? window = null)
    {
        for (var index = 0; index < indices.Length; index++)
        {
            RequireNodeWithinLimit(index, indices[index], options, token, animationIndex, window);
        }
    }

    /// <summary>Rejects one node as soon as its accumulated monotone bound exceeds an unchanged phase allowance.</summary>
    /// <param name="index">Compact index into this attempt's error arrays.</param>
    /// <param name="originalNode">Original source identity used in the existing failure diagnostic.</param>
    /// <param name="options">Output scaling used by the unchanged displacement allowance.</param>
    /// <param name="token">Cancels before examining the node.</param>
    /// <param name="animationIndex">The original clip index, or minus one for rest.</param>
    /// <param name="window">The retained source-time interval, or null for the complete phase.</param>
    /// <exception cref="NotSupportedException">A bound is nonfinite or exceeds its allowance.</exception>
    internal void RequireNodeWithinLimit(int index, int originalNode, ModelConvertOptions options,
        CancellationToken token, int animationIndex = -1, (float First, float Last)? window = null)
    {
        token.ThrowIfCancellationRequested();
        var limit = .0005 * options.Scale;
        Require(originalNode, Rigid[index], limit, "rigid output-position allowance", animationIndex, window);
        Require(originalNode, Skin[index], limit, "skinned output-position allowance", animationIndex, window);
        Require(originalNode, Directions[index], ModelGltfHierarchyDirections.MaximumDegrees,
            "world-direction allowance (degrees)", animationIndex, window);
    }

    /// <summary>Applies the unchanged early-stop check to one node, unless the rest phase left it unproved.</summary>
    /// <param name="unproved">Per compact node, whether its rest bound already exceeded an allowance.</param>
    /// <param name="index">Compact index into this attempt's error arrays.</param>
    /// <param name="indices">Original node identities in compact order.</param>
    /// <param name="options">Output scaling used by the unchanged displacement allowance.</param>
    /// <param name="token">Cancels before examining the node.</param>
    /// <param name="animationIndex">The original clip index.</param>
    /// <param name="window">The retained source-time interval, or null for the complete phase.</param>
    /// <exception cref="NotSupportedException">A proved node's bound is nonfinite or exceeds its allowance.</exception>
    internal void RequireProvedWithinLimit(bool[] unproved, int index, int[] indices, ModelConvertOptions options,
        CancellationToken token, int animationIndex, (float First, float Last)? window)
    {
        if (!unproved[index])
        {
            RequireNodeWithinLimit(index, indices[index], options, token, animationIndex, window);
        }
    }

    /// <summary>Applies the unchanged completed-window check to every node the rest phase proved.</summary>
    /// <param name="unproved">Per compact node, whether its rest bound already exceeded an allowance.</param>
    /// <param name="indices">Original node identities in compact order.</param>
    /// <param name="options">Output scaling used by the unchanged displacement allowance.</param>
    /// <param name="token">Cancels between node checks.</param>
    /// <param name="animationIndex">The original clip index.</param>
    /// <param name="window">The retained source-time interval, or null for the complete phase.</param>
    /// <exception cref="NotSupportedException">A proved node's bound is nonfinite or exceeds its allowance.</exception>
    internal void RequireProvedWithinLimit(bool[] unproved, int[] indices, ModelConvertOptions options,
        CancellationToken token, int animationIndex, (float First, float Last)? window)
    {
        for (var index = 0; index < indices.Length; index++)
        {
            RequireProvedWithinLimit(unproved, index, indices, options, token, animationIndex, window);
        }
    }

    /// <summary>Whether one node's accumulated bound is not finite or exceeds an unchanged phase allowance.</summary>
    /// <param name="index">Compact index into this attempt's error arrays.</param>
    /// <param name="options">Output scaling used by the unchanged displacement allowance.</param>
    /// <returns>True when no bound within the allowances is established for the node; nothing is thrown.</returns>
    internal bool Exceeds(int index, ModelConvertOptions options)
    {
        var limit = .0005 * options.Scale;
        // Written as negated comparisons so a NaN bound counts as exceeded.
        return !double.IsFinite(Matrices[index]) || !(Rigid[index] <= limit) || !(Skin[index] <= limit) ||
               !(Directions[index] <= ModelGltfHierarchyDirections.MaximumDegrees);
    }

    /// <summary>Merges an admitted complete window, leaving the retained result independent of reusable scratch.</summary>
    internal void Merge(ModelGltfHierarchyErrors completed, CancellationToken token)
    {
        for (var index = 0; index < Matrices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            Matrices[index] = Math.Max(Matrices[index], completed.Matrices[index]);
            Rigid[index] = Math.Max(Rigid[index], completed.Rigid[index]);
            Skin[index] = Math.Max(Skin[index], completed.Skin[index]);
            Directions[index] = Math.Max(Directions[index], completed.Directions[index]);
        }
    }

    /// <summary>Refuses a nonfinite or excessive result without changing its fixed allowance.</summary>
    /// <param name="node">Original source node index.</param>
    /// <param name="error">Complete computed error bound.</param>
    /// <param name="limit">Unchanged admission threshold.</param>
    /// <param name="label">The failed bound's description and units.</param>
    /// <param name="animationIndex">The original clip index, or minus one for rest.</param>
    /// <param name="window">Optional retained source-time interval.</param>
    private static void Require(int node, double error, double limit, string label, int animationIndex,
        (float First, float Last)? window)
    {
        if (!double.IsFinite(error) || error > limit)
        {
            var phase = "rest pose";
            if (animationIndex >= 0)
            {
                phase = window is { } span
                    ? string.Create(CultureInfo.InvariantCulture,
                        $"animation {animationIndex}, source interval=[{span.First:R}, {span.Last:R}]")
                    : string.Create(CultureInfo.InvariantCulture, $"animation {animationIndex}, complete clip");
            }

            var failure = new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Node {node} exceeds the complete {label}: {error:R} > {limit:R}. Phase: {phase}."));
            failure.Data[AllowanceDataKey] = true;
            throw failure;
        }
    }

    /// <summary>Whether a refusal came from an exceeded or nonfinite allowance check of this class.</summary>
    /// <param name="failure">A refusal raised during a proof attempt.</param>
    /// <returns>True for an allowance refusal; false for a structural one, such as a singular direction map.</returns>
    internal static bool IsAllowance(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return failure.Data[AllowanceDataKey] is true;
    }
}
