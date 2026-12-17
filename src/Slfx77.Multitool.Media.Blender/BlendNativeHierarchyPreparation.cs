// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns the matrix-controller static armature preparation against one unchanged native layout.</summary>
/// <remarks>
///     Retains the exact source evaluator, layout, bounded candidate cache and the measured armature bindings,
///     under one 256 MiB retained-memory admission and one persistent work ledger. Normal native writes charge their
///     work through the write-local suspended-stack scheduler; legacy synchronous owners keep their original lifetime
///     work ceiling. No hierarchy or geometry comparison runs here: the writer samples the saved file instead.
/// </remarks>
internal sealed class BlendNativeHierarchyPreparation
{
    private const int MaximumWork = SceneSourcePoseBounds.MaximumWorkItems;
    private const int MaximumPendingWindows = 192;
    private readonly BlendNativePreparationBatches? _batches;
    private readonly ScenePoseEvaluator _evaluator;
    private readonly BlendGrannySrtPreparation _preparation;
    private int _analyzing;
    private ReadOnlyCollection<BlendArmatureSceneBinding>? _armatures;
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

    /// <summary>The exact original document.</summary>
    internal ModelDocument Source => _evaluator.Document;

    /// <summary>The exact persistent node representation used by the eventual package.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }

    /// <summary>The unchanged requested output-root scale.</summary>
    internal double OptionScale { get; }

    /// <summary>The inverse schedule of the executable pinned for this write; every armature binding uses it.</summary>
    internal BlendInverseProfile InverseProfile { get; }

    /// <summary>Cumulative admitted work, including unsuccessful attempts from every call on this owner.</summary>
    internal long WorkItems { get; private set; }

    /// <summary>Current slice availability, or remaining lifetime work for legacy synchronous preparation.</summary>
    internal long RemainingWork => _batches?.RemainingWork ?? MaximumWork - WorkItems;

    /// <summary>The current retained native-key generation, distinct from source or clip identity.</summary>
    internal long NativeRevision => _preparation.NativeRevision;

    /// <summary>Reserves complete and retry-local maxima plus the bounded pending-window stack.</summary>
    private static long RetainedBytesReservation(long context, int nodes)
    {
        return context + 8192L + nodes * 2L * sizeof(double) + MaximumPendingWindows * 16L +
               SceneGranny2AnimationSampling.MaximumKeys * 16L;
    }

    /// <summary>Creates one exact-source owner without preparing any output phase.</summary>
    /// <param name="evaluator">The validated source-space evaluator retaining the original document.</param>
    /// <param name="layout">The persistent explicit original-node Blender layout.</param>
    /// <param name="preparation">The same bounded candidate cache used for native package mapping.</param>
    /// <param name="optionScale">The finite positive scale used by the package output root.</param>
    /// <param name="token">Cancels ownership and extent admission.</param>
    /// <param name="retainedContextBytes">Additional live owners, including their query scratch.</param>
    /// <param name="inverseProfile">The pinned executable's inverse schedule; null uses the admitted profile.</param>
    /// <param name="batches">The write-local suspended-stack scheduler, or null for legacy bounded preparation.</param>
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

    /// <summary>Charges shared work without resetting prior attempts or partially accepting a block.</summary>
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

    /// <summary>Retains native measured static factors under the same scene allowance.</summary>
    /// <param name="bounds">Complete original-order native receipts, tied to this exact source and output scale.</param>
    /// <param name="token">Cancels validation and publication of the complete binding batch.</param>
    /// <returns>Cached bindings whose singleton static values must be checked again by the final importer.</returns>
    /// <remarks>
    ///     Failed attempts retain work charges but publish neither partial bindings nor a retained-memory charge.
    /// </remarks>
    /// <exception cref="ArgumentException">Receipts differ from this source or from previously retained factors.</exception>
    /// <exception cref="InvalidOperationException">This owner is already preparing a scene.</exception>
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
            return complete;
        }
        finally
        {
            Volatile.Write(ref _analyzing, 0);
        }
    }

    /// <summary>Includes external owners and prepared native curves before allocating binding buffers.</summary>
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
}
