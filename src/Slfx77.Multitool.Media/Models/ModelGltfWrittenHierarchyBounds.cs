// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reads destination factor chains from the actual ordinary document passed to the GLB builder.</summary>
/// <remarks>Selected identities are explicit node indices, never names. Appended helper nodes remain executed
/// factors. Source worlds, source clocks, original-to-written clip correspondence and geometry are separate
/// caller obligations. The arithmetic profile is ModelGltfTrsDestinationCertificate.RuntimeProfile at stored
/// Float32 playback instants. No source sampler or conversion certificate is inferred from destination buffers.</remarks>
internal static class ModelGltfWrittenHierarchyBounds
{
    /// <summary>Encloses exact emitted channels and helper edges over one inclusive destination playback window.</summary>
    /// <param name="written">Immutable final ordinary destination with the same buffers passed to the GLB builder.</param>
    /// <param name="sourceNodes">Compact result order mapped to distinct actual written node indices.</param>
    /// <param name="animationIndex">Written clip index, independently mapped from its original source clip; null for rest.</param>
    /// <param name="first">Finite nonnegative inclusive stored Float32 output-time start.</param>
    /// <param name="last">Finite inclusive output-time end, at least the start.</param>
    /// <param name="output">Optional output context; actual scene-root matrices must match it exactly and execute once.</param>
    /// <param name="token">Cancels preflight, graph traversal, factor evaluation and result publication.</param>
    /// <returns>Immutable compact-index destination parents and actual child-to-parent factor ranges.</returns>
    /// <exception cref="ArgumentNullException">The document or index map is null.</exception>
    /// <exception cref="ArgumentException">A selected index is duplicated or outside the written node domain.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The clip index or output-time window is invalid.</exception>
    /// <exception cref="NotSupportedException">Topology, coordinate correspondence, channel semantics or bounded work is unsupported.</exception>
    /// <exception cref="OperationCanceledException">No partial factor result is returned.</exception>
    /// <remarks>For N written nodes, S selected nodes, T channels and K stored keys, preparation uses O(N+T+K)
    /// time plus existing per-local enclosure work and at most sixteen ancestor visits per selected node. Owned
    /// storage is O(N+T+S), plus existing local bounds scratch. Input collections must not change during a call.</remarks>
    internal static IReadOnlyList<SceneHierarchyDestinationNode> Enclose(ModelDocument written,
        IReadOnlyList<int> sourceNodes, int? animationIndex, float first, float last,
        SceneHierarchyOutputTransform? output = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(sourceNodes);
        if (!float.IsFinite(first) || BitConverter.SingleToInt32Bits(first) < 0)
            throw new ArgumentOutOfRangeException(nameof(first));
        if (!float.IsFinite(last) || last < first || BitConverter.SingleToInt32Bits(last) < 0)
            throw new ArgumentOutOfRangeException(nameof(last));
        if (animationIndex is { } clipIndex && (clipIndex < 0 || clipIndex >= written.Animations.Count))
            throw new ArgumentOutOfRangeException(nameof(animationIndex));
        if (written.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            sourceNodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            written.Scenes.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
            throw new NotSupportedException("Written hierarchy bounds exceed the node budget.");

        var map = new Dictionary<int, int>(sourceNodes.Count);
        for (var index = 0; index < sourceNodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = sourceNodes[index];
            if (node < 0 || node >= written.Nodes.Count || !map.TryAdd(node, index))
                throw new ArgumentException("Written node identities must be distinct valid indices.", nameof(sourceNodes));
        }
        var parents = Parents(written, token);
        var roots = Roots(written, parents, token);
        var tracks = Tracks(written, animationIndex, token);
        var locals = new Dictionary<int, SceneAffineMatrixEnvelope>();
        var results = new SceneHierarchyDestinationNode[sourceNodes.Count];
        for (var index = 0; index < results.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var factors = new List<SceneAffineMatrixEnvelope>();
            var current = sourceNodes[index];
            int? mappedParent = null;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (output is not null && roots.Contains(current))
                    throw new NotSupportedException("A selected destination node cannot replace its coordinate root.");
                if (factors.Count == SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode)
                    throw new NotSupportedException("A written helper chain exceeds sixteen executed factors.");
                if (!locals.TryGetValue(current, out var local))
                {
                    IReadOnlyList<SceneTransformTrack> channels = tracks.TryGetValue(current, out var group) ? group : [];
                    local = ModelGltfWrittenLocalBounds.Enclose(written.Nodes[current], channels, first, last, token);
                    locals.Add(current, local);
                }
                factors.Add(local);
                if (parents[current] is not { } parent)
                {
                    if (output is not null)
                        throw new NotSupportedException("A selected written hierarchy is missing its actual coordinate root.");
                    break;
                }
                if (map.TryGetValue(parent, out var compactParent))
                {
                    mappedParent = compactParent;
                    break;
                }
                if (output is not null && roots.Contains(parent))
                {
                    RequireCoordinate(written.Nodes[parent], tracks.ContainsKey(parent), output, token);
                    break;
                }
                current = parent;
            }
            results[index] = new SceneHierarchyDestinationNode(mappedParent, factors);
        }
        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(results);
    }

