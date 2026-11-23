// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains actual source-slot and destination-group ancestry for narrower source-clock queries.</summary>
/// <remarks>
///     This is not a complete pose. Unselected nodes have no fabricated images. Initial admission
///     borrows a complete original proof; subsequent queries execute the selected native tracks and every
///     selected world/palette operation again. Unsupported driven ordinary or rigid ancestry is refused.
///     The same persistent charge callback owns selection, each cell and all later point contractions.
/// </remarks>
public sealed class SceneSourcePoseSelection : ISceneSourcePoseImages
{
    private readonly Action<int> _chargeWork;
    private readonly ScenePoseEvaluator _evaluator;
    private readonly Dictionary<int, SceneGranny2FrameBounds?> _frames;
    private readonly SceneAffineMatrixEnvelope[] _palettes;
    private readonly int[] _slots;
    private readonly Dictionary<int, SceneMatrixTrack> _tracks;
    private readonly Dictionary<int, SceneAffineMatrixEnvelope> _worlds;

    [SuppressMessage("Sonar", "S107",
        Justification = "Retains exact original selection metadata and its one persistent work owner.")]
    private SceneSourcePoseSelection(ScenePoseEvaluator evaluator, SceneSourcePoseEnclosure original,
        int skin, int[] slots, IReadOnlyList<int> nodes, Dictionary<int, SceneMatrixTrack> tracks,
        Action<int> chargeWork)
    {
        _evaluator = evaluator;
        OriginalPose = original;
        _slots = slots;
        _tracks = tracks;
        _chargeWork = chargeWork;
        SkinIndex = skin;
        NodeIndices = nodes;
        StartSeconds = original.StartSeconds;
        StopSeconds = original.StopSeconds;
        _worlds = nodes.ToDictionary(static node => node, node => original.WorldMatrices[node]);
        _frames = nodes.ToDictionary(static node => node, node => original.NativeFrames[node]);
        _palettes = slots.Select(joint => original.SkinMatrices[skin][joint]).ToArray();
    }

    private SceneSourcePoseSelection(SceneSourcePoseSelection owner, float first, float last,
        Dictionary<int, SceneAffineMatrixEnvelope> worlds, Dictionary<int, SceneGranny2FrameBounds?> frames,
        SceneAffineMatrixEnvelope[] palettes, Action<int>? chargeWork = null)
    {
        _evaluator = owner._evaluator;
        OriginalPose = owner.OriginalPose;
        _slots = owner._slots;
        _tracks = owner._tracks;
        _chargeWork = chargeWork ?? owner._chargeWork;
        SkinIndex = owner.SkinIndex;
        NodeIndices = owner.NodeIndices;
        StartSeconds = first;
        StopSeconds = last;
        _worlds = worlds;
        _frames = frames;
        _palettes = palettes;
    }

    /// <summary>The exact complete proof whose admitted domain authorized this selected refinement.</summary>
    public SceneSourcePoseEnclosure OriginalPose { get; }

    /// <summary>The original skin, without a remapped or synthesized joint domain.</summary>
    public int SkinIndex { get; }

    /// <summary>
    ///     Original node identities in parent-before-child order, including all source slots and requested destination
    ///     joints.
    /// </summary>
    public IReadOnlyList<int> NodeIndices { get; }

    /// <summary>Inclusive stored output start for these selected images.</summary>
    public float StartSeconds { get; }

    /// <summary>Inclusive stored output end for these selected images.</summary>
    public float StopSeconds { get; }

    /// <summary>The unchanged original source document.</summary>
    public ModelDocument Document => OriginalPose.Document;

    /// <summary>Reads a selected original world; an unselected node is rejected rather than supplied a default.</summary>
    public SceneAffineMatrixEnvelope GetWorld(int node)
    {
        return _worlds[node];
    }

    SceneGranny2FrameBounds? ISceneSourcePoseImages.GetFrame(int node)
    {
        return _frames[node];
    }

    int ISceneSourcePoseImages.GetParentIndex(int node)
    {
        return _evaluator.GetParentIndex(node);
    }

