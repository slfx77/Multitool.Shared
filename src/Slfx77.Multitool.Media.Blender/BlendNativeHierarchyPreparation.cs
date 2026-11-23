// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Coordinates independent rest and every original clip against one unchanged native Blender layout.</summary>
/// <remarks>
///     Retains one prepared phase and one comparison window at a time, plus a bounded candidate cache,
///     original-node maxima and at most 192 pending endpoint pairs. The 256 MiB phase admission includes this
///     coordinator's buffers. Source data is borrowed; any windows retained by the callback are the caller's storage.
///     Work counts admitted node, channel, key, native-cell and window visits across all phases and all attempts on this
///     owner. Existing callbackless converters keep their own adaptive limits and contribute actual prepared keys.
///     Normal native writes retain one suspended stack across bounded work grants. Legacy synchronous owners instead
///     retain their original lifetime work ceiling; neither mode resets charges or numerical evidence when scheduling.
///     Analyze subdivides fixed candidates. AnalyzeRefined additionally resamples native candidates at failed
///     stored-time points, restarting that original clip before publishing any of its provisional evidence.
///     Repeated references to one original clip share candidates; refining a later occurrence restarts complete
///     traversal so earlier occurrences cannot contribute stale maxima. Distinct clips retain their local retries.
///     Analyze and AnalyzeRefined retain transform-only evidence. AnalyzeGeometry adds complete geometry under the
///     declared conditional point and normal arithmetic profiles; it does not certify a final Blender renderer,
///     materials, pixels or production source admission.
/// </remarks>
internal sealed class BlendNativeHierarchyPreparation
{
    private const int MaximumWork = SceneSourcePoseBounds.MaximumWorkItems;
    private const int MaximumPendingWindows = 192;
    internal const string RefinementPhaseDataKey = "BlenderNativeRefinementPhase";
    internal const string RefinementTimeBitsDataKey = "BlenderNativeRefinementTimeBits";
    private readonly BlendNativePreparationBatches? _batches;
    private readonly ScenePoseEvaluator _evaluator;
    private readonly BlendGrannySrtPreparation _preparation;
    private int _analyzing;
    private ReadOnlyCollection<BlendArmatureSceneBinding>? _armatures;
    private SceneAffineMatrixEnvelope? _evaluatedRoot;
    private BlendNativeSceneGeometry? _geometry;
    private long _retainedContextBytes;

    /// <summary>Retains exact immutable owners without keeping any phase or previously completed comparison arrays.</summary>
    private BlendNativeHierarchyPreparation(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        BlendGrannySrtPreparation preparation, double optionScale, long retainedContextBytes,
        BlendInverseProfile inverseProfile, BlendNativePreparationBatches? batches)
    {
        _evaluator = evaluator;
        _preparation = preparation;
        _batches = batches;
        Layout = layout;
        OptionScale = optionScale;
        InverseProfile = inverseProfile;
        _retainedContextBytes = RetainedBytesReservation(retainedContextBytes, Source.Nodes.Count);
    }

    /// <summary>The exact original document; every callback index belongs to its unchanged animation collection.</summary>
    internal ModelDocument Source => _evaluator.Document;

    /// <summary>The exact persistent node representation used by every phase and the eventual package.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }

    /// <summary>The unchanged requested output-root scale.</summary>
    internal double OptionScale { get; }

    /// <summary>The inverse schedule of the executable pinned for this write; every armature binding uses it.</summary>
    internal BlendInverseProfile InverseProfile { get; }

    /// <summary>Cumulative admitted work, including unsuccessful phases and windows from every call on this owner.</summary>
    internal long WorkItems { get; private set; }

    /// <summary>Current slice availability, or remaining lifetime work for legacy synchronous analysis.</summary>
    internal long RemainingWork => _batches?.RemainingWork ?? MaximumWork - WorkItems;

    /// <summary>The current retained native-key generation, distinct from source or clip identity.</summary>
    internal long NativeRevision => _preparation.NativeRevision;

    /// <summary>Reserves complete and retry-local maxima plus the bounded pending-window stack.</summary>
    private static long RetainedBytesReservation(long context, int nodes)
    {
        return context + 8192L + nodes * 2L * sizeof(double) + MaximumPendingWindows * 16L +
               SceneGranny2AnimationSampling.MaximumKeys * 16L;
    }

