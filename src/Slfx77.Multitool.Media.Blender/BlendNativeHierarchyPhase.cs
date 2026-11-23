// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Connects one original rest or clip phase to its actual mixed Blender matrix/component hierarchy.</summary>
/// <remarks>
///     One owner retains one phase. Original source evaluation and native destination arithmetic remain
///     independent. Work charges survive failed window queries; the owner is intentionally not concurrent. Whole-clip
///     refinement, armature deformation and final package admission remain the caller's separate obligations.
/// </remarks>
internal sealed class BlendNativeHierarchyPhase
{
    private const int MaximumWork = SceneSourcePoseBounds.MaximumWorkItems;
    private const long MaximumBytes = 256L * 1024 * 1024;
    private const long CurveWorkingBytes = 16L * 1024 * 1024;
    private const long OrdinarySourceWorkingBytes = 96L * 1024 * 1024;

    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private readonly bool _batchedWork;

    private readonly Action<int>? _chargeWork;
    private readonly BlendNativeSkinClockCache _clockCells = new();
    private readonly ScenePoseEvaluator _evaluator;
    private readonly Dictionary<int, SceneAffineMatrixEnvelope> _granny1Sources = [];
    private readonly BlendNativeHierarchyLayout _layout;
    private readonly Dictionary<int, BlendMatrixDestinationResult> _matrices = [];

    private readonly long _motionReservationBytes;

    // Borrow original sampling times, not destination keys inserted for discontinuities. The existing
    // per-node phase reservation includes these references; candidate arrays are already retained below.
    private readonly List<IReadOnlyList<float>> _nativeSampleTimes = [];
    private readonly BlendOrdinaryLocalDestinationBounds?[] _ordinary;
    private readonly SceneHierarchyOutputTransform _output;
    private readonly int?[] _parents;
    private readonly SceneAffineMatrixEnvelope[] _rest;
    private readonly bool _retainWholePhaseSource;
    private readonly long _retainedContextBytes;
    private int _clockCellQuery;
    private long _clockCellRetainedBytes;
    private bool _motionReserved;
    private long _nativeRevision;
    private int _ordinaryQueryCurveVisits;
    private SceneOrdinaryTrsSourceBounds? _ordinarySource;
    private BlendGrannySrtPreparation? _preparation;

    /// <summary>Allocates bounded phase metadata only after exact ownership and source-domain admission.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Includes the exact phase context plus independently retained coordinator and cache memory before allocation.")]
    private BlendNativeHierarchyPhase(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        int? animationIndex, double optionScale, Action<int>? chargeWork, long retainedContextBytes, long cacheBytes,
        SceneAffineMatrixEnvelope? evaluatedRoot, bool retainWholePhaseSource, CancellationToken token,
        bool batchedWork)
    {
        _evaluator = evaluator;
        _layout = layout;
        _chargeWork = chargeWork;
        _batchedWork = batchedWork;
        _retainedContextBytes = retainedContextBytes;
        _retainWholePhaseSource = retainWholePhaseSource && animationIndex.HasValue;
        AnimationIndex = animationIndex;
        OptionScale = optionScale;
        _output = BlendRootPrecision.Context(evaluator.Document, optionScale, evaluatedRoot);
        var count = Source.Nodes.Count;
        _motionReservationBytes = checked(262_144L + count * 16_384L);
        // Includes one live query's world, palette and comparison arrays as well as retained phase metadata.
        // Includes an optional eight-interval source quaternion alternative array plus its owner fields/header.
        var sourcePoseBytes = count * (7168L + 192L) + SceneSourcePoseEnclosure.PreparedLocalCacheBytes(count);
        RetainedBytes = CurveWorkingBytes + sourcePoseBytes + BlendNativeSkinClockCache.BaseRetainedBytes;
        // A retained source enclosure owns locals, worlds, native frames and palettes, with fixed-size
        // evidence per node/joint. Reserve another complete per-node/per-joint query block before
        // allocating this phase, including while the preceding attempt's source enclosure is alive.
        var sourceRetentionBytes = _retainWholePhaseSource ? 4096L + sourcePoseBytes : 0;
        Spend(Source.Skins.Count, token);
        foreach (var skin in Source.Skins)
        {
            token.ThrowIfCancellationRequested();
            RetainedBytes = checked(RetainedBytes + skin.JointNodeIndices.Count * 1024L);
            _motionReservationBytes = checked(_motionReservationBytes + skin.JointNodeIndices.Count * 16_384L);
            if (_retainWholePhaseSource)
            {
                sourceRetentionBytes = checked(sourceRetentionBytes + skin.JointNodeIndices.Count * 1024L);
            }
        }

        RetainedBytes = checked(RetainedBytes + sourceRetentionBytes);
        RequireMemory(cacheBytes);
        Spend(count, token);
        _parents = new int?[count];
        _rest = new SceneAffineMatrixEnvelope[count];
        _ordinary = new BlendOrdinaryLocalDestinationBounds?[count];
        for (var node = 0; node < count; node++)
        {
            token.ThrowIfCancellationRequested();
            _rest[node] = SceneAffineMatrixEnvelope.FromMatrix(layout.GetDestinationRestMatrix(node));
            foreach (var child in Source.Nodes[node].Children)
            {
                _parents[child] = node;
            }
        }
    }

