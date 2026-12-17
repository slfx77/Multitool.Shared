// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reads destination factor chains from the actual ordinary document passed to the GLB builder.</summary>
/// <remarks>
///     Selected identities are explicit node indices, never names. Appended helper nodes remain executed
///     factors. Source worlds, source clocks, original-to-written clip correspondence and geometry are separate
///     caller obligations. The arithmetic profile is ModelGltfTrsDestinationCertificate.RuntimeProfile at stored
///     Float32 playback instants. No source sampler or conversion certificate is inferred from destination buffers.
/// </remarks>
internal sealed class ModelGltfWrittenHierarchyBounds
{
    private readonly int? _animationIndex;
    private readonly int[][] _factors;
    private readonly ModelGltfWrittenLocalBounds[] _locals;
    private readonly SceneHierarchyOutputTransform? _output;
    private readonly int?[] _parents;
    private readonly ModelDocument _written;
    private int _completedFirstBits;
    private int _completedLastBits;
    private SceneAffineMatrixEnvelope[]? _completedLocals;

    /// <summary>Owns prepared grouping/topology while borrowing exact immutable destination and output owners.</summary>
    private ModelGltfWrittenHierarchyBounds(ModelDocument written, int? animationIndex,
        SceneHierarchyOutputTransform? output,
        ModelGltfWrittenLocalBounds[] locals, int[][] factors, int?[] parents)
    {
        _written = written;
        _animationIndex = animationIndex;
        _output = output;
        _locals = locals;
        _factors = factors;
        _parents = parents;
    }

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
    /// <exception cref="NotSupportedException">
    ///     Topology, coordinate correspondence, channel semantics or bounded work is
    ///     unsupported.
    /// </exception>
    /// <exception cref="OperationCanceledException">No partial factor result is returned.</exception>
    /// <remarks>
    ///     For N written nodes, S selected nodes, T channels and K stored keys, preparation uses O(N+T+K)
    ///     time plus existing per-local enclosure work and at most sixteen ancestor visits per selected node. Owned
    ///     storage is O(N+T+S), plus existing local bounds scratch. Input collections must not change during a call.
    /// </remarks>
    internal static IReadOnlyList<SceneHierarchyDestinationNode> Enclose(ModelDocument written,
        IReadOnlyList<int> sourceNodes, int? animationIndex, float first, float last,
        SceneHierarchyOutputTransform? output = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(sourceNodes);
        if (!float.IsFinite(first) || BitConverter.SingleToInt32Bits(first) < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first || BitConverter.SingleToInt32Bits(last) < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        return Prepare(written, sourceNodes, animationIndex, output, token).Enclose(first, last, token);
    }

    /// <summary>Reuses one completed exact local window while rebuilding requested motion and destination factor wrappers.</summary>
    /// <param name="first">Finite nonnegative inclusive stored output start.</param>
    /// <param name="last">Inclusive output end.</param>
    /// <param name="token">Cancels each local, factor chain and completed publication.</param>
    /// <param name="includeMotion">Whether to retain optional derivatives after complete local admission.</param>
    /// <returns>New immutable window evidence; completed local envelopes may be shared on an exact same-owner window.</returns>
    /// <remarks>
    ///     Only local runtime images are retained, never hierarchy, geometry or motion evidence. A new
    ///     window releases the previous local array before replacement work; failed or canceled local evaluation
    ///     cannot publish a partial cache. Every call still observes cancellation and the requested motion mode.
    /// </remarks>
    internal IReadOnlyList<SceneHierarchyDestinationNode> Enclose(float first, float last, CancellationToken token,
        bool includeMotion = false)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || BitConverter.SingleToInt32Bits(first) < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first || BitConverter.SingleToInt32Bits(last) < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        var locals = EncloseLocals(first, last, token);
        SceneTrsLocalMotion?[]? motion = null;
        // Retain original range behavior when optional three-phase local storage cannot fit.
        // Reserve current local images/results as well as motion owners before creating any.
        var motionBytes = 65_536L + _locals.Length * 4096L + _factors.Length * 2048L;
        if (includeMotion && motionBytes <= ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            motion = new SceneTrsLocalMotion?[_locals.Length];
            for (var index = 0; index < locals.Length; index++)
            {
                motion[index] = _locals[index].EncloseMotion(first, last, token);
            }
        }

        var results = new SceneHierarchyDestinationNode[_factors.Length];
        for (var index = 0; index < results.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var chain = _factors[index];
            var factors = new SceneAffineMatrixEnvelope[chain.Length];
            for (var factor = 0; factor < factors.Length; factor++)
            {
                factors[factor] = locals[chain[factor]];
            }

            SceneTrsLocalMotion[]? factorMotion = null;
            if (motion is not null && chain.All(local => motion[local] is not null))
            {
                factorMotion = new SceneTrsLocalMotion[chain.Length];
                for (var factor = 0; factor < chain.Length; factor++)
                {
                    factorMotion[factor] = motion[chain[factor]]!;
                }
            }

            results[index] = new SceneHierarchyDestinationNode(_parents[index], factors, factorMotion);
        }

        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(results);
    }

