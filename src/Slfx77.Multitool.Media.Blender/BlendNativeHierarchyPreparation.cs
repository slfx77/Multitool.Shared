// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Coordinates independent rest and every original clip against one unchanged native Blender layout.</summary>
/// <remarks>Retains one prepared phase and one comparison window at a time, plus a bounded candidate cache,
/// original-node maxima and at most 192 pending endpoint pairs. The 256 MiB phase admission includes this
/// coordinator's buffers. Source data is borrowed; any windows retained by the callback are the caller's storage.
/// Work counts admitted node, channel, key, native-cell and window visits across all phases and all attempts on this
/// owner. Existing callbackless converters keep their own adaptive limits and contribute actual prepared keys.
/// Subdivision tightens windows of fixed prepared candidates; it never refines native animation controls.
/// This owner does not certify geometry, armature deformation, normals, pixels or production export admission.</remarks>
internal sealed class BlendNativeHierarchyPreparation
{
    private const int MaximumWork = SceneSourcePoseBounds.MaximumWorkItems;
    private const int MaximumPendingWindows = 192;
    private readonly ScenePoseEvaluator _evaluator;
    private readonly BlendGrannySrtPreparation _preparation;
    private long _retainedContextBytes;
    private ReadOnlyCollection<BlendArmatureSceneBinding>? _armatures;
    private int _analyzing;

    /// <summary>Retains exact immutable owners without keeping any phase or previously completed comparison arrays.</summary>
    private BlendNativeHierarchyPreparation(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        BlendGrannySrtPreparation preparation, double optionScale, long retainedContextBytes)
    {
        _evaluator = evaluator;
        _preparation = preparation;
        Layout = layout;
        OptionScale = optionScale;
        _retainedContextBytes = retainedContextBytes + 4096L + Source.Nodes.Count * sizeof(double) + MaximumPendingWindows * 16L;
    }

    /// <summary>The exact original document; every callback index belongs to its unchanged animation collection.</summary>
    internal ModelDocument Source => _evaluator.Document;

    /// <summary>The exact persistent node representation used by every phase and the eventual package.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }

    /// <summary>The unchanged requested output-root scale.</summary>
    internal double OptionScale { get; }

    /// <summary>Cumulative admitted work, including unsuccessful phases and windows from every call on this owner.</summary>
    internal int WorkItems { get; private set; }