    /// <summary>The exact source retained by the validated source-space evaluator and layout.</summary>
    internal ModelDocument Source => _evaluator.Document;

    /// <summary>The original clip index, or null for independent true rest.</summary>
    internal int? AnimationIndex { get; }

    /// <summary>The exact package scale retained with every output window and static binding check.</summary>
    internal double OptionScale { get; }

    /// <summary>The complete original playback extent; rest uses the singleton zero window.</summary>
    internal float PlaybackDurationSeconds { get; private set; }

    /// <summary>Conservative preparation and query visits, retained even after an unsuccessful query.</summary>
    internal long WorkItems { get; private set; }

    // Independent Core queries stay bounded even after this phase spans several scheduling slices.
    private int QueryWorkLimit => _batchedWork ? MaximumWork : (int)Math.Max(1, MaximumWork - WorkItems);

    /// <summary>Conservative live-buffer charge including one query, excluding borrowed immutable source buffers.</summary>
    internal long RetainedBytes { get; private set; }

    /// <summary>The one completed whole-clip source enclosure, independent of destination key revisions.</summary>
    internal SceneSourcePoseEnclosure? WholePhaseSource { get; private set; }

    /// <summary>
    ///     Prepares exact source associations, native controls and independently evaluated ordinary destination
    ///     components.
    /// </summary>
    /// <param name="evaluator">A source-space evaluator retaining the exact original document.</param>
    /// <param name="layout">The persistent per-node layout used by the package importer.</param>
    /// <param name="animationIndex">An original clip index, or null for independent rest.</param>
    /// <param name="preparation">The bounded candidate owner also used by native package mapping.</param>
    /// <param name="optionScale">The package's output-root scale.</param>
    /// <param name="token">Cancels all preparation before a phase is published.</param>
    /// <returns>A complete phase without advancing production export admission.</returns>
    /// <exception cref="NotSupportedException">A source path, finite destination policy, storage or work bound is unavailable.</exception>
    internal static BlendNativeHierarchyPhase Prepare(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        int? animationIndex, BlendGrannySrtPreparation preparation, double optionScale, CancellationToken token)
    {
        return Prepare(evaluator, layout, animationIndex, preparation, optionScale, null, 0, token);
    }

    /// <summary>Prepares one phase while charging the existing complete-scene owner before admitted work.</summary>
    /// <param name="evaluator">The exact validated source evaluator.</param>
    /// <param name="layout">The exact persistent node layout.</param>
    /// <param name="animationIndex">The original clip index, or null for independent rest.</param>
    /// <param name="preparation">The bounded shared native candidate cache.</param>
    /// <param name="optionScale">The unchanged package scale.</param>
    /// <param name="chargeWork">Optional persistent accounting; exceptions propagate and charges are never rolled back.</param>
    /// <param name="retainedContextBytes">
    ///     Other live coordinator buffers, excluding this phase and the separately charged
    ///     cache.
    /// </param>
    /// <param name="token">Cancels preparation before publication.</param>
    /// <returns>A complete phase with the same native controls as package preparation.</returns>
    /// <remarks>
    ///     Work units count admitted nodes, channels, keys and native source cells. Legacy Granny 1 and ordinary
    ///     quaternion converters retain their own bounded adaptive work limits and contribute their actual prepared key
    ///     counts; this callback is not a count of every operation inside those independent converters.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Retains the existing exact phase inputs and adds persistent work and retained-context memory accounting.")]
    internal static BlendNativeHierarchyPhase Prepare(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        int? animationIndex, BlendGrannySrtPreparation preparation, double optionScale, Action<int>? chargeWork,
        long retainedContextBytes, CancellationToken token)
    {
        return Prepare(evaluator, layout, animationIndex, preparation, optionScale, chargeWork, retainedContextBytes,
            null, token);
    }

    /// <summary>Uses the same guarded static root as armature preparation, with unchanged source evaluation and clocks.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Adds exact measured static root storage to the existing source, phase and accounting context.")]
    internal static BlendNativeHierarchyPhase Prepare(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        int? animationIndex, BlendGrannySrtPreparation preparation, double optionScale, Action<int>? chargeWork,
        long retainedContextBytes, SceneAffineMatrixEnvelope? evaluatedRoot, CancellationToken token,
        bool batchedWork = false)
    {
        return PrepareCore(evaluator, layout, animationIndex, preparation, optionScale, chargeWork,
            retainedContextBytes,
            evaluatedRoot, false, null, token, batchedWork);
    }