    /// <summary>Retains one fully admitted local image array for this immutable destination, clip and selected hierarchy.</summary>
    /// <param name="first">Validated stored output start.</param>
    /// <param name="last">Validated stored output end.</param>
    /// <param name="token">Cancels cache hits, every local enclosure and completed publication.</param>
    /// <returns>The exact completed images for these endpoint bits, without changing any domain or arithmetic check.</returns>
    private SceneAffineMatrixEnvelope[] EncloseLocals(float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var firstBits = BitConverter.SingleToInt32Bits(first);
        var lastBits = BitConverter.SingleToInt32Bits(last);
        if (firstBits == _completedFirstBits && lastBits == _completedLastBits && _completedLocals is { } completed)
        {
            return completed;
        }

        // The existing local-image reservation holds only one array. Release it before replacement
        // allocation, including replacement attempts that later refuse or observe cancellation.
        _completedLocals = null;
        var locals = new SceneAffineMatrixEnvelope[_locals.Length];
        for (var index = 0; index < locals.Length; index++)
        {
            locals[index] = _locals[index].Enclose(first, last, token);
        }

        token.ThrowIfCancellationRequested();
        _completedFirstBits = firstBits;
        _completedLastBits = lastBits;
        _completedLocals = locals;
        return locals;
    }

    /// <summary>Requires a new prepared owner after any destination document, clip ordinal or output-owner change.</summary>
    internal bool Matches(ModelDocument written, int? animationIndex, SceneHierarchyOutputTransform? output)
    {
        return ReferenceEquals(_written, written) && _animationIndex == animationIndex &&
               ReferenceEquals(_output, output);
    }

