// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>What one scene of a document draws at rest: its placed mesh nodes, their triangles and the distinct textures.</summary>
/// <param name="Nodes">
///     The shown nodes reachable from the scene's roots that place a mesh; a mesh placed twice counts
///     twice.
/// </param>
/// <param name="Triangles">The triangles of those nodes' primitives, counted once per placing node.</param>
/// <param name="Textures">The distinct image indices bound by the materials of those primitives, in any slot or layer.</param>
/// <remarks>
///     The counts describe the scene at rest, as a preview first shows it before playback: a node whose
///     <see cref="SceneNode.Visible" /> is false, and a flipbook frame other than the one shown at time zero, are left out
///     with their whole subtree, the rule the native presentation applies to its rest sample. Visibility animation is not
///     sampled. Textures count every binding the scene composition maps: the eleven standard texture slots, every source
///     layer and every binding of a source layer stack, each material once. A node, mesh or material reference outside
///     the document's collections counts as nothing; validating the document belongs to the renderer that prepares it.
/// </remarks>
public sealed record SceneDrawStatistics(long Nodes, long Triangles, int Textures)
{
    /// <summary>Counts what one scene of a document draws at rest.</summary>
    /// <param name="document">The document.</param>
    /// <param name="sceneIndex">The scene, from 0 to the document's scene count less one.</param>
    /// <param name="cancellationToken">Checked once per node.</param>
    /// <returns>The scene's counts.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is outside the document's scenes.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    /// <remarks>
    ///     Walks the scene's nodes with an explicit stack, each node once, so the time is linear in the reachable nodes,
    ///     their primitives and their materials' bindings, and the space is linear in the document's nodes and materials.
    /// </remarks>
    public static SceneDrawStatistics Measure(ModelDocument document, int sceneIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentOutOfRangeException.ThrowIfNegative(sceneIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sceneIndex, document.Scenes.Count);
        var nodes = document.Nodes;
        var visited = new bool[nodes.Count];
        var collected = new bool[document.Materials.Count];
        var images = new HashSet<int>();
        var pending = new Stack<int>(document.Scenes[sceneIndex].RootNodeIndices);
        long placed = 0;
        long triangles = 0;
        while (pending.TryPop(out var index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((uint)index >= (uint)nodes.Count || visited[index])
            {
                continue;
            }

            visited[index] = true;
            var node = nodes[index];
            if (!ShownAtRest(node))
            {
                continue;
            }

            foreach (var child in node.Children)
            {
                pending.Push(child);
            }

            if (node.MeshIndex is not { } mesh || (uint)mesh >= (uint)document.Meshes.Count)
            {
                continue;
            }

            placed++;
            foreach (var primitive in document.Meshes[mesh].Primitives)
            {
                triangles += primitive.Indices.Count / 3;
                if (primitive.MaterialIndex is not { } material || (uint)material >= (uint)collected.Length ||
                    collected[material])
                {
                    continue;
                }

                collected[material] = true;
                CollectImages(document.Materials[material], images);
            }
        }

        return new SceneDrawStatistics(placed, triangles, images.Count);
    }

    /// <summary>Whether a node and its subtree are drawn at rest: visible, and not a flipbook frame hidden at time zero.</summary>
    /// <param name="node">The node.</param>
    /// <returns>True when the node is shown at rest.</returns>
    private static bool ShownAtRest(SceneNode node)
    {
        return node.Visible && (node.Presentation?.Flipbook is not { } frame || frame.FrameIndex == frame.Sample(0));
    }

    /// <summary>Adds the image of every binding a material declares, as the scene composition maps them.</summary>
    /// <param name="material">The material.</param>
    /// <param name="images">The distinct image indices found so far.</param>
    private static void CollectImages(SceneMaterial material, HashSet<int> images)
    {
        SceneTextureBinding?[] slots =
        [
            material.Texture, material.NormalTexture, material.MetallicRoughnessTexture, material.TransmissionTexture,
            material.ClearcoatTexture, material.ClearcoatRoughnessTexture, material.ClearcoatNormalTexture,
            material.SpecularTexture, material.SpecularColorTexture, material.OcclusionTexture, material.EmissiveTexture
        ];
        images.UnionWith(slots.OfType<SceneTextureBinding>().Select(static binding => binding.ImageIndex));
        images.UnionWith(material.Layers.Select(static layer => layer.Binding.ImageIndex));
        if (material.Source?.LayerStack is { } stack)
        {
            images.UnionWith(SceneMaterialLayerStackValidation.Bindings(stack)
                .Select(static binding => binding.ImageIndex));
        }
    }
}