    /// <summary>Checks unique parent edges and acyclicity before following any selected helper chain.</summary>
    /// <param name="written">Actual immutable written node topology.</param><param name="token">Cancels each edge and walk.</param>
    /// <returns>One parent index or null per written node, with O(N) owned storage and traversal.</returns>
    /// <exception cref="NotSupportedException">A child is invalid, repeated, multiply parented or cyclic.</exception>
    private static int?[] Parents(ModelDocument written, CancellationToken token)
    {
        var parents = new int?[written.Nodes.Count];
        for (var index = 0; index < parents.Length; index++)
            foreach (var child in written.Nodes[index].Children)
            {
                token.ThrowIfCancellationRequested();
                if (child < 0 || child >= parents.Length || parents[child] is not null)
                    throw new NotSupportedException("Written hierarchy bounds require valid unique parent edges.");
                parents[child] = index;
            }
        var state = new byte[parents.Length];
        for (var index = 0; index < parents.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var current = index;
            while (current >= 0 && state[current] == 0)
            {
                token.ThrowIfCancellationRequested();
                state[current] = 1;
                current = parents[current] ?? -1;
            }
            if (current >= 0 && state[current] == 1)
                throw new NotSupportedException("Written hierarchy bounds require an acyclic parent forest.");
            current = index;
            while (current >= 0 && state[current] == 1)
            {
                token.ThrowIfCancellationRequested();
                state[current] = 2;
                current = parents[current] ?? -1;
            }
        }
        return parents;
    }

    /// <summary>Identifies actual scene roots without interpreting display names or metadata labels.</summary>
    /// <param name="written">Actual destination scenes.</param><param name="parents">Already validated topology.</param>
    /// <param name="token">Cancels root visits.</param><returns>Distinct parentless written scene roots.</returns>
    /// <exception cref="NotSupportedException">A scene root is invalid or parented.</exception>
    private static HashSet<int> Roots(ModelDocument written, int?[] parents, CancellationToken token)
    {
        var roots = new HashSet<int>();
        var remaining = ModelGltfHierarchyProof.MaximumNodePhaseVisits - written.Scenes.Count;
        foreach (var scene in written.Scenes)
        {
            token.ThrowIfCancellationRequested();
            foreach (var root in scene.RootNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                if (--remaining < 0 || root < 0 || root >= parents.Length || parents[root] is not null)
                    throw new NotSupportedException("Written scene roots are invalid or exceed the work budget.");
                roots.Add(root);
            }
        }
        return roots;
    }

    /// <summary>Groups the actual destination clip's channels under bounded key and channel counts.</summary>
    /// <param name="written">Final written clip domain.</param><param name="animationIndex">Written clip index, or rest.</param>
    /// <param name="token">Cancels channel grouping.</param><returns>Borrowed channels grouped by exact written node index.</returns>
    /// <exception cref="NotSupportedException">Native transform schedules, clocks or key budgets remain in the destination.</exception>
    private static Dictionary<int, List<SceneTransformTrack>> Tracks(ModelDocument written, int? animationIndex,
        CancellationToken token)
    {
        var result = new Dictionary<int, List<SceneTransformTrack>>();
        if (animationIndex is not { } index) return result;
        var clip = written.Animations[index];
        if (clip.Clock is not null || clip.MatrixTracks.Count != 0 || clip.EulerRotationTracks.Count != 0 ||
            clip.TransformBases.Count != 0 || clip.TransformTracks.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
            throw new NotSupportedException("Written hierarchy bounds require ordinary emitted transform channels without source clocks.");
        var remaining = ModelGltfHierarchyProof.MaximumNodePhaseVisits - clip.TransformTracks.Count;
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.NodeIndex < 0 || track.NodeIndex >= written.Nodes.Count || track.Times.Count > remaining)
                throw new NotSupportedException("Written transform channels exceed their identity or key budget.");
            remaining -= track.Times.Count;
            if (!result.TryGetValue(track.NodeIndex, out var group))
            {
                group = [];
                result.Add(track.NodeIndex, group);
            }
            if (group.Count == 3)
                throw new NotSupportedException("A written node has more than three transform channels.");
            group.Add(track);
        }
        return result;
    }

    /// <summary>Matches the actual stored matrix root to the separate output context before omitting it from a factor chain.</summary>
    /// <param name="node">The actual parentless coordinate node.</param><param name="animated">Whether it has written transform channels.</param>
    /// <param name="output">The single executed root and independently ideal source conversion.</param>
    /// <param name="token">Cancels exact component comparisons.</param>
    /// <exception cref="NotSupportedException">The root is animated, nonordinary, decomposed or different from the declared root.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "The executed coordinate root must match exactly; a tolerance would omit a different transform from the hierarchy proof.")]
    private static void RequireCoordinate(SceneNode node, bool animated, SceneHierarchyOutputTransform output,
        CancellationToken token)
    {
        if (animated || node.LocalTrs is not null)
            throw new NotSupportedException("The written coordinate root must retain its static matrix representation.");
        var actual = ModelGltfWrittenLocalBounds.Enclose(node, [], 0, 0, token);
        for (var lane = 0; lane < actual.Components.Count; lane++)
        {
            token.ThrowIfCancellationRequested();
            var expected = output.ActualDestinationRoot.Components[lane];
            var value = actual.Components[lane];
            if (!value.Low.Equals(expected.Low) || !value.High.Equals(expected.High))
                throw new NotSupportedException("The written coordinate root differs from its output arithmetic context.");
        }
    }
}