    /// <summary>Admits immutable topology, coordinate roots and all reached local keys once for one exact candidate clip.</summary>
    /// <param name="written">Actual final ordinary document; later candidates require a separate preparation.</param>
    /// <param name="sourceNodes">Compact original-node order copied into private helper chains.</param>
    /// <param name="animationIndex">Exact written clip ordinal, or null for rest.</param>
    /// <param name="output">Exact independently retained coordinate owner.</param>
    /// <param name="token">Cancels all preparation.</param>
    /// <returns>One bounded reusable owner without copying numeric channel payloads or retaining completed hierarchy evidence.</returns>
    /// <remarks>
    ///     Retained metadata plus enclosure scratch are conservatively reserved under the existing 128 MiB allowance.
    ///     Static locals are time independent. Animated locals execute the original destination proof for every
    ///     distinct endpoint pair; one completed pair can be reused by a same-window motion retry.
    /// </remarks>
    internal static ModelGltfWrittenHierarchyBounds Prepare(ModelDocument written, IReadOnlyList<int> sourceNodes,
        int? animationIndex, SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(sourceNodes);
        if (animationIndex is { } clipIndex && (clipIndex < 0 || clipIndex >= written.Animations.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(animationIndex));
        }

        if (written.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            sourceNodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            written.Scenes.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
        {
            throw new NotSupportedException("Written hierarchy bounds exceed the node budget.");
        }

        RequireWorkingStorage(written, sourceNodes.Count, animationIndex, token);

        var map = new Dictionary<int, int>(sourceNodes.Count);
        for (var index = 0; index < sourceNodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = sourceNodes[index];
            if (node < 0 || node >= written.Nodes.Count || !map.TryAdd(node, index))
            {
                throw new ArgumentException("Written node identities must be distinct valid indices.",
                    nameof(sourceNodes));
            }
        }

        var parents = Parents(written, token);
        var roots = Roots(written, parents, token);
        var tracks = Tracks(written, animationIndex, token);
        var localIndices = new Dictionary<int, int>();
        var locals = new List<ModelGltfWrittenLocalBounds>();
        var coordinates = new HashSet<int>();
        var chains = new int[sourceNodes.Count][];
        var mappedParents = new int?[sourceNodes.Count];
        for (var index = 0; index < chains.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var factors = new List<int>();
            var current = sourceNodes[index];
            int? mappedParent = null;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (output is not null && roots.Contains(current))
                {
                    throw new NotSupportedException("A selected destination node cannot replace its coordinate root.");
                }

                if (factors.Count == SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode)
                {
                    throw new NotSupportedException("A written helper chain exceeds sixteen executed factors.");
                }

                if (!localIndices.TryGetValue(current, out var local))
                {
                    IReadOnlyList<SceneTransformTrack> channels =
                        tracks.TryGetValue(current, out var group) ? group : [];
                    local = locals.Count;
                    locals.Add(ModelGltfWrittenLocalBounds.Prepare(written.Nodes[current], channels, token));
                    localIndices.Add(current, local);
                }

                factors.Add(local);
                if (parents[current] is not { } parent)
                {
                    if (output is not null)
                    {
                        throw new NotSupportedException(
                            "A selected written hierarchy is missing its actual coordinate root.");
                    }

                    break;
                }

                if (map.TryGetValue(parent, out var compactParent))
                {
                    mappedParent = compactParent;
                    break;
                }

                if (output is not null && roots.Contains(parent))
                {
                    if (coordinates.Add(parent))
                    {
                        RequireCoordinate(written.Nodes[parent], tracks.ContainsKey(parent), output, token);
                    }

                    break;
                }

                current = parent;
            }

            chains[index] = factors.ToArray();
            mappedParents[index] = mappedParent;
        }

        var preparedLocals = locals.ToArray();
        token.ThrowIfCancellationRequested();
        return new ModelGltfWrittenHierarchyBounds(written, animationIndex, output, preparedLocals, chains,
            mappedParents);
    }

    /// <summary>
    ///     Reserves owned maps, local owners/images, copied chains and peak window scratch before proportional
    ///     allocation.
    /// </summary>
    private static void RequireWorkingStorage(ModelDocument written, int selectedCount, int? animationIndex,
        CancellationToken token)
    {
        long keys = 0;
        if (animationIndex is { } index)
        {
            var tracks = written.Animations[index].TransformTracks;
            if (tracks.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
            {
                throw new NotSupportedException("Written transform channels exceed their identity or key budget.");
            }

            foreach (var track in tracks)
            {
                token.ThrowIfCancellationRequested();
                keys += track.Times.Count;
                if (keys > ModelGltfHierarchyProof.MaximumNodePhaseVisits - tracks.Count)
                {
                    throw new NotSupportedException("Written transform channels exceed their identity or key budget.");
                }
            }
        }

        // Payloads remain borrowed. One local admits at most three 65,536-key channels; its
        // ordered boundary set is the only key-proportional scratch retained during evaluation.
        // Each selected result may additionally retain one folded local envelope and two sixteen-double
        // recurrence arrays. The 1.5 KiB per-node reservation includes the one retained completed local
        // image, its array slot and optional TRS point evidence (ten intervals, nine errors and four
        // owned arrays). Replacement drops that array before allocating another. No second
        // local-image set or motion graph is cached. The fixed 64 KiB scratch covers local folding.
        var bytes = 64 * 1024L + written.Nodes.Count * 1536L + selectedCount * 1536L + Math.Min(keys, 3 * 65_536L) * 64;
        if (bytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            throw new NotSupportedException(
                "Prepared written hierarchy exceeds the existing 128 MiB working allowance.");
        }
    }

    /// <summary>Checks unique parent edges and acyclicity before following any selected helper chain.</summary>
    /// <param name="written">Actual immutable written node topology.</param>
    /// <param name="token">Cancels each edge and walk.</param>
    /// <returns>One parent index or null per written node, with O(N) owned storage and traversal.</returns>
    /// <exception cref="NotSupportedException">A child is invalid, repeated, multiply parented or cyclic.</exception>
    private static int?[] Parents(ModelDocument written, CancellationToken token)
    {
        var parents = new int?[written.Nodes.Count];
        for (var index = 0; index < parents.Length; index++)
        {
            foreach (var child in written.Nodes[index].Children)
            {
                token.ThrowIfCancellationRequested();
                if (child < 0 || child >= parents.Length || parents[child] is not null)
                {
                    throw new NotSupportedException("Written hierarchy bounds require valid unique parent edges.");
                }

                parents[child] = index;
            }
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
            {
                throw new NotSupportedException("Written hierarchy bounds require an acyclic parent forest.");
            }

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
    /// <param name="written">Actual destination scenes.</param>
    /// <param name="parents">Already validated topology.</param>
    /// <param name="token">Cancels root visits.</param>
    /// <returns>Distinct parentless written scene roots.</returns>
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
                {
                    throw new NotSupportedException("Written scene roots are invalid or exceed the work budget.");
                }

                roots.Add(root);
            }
        }

        return roots;
    }

