// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Retains one complete source skin phase and optionally tightens over-limit positions with destination-only
///     evidence.
/// </summary>
/// <remarks>
///     The coordinator owns the borrowed joint/bind lists for this skin visit. Source palette construction,
///     native byte arithmetic and every zero slot remain mandatory. The optional four-entry witness preserves slots
///     and uses only its reference and destination errors; its generic source execution is never a raw-source claim.
///     At most 128 ordered four-slot destination palettes are reused within this immutable rest or complete window.
///     Weights,
///     positions and the authoritative raw proof are evaluated for every request. A separately qualified shared
///     source-world reference can compare native palette/point rounding with destination-only errors without
///     subtracting independent copies of that reference's interval. It never borrows generic source arithmetic.
/// </remarks>
internal sealed class ModelGltfGranny2RestPosition
{
    private const int MaximumCachedPalettes = 128;
    private const int MaximumRefinedJoints = 128;
    private const long PaletteBytes = 4 * 4096 + 128;
    private static readonly int[] LocalSlots = [0, 1, 2, 3];
    private readonly HashSet<int> _attemptedNativeJoints = [];
    private readonly IReadOnlyList<Matrix4x4> _binds;
    private readonly Action<int> _chargeWork;
    private readonly Dictionary<(int, int, int, int), SceneSkinPositionPalette> _destinations = [];
    private readonly IReadOnlyList<SceneHierarchyNodeError> _joints;
    private readonly SceneHierarchyOutputTransform _output;
    private readonly SceneSourcePoseEnclosure? _sourceRange;
    private readonly int? _sourceSkin;
    private SceneSkinPositionPalette? _refinedPalette;
    private SceneSourcePoseEnclosure? _refinedSourceRange;

    /// <summary>Creates the primary authoritative palette and keeps its exact destination preparation context.</summary>
    internal ModelGltfGranny2RestPosition(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> binds, IReadOnlyList<Matrix4x4> stored,
        SceneHierarchyOutputTransform output, Action<int> chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(chargeWork);
        ArgumentNullException.ThrowIfNull(output);
        Palette = SceneSkinPositionCertificate.PrepareStoredPalettes(joints, binds, stored, output, token);
        _joints = joints;
        _binds = binds;
        _output = output;
        _chargeWork = chargeWork;
    }