    /// <summary>Reserves and retains only a whole-clip source proof while destination keys are refined.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Adds the same phase's immutable source proof to its existing source, root and memory/work owners.")]
    internal static BlendNativeHierarchyPhase Prepare(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        int? animationIndex, BlendGrannySrtPreparation preparation, double optionScale, Action<int>? chargeWork,
        long retainedContextBytes, SceneAffineMatrixEnvelope? evaluatedRoot,
        SceneSourcePoseEnclosure? wholePhaseSource, CancellationToken token, bool batchedWork = false)
    {
        return PrepareCore(evaluator, layout, animationIndex, preparation, optionScale, chargeWork,
            retainedContextBytes,
            evaluatedRoot, true, wholePhaseSource, token, batchedWork);
    }

    /// <summary>Prepares fresh destination evidence with an optional independently owned source enclosure.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification = "Keeps source retention inside the existing complete phase preparation and allocation checks.")]
    private static BlendNativeHierarchyPhase PrepareCore(ScenePoseEvaluator evaluator,
        BlendNativeHierarchyLayout layout,
        int? animationIndex, BlendGrannySrtPreparation preparation, double optionScale, Action<int>? chargeWork,
        long retainedContextBytes, SceneAffineMatrixEnvelope? evaluatedRoot, bool retainWholePhaseSource,
        SceneSourcePoseEnclosure? wholePhaseSource, CancellationToken token, bool batchedWork)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(preparation);
        if (batchedWork)
        {
            ArgumentNullException.ThrowIfNull(chargeWork);
        }

        ArgumentOutOfRangeException.ThrowIfNegative(retainedContextBytes);
        token.ThrowIfCancellationRequested();
        layout.RequireSource(evaluator.Document);
        if (animationIndex is { } index && (index < 0 || index >= evaluator.Document.Animations.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(animationIndex));
        }

        var phase = new BlendNativeHierarchyPhase(evaluator, layout, animationIndex, optionScale, chargeWork,
            retainedContextBytes, preparation.RetainedBytes, evaluatedRoot, retainWholePhaseSource, token, batchedWork);
        var channels = new Dictionary<int, BlendNumericDestinationResult?[]>();
        if (animationIndex is { } selected)
        {
            phase.PrepareClip(evaluator.Document.Animations[selected], preparation, channels, token);
        }

        for (var node = 0; node < phase._ordinary.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            if (layout.IsDirectMatrix(node))
            {
                continue;
            }

            channels.TryGetValue(node, out var curves);
            phase._ordinary[node] = BlendOrdinaryLocalDestinationBounds.Prepare(phase.Source.Nodes[node],
                curves?[0], curves?[1], curves?[2], phase.PlaybackDurationSeconds, token);
        }

        phase.RequireMemory(preparation.RetainedBytes);
        if (wholePhaseSource is not null)
        {
            if (!phase._retainWholePhaseSource || !ReferenceEquals(wholePhaseSource.Document, phase.Source) ||
                wholePhaseSource.AnimationIndex != animationIndex ||
                BitConverter.SingleToInt32Bits(wholePhaseSource.StartSeconds) != 0 ||
                BitConverter.SingleToInt32Bits(wholePhaseSource.StopSeconds) !=
                BitConverter.SingleToInt32Bits(phase.PlaybackDurationSeconds))
            {
                throw new ArgumentException(
                    "A retained source enclosure must belong to this exact source, clip and whole playback window.",
                    nameof(wholePhaseSource));
            }

            phase.WholePhaseSource = wholePhaseSource;
        }