    /// <summary>Creates one exact-source coordinator without preparing or certifying any output phase.</summary>
    /// <param name="evaluator">The validated source-space evaluator retaining the original document.</param>
    /// <param name="layout">The persistent explicit original-node Blender layout.</param>
    /// <param name="preparation">The same bounded candidate cache used for native package mapping.</param>
    /// <param name="optionScale">The finite positive scale used by the package output root.</param>
    /// <param name="token">Cancels ownership and extent admission.</param>
    /// <param name="retainedContextBytes">Additional live geometry or static-binding owners, including their query scratch.</param>
    /// <param name="inverseProfile">The pinned executable's inverse schedule; null uses the admitted profile.</param>
    /// <param name="batches">The write-local suspended-stack scheduler, or null for legacy bounded analysis.</param>
    /// <returns>A nonconcurrent owner with persistent accounting and either bounded slices or the legacy lifetime cap.</returns>
    /// <exception cref="ArgumentNullException">A required owner is null.</exception>
    /// <exception cref="ArgumentException">The layout belongs to another document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not finite and positive.</exception>
    /// <exception cref="NotSupportedException">The complete original phase count exceeds the bounded work profile.</exception>
    internal static BlendNativeHierarchyPreparation Create(ScenePoseEvaluator evaluator,
        BlendNativeHierarchyLayout layout,
        BlendGrannySrtPreparation preparation, double optionScale, CancellationToken token,
        long retainedContextBytes = 0,
        BlendInverseProfile? inverseProfile = null, BlendNativePreparationBatches? batches = null)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(preparation);
        token.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(retainedContextBytes);
        if (retainedContextBytes > 256L * 1024 * 1024)
        {
            throw SceneBoundResourceFailure.Create(
                "Complete Blender preparation exceeds its retained-context memory allowance.");
        }

