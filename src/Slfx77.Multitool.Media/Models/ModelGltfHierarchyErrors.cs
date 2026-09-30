// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains transactional per-node maxima so an abandoned broad proof cannot contaminate narrower evidence.</summary>
internal sealed class ModelGltfHierarchyErrors(int count)
{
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
    internal void Accumulate(ModelGltfHierarchyGeometry geometry, SceneHierarchyConversionNode[] nodes,
        SceneHierarchyOutputTransform output, CancellationToken token)
    {
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        for (var index = 0; index < nodes.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            Matrices[index] = proof[index].MaximumAbsoluteComponentError;
        }
        geometry.Accumulate(proof, output, Rigid, Skin, Directions, token);
    }

    /// <summary>Admits a completed window only under the original output-position and angular allowances.</summary>
    /// <param name="indices">Original node identities corresponding to the completed error buffers.</param>
    /// <param name="options">Output scaling used by the unchanged displacement allowance.</param>
    /// <param name="token">Cancels between node checks.</param>
    /// <param name="animationIndex">The original clip index, or minus one for the independently checked rest pose.</param>
    /// <param name="window">The retained source-time window, or null for the complete phase.</param>
    /// <exception cref="NotSupportedException">A bound is nonfinite or exceeds its allowance; the message identifies the phase.</exception>
    internal void RequireWithinLimit(int[] indices, ModelConvertOptions options, CancellationToken token,
        int animationIndex = -1, (float First, float Last)? window = null)
    {
        var limit = .0005 * options.Scale;
        for (var index = 0; index < indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            Require(indices[index], Rigid[index], limit, "rigid output-position allowance", animationIndex, window);
            Require(indices[index], Skin[index], limit, "skinned output-position allowance", animationIndex, window);
            Require(indices[index], Directions[index], ModelGltfHierarchyDirections.MaximumDegrees,
                "world-direction allowance (degrees)", animationIndex, window);
        }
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
    /// <param name="node">Original source node index.</param><param name="error">Complete computed error bound.</param>
    /// <param name="limit">Unchanged admission threshold.</param><param name="label">The failed bound's description and units.</param>
    /// <param name="animationIndex">The original clip index, or minus one for rest.</param>
    /// <param name="window">Optional retained source-time interval.</param>
    private static void Require(int node, double error, double limit, string label, int animationIndex,
        (float First, float Last)? window)
    {
        if (!double.IsFinite(error) || error > limit)
        {
            var phase = "rest pose";
            if (animationIndex >= 0)
                phase = window is { } span
                    ? string.Create(CultureInfo.InvariantCulture, $"animation {animationIndex}, source interval=[{span.First:R}, {span.Last:R}]")
                    : string.Create(CultureInfo.InvariantCulture, $"animation {animationIndex}, complete clip");
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Node {node} exceeds the complete {label}: {error:R} > {limit:R}. Phase: {phase}."));
        }
    }
}
