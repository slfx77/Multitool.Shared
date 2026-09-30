// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reports and rejects native parent arithmetic that Blender cannot yet reproduce with a proved bound.</summary>
internal static class BlendWorldComposition
{
    /// <summary>Identifies an unsupported parent-composition policy independently of the node's local transform.</summary>
    /// <param name="node">The immutable source node, including static rest or an undriven joint.</param>
    /// <param name="implicitNativeParent">Whether a typed animated child activates native multiplication despite an ordinary static policy.</param>
    /// <returns>A concrete no-bound limitation, or null for ordinary parent arithmetic.</returns>
    internal static string? Limitation(SceneNode node, bool implicitNativeParent = false)
    {
        if (node.WorldComposition == SceneWorldComposition.Standard && !implicitNativeParent) return null;
        var policy = implicitNativeParent ? SceneWorldComposition.Granny1Pc53 : node.WorldComposition;
        return string.Create(CultureInfo.InvariantCulture,
            $"Node world-composition policy {policy} is unsupported by the Blender hierarchy. Its native parent multiplication and rounding are not reproduced, including explicit static policies and implicit typed animation policies. No world-space error bound is established. Blend execution and package construction are refused until a bounded conversion exists.");
    }

    /// <summary>Collects explicit node policies and typed animated children whose sampler activates native parent arithmetic.</summary>
    /// <param name="document">A structurally validated document with exact node and track identities.</param>
    /// <param name="token">Cancels every bounded node and track traversal.</param>
    /// <returns>Indexed limitations; root-only typed animation performs no source parent multiplication.</returns>
    /// <remarks>Time is O(nodes + edges + matrix tracks), and auxiliary space is O(nodes).</remarks>
    internal static IReadOnlyDictionary<int, string> Limitations(ModelDocument document, CancellationToken token)
    {
        var hasParent = new bool[document.Nodes.Count];
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in node.Children) hasParent[child] = true;
        }
        var implicitNative = new bool[document.Nodes.Count];
        foreach (var clip in document.Animations)
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is not null && hasParent[track.NodeIndex]) implicitNative[track.NodeIndex] = true;
            }
        var result = new Dictionary<int, string>();
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (Limitation(document.Nodes[index], implicitNative[index]) is { } limitation) result.Add(index, limitation);
        }
        return result;
    }

    /// <summary>Rejects unsupported hierarchy arithmetic before a package or Blender output can be staged.</summary>
    /// <param name="document">The unchanged document retained by the inspectable writer plan.</param>
    /// <param name="cancellationToken">Cancels before or during the node scan.</param>
    /// <exception cref="NotSupportedException">A node declares parent arithmetic without a bounded Blender conversion.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    internal static void RequireSupported(ModelDocument document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var limitations = Limitations(document, cancellationToken);
        if (limitations.Count == 0) return;
        var first = limitations.First();
        throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture, $"Node {first.Key}: {first.Value}"));
    }
}
