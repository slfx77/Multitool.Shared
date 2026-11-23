// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Identifies morph channels excluded solely by a declared exclusive-layer choice.</summary>
internal static class ModelGltfExclusiveMorphs
{
    /// <summary>Finds direct unselected exclusive members that would otherwise have ordinary scene geometry.</summary>
    /// <param name="source">The source with validated layer members and hierarchy.</param>
    /// <param name="selection">The static selection; All retains every alternative.</param>
    /// <param name="selected">Resolved original selected layer indices.</param>
    /// <param name="roots">Each original node's topological root.</param>
    /// <param name="token">Cancels layer, node and primitive scans.</param>
    /// <returns>One exact omitted layer ID per eligible node, or null for every other suppression.</returns>
    internal static string?[] Select(ModelDocument source, ModelLayerSelection selection,
        IReadOnlyList<int> selected, int[] roots, CancellationToken token)
    {
        var result = new string?[source.Nodes.Count];
        if (selection.Mode == ModelLayerSelectionMode.All)
        {
            return result;
        }

        var chosen = new bool[source.LayerSets.Count];
        foreach (var index in selected)
        {
            chosen[index] = true;
        }

        var blocked = new bool[result.Length];
        for (var index = 0; index < source.LayerSets.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var layer = source.LayerSets[index];
            foreach (var member in layer.Members)
            {
                token.ThrowIfCancellationRequested();
                if (chosen[index] || layer.ExclusiveGroup is null)
                {
                    blocked[member] = true;
                }
                else
                {
                    result[member] ??= layer.Id;
                }
            }
        }

        var sceneRoots = new bool[result.Length];
        foreach (var scene in source.Scenes)
        foreach (var root in scene.RootNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            sceneRoots[root] = true;
        }

        for (var index = 0; index < result.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (result[index] is null)
            {
                continue;
            }

            var node = source.Nodes[index];
            if (blocked[index] || !sceneRoots[roots[index]] ||
                node.Role is not (null or SceneNodeRole.Transform or SceneNodeRole.Joint) ||
                node.MeshIndex is not { } mesh)
            {
                result[index] = null;
                continue;
            }

            if ((uint)mesh >= (uint)source.Meshes.Count)
            {
                throw new InvalidDataException("An exclusive layer member references an invalid mesh.");
            }

            var hasRender = false;
            foreach (var primitive in source.Meshes[mesh].Primitives)
            {
                token.ThrowIfCancellationRequested();
                hasRender |= primitive.Purpose == ScenePrimitivePurpose.Render;
            }

            if (!hasRender)
            {
                result[index] = null;
            }
        }

        return result;
    }

    /// <summary>Tests an exact original node against the source-bound exclusive selection.</summary>
    /// <param name="layers">The applied layer plan, or null for an unselected legacy path.</param>
    /// <param name="node">Original target node index.</param>
    /// <returns>Whether this node's morph tracks are excluded by an exclusive choice.</returns>
    internal static bool Omits(ModelGltfLayerPlan? layers, int node)
    {
        return layers is not null && (uint)node < (uint)layers.UnselectedExclusiveLayers.Count &&
               layers.UnselectedExclusiveLayers[node] is not null;
    }

    /// <summary>Finds an omitted morph channel without allocating a projected clip or copying retained collections.</summary>
    /// <param name="source">The original immutable clip.</param>
    /// <param name="layers">The source-bound exclusive selection, if present.</param>
    /// <param name="token">Cancels source channel traversal.</param>
    /// <returns>True when at least one original vector or scalar track is omitted.</returns>
    internal static bool Affects(SceneAnimation source, ModelGltfLayerPlan? layers, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (layers is null)
        {
            return false;
        }

        foreach (var track in source.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (Omits(layers, track.NodeIndex))
            {
                return true;
            }
        }

        foreach (var track in source.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            if (Omits(layers, track.NodeIndex))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Projects only channel membership for playback counting without mutating source clips or key payloads.</summary>
    /// <param name="source">The original clip whose indices remain the metadata identities.</param>
    /// <param name="layers">The source-bound static layer decision.</param>
    /// <param name="token">Cancels channel enumeration.</param>
    /// <returns>The source when unchanged; otherwise a clip sharing every retained channel and source declaration.</returns>
    /// <remarks>Numeric lowering still receives the original clip so omitted alternatives cannot change its clock window.</remarks>
    internal static SceneAnimation Filter(SceneAnimation source, ModelGltfLayerPlan? layers, CancellationToken token)
    {
        if (!Affects(source, layers, token))
        {
            return source;
        }

        var morphs = new List<SceneMorphTrack>();
        foreach (var track in source.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!Omits(layers, track.NodeIndex))
            {
                morphs.Add(track);
            }
        }

        var targets = new List<SceneMorphTargetTrack>();
        foreach (var track in source.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!Omits(layers, track.NodeIndex))
            {
                targets.Add(track);
            }
        }

        return new SceneAnimation(source.Name, morphs, source.ExtrasJson, source.TransformTracks, source.MatrixTracks,
            source.DurationSeconds, source.TransformBases, source.Clock, source.Timing, source.Events,
            source.SourcePolicy, source.EulerRotationTracks, source.PropertyTracks, targets);
    }
}