    /// <summary>Groups the actual destination clip's channels under bounded key and channel counts.</summary>
    /// <param name="written">Final written clip domain.</param>
    /// <param name="animationIndex">Written clip index, or rest.</param>
    /// <param name="token">Cancels channel grouping.</param>
    /// <returns>Borrowed channels grouped by exact written node index.</returns>
    /// <exception cref="NotSupportedException">Native transform schedules, clocks or key budgets remain in the destination.</exception>
    private static Dictionary<int, List<SceneTransformTrack>> Tracks(ModelDocument written, int? animationIndex,
        CancellationToken token)
    {
        var result = new Dictionary<int, List<SceneTransformTrack>>();
        if (animationIndex is not { } index)
        {
            return result;
        }

        var clip = written.Animations[index];
        if (clip.Clock is not null || clip.MatrixTracks.Count != 0 || clip.EulerRotationTracks.Count != 0 ||
            clip.TransformBases.Count != 0 ||
            clip.TransformTracks.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
        {
            throw new NotSupportedException(
                "Written hierarchy bounds require ordinary emitted transform channels without source clocks.");
        }

        var remaining = ModelGltfHierarchyProof.MaximumNodePhaseVisits - clip.TransformTracks.Count;
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.NodeIndex < 0 || track.NodeIndex >= written.Nodes.Count || track.Times.Count > remaining)
            {
                throw new NotSupportedException("Written transform channels exceed their identity or key budget.");
            }

            remaining -= track.Times.Count;
            if (!result.TryGetValue(track.NodeIndex, out var group))
            {
                group = [];
                result.Add(track.NodeIndex, group);
            }

            if (group.Count == 3)
            {
                throw new NotSupportedException("A written node has more than three transform channels.");
            }

            group.Add(track);
        }

        return result;
    }

    /// <summary>Matches the actual stored matrix root to the separate output context before omitting it from a factor chain.</summary>
    /// <param name="node">The actual parentless coordinate node.</param>
    /// <param name="animated">Whether it has written transform channels.</param>
    /// <param name="output">The single executed root and independently ideal source conversion.</param>
    /// <param name="token">Cancels exact component comparisons.</param>
    /// <exception cref="NotSupportedException">
    ///     The root is animated, nonordinary, decomposed or different from the declared
    ///     root.
    /// </exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "The executed coordinate root must match exactly; a tolerance would omit a different transform from the hierarchy proof.")]
    private static void RequireCoordinate(SceneNode node, bool animated, SceneHierarchyOutputTransform output,
        CancellationToken token)
    {
        if (animated || node.LocalTrs is not null)
        {
            throw new NotSupportedException(
                "The written coordinate root must retain its static matrix representation.");
        }

        var actual = ModelGltfWrittenLocalBounds.Enclose(node, [], 0, 0, token);
        for (var lane = 0; lane < actual.Components.Count; lane++)
        {
            token.ThrowIfCancellationRequested();
            var expected = output.ActualDestinationRoot.Components[lane];
            var value = actual.Components[lane];
            if (!value.Low.Equals(expected.Low) || !value.High.Equals(expected.High))
            {
                throw new NotSupportedException(
                    "The written coordinate root differs from its output arithmetic context.");
            }
        }
    }
}
