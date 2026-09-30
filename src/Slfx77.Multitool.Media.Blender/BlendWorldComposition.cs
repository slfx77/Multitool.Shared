// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reports and rejects native parent arithmetic that Blender cannot yet reproduce with a proved bound.</summary>
internal static class BlendWorldComposition
{
    /// <summary>Identifies an unsupported parent-composition policy independently of the node's local transform.</summary>
    /// <param name="node">The immutable source node, including static rest or an undriven joint.</param>
    /// <returns>A concrete no-bound limitation, or null for ordinary parent arithmetic.</returns>
    internal static string? Limitation(SceneNode node)
    {
        if (node.WorldComposition == SceneWorldComposition.Standard) return null;
        return string.Create(CultureInfo.InvariantCulture,
            $"Node world-composition policy {node.WorldComposition} is unsupported by the Blender hierarchy. Its native parent multiplication and rounding are not reproduced, including static rest and undriven nodes. No world-space error bound is established. Blend execution and package construction are refused until a bounded conversion exists.");
    }

    /// <summary>Rejects unsupported hierarchy arithmetic before a package or Blender output can be staged.</summary>
    /// <param name="document">The unchanged document retained by the inspectable writer plan.</param>
    /// <param name="cancellationToken">Cancels before or during the node scan.</param>
    /// <exception cref="NotSupportedException">A node declares parent arithmetic without a bounded Blender conversion.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    internal static void RequireSupported(ModelDocument document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Limitation(document.Nodes[index]) is { } limitation)
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture, $"Node {index}: {limitation}"));
        }
    }
}