    /// <summary>Shares completed immutable images with the current query's persistent work callback.</summary>
    /// <param name="chargeWork">The same persistent ledger, wrapped for the current query's cancellation and failure handling.</param>
    /// <param name="cancellationToken">Cancels before the new wrapper is published.</param>
    /// <returns>A constant-size wrapper with unchanged source identities, times, ancestry and images.</returns>
    /// <remarks>
    ///     No graph is evaluated, work refunded or allowance created. The caller must retain the same
    ///     persistent ledger. Neither this wrapper nor later queries mutate another wrapper's callback.
    ///     Point/ancestor operations still charge their actual work through the supplied callback.
    /// </remarks>
    public SceneSourcePoseSelection WithWorkOwner(Action<int> chargeWork, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chargeWork);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSourcePoseSelection(this, StartSeconds, StopSeconds, _worlds, _frames, _palettes, chargeWork);
    }

    /// <summary>Selects complete ancestry from an already admitted pose without evaluating unrelated source tracks.</summary>
    /// <param name="evaluator">The exact validated original source evaluator.</param>
    /// <param name="original">The complete finite source proof whose window contains every later cell.</param>
    /// <param name="skinIndex">Original skin identity.</param>
    /// <param name="slots">Exactly four unchanged source slots, including inactive slots.</param>
    /// <param name="additionalJoints">At most four actual destination-group joints from the same original skin.</param>
    /// <param name="chargeWork">One persistent work owner, retained by every child query and point contraction.</param>
    /// <param name="cancellationToken">Cancels selection before publication.</param>
    /// <returns>Null for an unsupported selected dispatch or a chain exceeding 256 nodes.</returns>
    public static SceneSourcePoseSelection? TryCreate(ScenePoseEvaluator evaluator, SceneSourcePoseEnclosure original,
        int skinIndex, ReadOnlySpan<int> slots, ReadOnlySpan<int> additionalJoints, Action<int> chargeWork,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(chargeWork);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(evaluator.Document, original.Document))
        {
            throw new ArgumentException("Selected source images require the original evaluator and pose.",
                nameof(original));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(skinIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(skinIndex, original.Document.Skins.Count);
        if (slots.Length != 4 || additionalJoints.Length > 4)
        {
            throw new ArgumentException(
                "Selected source images require four original slots and at most four additional joints.",
                nameof(slots));
        }

        var skin = original.Document.Skins[skinIndex];
        Span<int> requested = stackalloc int[8];
        slots.CopyTo(requested);
        additionalJoints.CopyTo(requested[4..]);
        requested = requested[..(4 + additionalJoints.Length)];
        foreach (var slot in requested)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, skin.JointNodeIndices.Count);
        }

        chargeWork(requested.Length);
        var selected = new HashSet<int>();
        var nodes = new List<int>();
        var chain = new List<int>();
        foreach (var slot in requested)
        {
            chain.Clear();
            var node = skin.JointNodeIndices[slot];
            while (node >= 0 && !selected.Contains(node))
            {
                cancellationToken.ThrowIfCancellationRequested();
                chargeWork(1);
                if (chain.Count == SceneGranny2WorldPointImages.MaximumAncestors ||
                    original.Document.Nodes[node].RigidSkinBinding is not null)
                {
                    return null;
                }

                chain.Add(node);
                node = evaluator.GetParentIndex(node);
            }

            for (var index = chain.Count - 1; index >= 0; index--)
            {
                selected.Add(chain[index]);
                nodes.Add(chain[index]);
            }
        }

        var tracks = new Dictionary<int, SceneMatrixTrack>();
        if (original.AnimationIndex is { } animation)
        {
            var clip = original.Document.Animations[animation];
            chargeWork(checked(clip.TransformTracks.Count + clip.EulerRotationTracks.Count +
                               clip.TransformBases.Count + clip.MatrixTracks.Count));
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (selected.Contains(track.NodeIndex) && track.State != SceneAnimationChannelState.NotDriven)
                {
                    return null;
                }
            }

            if (clip.EulerRotationTracks.Any(track => selected.Contains(track.NodeIndex)) ||
                clip.TransformBases.Any(basis => selected.Contains(basis.NodeIndex)))
            {
                return null;
            }

            foreach (var track in clip.MatrixTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!selected.Contains(track.NodeIndex))
                {
                    continue;
                }

                if (track.Granny2Srt is null)
                {
                    return null;
                }

                tracks.Add(track.NodeIndex, track);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSourcePoseSelection(evaluator, original, skinIndex, slots.ToArray(),
            nodes.AsReadOnly(), tracks, chargeWork);
    }

    /// <summary>Re-evaluates only selected complete chains for a closed subwindow of the original proof.</summary>
    /// <remarks>
    ///     The local ceiling only bounds allocation/partitioning; every charge also reaches the retained
    ///     persistent owner. Its allowance is never replaced or refunded, including when this query fails.
    /// </remarks>
    public SceneSourcePoseSelection Enclose(float first, float last, int maximumWorkItems,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || BitConverter.SingleToInt32Bits(first) < 0 || first < StartSeconds ||
            !float.IsFinite(last) || last < first || last > StopSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(first),
                "A selected query must stay inside its admitted output window.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(maximumWorkItems, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumWorkItems, SceneSourcePoseBounds.MaximumWorkItems);
        var fixedWork = checked(1 + NodeIndices.Count * 3 + 4);
        if (fixedWork > maximumWorkItems)
        {
            throw SceneBoundResourceFailure.Create("Selected source ancestry exceeds the remaining work allowance.");
        }

        _chargeWork(fixedWork);
        var remaining = maximumWorkItems - fixedWork;
        var worlds = new Dictionary<int, SceneAffineMatrixEnvelope>();
        var frames = new Dictionary<int, SceneGranny2FrameBounds?>();
        var clip = OriginalPose.AnimationIndex is { } animation ? Document.Animations[animation] : null;
        foreach (var nodeIndex in NodeIndices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = Document.Nodes[nodeIndex];
            var local = SceneAffineMatrixEnvelope.FromMatrix(node.LocalTransform);
            var frame = node.Granny2Transform is { } rest
                ? SceneGranny2FrameBounds.FromFrame(rest, cancellationToken)
                : null;
            if (_tracks.TryGetValue(nodeIndex, out var track))
            {
                frame = SceneSourcePoseBounds.NativeFrame(track.Granny2Srt!, clip!.Clock, track.Clock, first, last,
                    ref remaining, _chargeWork, cancellationToken);
                // The original evaluator executes this local store even when native world dispatch ignores it.
                local = SceneGranny2TransformBounds.BuildLocalComposite(frame, cancellationToken);
            }

            var parent = _evaluator.GetParentIndex(nodeIndex);
            worlds.Add(nodeIndex, SceneSourceWorldBounds.ComposeNode(local, frame,
                parent < 0 ? null : worlds[parent], node.WorldComposition == SceneWorldComposition.Granny1Pc53,
                cancellationToken));
            frames.Add(nodeIndex, frame);
        }

        var skin = Document.Skins[SkinIndex];
        var palettes = new SceneAffineMatrixEnvelope[4];
        for (var slot = 0; slot < palettes.Length; slot++)
        {
            var node = skin.JointNodeIndices[_slots[slot]];
            palettes[slot] =
                SceneSourceWorldBounds.ComposeSkin(skin, _slots[slot], worlds[node], frames[node], cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSourcePoseSelection(this, first, last, worlds, frames, palettes);
    }

    /// <summary>Executes all original skin slots, then shares the original pose-aware point contractions.</summary>
    public void EnclosePosition(Vector3 position, ReadOnlySpan<byte> bytes, Span<SceneClockInterval> destination,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (destination.Length < 3)
        {
            throw new ArgumentException("A selected skin position requires three output lanes.", nameof(destination));
        }

        _chargeWork(9);
        Span<SceneClockInterval> result = stackalloc SceneClockInterval[3];
        SceneGranny2SkinBounds.TransformPositionDefined(position, [0, 1, 2, 3], bytes, _palettes, result,
            cancellationToken);
        if (StartSeconds < StopSeconds)
        {
            SceneGranny2SkinImages.Refine(position, _slots, bytes, this, SkinIndex, result, _chargeWork,
                cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        result.CopyTo(destination);
    }
}
