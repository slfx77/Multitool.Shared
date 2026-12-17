// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Admits native parent arithmetic only when the complete direct-matrix Blender hierarchy has a finite proof.</summary>
internal static class BlendWorldComposition
{
    /// <summary>
    ///     Collects native identities and either certifies all phases or retains a concrete limitation for each native
    ///     node.
    /// </summary>
    /// <param name="document">A structurally validated document with exact node and track identities.</param>
    /// <param name="optionScale">The same scale used by the output-root manifest.</param>
    /// <param name="token">Cancels topology, source and proof traversal.</param>
    /// <returns>A complete proof or immutable indexed refusal reasons; ordinary scenes retain their previous path.</returns>
    internal static BlendWorldCompositionResult Analyze(ModelDocument document, double optionScale,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var parents = new int?[document.Nodes.Count];
        var native = new bool[document.Nodes.Count];
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            native[index] = node.WorldComposition != SceneWorldComposition.Standard;
            foreach (var child in node.Children)
            {
                parents[child] = index;
            }
        }

        foreach (var clip in document.Animations)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is not null && parents[track.NodeIndex] is not null)
                {
                    native[track.NodeIndex] = true;
                }
            }
        }

        var limitations = new Dictionary<int, string>();
        BlendGrannyHierarchyProof? proof = null;
        if (native.Contains(true))
        {
            try
            {
                proof = BlendGrannyHierarchyProof.Analyze(document, parents, optionScale, token);
            }
            catch (NotSupportedException error)
            {
                for (var index = 0; index < native.Length; index++)
                {
                    token.ThrowIfCancellationRequested();
                    if (native[index])
                    {
                        limitations.Add(index, string.Create(CultureInfo.InvariantCulture,
                            $"Node world-composition policy {SceneWorldComposition.Granny1Pc53} has no complete Blender hierarchy certificate: {error.Message} No world-space error bound is established. Blend execution and package construction are refused; source policies and clips remain retained."));
                    }
                }
            }
        }

        return new BlendWorldCompositionResult(proof, new ReadOnlyDictionary<int, string>(limitations));
    }

    /// <summary>Rejects incomplete hierarchy arithmetic before a package or Blender output can be staged.</summary>
    /// <param name="document">The unchanged source retained by the writer plan.</param>
    /// <param name="optionScale">The exact selected output scale.</param>
    /// <param name="cancellationToken">Cancels before or during certification.</param>
    /// <returns>The complete native hierarchy proof, or null when no native policy requires the direct-matrix path.</returns>
    /// <exception cref="NotSupportedException">A native hierarchy has no complete bounded Blender conversion.</exception>
    internal static BlendGrannyHierarchyProof? RequireSupported(ModelDocument document, double optionScale,
        CancellationToken cancellationToken)
    {
        var result = Analyze(document, optionScale, cancellationToken);
        if (result.Limitations.Count == 0)
        {
            return result.Proof;
        }

        var first = result.Limitations.First();
        throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
            $"Node {first.Key}: {first.Value}"));
    }
}