        token.ThrowIfCancellationRequested();
        phase._preparation = preparation;
        phase._nativeRevision = preparation.NativeRevision;
        return phase;
    }

    /// <summary>
    ///     Compares the same inclusive stored-time window without substituting destination samples into source
    ///     evaluation.
    /// </summary>
    /// <param name="first">Finite nonnegative output seconds inside the complete phase.</param>
    /// <param name="last">Inclusive output end, no earlier than the start.</param>
    /// <param name="token">Cancels accounting, source execution, destination factors and result publication.</param>
    /// <returns>Complete original-node matrix comparisons and independently retained source palettes.</returns>
    /// <exception cref="NotSupportedException">The cumulative work allowance or a finite arithmetic premise is exhausted.</exception>
    /// <remarks>
    ///     Matrix destination queries charge their actual search and local key traversal. Ordinary channels
    ///     retain their existing complete-key reservation; every charge shares the persistent preparation allowance.
    /// </remarks>
    internal BlendNativeHierarchyWindow Enclose(float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || BitConverter.SingleToInt32Bits(first) < 0 || first > PlaybackDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first || last > PlaybackDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        ReleaseOptionalClockCells();
        Spend(checked(Source.Nodes.Count + _ordinaryQueryCurveVisits), token);
        Action<int> chargeQueryWork = count => Spend(count, token);
        var source = EncloseSource(first, last, chargeQueryWork, token);
        var nodes = new SceneHierarchyDestinationNode[Source.Nodes.Count];
        for (var node = 0; node < nodes.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            if (_layout.IsDirectMatrix(node))
            {
                var local = _matrices.TryGetValue(node, out var curve)
                    ? curve.Enclose(first, last, token, chargeQueryWork)
                    : _rest[node];
                nodes[node] = new SceneHierarchyDestinationNode(_parents[node], [Identity, local]);
            }
            else
            {
                var ordinary = _ordinary[node]!;
                nodes[node] = new SceneHierarchyDestinationNode(_parents[node],
                    [ordinary.Enclose(first, last, token), ordinary.ParentInverse]);
            }
        }

        Spend(nodes.Length, token);
        var hierarchy =
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(source.WorldMatrices, nodes, _output, token);
        token.ThrowIfCancellationRequested();
        var absent = BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last) &&
                     HasAbsentNativeSample(first, token);
        token.ThrowIfCancellationRequested();
        return new BlendNativeHierarchyWindow(_layout, source, hierarchy, _output, OptionScale)
        {
            HasAbsentNativeSample = absent,
            MotionOwner = this
        };
    }

    /// <summary>Drops obsolete optional evidence and its byte reservation before required work; never refunds work.</summary>
    /// <exception cref="InvalidOperationException">A query still owns the cached factors being used.</exception>
    internal void ReleaseOptionalClockCells()
    {
        if (Volatile.Read(ref _clockCellQuery) != 0)
        {
            throw new InvalidOperationException("Optional clock cells cannot be retired during an active query.");
        }

        _clockCells.Clear(this);
    }

    /// <summary>Rejects foreign windows and old destination generations before optional motion access.</summary>
    internal void RequireMotionWindow(BlendNativeHierarchyWindow window)
    {
        if (!ReferenceEquals(window.MotionOwner, this) || !ReferenceEquals(window.Layout, _layout) ||
            !ReferenceEquals(window.SourcePose.Document, Source) ||
            window.SourcePose.AnimationIndex != AnimationIndex ||
            !ReferenceEquals(window.Output, _output))
        {
            throw new ArgumentException("Matrix motion requires its exact original phase/window owner.",
                nameof(window));
        }

        if (_preparation is null || _preparation.NativeRevision != _nativeRevision)
        {
            throw new InvalidOperationException("Native keys changed after this matrix-motion window was prepared.");
        }
    }

    /// <summary>Selects original skin ancestry while retaining this phase's exact source and persistent work owner.</summary>
    internal SceneSourcePoseSelection? SelectPositionAncestry(BlendNativeHierarchyWindow window, int skin,
        ReadOnlySpan<int> slots, ReadOnlySpan<BlendNativeSkinGroup> groups, Action<int> charge, CancellationToken token)
    {
        RequireMotionWindow(window);
        Span<int> additional = stackalloc int[4];
        for (var index = 0; index < groups.Length; index++)
        {
            additional[index] = groups[index].Joint;
        }

        return SceneSourcePoseSelection.TryCreate(_evaluator, window.SourcePose, skin, slots,
            additional[..groups.Length], charge, token);
    }

    /// <summary>Guards one clock-cell query and its single phase-owned reuse entry against reentrancy.</summary>
    internal BlendNativeSkinClockCache BeginClockCellQuery(BlendNativeHierarchyWindow window, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RequireMotionWindow(window);
        if (Interlocked.CompareExchange(ref _clockCellQuery, 1, 0) != 0)
        {
            throw new InvalidOperationException("Clock-cell refinement is not concurrent or reentrant.");
        }

        return _clockCells;
    }

    /// <summary>Ends the query without dropping completed evidence or refunding any work.</summary>
    internal void EndClockCellQuery()
    {
        Volatile.Write(ref _clockCellQuery, 0);
    }

    /// <summary>Releases only unreachable cache storage; spent persistent work is never changed.</summary>
    internal void ReleaseClockCellStorage()
    {
        RetainedBytes -= _clockCellRetainedBytes;
        _clockCellRetainedBytes = 0;
    }

    /// <summary>Reserves one whole bounded entry plus its next construction scratch before retaining any cell.</summary>
    /// <returns>False when optional reuse cannot fit; the original streaming calculation remains available.</returns>
    internal bool TryReserveClockCellStorage(long bytes, long workingBytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_clockCellRetainedBytes != 0 || bytes < 0 || workingBytes < 0)
        {
            throw new InvalidOperationException("Clock-cell storage must replace the one released cache entry.");
        }

        var additional = checked(_preparation!.RetainedBytes + bytes + workingBytes);
        if (!FitsMemory(additional))
        {
            return false;
        }

        RetainedBytes = checked(RetainedBytes + bytes);
        _clockCellRetainedBytes = bytes;
        return true;
    }

    /// <summary>Charges optional selected queries through the same owner as full hierarchy admission.</summary>
    internal void ChargeSelectedWork(int count, CancellationToken token)
    {
        Spend(count, token);
    }

    /// <summary>Bounds one selected source/destination graph, its four channel witnesses and construction scratch.</summary>
    internal static long SelectedQueryBytes(int nodeCount)
    {
        return checked(nodeCount * 16_384L +
                       4 * (BlendArmatureChannelPointBounds.RetainedBytes + 8192L) +
                       BlendArmatureChannelPointBounds.WorkingBytes);
    }

    /// <summary>Encloses real selected source/destination ancestry on one closed cell, without a full-pose rebuild.</summary>
    internal (SceneSourcePoseSelection Source, IReadOnlyDictionary<int, SceneHierarchyNodeError> Hierarchy)
        EncloseSelected(BlendNativeHierarchyWindow window, SceneSourcePoseSelection selection,
            float first, float last, Action<int> charge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RequireMotionWindow(window);
        if (!ReferenceEquals(selection.OriginalPose, window.SourcePose))
        {
            throw new ArgumentException("Selected hierarchy queries require this exact original window.",
                nameof(selection));
        }

        var count = selection.NodeIndices.Count;
        // The original full window and any completed cached cells remain live. RetainedBytes includes
        // their reservation; this additional allowance covers the next selected query and its scratch.
        RequireMemory(checked(_preparation!.RetainedBytes + SelectedQueryBytes(count)));
        charge(checked(1 + count * 3));
        var source = selection.Enclose(first, last, QueryWorkLimit, token);
        var map = new Dictionary<int, int>();
        var worlds = new SceneAffineMatrixEnvelope[count];
        var nodes = new SceneHierarchyDestinationNode[count];
        for (var index = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = selection.NodeIndices[index];
            var parent = _parents[node] is { } originalParent ? map[originalParent] : (int?)null;
            worlds[index] = source.GetWorld(node);
            if (_layout.IsDirectMatrix(node))
            {
                var local = _matrices.TryGetValue(node, out var curve)
                    ? curve.Enclose(first, last, token, charge)
                    : _rest[node];
                nodes[index] = new SceneHierarchyDestinationNode(parent, [Identity, local]);
            }
            else
            {
                var ordinary = _ordinary[node]!;
                nodes[index] = new SceneHierarchyDestinationNode(parent,
                    [ordinary.Enclose(first, last, token), ordinary.ParentInverse]);
            }

            map.Add(node, index);
        }

        var compact = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, _output, token);
        var result = map.ToDictionary(static entry => entry.Key, entry => compact[entry.Value]);
        RequireMotionWindow(window);
        token.ThrowIfCancellationRequested();
        return (source, result);
    }

    /// <summary>Adapts only admitted static/LINEAR matrix factors to the existing same-time native motion proof.</summary>
    internal SceneGranny2MotionComparison? TryCreateMotion(BlendNativeHierarchyWindow window, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RequireMotionWindow(window);
        var first = window.SourcePose.StartSeconds;
        var last = window.SourcePose.StopSeconds;
        if (first >= last || AnimationIndex is not { } index)
        {
            return null;
        }

        var clip = Source.Animations[index];
        if (clip.Clock is not null ||
            clip.TransformTracks.Any(static track => track.State != SceneAnimationChannelState.NotDriven) ||
            clip.EulerRotationTracks.Count != 0 || clip.TransformBases.Count != 0 ||
            clip.MatrixTracks.Any(static track => track.Granny2Srt is null || track.Clock is not null))
        {
            return null;
        }

        // Includes all three source/world/palette phases, actual destination factors, per-skin witnesses
        // and simultaneous composition scratch while the original range proof stays alive.
        if (!_motionReserved)
        {
            RequireMemory(checked(_preparation!.RetainedBytes + _motionReservationBytes));
            RetainedBytes = checked(RetainedBytes + _motionReservationBytes);
            _motionReserved = true;
        }
        else
        {
            RequireMemory(_preparation!.RetainedBytes);
        }

        Spend(Source.Nodes.Count, token);
        var nodes = new SceneHierarchyDestinationNode[Source.Nodes.Count];
        var indices = new int[nodes.Length];
        Action<int> charge = count => Spend(count, token);
        var identity = SceneTrsLocalMotion.CreateConstant(Identity, first, last, token);
        for (var node = 0; node < nodes.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            indices[node] = node;
            if (_layout.IsDirectMatrix(node))
            {
                var local = _matrices.TryGetValue(node, out var curve)
                    ? curve.TryCreateMotion(first, last, charge, token)
                    : SceneTrsLocalMotion.CreateConstant(_rest[node], first, last, token);
                if (local is null)
                {
                    return null;
                }

                var runtime = curve is null ? _rest[node] : curve.Enclose(first, last, token, charge);
                nodes[node] = new SceneHierarchyDestinationNode(_parents[node], [Identity, runtime], [identity, local]);
            }
            else
            {
                var ordinary = _ordinary[node]!;
                var runtime = ordinary.Enclose(first, last, token);
                nodes[node] = new SceneHierarchyDestinationNode(_parents[node], [runtime, ordinary.ParentInverse],
                [
                    SceneTrsLocalMotion.CreateConstant(runtime, first, last, token),
                    SceneTrsLocalMotion.CreateConstant(ordinary.ParentInverse, first, last, token)
                ]);
            }
        }

        return SceneGranny2MotionComparison.TryCreateBlender(window.SourcePose, indices, nodes, _output,
            QueryWorkLimit, charge, token);
    }

    /// <summary>Reuses only the immutable source side of a repeated whole-clip query, never destination evidence.</summary>
    private SceneSourcePoseEnclosure EncloseSource(float first, float last, Action<int> chargeQueryWork,
        CancellationToken token)
    {
        var wholePhase = _retainWholePhaseSource && BitConverter.SingleToInt32Bits(first) == 0 &&
                         BitConverter.SingleToInt32Bits(last) ==
                         BitConverter.SingleToInt32Bits(PlaybackDurationSeconds);
        if (wholePhase)
        {
            Spend(1, token);
            if (WholePhaseSource is { } retained)
            {
                return retained;
            }
        }

        var source = SceneSourcePoseBounds.Enclose(_evaluator, AnimationIndex, first, last,
            (node, start, stop) => SourceLocal(node, start, stop, token),
            QueryWorkLimit, chargeQueryWork, token);
        token.ThrowIfCancellationRequested();
        if (wholePhase)
        {
            WholePhaseSource = source;
        }

        return source;
    }

    /// <summary>
    ///     Finds whether a singleton can request an additional original sample without rescanning
    ///     or retrieving whole cached candidates. Visits are charged before each track and binary-search step.
    /// </summary>
    /// <param name="seconds">The already validated exact stored playback time.</param>
    /// <param name="token">Cancels each search and prevents publication after a canceled charge.</param>
    /// <returns>True if any native track lacks the time; false for rest, nonnative phases or fully sampled points.</returns>
    /// <remarks>
    ///     Uses O(tracks times log keys) time and constant auxiliary space. Borrowed lists remain
    ///     immutable for the phase; the coordinator rejects a changed native revision after each query.
    /// </remarks>
    private bool HasAbsentNativeSample(float seconds, CancellationToken token)
    {
        foreach (var times in _nativeSampleTimes)
        {
            Spend(1, token);
            var first = 0;
            var last = times.Count - 1;
            var found = false;
            while (first <= last)
            {
                Spend(1, token);
                var middle = first + (last - first) / 2;
#pragma warning disable S1244 // Native sample membership requires exact stored Float32 time equality.
                if (times[middle].Equals(seconds))
#pragma warning restore S1244
                {
                    found = true;
                    break;
                }

                if (times[middle] < seconds)
                {
                    first = middle + 1;
                }
                else
                {
                    last = middle - 1;
                }
            }

            token.ThrowIfCancellationRequested();
            if (!found)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds an existing native sample nearest the midpoint of an already validated output window.</summary>
    /// <param name="first">Inclusive stored playback start.</param>
    /// <param name="last">Inclusive stored playback end.</param>
    /// <param name="token">Cancels each charged track and binary-search visit.</param>
    /// <returns>A strictly interior stored native key, or null when arithmetic bisection is still required.</returns>
    /// <remarks>
    ///     Searches only immutable original-sample timelines belonging to this exact candidate revision.
    ///     These are output seconds after source clock mapping. No union or new sample is allocated, and destination-only
    ///     discontinuities, fuzzy lookup reach and STEP policies remain obligations of the existing window proof.
    ///     Work is O(tracks times log keys), with constant auxiliary storage. Equidistant keys choose the earlier time.
    /// </remarks>
    internal float? FindNativeKeySplit(float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_preparation is null || _preparation.NativeRevision != _nativeRevision)
        {
            throw new InvalidOperationException("Native keys changed after this subdivision phase was prepared.");
        }

        if (MathF.BitIncrement(first) >= last)
        {
            return null;
        }

        var midpoint = ((double)first + last) * .5;
        float? selected = null;
        var distance = double.PositiveInfinity;
        foreach (var times in _nativeSampleTimes)
        {
            Spend(1, token);
            token.ThrowIfCancellationRequested();
            var lower = 0;
            var upper = times.Count;
            while (lower < upper)
            {
                Spend(1, token);
                token.ThrowIfCancellationRequested();
                var middle = lower + (upper - lower) / 2;
                if (times[middle] < midpoint)
                {
                    lower = middle + 1;
                }
                else
                {
                    upper = middle;
                }
            }

            // Only the keys immediately around the midpoint can be the nearest strictly interior key.
            for (var index = Math.Max(0, lower - 1); index <= lower && index < times.Count; index++)
            {
                Spend(1, token);
                token.ThrowIfCancellationRequested();
                var seconds = times[index];
                if (seconds <= first || seconds >= last)
                {
                    continue;
                }

                var candidateDistance = Math.Abs(seconds - midpoint);
                if (candidateDistance < distance || (candidateDistance.Equals(distance) &&
                                                     (selected is null || seconds < selected.Value)))
                {
                    selected = seconds;
                    distance = candidateDistance;
                }
            }
        }

        token.ThrowIfCancellationRequested();
        if (_preparation.NativeRevision != _nativeRevision)
        {
            throw new InvalidOperationException("Native keys changed during subdivision selection.");
        }

        return selected;
    }

    /// <summary>
    ///     Admits source policies before destination conversion and retains exact native candidate arrays by original
    ///     node.
    /// </summary>
    private void PrepareClip(SceneAnimation clip, BlendGrannySrtPreparation preparation,
        Dictionary<int, BlendNumericDestinationResult?[]> channels, CancellationToken token)
    {
        var visits = (long)clip.TransformTracks.Count + clip.MatrixTracks.Count + 3L * clip.EulerRotationTracks.Count +
                     clip.TransformBases.Count + clip.MorphTracks.Count + clip.MorphTargetTracks.Count +
                     clip.PropertyTracks.Count;
        if (visits > (_batchedWork ? MaximumWork : MaximumWork - WorkItems))
        {
            throw SceneBoundResourceFailure.Create(
                "Mixed Blender clip traversal exceeds its cumulative work allowance.");
        }

        Spend((int)visits, token);
        if (clip.EulerRotationTracks.Count != 0 || clip.TransformBases.Count != 0 ||
            clip.MatrixTracks.Any(static track => track.GrannySrt is null && track.Granny2Srt is null))
        {
            throw new NotSupportedException(
                "Mixed Blender source bounds require native matrix or ordinary TRS channels; Euler, basis and general matrix source evaluation remains separate.");
        }

        PlaybackDurationSeconds = BlendAnimationAdmission.Duration(clip, token);
        if (!float.IsFinite(PlaybackDurationSeconds) || BitConverter.SingleToInt32Bits(PlaybackDurationSeconds) < 0 ||
            PlaybackDurationSeconds > BlendAnimationAdmission.MaximumDurationSeconds)
        {
            throw new NotSupportedException("Mixed Blender hierarchy playback exceeds the finite native timeline.");
        }

        var selected = new HashSet<int>();
        for (var node = 0; node < Source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (!_layout.IsDirectMatrix(node))
            {
                selected.Add(node);
            }
        }

        RequireMemory(OrdinarySourceWorkingBytes + preparation.RetainedBytes);
        // Core verifies exact clip ownership by walking original clips, then visits selected original keys.
        // Admit these blocks before that traversal, including attempts that later refuse a source policy.
        Spend(AnimationIndex!.Value + 1, token);
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (selected.Contains(track.NodeIndex) && track.State != SceneAnimationChannelState.NotDriven)
            {
                Spend(track.Times.Count, token);
            }
        }

        _ordinarySource = SceneOrdinaryTrsSourceBounds.Prepare(Source, clip, selected, PlaybackDurationSeconds, token);
        RetainedBytes += _ordinarySource.Boundaries.Count * 16L;
        foreach (var curve in BlendAnimationCurves.Enumerate(clip))
        {
            Spend(1, token);
            if (curve.SourceDomain is not ("matrix-tracks" or "transform-tracks") ||
                curve.State == SceneAnimationChannelState.NotDriven)
            {
                continue;
            }

            Spend(curve.Times.Count, token);
            RequireMemory(CurveWorkingBytes + preparation.RetainedBytes);
            if (curve.MatrixTrack is not null)
            {
                PrepareMatrix(curve, preparation, token);
            }
            else
            {
                PrepareComponents(curve, channels, token);
            }

            RequireMemory(preparation.RetainedBytes);
        }
    }

    /// <summary>Retains the exact prepared native controls; Granny 1 keeps its independent complete source hull.</summary>
    private void PrepareMatrix(BlendAnimationCurve curve, BlendGrannySrtPreparation preparation,
        CancellationToken token)
    {
        BlendMatrixDestinationResult destination;
        if (curve.MatrixTrack!.Granny2Srt is not null)
        {
            var candidate = preparation.GetGranny2(curve, token, checked(RetainedBytes + _retainedContextBytes),
                count => Spend(count, token));
            destination = candidate.Destination;
            _nativeSampleTimes.Add(candidate.Samples.Times);
            RetainedBytes += BlendGrannySrtPreparation.RetainedSize(candidate);
        }
        else
        {
            // Legacy conversion already admits its own complete 128 MiB peak. Keep that whole
            // reservation, plus destination scratch, separate from this phase and prior cache entries.
            RequireMemory(SceneGranny1SrtComponentConversion.MaximumWorkingBytes + CurveWorkingBytes +
                          preparation.RetainedBytes);
            var candidate = preparation.Get(curve, token);
            Spend(candidate.Times.Count, token);
            destination = BlendMatrixDestinationCertificate.Prepare(candidate.Times, candidate.Values,
                SceneInterpolation.Linear, candidate.SegmentInterpolations, token, PlaybackDurationSeconds);
            _granny1Sources.Add(curve.Node, candidate.SourceRuntimeLocalEnvelope);
            RetainedBytes += 4096L + candidate.Times.Count * 160L;
        }

        _matrices.Add(curve.Node, destination);
    }

    /// <summary>Bounds the exact emitted ordinary channels without replacing cubic channels by unapproved chords.</summary>
    private void PrepareComponents(BlendAnimationCurve curve,
        Dictionary<int, BlendNumericDestinationResult?[]> channels, CancellationToken token)
    {
        var lowered = BlendAnimationCurves.LowerNative(curve, token);
        if (lowered.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step) ||
            lowered.SegmentInterpolations?.Any(static policy =>
                policy is not (SceneInterpolation.Linear or SceneInterpolation.Step)) == true)
        {
            throw new NotSupportedException(
                "Ordinary Blender hierarchy components require their actual emitted LINEAR or STEP controls.");
        }

        Spend(lowered.Times.Count, token);
        var destination = BlendNumericDestinationCertificate.Prepare(lowered.Times, lowered.Values, curve.Width,
            lowered.Interpolation, lowered.SegmentInterpolations, token, PlaybackDurationSeconds);
        if (!channels.TryGetValue(curve.Node, out var components))
        {
            components = new BlendNumericDestinationResult?[3];
            channels.Add(curve.Node, components);
        }

        var index = curve.Property switch
        {
            "Translation" => 0, "Rotation" => 1, "Scale" => 2,
            _ => throw new NotSupportedException("Unknown ordinary component target.")
        };
        if (components[index] is not null)
        {
            throw new NotSupportedException("Duplicate driven ordinary component target.");
        }

        components[index] = destination;
        _ordinaryQueryCurveVisits = checked(_ordinaryQueryCurveVisits + destination.Times.Count + curve.Times.Count);
        RetainedBytes += 4096L + ((long)destination.Times.Count + destination.Values.Count) * sizeof(float) +
                         destination.SegmentInterpolations.Count * sizeof(int);
    }

    /// <summary>Supplies only original source locals to Core's original world and palette schedule.</summary>
    private SceneAffineMatrixEnvelope SourceLocal(int node, float first, float last, CancellationToken token)
    {
        return _granny1Sources.TryGetValue(node, out var native)
            ? native
            : _ordinarySource!.EncloseLocal(node, first, last, token);
    }

    /// <summary>Charges visits before work and preserves spent work after cancellation or a later arithmetic refusal.</summary>
    private void Spend(int count, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count < 0 || count > (_batchedWork ? MaximumWork : MaximumWork - WorkItems))
        {
            throw SceneBoundResourceFailure.Create(
                "Mixed Blender hierarchy comparison exhausted its cumulative work allowance.");
        }

        var total = checked(WorkItems + count);
        _chargeWork?.Invoke(count);
        WorkItems = total;
    }

    /// <summary>Admits the next temporary allocation while accounting for retained phase and cache buffers.</summary>
    private void RequireMemory(long additional)
    {
        if (!FitsMemory(additional))
        {
            throw SceneBoundResourceFailure.Create(
                "Mixed Blender hierarchy comparison exceeds its 256 MiB working-memory allowance.");
        }
    }

    /// <summary>Uses the unchanged complete live-buffer ceiling for required queries and optional retention.</summary>
    private bool FitsMemory(long additional)
    {
        return additional >= 0 && _retainedContextBytes <= MaximumBytes &&
               additional <= MaximumBytes - _retainedContextBytes &&
               RetainedBytes <= MaximumBytes - _retainedContextBytes - additional;
    }
}