    /// <summary>Retains a complete source range and the unchanged destination context for its original skin.</summary>
    /// <param name="joints">Matching destination joint evidence for this same source window.</param>
    /// <param name="binds">Actual destination inverse binds in unchanged palette order.</param>
    /// <param name="sourceRange">The exact completed original source enclosure over the same destination window.</param>
    /// <param name="sourceSkin">Original skin ordinal supplying the authoritative native palette range.</param>
    /// <param name="output">The same ideal-source and actual-destination output context.</param>
    /// <param name="chargeWork">Persistent optional-witness work accounting.</param>
    /// <param name="token">Cancels preparation.</param>
    /// <remarks>
    ///     The borrowed range is already retained by the measurement. No extra source arrays or samples
    ///     are created, and every point still completes native defined-range admission before optional comparison.
    /// </remarks>
    internal ModelGltfGranny2RestPosition(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> binds, SceneSourcePoseEnclosure sourceRange, int sourceSkin,
        SceneHierarchyOutputTransform output, Action<int> chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(sourceRange);
        ArgumentNullException.ThrowIfNull(chargeWork);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceSkin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sourceSkin, sourceRange.SkinMatrices.Count);
        Palette = SceneSkinPositionCertificate.PrepareSourcePalettes(joints, binds, sourceRange, sourceSkin, output,
            token);
        _joints = joints;
        _binds = binds;
        _output = output;
        _chargeWork = chargeWork;
        _sourceRange = sourceRange;
        _sourceSkin = sourceSkin;
    }

    /// <summary>The same authoritative source palette consumed by the existing normal and influence paths.</summary>
    internal SceneSkinPositionPalette Palette { get; }

    /// <summary>Reads the coordinator's current aggregate allowance before optional native enumeration.</summary>
    internal Func<int>? GetRemainingSourceWork { get; init; }

    /// <summary>
    ///     Requires the exact phase, palette and original skin identity before sharing this witness with a geometry
    ///     visit.
    /// </summary>
    /// <param name="palette">The visitor's primary source/destination palette.</param>
    /// <param name="sourceRange">The exact complete source enclosure, or null for stored rest.</param>
    /// <param name="sourceSkin">Original skin ordinal for a range, or null for stored rest.</param>
    /// <returns>Whether every independently retained phase owner matches.</returns>
    internal bool Matches(SceneSkinPositionPalette? palette, SceneSourcePoseEnclosure? sourceRange, int? sourceSkin)
    {
        return ReferenceEquals(Palette, palette) && ReferenceEquals(_sourceRange, sourceRange) &&
               _sourceSkin == sourceSkin;
    }

    /// <summary>Completes the original raw proof before any optional work, preserving all original finite admission.</summary>
    internal double Enclose(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double limit, CancellationToken token)
    {
        return Enclose(indices, bytes, writtenWeights, position, limit, null, token);
    }

    /// <summary>Copies existing point values to optional failure diagnostics without changing either proof or its accounting.</summary>
    /// <param name="indices">The original four ordered slots.</param>
    /// <param name="bytes">Original raw weights.</param>
    /// <param name="writtenWeights">Actual destination weights.</param>
    /// <param name="position">The unchanged point.</param>
    /// <param name="limit">The existing fixed output allowance.</param>
    /// <param name="progress">Current vertex context, or null.</param>
    /// <param name="token">Cancels the unchanged source and optional destination proofs.</param>
    /// <returns>The same minimum completed bound as the diagnostic-free entry point.</returns>
    internal double Enclose(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double limit, ModelGltfHierarchyProgress? progress,
        CancellationToken token)
    {
        return EncloseCore(Palette, indices, bytes, writtenWeights, position, limit, progress, token);
    }

    /// <summary>Measures one vertex from its original inputs and reuses that completed comparison for this call's retry.</summary>
    /// <param name="indices">Original ordered palette slots, including zero-weight slots.</param>
    /// <param name="bytes">Original native weights in slot order.</param>
    /// <param name="writtenWeights">Actual destination weights in that same order.</param>
    /// <param name="position">Unchanged local point.</param>
    /// <param name="limit">Existing output-position allowance.</param>
    /// <param name="refinement">Optional motion, whether accepted points need its full measurement, and whether to retry rejected points.</param>
    /// <param name="progress">Receives the completed bounds for this vertex when diagnostics are enabled.</param>
    /// <param name="token">Cancels original admission and any subsequent refinement.</param>
    /// <returns>The original position comparison and the smallest subsequently completed bound.</returns>
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps the native and written vertex operands, the existing refinement policy and the diagnostic context together.")]
    internal (double Original, double Refined) MeasurePoint(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double limit,
        (SceneGranny2SkinMotion? Motion, bool MeasureAccepted, bool RefineRejected) refinement,
        ModelGltfHierarchyProgress? progress, CancellationToken token)
    {
        var original = Enclose(indices, bytes, writtenWeights, position, limit, progress, token);
        var refined = original;
        if (refinement.Motion is { } motion && (refinement.MeasureAccepted || original > limit))
        {
            refined = motion.Refine(indices, bytes, writtenWeights, position, original, token);
        }

        if (refinement.RefineRejected && refined > limit)
        {
            refined = RefineRejectedCore(indices, bytes, writtenWeights, position, refined, limit, progress, token,
                originalCompleted: true);
        }

        return (original, refined);
    }

    /// <summary>Refines only joints used by a position still rejected after the existing completed comparisons.</summary>
    /// <param name="indices">The current vertex's four original ordered palette slots.</param>
    /// <param name="bytes">The same four raw source weights, including zero slots.</param>
    /// <param name="writtenWeights">The actual corresponding destination weights.</param>
    /// <param name="position">The unchanged source vertex.</param>
    /// <param name="currentError">The already completed bound, including any motion refinement.</param>
    /// <param name="limit">The unchanged output allowance.</param>
    /// <param name="token">Cancels original admission, native enumeration and completed comparison.</param>
    /// <returns>The smaller completed bound, or the current bound when optional refinement cannot improve it.</returns>
    /// <remarks>
    ///     Original point admission is repeated before inspecting slots. Each of at most 128 original
    ///     joints is attempted once per skin/window. Only the latest immutable source and its prepared palette are
    ///     retained. Destination evidence remains shared with this exact owner's original comparison; no source
    ///     normal, motion reference, source time or output channel is replaced. Point and palette preparation are
    ///     charged separately from complete native tuple work. Accounting exceptions always propagate.
    /// </remarks>
    internal double RefineRejected(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double currentError, double limit,
        CancellationToken token)
    {
        return RefineRejectedCore(indices, bytes, writtenWeights, position, currentError, limit, null, token,
            originalCompleted: false);
    }

    /// <summary>Retains the narrowed point diagnostics alongside the current vertex's independently completed minimum.</summary>
    /// <param name="indices">Original ordered palette slots.</param>
    /// <param name="bytes">Original four source bytes.</param>
    /// <param name="writtenWeights">Actual destination weights.</param>
    /// <param name="position">Unchanged source point.</param>
    /// <param name="currentError">Completed original and motion minimum.</param>
    /// <param name="limit">Fixed allowance.</param>
    /// <param name="progress">Current-vertex attribution owner, or null without diagnostics.</param>
    /// <param name="token">Cancels admission and optional refinement.</param>
    /// <param name="originalCompleted">True only when this owner just evaluated the same point and ordered slots.</param>
    /// <returns>The minimum completed bound.</returns>
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps the unchanged four-slot point comparison and its completed minimum with optional current-vertex diagnostics.")]
    private double RefineRejectedCore(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double currentError, double limit,
        ModelGltfHierarchyProgress? progress, CancellationToken token, bool originalCompleted)
    {
        token.ThrowIfCancellationRequested();
        if (currentError <= limit || _sourceRange is null || _sourceSkin is not { } skin ||
            !(_sourceRange.StartSeconds < _sourceRange.StopSeconds))
        {
            return currentError;
        }

        // Keep the primary palette, previous narrowed palette and a replacement alive at peak, along
        // with the bounded destination cache, immutable palette-reference copies and fixed tuple scratch.
        var workingBytes = checked(_joints.Count * (3L * 4096 + 32) +
                                   _sourceRange.Document.Skins.Count * 16L + MaximumCachedPalettes * PaletteBytes +
                                   ModelGltfSkinInfluenceCache.MaximumRetainedBytes + 128 * 1024);
        if (workingBytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            return currentError;
        }

        if (!originalCompleted)
        {
            _chargeWork(9); // The standalone retry still admits the current point and all four ordered slots.
            currentError = Math.Min(currentError,
                Enclose(indices, bytes, writtenWeights, position, limit, progress, token));
            if (currentError <= limit)
            {
                return currentError;
            }
        }

        Span<int> fresh = stackalloc int[4];
        var count = 0;
        foreach (var joint in indices)
        {
            if (!_attemptedNativeJoints.Contains(joint) && !fresh[..count].Contains(joint))
            {
                fresh[count++] = joint;
            }
        }

        if (_attemptedNativeJoints.Count + count > MaximumRefinedJoints)
        {
            return currentError;
        }

        var previous = _refinedSourceRange ?? _sourceRange;
        if (count != 0)
        {
            var refined = SceneSourcePoseBounds.RefineNativePalette(previous, skin, fresh[..count].ToArray(),
                GetRemainingSourceWork?.Invoke() ?? SceneSourcePoseBounds.MaximumWorkItems, _chargeWork, token);
            if (!ReferenceEquals(previous, refined))
            {
                _chargeWork(_joints.Count);
                var palette = SceneSkinPositionCertificate.PrepareSourcePalettes(_joints, _binds,
                    refined, skin, _output, token);
                _refinedSourceRange = refined;
                _refinedPalette = palette;
            }

            foreach (var joint in fresh[..count])
            {
                _attemptedNativeJoints.Add(joint);
            }
        }

        if (_refinedPalette is not null)
        {
            _chargeWork(9); // Includes narrowed primary proof even when its optional witness is unnecessary.
            var candidate = EncloseCore(_refinedPalette, indices, bytes, writtenWeights, position, limit, progress,
                token);
            token.ThrowIfCancellationRequested();
            currentError = Math.Min(currentError, candidate);
            progress?.NativePositionCompleted(candidate, currentError);
        }

        if (currentError <= limit)
        {
            return currentError;
        }

        Span<Bound> sourcePoint = stackalloc Bound[3];
        if (!SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(_refinedPalette ?? Palette,
                indices, bytes, position, sourcePoint,
                GetRemainingSourceWork?.Invoke() ?? SceneSourcePoseBounds.MaximumWorkItems, _chargeWork, token))
        {
            return currentError;
        }

        var reference = sourcePoint.ToArray();
        progress?.NativePositionOriginal(reference, currentError);
        return CompareDestination(reference, indices, bytes, writtenWeights, position, currentError, progress, token);
    }

    /// <summary>Compares one admitted original or narrowed source palette against this owner's unchanged destination.</summary>
    /// <param name="palette">Source palette retaining the same document, skin, window and output identity.</param>
    /// <param name="indices">Four original ordered slots.</param>
    /// <param name="bytes">Original raw weights.</param>
    /// <param name="writtenWeights">Actual destination weights.</param>
    /// <param name="position">Unchanged source point.</param>
    /// <param name="limit">Fixed output allowance.</param>
    /// <param name="progress">Optional current-vertex diagnostics.</param>
    /// <param name="token">Cancels admission, destination preparation and comparison.</param>
    /// <returns>The minimum of completed original and destination-only comparison bounds.</returns>
    [SuppressMessage("Sonar", "S107", Justification =
        "Retains the exact source palette with the existing ordered source/destination point and diagnostic context.")]
    private double EncloseCore(SceneSkinPositionPalette palette, ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double limit, ModelGltfHierarchyProgress? progress,
        CancellationToken token)
    {
        var original = _sourceRange is null
            ? SceneSkinPositionCertificate.EncloseGranny2Stored(palette, indices, bytes, writtenWeights, position,
                token)
            : SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette, indices, bytes, writtenWeights,
                position, token);
        var error = original.MaximumEuclideanDisplacement;
        progress?.NativePositionOriginal(original.ReferencePosition, error);
        if (error <= limit)
        {
            return error;
        }

        return CompareDestination(original.ReferencePosition, indices, bytes, writtenWeights, position, error, progress,
            token);
    }

    /// <summary>Reuses the unchanged destination witness for an admitted source palette or complete native point image.</summary>
    /// <param name="sourceReference">Three complete source ranges after this owner's ideal output mapping.</param>
    /// <param name="indices">Four original ordered slots.</param>
    /// <param name="bytes">The unchanged native weight bytes.</param>
    /// <param name="writtenWeights">Actual destination weights.</param>
    /// <param name="position">Unchanged source point.</param>
    /// <param name="error">Already completed minimum to retain.</param>
    /// <param name="progress">Optional current-vertex diagnostics.</param>
    /// <param name="token">Cancels preparation and comparison.</param>
    /// <returns>The minimum completed bound, preserving accounting failures and the bounded per-owner cache.</returns>
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps the original point, ordered native bytes, written weights and current diagnostic context together.")]
    private double CompareDestination(IReadOnlyList<Bound> sourceReference, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> bytes, ReadOnlySpan<float> writtenWeights, Vector3 position, double error,
        ModelGltfHierarchyProgress? progress, CancellationToken token)
    {
        // Reserve the capped destination-palette cache as well as a transient miss, one influence
        // proof, the primary palette and its existing influence cache before optional allocation.
        var workingBytes = checked((_joints.Count + (long)indices.Length) * 4096 +
                                   MaximumCachedPalettes * PaletteBytes +
                                   ModelGltfSkinInfluenceCache.MaximumRetainedBytes +
                                   8192 + 64 * 1024);
        if (workingBytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            return error;
        }

        var key = (indices[0], indices[1], indices[2], indices[3]);
        var retained = _destinations.TryGetValue(key, out var destination);
        // A miss prepares four joints. Every request still prepares four influences, visits four
        // points and compares the result. Each active slot also prepays its bounded ancestor traversal;
        // source proof work remains unchanged above, and cache hits still pay every point query.
        // Callback failures must propagate, including a NotSupportedException from the persistent budget.
        var contractionWork = 0;
        for (var slot = 0; slot < indices.Length; slot++)
        {
            if (!writtenWeights[slot].Equals(0f))
            {
                contractionWork = checked(contractionWork + _joints[indices[slot]].DestinationPointComparisonWork);
            }
        }

        // The optional common-reference query repeats all four native admission slots, visits four
        // native contributions and combines their errors. Changed weights also require four signed
        // reference contributions and their mapped comparison. Cache hits prepay the same query work.
        var nativeReferenceWork = _sourceRange is null
            ? 0
            : SceneSkinPositionCertificate.Granny2ReferenceComparisonWork(bytes, writtenWeights);
        // Source-image preparation borrows the same immutable pose on hits and misses. Charge its
        // bounded ancestor traversal before entering any optional numerical fallback.
        var nativeImageWork = _sourceRange is null
            ? 0
            : SceneSkinPositionCertificate.Granny2ReferenceImageWork(Palette, indices, writtenWeights);
        _chargeWork(checked(indices.Length * (retained ? 2 : 3) + 1 + contractionWork + nativeReferenceWork +
                            nativeImageWork));
        token.ThrowIfCancellationRequested();
        try
        {
            if (!retained)
            {
                var joints = new SceneHierarchyNodeError[4];
                var binds = new Matrix4x4[4];
                for (var slot = 0; slot < 4; slot++)
                {
                    token.ThrowIfCancellationRequested();
                    joints[slot] = _joints[indices[slot]];
                    binds[slot] = _binds[indices[slot]];
                }

                destination = _sourceRange is null
                    ? SceneSkinPositionCertificate.Prepare(joints, binds, _output, token)
                    : SceneSkinPositionCertificate.PrepareGranny2ReferenceDestination(Palette, indices, joints, binds,
                        _output, token);
                token.ThrowIfCancellationRequested();
                if (_destinations.Count < MaximumCachedPalettes)
                {
                    _destinations.Add(key, destination);
                }
            }

            var witness = SceneSkinPositionCertificate.Enclose(destination!, LocalSlots, writtenWeights,
                writtenWeights, position, token);
            var candidate = Difference(sourceReference, witness.Position, progress);
            Span<double> sourceErrors = stackalloc double[3];
            if (_sourceRange is not null &&
                SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(Palette, destination!, indices,
                    LocalSlots, bytes, writtenWeights, position, sourceErrors, token))
            {
                // Palette retains the original immutable source owner used by the destination witness.
                // Its bound remains valid even when an earlier independent point image was narrowed.
                var correlated = CommonReferenceDifference(sourceErrors, witness.Position);
                if (correlated < candidate)
                {
                    candidate = correlated;
                    progress?.NativePositionCommonReference(sourceErrors, nativeReferenceWork > 9);
                }
            }

            token.ThrowIfCancellationRequested();
            var selected = Math.Min(error, candidate);
            progress?.NativePositionCompleted(candidate, selected,
                OriginalSlots(witness.DestinationAttribution, indices, writtenWeights));
            return selected;
        }
        catch (NotSupportedException)
        {
            // Optional generic arithmetic may be unsupported even though the authoritative proof completed.
            token.ThrowIfCancellationRequested();
            return error;
        }
    }

    /// <summary>Restores the original palette joints behind the witness's four local slots for failure diagnostics.</summary>
    /// <param name="attribution">The witness attribution, whose slots index its local four-joint palette.</param>
    /// <param name="indices">The original four ordered palette slots.</param>
    /// <param name="writtenWeights">Actual written weights.</param>
    /// <returns>The same evaluated terms with original slot identities.</returns>
    private static SceneSkinDestinationAttribution OriginalSlots(SceneSkinDestinationAttribution attribution,
        ReadOnlySpan<int> indices, ReadOnlySpan<float> writtenWeights)
    {
        return attribution with
        {
            Slot0 = new SceneSkinSlotIdentity(indices[0], writtenWeights[0]),
            Slot1 = new SceneSkinSlotIdentity(indices[1], writtenWeights[1]),
            Slot2 = new SceneSkinSlotIdentity(indices[2], writtenWeights[2]),
            Slot3 = new SceneSkinSlotIdentity(indices[3], writtenWeights[3])
        };
    }

    /// <summary>Compares the authoritative raw point or range with the witness's independently bounded destination only.</summary>
    private static double Difference(IReadOnlyList<Bound> source, SceneHierarchyPositionError destination,
        ModelGltfHierarchyProgress? progress)
    {
        Span<double> errors = stackalloc double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var difference = (source[axis] - destination.ReferencePosition[axis]).Magnitude();
            progress?.NativePositionAxis(axis, destination.ReferencePosition[axis], difference,
                destination.DestinationErrors[axis]);
            errors[axis] = (Bound.Exact(difference) +
                            Bound.Exact(destination.DestinationErrors[axis])).High;
        }

        return ErrorMagnitude(errors);
    }

    /// <summary>Adds independently executed errors only after both sides establish the same real source-world expression.</summary>
    /// <param name="sourceErrors">Three native palette and point rounding allowances in comparison space.</param>
    /// <param name="destination">The matching witness; only its destination-side errors participate.</param>
    /// <returns>An outward Euclidean bound without subtracting correlated reference intervals.</returns>
    private static double CommonReferenceDifference(ReadOnlySpan<double> sourceErrors,
        SceneHierarchyPositionError destination)
    {
        Span<double> errors = stackalloc double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            errors[axis] = (Bound.Exact(sourceErrors[axis]) + Bound.Exact(destination.DestinationErrors[axis])).High;
        }

        return ErrorMagnitude(errors);
    }

    /// <summary>Combines three nonnegative coordinate bounds without overflowing their unscaled squares.</summary>
    /// <param name="errors">Three completed source-plus-destination error magnitudes.</param>
    /// <returns>The outward Euclidean bound, or infinity when finite comparison is unavailable.</returns>
    private static double ErrorMagnitude(ReadOnlySpan<double> errors)
    {
        var maximum = Math.Max(errors[0], Math.Max(errors[1], errors[2]));
        if (!double.IsFinite(maximum))
        {
            return double.PositiveInfinity;
        }

        if (!(maximum > 0))
        {
            return 0;
        }

        var squared = Bound.Exact(0);
        foreach (var error in errors)
        {
            squared += (Bound.Exact(error) / Bound.Exact(maximum)).Square();
        }

        return (squared.Sqrt() * Bound.Exact(maximum)).High;
    }
}