        layout.RequireSource(evaluator.Document);
        if (!double.IsFinite(optionScale) || optionScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(optionScale));
        }

        if ((long)evaluator.Document.Animations.Count + 1 > MaximumWork)
        {
            throw SceneBoundResourceFailure.Create(
                "Complete Blender hierarchy preparation exceeds 1,048,576 original phases.");
        }

        token.ThrowIfCancellationRequested();
        return new BlendNativeHierarchyPreparation(evaluator, layout, preparation, optionScale, retainedContextBytes,
            inverseProfile ?? BlendInverseProfile.Admitted, batches);
    }

    /// <summary>Charges shared geometry or hierarchy work without resetting prior attempts or partially accepting a block.</summary>
    /// <param name="count">Nonnegative admitted work units; the caller checks its cancellation before proportional work.</param>
    /// <exception cref="ArgumentOutOfRangeException">The requested charge is negative.</exception>
    /// <exception cref="NotSupportedException">The legacy allowance or a bounded indivisible grant cannot admit the block.</exception>
    internal void ChargeWork(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (_batches is null && count > MaximumWork - WorkItems)
        {
            throw SceneBoundResourceFailure.Create(
                "Complete Blender hierarchy preparation exhausted its persistent work allowance.");
        }

        var total = checked(WorkItems + count);
        _batches?.Charge(count);
        WorkItems = total;
    }

    /// <summary>Retains native measured static factors under the same scene allowance before complete-window comparison.</summary>
    /// <param name="bounds">Complete original-order native receipts, tied to this exact source and output scale.</param>
    /// <param name="token">Cancels validation and publication of the complete binding batch.</param>
    /// <returns>Cached bindings whose singleton static values must be checked again by the final importer.</returns>
    /// <remarks>
    ///     Call before Analyze. Failed attempts retain work charges but publish neither partial bindings nor a
    ///     retained-memory charge. Geometry and normal comparisons remain separate from static storage validation.
    /// </remarks>
    /// <exception cref="ArgumentException">Receipts differ from this source or from previously retained factors.</exception>
    /// <exception cref="InvalidOperationException">This owner is already preparing or analyzing a scene.</exception>
    /// <exception cref="NotSupportedException">A binding or the complete storage/work budget is unsupported.</exception>
    internal IReadOnlyList<BlendArmatureSceneBinding> PrepareArmatures(
        IReadOnlyList<BlendArmatureStaticBounds> bounds, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        token.ThrowIfCancellationRequested();
        if (bounds.Count != Source.Skins.Count)
        {
            throw new ArgumentException("Native static receipts must cover every original skin.", nameof(bounds));
        }

        return PrepareArmaturesCore(bounds, token);
    }

    /// <summary>Validates measured factors, charges persistent work and atomically publishes every binding.</summary>
    private ReadOnlyCollection<BlendArmatureSceneBinding> PrepareArmaturesCore(
        IReadOnlyList<BlendArmatureStaticBounds> measured, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _analyzing, 1, 0) != 0)
        {
            throw new InvalidOperationException("Complete Blender preparation is not concurrent or reentrant.");
        }

        try
        {
            if (_armatures is not null)
            {
                for (var skin = 0; skin < measured.Count; skin++)
                {
                    token.ThrowIfCancellationRequested();
                    if (!ReferenceEquals(measured[skin], _armatures[skin].StaticBounds))
                    {
                        throw new ArgumentException(
                            "Static armature factors cannot be replaced after binding preparation.", nameof(measured));
                    }
                }

                return _armatures;
            }

            ChargeWork(Source.Skins.Count);
            var retained = 4096L + Source.Skins.Count * (long)IntPtr.Size;
            for (var skin = 0; skin < Source.Skins.Count; skin++)
            {
                token.ThrowIfCancellationRequested();
                retained += BlendArmatureSceneBinding.EstimateRetainedBytes(Source.Skins[skin].JointNodeIndices.Count);
                RequireRetainedMemory(retained);
            }

            RequireRetainedMemory(retained);
            var evaluatedRoot = measured.Count == 0
                ? null
                : (measured[0] ??
                   throw new ArgumentException("A native static armature receipt is missing.", nameof(measured)))
                .EvaluatedRootEnvelope;
            foreach (var receipt in measured)
            {
                token.ThrowIfCancellationRequested();
                if (receipt is null)
                {
                    throw new ArgumentException("A native static armature receipt is missing.", nameof(measured));
                }

                BlendRootPrecision.RequireSame(evaluatedRoot, receipt.EvaluatedRootEnvelope);
            }

            var pending = new BlendArmatureSceneBinding[Source.Skins.Count];
            for (var skin = 0; skin < pending.Length; skin++)
            {
                token.ThrowIfCancellationRequested();
                var bounds = measured[skin] ??
                             throw new ArgumentException("A native static armature receipt is missing.",
                                 nameof(measured));
                bounds.RequireSource(Source, skin, OptionScale);
                pending[skin] =
                    BlendArmatureSceneBinding.Prepare(Layout, bounds, token, ChargeWork, InverseProfile.Schedule);
            }

            token.ThrowIfCancellationRequested();
            var complete = Array.AsReadOnly(pending);
            _retainedContextBytes += retained;
            _armatures = complete;
            _evaluatedRoot = evaluatedRoot;
            return complete;
        }
        finally
        {
            Volatile.Write(ref _analyzing, 0);
        }
    }

    /// <summary>Includes external owners and prepared native curves before allocating complete binding or geometry buffers.</summary>
    /// <param name="additional">The complete additional reservation, including retained owners and current query scratch.</param>
    /// <exception cref="NotSupportedException">The peak exceeds the aggregate 256 MiB scene allowance.</exception>
    private void RequireRetainedMemory(long additional)
    {
        const long maximumBytes = 256L * 1024 * 1024;
        if (_retainedContextBytes > maximumBytes || additional > maximumBytes - _retainedContextBytes ||
            _preparation.RetainedBytes > maximumBytes - _retainedContextBytes - additional)
        {
            throw SceneBoundResourceFailure.Create(
                "Complete Blender preparation exceeds its retained and query memory allowance.");
        }
    }

    /// <summary>Measures every original mesh placement over rest and every complete original clip under fixed geometry limits.</summary>
    /// <param name="token">Cancels preparation, native refinement, geometry comparison and final publication.</param>
    /// <returns>Complete original-order geometry bounds and the exact final hierarchy and package lane owners.</returns>
    /// <remarks>
    ///     Measured armature bindings must already cover all source skins. The supported profile is unchanged
    ///     unskinned geometry and original four-byte skin inputs without morphs or point remapping. This conditional
    ///     point and normal execution result does not widen production source admission or certify the final Blender
    ///     renderer, tangents, materials, lighting or pixels.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Armature preparation is missing or this owner is already active.</exception>
    /// <exception cref="NotSupportedException">
    ///     A geometry profile, fixed fidelity limit or persistent resource allowance
    ///     refuses.
    /// </exception>
    internal BlendNativeSceneGeometryResult AnalyzeGeometry(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _analyzing, 1, 0) != 0)
        {
            throw new InvalidOperationException("Complete Blender preparation is not concurrent or reentrant.");
        }

        try
        {
            if (Source.Skins.Count != 0 && _armatures is null)
            {
                throw new InvalidOperationException(
                    "Complete geometry comparison requires measured bindings for every original skin.");
            }

            if (_geometry is null)
            {
                var admission = BlendNativeSceneGeometryAdmission.Measure(this, token);
                RequireRetainedMemory(admission.RetainedBytes);
                var pending = BlendNativeSceneGeometry.Prepare(this, _armatures, admission, token);
                token.ThrowIfCancellationRequested();
                RequireRetainedMemory(admission.RetainedBytes);
                _retainedContextBytes += admission.RetainedBytes;
                _geometry = pending;
            }

            return _geometry.Analyze((accept, begin) => AnalyzeCompletePhases(accept, begin, token), token);
        }
        finally
        {
            Volatile.Write(ref _analyzing, 0);
        }
    }

    /// <summary>Visits independent true rest and every original clip, publishing maxima only after complete coverage.</summary>
    /// <param name="acceptWindow">
    ///     Evaluates actual geometry or other independent obligations for the same inclusive
    ///     stored-time window. Null index identifies rest; integer indices identify every original clip without merging
    ///     labels. False requests subdivision of the current fixed candidates. Exceptions propagate without retry.
    ///     Callback side effects must remain provisional until this method returns successfully.
    /// </param>
    /// <param name="token">Cancels preparation, queries, callbacks and aggregate publication.</param>
    /// <returns>Immutable transform-only maxima over all accepted covering windows and original phases.</returns>
    /// <exception cref="ArgumentNullException">The window callback is null.</exception>
    /// <exception cref="InvalidOperationException">Analysis is concurrent or reentrant on this owner.</exception>
    /// <exception cref="NotSupportedException">Preparation, a resource allowance or an irreducible window refuses.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication; admitted work remains spent.</exception>
    internal BlendNativeHierarchyResult Analyze(
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow, CancellationToken token)
    {
        return AnalyzeCore(acceptWindow, null, token);
    }

    /// <summary>Refines original native keys when singleton comparisons fail, retaining all original phases.</summary>
    /// <param name="acceptWindow">Complete independent obligations for the exact window; singleton probes are provisional.</param>
    /// <param name="beginPhase">
    ///     Resets caller-owned provisional evidence before true rest and each clip attempt, including
    ///     retries.
    /// </param>
    /// <param name="token">Cancels callbacks, subdivision, native resampling and aggregate publication.</param>
    /// <returns>Complete transform maxima tied to the retained final native-key revision.</returns>
    /// <remarks>
    ///     False requests tighter evidence or new native samples, never permission to omit a clip. A failure
    ///     at an existing native sample refuses the representation. No new controls are synthesized for ordinary clips.
    ///     Callbacks must not mutate preparation, and may publish their aggregate only after this method succeeds.
    /// </remarks>
    /// <exception cref="NotSupportedException">A complete original phase or the persistent work/storage allowance refuses.</exception>
    /// <exception cref="InvalidOperationException">Analysis is reentrant, concurrent, or a callback replaces native keys.</exception>
    internal BlendNativeHierarchyResult AnalyzeRefined(
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        Action<int?> beginPhase, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(beginPhase);
        return AnalyzeCore(acceptWindow, beginPhase, token);
    }

    /// <summary>Owns one complete analysis and publishes only the final accepted version of every original phase.</summary>
    private BlendNativeHierarchyResult AnalyzeCore(
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        Action<int?>? beginPhase, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(acceptWindow);
        token.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _analyzing, 1, 0) != 0)
        {
            throw new InvalidOperationException(
                "Complete Blender hierarchy preparation is not concurrent or reentrant.");
        }

        try
        {
            return AnalyzeCompletePhases(acceptWindow, beginPhase, token);
        }
        finally
        {
            Volatile.Write(ref _analyzing, 0);
        }
    }

    /// <summary>Runs the existing complete fixed or refining traversal under an already acquired owner guard.</summary>
    private BlendNativeHierarchyResult AnalyzeCompletePhases(
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        Action<int?>? beginPhase, CancellationToken token)
    {
        ChargeWork(Source.Nodes.Count);
        var errors = new double[Source.Nodes.Count];
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (!TryVisitCompletePhases(acceptWindow, beginPhase, errors, out var accepted, out var revision, token))
            {
                token.ThrowIfCancellationRequested();
                ChargeWork(errors.Length);
                Array.Clear(errors);
                continue;
            }

            token.ThrowIfCancellationRequested();
            RequireNativeRevision(revision);
            var staticBounds = _armatures?.Select(static binding => binding.StaticBounds).ToArray();
            token.ThrowIfCancellationRequested();
            return new BlendNativeHierarchyResult(Source, Layout, OptionScale, Source.Animations.Count + 1, accepted,
                errors,
                _preparation, revision, _evaluatedRoot, staticBounds);
        }
    }

    /// <summary>Visits every original phase, requesting a fresh pass if later refinement invalidates an earlier aliased clip.</summary>
    /// <param name="acceptWindow">Independent obligations for each synchronized window.</param>
    /// <param name="beginPhase">Resets provisional evidence on every phase attempt, including a restarted whole pass.</param>
    /// <param name="errors">Private current-pass maxima, discarded by the caller when this method returns false.</param>
    /// <param name="accepted">Receives only this pass's accepted covering count.</param>
    /// <param name="revision">Receives the final candidate revision of this attempt.</param>
    /// <param name="token">Cancels traversal and candidate-sharing checks.</param>
    /// <returns>True only when no previously visited phase uses a replaced native candidate.</returns>
    private bool TryVisitCompletePhases(Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        Action<int?>? beginPhase, double[] errors, out int accepted, out long revision, CancellationToken token)
    {
        accepted = 0;
        revision = VisitCompletePhase(null, acceptWindow, beginPhase, errors, ref accepted, token);
        for (var clip = 0; clip < Source.Animations.Count; clip++)
        {
            token.ThrowIfCancellationRequested();
            RequireNativeRevision(revision);
            var previous = revision;
            revision = VisitCompletePhase(clip, acceptWindow, beginPhase, errors, ref accepted, token);
            if (revision != previous && HasEarlierClipAlias(clip, token))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Checks the necessary shared-candidate identity without merging names or distinct original clip indices.</summary>
    /// <remarks>
    ///     Native cache matching requires the exact SourceAnimation reference. Other clips cannot share this
    ///     candidate even if their tracks and clocks are shared. Work from discarded passes remains charged.
    /// </remarks>
    private bool HasEarlierClipAlias(int clip, CancellationToken token)
    {
        for (var earlier = 0; earlier < clip; earlier++)
        {
            token.ThrowIfCancellationRequested();
            ChargeWork(1);
            if (ReferenceEquals(Source.Animations[earlier], Source.Animations[clip]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Uses the same complete-scene owner for fixed or native-refining phase traversal.</summary>
    private long VisitCompletePhase(int? index, Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        Action<int?>? beginPhase, double[] errors, ref int accepted, CancellationToken token)
    {
        return beginPhase is null
            ? VisitPhase(index, acceptWindow, errors, ref accepted, token)
            : BlendNativeHierarchyRefinement.VisitPhase(this, index, acceptWindow, beginPhase, errors, ref accepted,
                token);
    }

    /// <summary>Prevents a callback from replacing candidates behind the current phase's retained evidence.</summary>
    internal void RequireNativeRevision(long revision)
    {
        if (NativeRevision != revision)
        {
            throw new InvalidOperationException("Native candidates changed during a hierarchy comparison callback.");
        }
    }

    /// <summary>Prepares one attempt with the same persistent source, layout, cache and memory/work ownership.</summary>
    internal BlendNativeHierarchyPhase PreparePhase(int? animationIndex, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ChargeWork(1);
        return BlendNativeHierarchyPhase.Prepare(_evaluator, Layout, animationIndex, _preparation, OptionScale,
            ChargeWork, _retainedContextBytes, _evaluatedRoot, token, _batches is not null);
    }

    /// <summary>Reserves a single whole-phase source enclosure before constructing fresh destination evidence.</summary>
    internal BlendNativeHierarchyPhase PreparePhase(int? animationIndex, SceneSourcePoseEnclosure? wholePhaseSource,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ChargeWork(1);
        return BlendNativeHierarchyPhase.Prepare(_evaluator, Layout, animationIndex, _preparation, OptionScale,
            ChargeWork, _retainedContextBytes, _evaluatedRoot, wholePhaseSource, token, _batches is not null);
    }

    /// <summary>Adds a bounded batch of failed stored output times to the original native tracks.</summary>
    /// <param name="animationIndex">The exact original clip; rest has no refinable native keys.</param>
    /// <param name="seconds">Failed singletons inside the clip's unchanged complete playback extent.</param>
    /// <param name="phaseBytes">The still-live old phase, including its query scratch.</param>
    /// <param name="token">Cancels source traversal and replacement; spent work remains charged.</param>
    /// <exception cref="NotSupportedException">
    ///     Every native track already samples this point, or replacement cannot be
    ///     admitted.
    /// </exception>
    internal void RefineNative(int? animationIndex, IReadOnlyList<float> seconds, long phaseBytes,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (seconds.Count is < 1 or > SceneGranny2AnimationSampling.MaximumKeys)
        {
            throw SceneBoundResourceFailure.Create("Native Blender refinement requires a bounded nonempty key batch.");
        }

        if (animationIndex is not { } clip)
        {
            throw RefinementFailure(animationIndex, seconds[0]);
        }

        var absent = new bool[seconds.Count];
        var retained = checked(_retainedContextBytes + phaseBytes);
        foreach (var curve in BlendAnimationCurves.Enumerate(Source.Animations[clip]))
        {
            token.ThrowIfCancellationRequested();
            ChargeWork(1);
            if (curve.MatrixTrack?.Granny2Srt is null)
            {
                continue;
            }

            var before = _preparation.GetGranny2(curve, token, retained, ChargeWork);
            ChargeWork(seconds.Count);
            for (var index = 0; index < seconds.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                absent[index] |= !Contains(before.Samples.Times, seconds[index]);
            }
        }

        for (var index = 0; index < absent.Length; index++)
        {
            if (!absent[index])
            {
                throw RefinementFailure(animationIndex, seconds[index]);
            }
        }

        foreach (var curve in BlendAnimationCurves.Enumerate(Source.Animations[clip]))
        {
            token.ThrowIfCancellationRequested();
            ChargeWork(1);
            if (curve.MatrixTrack?.Granny2Srt is not null)
            {
                _preparation.RefineGranny2(curve, seconds, token, retained, ChargeWork);
            }
        }
    }

    /// <summary>Finds exact stored sampling times without confusing native source samples with inserted destination keys.</summary>
    private static bool Contains(IReadOnlyList<float> times, float seconds)
    {
        var first = 0;
        var last = times.Count - 1;
        while (first <= last)
        {
            var middle = first + (last - first) / 2;
#pragma warning disable S1244 // Exact stored Float32 identity determines whether this native sample already exists.
            if (times[middle].Equals(seconds))
            {
                return true;
            }
#pragma warning restore S1244
            if (times[middle] < seconds)
            {
                first = middle + 1;
            }
            else
            {
                last = middle - 1;
            }
        }

        return false;
    }

    /// <summary>Reports a failed original point that more native keys cannot repair.</summary>
    private static NotSupportedException RefinementFailure(int? index, float seconds)
    {
        var failure = new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
            $"Blender hierarchy phase {index?.ToString(CultureInfo.InvariantCulture) ?? "rest"} exceeds its allowance at {seconds:R} seconds with no absent native sample. More keys cannot repair this representation loss."));
        failure.Data[RefinementPhaseDataKey] = index ?? -1;
        failure.Data[RefinementTimeBitsDataKey] = BitConverter.SingleToInt32Bits(seconds);
        return failure;
    }

    /// <summary>Retains only this phase while visiting a bounded depth-first partition of its complete playback extent.</summary>
    private long VisitPhase(int? animationIndex,
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        double[] errors, ref int accepted, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var revision = NativeRevision;
        // Preparation failures are outside the query-refinement path. The next phase always starts from true rest.
        var phase = PreparePhase(animationIndex, token);
        RequireNativeRevision(revision);
        var pending = new Stack<(float First, float Last)>(MaximumPendingWindows);
        pending.Push((0, phase.PlaybackDurationSeconds));
        while (pending.TryPop(out var interval))
        {
            token.ThrowIfCancellationRequested();
            ChargeWork(1);
            RequireNativeRevision(revision);
            var acceptedWindow = Accept(phase, interval.First, interval.Last, acceptWindow, errors, token);
            RequireNativeRevision(revision);
            if (acceptedWindow)
            {
                accepted++;
                continue;
            }

            if (MathF.BitIncrement(interval.First) >= interval.Last)
            {
                throw Irreducible(animationIndex, interval.First, interval.Last);
            }

            var middle = (float)(((double)interval.First + interval.Last) * .5);
            if (middle <= interval.First || middle >= interval.Last || pending.Count > MaximumPendingWindows - 2)
            {
                throw SceneBoundResourceFailure.Create(
                    "Complete Blender hierarchy refinement exceeds its bounded stored-time subdivision.");
            }

            // Closed children share the exact stored midpoint; every original stored instant remains included.
            pending.Push((middle, interval.Last));
            pending.Push((interval.First, middle));
        }

        RequireNativeRevision(revision);
        return revision;
    }

    /// <summary>Keeps callback exceptions outside arithmetic retry handling and merges only accepted complete windows.</summary>
    private bool Accept(BlendNativeHierarchyPhase phase, float first, float last,
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow, double[] errors,
        CancellationToken token)
    {
        var revision = NativeRevision;
        var window = TryEnclose(phase, first, last, token);
        if (window is null)
        {
            return false;
        }

        token.ThrowIfCancellationRequested();
        var accepted = acceptWindow(phase.AnimationIndex, first, last, window);
        token.ThrowIfCancellationRequested();
        RequireNativeRevision(revision);
        if (!accepted)
        {
            return false;
        }

        ChargeWork(errors.Length);
        for (var node = 0; node < errors.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            errors[node] = Math.Max(errors[node], window.Hierarchy[node].MaximumAbsoluteComponentError);
        }

        return true;
    }

    /// <summary>Separates potentially tighter interval queries from resource exhaustion and caller failures.</summary>
    internal static BlendNativeHierarchyWindow? TryEnclose(BlendNativeHierarchyPhase phase, float first, float last,
        CancellationToken token)
    {
        return TryEnclose(phase, first, last, out _, token);
    }

    /// <summary>Returns the same enclosure or its already caught subdividable failure, without repeating the query.</summary>
    /// <param name="phase">The current exact native candidate.</param>
    /// <param name="first">Inclusive stored start.</param>
    /// <param name="last">Inclusive stored stop.</param>
    /// <param name="failure">The original subdividable exception, or null.</param>
    /// <param name="token">Preserves cancellation and work failures as immediate exceptions.</param>
    internal static BlendNativeHierarchyWindow? TryEnclose(BlendNativeHierarchyPhase phase, float first, float last,
        out Exception? failure, CancellationToken token)
    {
        failure = null;
        try
        {
            return phase.Enclose(first, last, token);
        }
        catch (NotSupportedException exception) when (!SceneBoundResourceFailure.IsResourceFailure(exception))
        {
            failure = exception;
            return null;
        }
        catch (ArithmeticException exception) when (exception is not OverflowException)
        {
            failure = exception;
            return null;
        }
    }

    /// <summary>Reports the exact original phase and inclusive stored-time interval that could not be accepted.</summary>
    private static NotSupportedException Irreducible(int? animationIndex, float first, float last)
    {
        return new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
            $"Blender hierarchy phase {animationIndex?.ToString(CultureInfo.InvariantCulture) ?? "rest"} has no accepted complete bound over [{first:R}, {last:R}]. Fixed candidate subdivision cannot remove this stored-time window."));
    }
}
