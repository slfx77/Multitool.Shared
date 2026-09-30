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
    internal void RequireWithinLimit(int[] indices, ModelConvertOptions options, CancellationToken token)
    {
        var limit = .0005 * options.Scale;
        for (var index = 0; index < indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            Require(indices[index], Rigid[index], limit, "rigid output-position allowance");
            Require(indices[index], Skin[index], limit, "skinned output-position allowance");
            Require(indices[index], Directions[index], ModelGltfHierarchyDirections.MaximumDegrees,
                "world-direction allowance (degrees)");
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
    private static void Require(int node, double error, double limit, string label)
    {
        if (!double.IsFinite(error) || error > limit)
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Node {node} exceeds the complete {label}: {error:R} > {limit:R}."));
    }
}