    /// <summary>Creates one exact-source coordinator without preparing or certifying any output phase.</summary>
    /// <param name="evaluator">The validated source-space evaluator retaining the original document.</param>
    /// <param name="layout">The persistent explicit original-node Blender layout.</param>
    /// <param name="preparation">The same bounded candidate cache used for native package mapping.</param>
    /// <param name="optionScale">The finite positive scale used by the package output root.</param>
    /// <param name="token">Cancels ownership and extent admission.</param>
    /// <param name="retainedContextBytes">Additional live geometry or static-binding owners, including their query scratch.</param>
    /// <returns>A nonconcurrent owner with one persistent work allowance.</returns>
    /// <exception cref="ArgumentNullException">A required owner is null.</exception>
    /// <exception cref="ArgumentException">The layout belongs to another document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not finite and positive.</exception>
    /// <exception cref="NotSupportedException">The complete original phase count exceeds the bounded work profile.</exception>
    internal static BlendNativeHierarchyPreparation Create(ScenePoseEvaluator evaluator, BlendNativeHierarchyLayout layout,
        BlendGrannySrtPreparation preparation, double optionScale, CancellationToken token, long retainedContextBytes = 0)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(preparation);
        token.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(retainedContextBytes);
        if (retainedContextBytes > 256L * 1024 * 1024)
            throw SceneBoundResourceFailure.Create("Complete Blender preparation exceeds its retained-context memory allowance.");
        layout.RequireSource(evaluator.Document);
        if (!double.IsFinite(optionScale) || optionScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(optionScale));
        if ((long)evaluator.Document.Animations.Count + 1 > MaximumWork)
            throw SceneBoundResourceFailure.Create("Complete Blender hierarchy preparation exceeds 1,048,576 original phases.");
        token.ThrowIfCancellationRequested();
        return new BlendNativeHierarchyPreparation(evaluator, layout, preparation, optionScale, retainedContextBytes);
    }

    /// <summary>Charges shared geometry or hierarchy work without resetting prior attempts or partially accepting a block.</summary>
    /// <param name="count">Nonnegative admitted work units; the caller checks its cancellation before proportional work.</param>
    /// <exception cref="ArgumentOutOfRangeException">The requested charge is negative.</exception>
    /// <exception cref="NotSupportedException">The complete owner's persistent allowance cannot admit the block.</exception>
    internal void ChargeWork(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > MaximumWork - WorkItems)
        {
            throw SceneBoundResourceFailure.Create("Complete Blender hierarchy preparation exhausted its persistent work allowance.");
        }
        WorkItems += count;
    }

    /// <summary>Prepares and retains every original armature once, sharing this export's work and memory allowance.</summary>
    /// <param name="token">Cancels admission, static reference construction and publication of the complete palette.</param>
    /// <returns>Immutable bindings in original skin order; repeated successful calls return the same owners.</returns>
    /// <remarks>Call before Analyze. Failed attempts retain work charges but publish neither partial bindings nor a
    /// retained-memory charge. Importer static checks and final whole-clip geometry/normal admission remain required.</remarks>
    /// <exception cref="InvalidOperationException">This owner is already preparing or analyzing a scene.</exception>
    /// <exception cref="NotSupportedException">A source binding or the complete storage/work budget is unsupported.</exception>
    internal IReadOnlyList<BlendArmatureSceneBinding> PrepareArmatures(CancellationToken token)
        => PrepareArmaturesCore(null, token);

    /// <summary>Retains native measured static factors under the same scene allowance before complete-window comparison.</summary>
    /// <param name="bounds">Complete original-order native receipts, tied to this exact source and output scale.</param>
    /// <param name="token">Cancels validation and publication of the complete binding batch.</param>
    /// <returns>Cached bindings whose singleton static values must be checked again by the final importer.</returns>
    /// <exception cref="ArgumentException">Receipts differ from this source or from previously retained factors.</exception>
    internal IReadOnlyList<BlendArmatureSceneBinding> PrepareArmatures(
        IReadOnlyList<BlendArmatureStaticBounds> bounds, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        token.ThrowIfCancellationRequested();
        if (bounds.Count != Source.Skins.Count)
            throw new ArgumentException("Native static receipts must cover every original skin.", nameof(bounds));
        return PrepareArmaturesCore(bounds, token);
    }

    /// <summary>Shares source validation, persistent charging and atomic publication across conditional and measured inputs.</summary>
    private ReadOnlyCollection<BlendArmatureSceneBinding> PrepareArmaturesCore(
        IReadOnlyList<BlendArmatureStaticBounds>? measured, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _analyzing, 1, 0) != 0)
            throw new InvalidOperationException("Complete Blender preparation is not concurrent or reentrant.");
        try
        {
            if (_armatures is not null)
            {
                if (measured is not null)
                    for (var skin = 0; skin < measured.Count; skin++)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!ReferenceEquals(measured[skin], _armatures[skin].StaticBounds))
                            throw new ArgumentException("Static armature factors cannot be replaced after binding preparation.", nameof(measured));
                    }
                return _armatures;
            }
            ChargeWork(Source.Skins.Count);
            var retained = 4096L + Source.Skins.Count * (long)IntPtr.Size;
            long preparationPeak = 0;
            for (var skin = 0; skin < Source.Skins.Count; skin++)
            {
                token.ThrowIfCancellationRequested();
                retained += BlendArmatureSceneBinding.EstimateRetainedBytes(Source.Skins[skin].JointNodeIndices.Count);
                if (measured is null)
                    preparationPeak = Math.Max(preparationPeak,
                        BlendArmatureStaticPreparation.EstimateWorkingBytes(Source.Skins[skin].JointNodeIndices.Count));
                RequireArmatureMemory(retained + preparationPeak);
            }
            RequireArmatureMemory(retained + preparationPeak);
            var pending = new BlendArmatureSceneBinding[Source.Skins.Count];
            for (var skin = 0; skin < pending.Length; skin++)
            {
                token.ThrowIfCancellationRequested();
                var bounds = measured is null
                    ? BlendArmatureStaticPreparation.Prepare(Layout, skin, OptionScale, token, ChargeWork)
                    : measured[skin] ?? throw new ArgumentException("A native static armature receipt is missing.", nameof(measured));
                bounds.RequireSource(Source, skin, OptionScale);
                pending[skin] = BlendArmatureSceneBinding.Prepare(Layout, bounds, token, ChargeWork);
            }
            token.ThrowIfCancellationRequested();
            var complete = Array.AsReadOnly(pending);
            _retainedContextBytes += retained;
            _armatures = complete;
            return complete;
        }
        finally
        {
            Volatile.Write(ref _analyzing, 0);
        }
    }

    /// <summary>Includes existing external owners and prepared native curves before allocating an armature batch.</summary>
    /// <param name="additional">The complete binding reservation plus peak static preparation scratch.</param>
    /// <exception cref="NotSupportedException">The peak exceeds the aggregate 256 MiB scene allowance.</exception>
    private void RequireArmatureMemory(long additional)
    {
        const long maximumBytes = 256L * 1024 * 1024;
        if (_retainedContextBytes > maximumBytes || additional > maximumBytes - _retainedContextBytes ||
            _preparation.RetainedBytes > maximumBytes - _retainedContextBytes - additional)
            throw SceneBoundResourceFailure.Create("Complete Blender armature preparation exceeds its retained and query memory allowance.");
    }

    /// <summary>Visits independent true rest and every original clip, publishing maxima only after complete coverage.</summary>
    /// <param name="acceptWindow">Evaluates actual geometry or other independent obligations for the same inclusive
    /// stored-time window. Null index identifies rest; integer indices identify every original clip without merging
    /// labels. False requests subdivision of the current fixed candidates. Exceptions propagate without retry.
    /// Callback side effects must remain provisional until this method returns successfully.</param>
    /// <param name="token">Cancels preparation, queries, callbacks and aggregate publication.</param>
    /// <returns>Immutable transform-only maxima over all accepted covering windows and original phases.</returns>
    /// <exception cref="ArgumentNullException">The window callback is null.</exception>
    /// <exception cref="InvalidOperationException">Analysis is concurrent or reentrant on this owner.</exception>
    /// <exception cref="NotSupportedException">Preparation, a resource allowance or an irreducible window refuses.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication; admitted work remains spent.</exception>
    internal BlendNativeHierarchyResult Analyze(
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(acceptWindow);
        token.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _analyzing, 1, 0) != 0)
            throw new InvalidOperationException("Complete Blender hierarchy preparation is not concurrent or reentrant.");
        try
        {
            ChargeWork(Source.Nodes.Count);
            var errors = new double[Source.Nodes.Count];
            var accepted = 0;
            VisitPhase(null, acceptWindow, errors, ref accepted, token);
            for (var clip = 0; clip < Source.Animations.Count; clip++)
            {
                token.ThrowIfCancellationRequested();
                VisitPhase(clip, acceptWindow, errors, ref accepted, token);
            }
            token.ThrowIfCancellationRequested();
            return new BlendNativeHierarchyResult(Source, Layout, OptionScale, Source.Animations.Count + 1, accepted, errors);
        }
        finally
        {
            Volatile.Write(ref _analyzing, 0);
        }
    }

    /// <summary>Retains only this phase while visiting a bounded depth-first partition of its complete playback extent.</summary>
    private void VisitPhase(int? animationIndex, Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        double[] errors, ref int accepted, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ChargeWork(1);
        // Preparation failures are outside the query-refinement path. The next phase always starts from true rest.
        var phase = BlendNativeHierarchyPhase.Prepare(_evaluator, Layout, animationIndex, _preparation, OptionScale,
            ChargeWork, _retainedContextBytes, token);
        var pending = new Stack<(float First, float Last)>(MaximumPendingWindows);
        pending.Push((0, phase.PlaybackDurationSeconds));
        while (pending.TryPop(out var interval))
        {
            token.ThrowIfCancellationRequested();
            ChargeWork(1);
            if (Accept(phase, interval.First, interval.Last, acceptWindow, errors, token))
            {
                accepted++;
                continue;
            }
            if (MathF.BitIncrement(interval.First) >= interval.Last)
                throw Irreducible(animationIndex, interval.First, interval.Last);
            var middle = (float)(((double)interval.First + interval.Last) * .5);
            if (middle <= interval.First || middle >= interval.Last || pending.Count > MaximumPendingWindows - 2)
                throw SceneBoundResourceFailure.Create("Complete Blender hierarchy refinement exceeds its bounded stored-time subdivision.");
            // Closed children share the exact stored midpoint; every original stored instant remains included.
            pending.Push((middle, interval.Last));
            pending.Push((interval.First, middle));
        }
    }

    /// <summary>Keeps callback exceptions outside arithmetic retry handling and merges only accepted complete windows.</summary>
    private bool Accept(BlendNativeHierarchyPhase phase, float first, float last,
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow, double[] errors, CancellationToken token)
    {
        BlendNativeHierarchyWindow window;
        try
        {
            window = phase.Enclose(first, last, token);
        }
        catch (NotSupportedException exception) when (!SceneBoundResourceFailure.IsResourceFailure(exception))
        {
            return false;
        }
        catch (ArithmeticException exception) when (exception is not OverflowException)
        {
            return false;
        }
        token.ThrowIfCancellationRequested();
        var accepted = acceptWindow(phase.AnimationIndex, first, last, window);
        token.ThrowIfCancellationRequested();
        if (!accepted) return false;
        ChargeWork(errors.Length);
        for (var node = 0; node < errors.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            errors[node] = Math.Max(errors[node], window.Hierarchy[node].MaximumAbsoluteComponentError);
        }
        return true;
    }

    /// <summary>Reports the exact original phase and inclusive stored-time interval that could not be accepted.</summary>
    private static NotSupportedException Irreducible(int? animationIndex, float first, float last) =>
        new(string.Create(CultureInfo.InvariantCulture,
            $"Blender hierarchy phase {animationIndex?.ToString(CultureInfo.InvariantCulture) ?? "rest"} has no accepted complete bound over [{first:R}, {last:R}]. Fixed candidate subdivision cannot remove this stored-time window."));
}
