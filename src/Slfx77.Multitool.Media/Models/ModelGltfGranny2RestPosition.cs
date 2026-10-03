// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one source skin phase and optionally tightens over-limit rest or singleton positions with destination-only evidence.</summary>
/// <remarks>The coordinator owns the borrowed joint/bind lists for this skin visit. Source palette construction,
/// native byte arithmetic and every zero slot remain mandatory. The optional four-entry witness preserves slots
/// and uses only its reference and destination errors; its generic source execution is never a raw-source claim.
/// At most 128 ordered four-slot destination palettes are reused within this immutable rest or singleton phase. Weights,
/// positions and the authoritative raw proof are evaluated for every request.</remarks>
internal sealed class ModelGltfGranny2RestPosition
{
    private const int MaximumCachedPalettes = 128;
    private const long PaletteBytes = 4 * 4096 + 128;
    private static readonly int[] LocalSlots = [0, 1, 2, 3];
    private readonly IReadOnlyList<SceneHierarchyNodeError> _joints;
    private readonly IReadOnlyList<Matrix4x4> _binds;
    private readonly SceneHierarchyOutputTransform _output;
    private readonly Action<int> _chargeWork;
    private readonly SceneSourcePoseEnclosure? _sourceRange;
    private readonly int? _sourceSkin;
    private readonly Dictionary<(int, int, int, int), SceneSkinPositionPalette> _destinations = [];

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

    /// <summary>Retains a complete singleton source range and the unchanged destination context for its original skin.</summary>
    /// <param name="joints">Matching destination joint evidence for this same source window.</param>
    /// <param name="binds">Actual destination inverse binds in unchanged palette order.</param>
    /// <param name="sourceRange">The exact completed original source enclosure; broad windows are refused.</param>
    /// <param name="sourceSkin">Original skin ordinal supplying the authoritative native palette range.</param>
    /// <param name="output">The same ideal-source and actual-destination output context.</param>
    /// <param name="chargeWork">Persistent optional-witness work accounting.</param><param name="token">Cancels preparation.</param>
    /// <remarks>The borrowed range is already retained by the measurement. No extra source arrays or samples
    /// are created, and every point still completes native defined-range admission before optional comparison.</remarks>
    internal ModelGltfGranny2RestPosition(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> binds, SceneSourcePoseEnclosure sourceRange, int sourceSkin,
        SceneHierarchyOutputTransform output, Action<int> chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(sourceRange);
        ArgumentNullException.ThrowIfNull(chargeWork);
        ArgumentNullException.ThrowIfNull(output);
        if (BitConverter.SingleToInt32Bits(sourceRange.StartSeconds) != BitConverter.SingleToInt32Bits(sourceRange.StopSeconds))
            throw new ArgumentException("Optional native position refinement requires a synchronized singleton source window.", nameof(sourceRange));
        ArgumentOutOfRangeException.ThrowIfNegative(sourceSkin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sourceSkin, sourceRange.SkinMatrices.Count);
        Palette = SceneSkinPositionCertificate.PrepareSourcePalettes(joints, binds, sourceRange.SkinMatrices[sourceSkin], output, token);
        _joints = joints;
        _binds = binds;
        _output = output;
        _chargeWork = chargeWork;
        _sourceRange = sourceRange;
        _sourceSkin = sourceSkin;
    }

    /// <summary>The same authoritative source palette consumed by the existing normal and influence paths.</summary>
    internal SceneSkinPositionPalette Palette { get; }

    /// <summary>Requires the exact phase, palette and original skin identity before sharing this witness with a geometry visit.</summary>
    /// <param name="palette">The visitor's primary source/destination palette.</param>
    /// <param name="sourceRange">The exact singleton source enclosure, or null for stored rest.</param>
    /// <param name="sourceSkin">Original skin ordinal for a singleton range, or null for stored rest.</param>
    /// <returns>Whether every independently retained phase owner matches.</returns>
    internal bool Matches(SceneSkinPositionPalette? palette, SceneSourcePoseEnclosure? sourceRange, int? sourceSkin) =>
        ReferenceEquals(Palette, palette) && ReferenceEquals(_sourceRange, sourceRange) && _sourceSkin == sourceSkin;

    /// <summary>Completes the original raw proof before any optional work, preserving all original finite admission.</summary>
    internal double Enclose(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double limit, CancellationToken token)
        => Enclose(indices, bytes, writtenWeights, position, limit, null, token);

    /// <summary>Copies existing point values to optional failure diagnostics without changing either proof or its accounting.</summary>
    /// <param name="indices">The original four ordered slots.</param><param name="bytes">Original raw weights.</param>
    /// <param name="writtenWeights">Actual destination weights.</param><param name="position">The unchanged point.</param>
    /// <param name="limit">The existing fixed output allowance.</param><param name="progress">Current vertex context, or null.</param>
    /// <param name="token">Cancels the unchanged source and optional destination proofs.</param>
    /// <returns>The same minimum completed bound as the diagnostic-free entry point.</returns>
    internal double Enclose(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double limit, ModelGltfHierarchyProgress? progress, CancellationToken token)
    {
        var original = _sourceRange is null
            ? SceneSkinPositionCertificate.EncloseGranny2Stored(Palette, indices, bytes, writtenWeights, position, token)
            : SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(Palette, indices, bytes, writtenWeights, position, token);
        var error = original.MaximumEuclideanDisplacement;
        progress?.NativePositionOriginal(original.ReferencePosition, error);
        if (error <= limit) return error;

        // Reserve the capped destination-palette cache as well as a transient miss, one influence
        // proof, the primary palette and its existing influence cache before optional allocation.
        var workingBytes = checked((_joints.Count + (long)indices.Length) * 4096 +
            MaximumCachedPalettes * PaletteBytes + ModelGltfSkinInfluenceCache.MaximumRetainedBytes +
            8192 + 64 * 1024);
        if (workingBytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes) return error;
        var key = (indices[0], indices[1], indices[2], indices[3]);
        var retained = _destinations.TryGetValue(key, out var destination);
        // A miss prepares four joints. Every request still prepares four influences, visits four
        // points and compares the result. Each active slot also prepays its bounded ancestor traversal;
        // source proof work remains unchanged above, and cache hits still pay every point query.
        // Callback failures must propagate, including a NotSupportedException from the persistent budget.
        var contractionWork = 0;
        for (var slot = 0; slot < indices.Length; slot++)
            if (!writtenWeights[slot].Equals(0f))
                contractionWork = checked(contractionWork + _joints[indices[slot]].DestinationPointComparisonWork);
        _chargeWork(checked(indices.Length * (retained ? 2 : 3) + 1 + contractionWork));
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
                destination = SceneSkinPositionCertificate.Prepare(joints, binds, _output, token);
                token.ThrowIfCancellationRequested();
                if (_destinations.Count < MaximumCachedPalettes) _destinations.Add(key, destination);
            }
            var witness = SceneSkinPositionCertificate.Enclose(destination!, LocalSlots, writtenWeights,
                writtenWeights, position, token);
            var candidate = Difference(original.ReferencePosition, witness.Position, progress);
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
    /// <param name="indices">The original four ordered palette slots.</param><param name="writtenWeights">Actual written weights.</param>
    /// <returns>The same evaluated terms with original slot identities.</returns>
    private static SceneSkinDestinationAttribution OriginalSlots(SceneSkinDestinationAttribution attribution,
        ReadOnlySpan<int> indices, ReadOnlySpan<float> writtenWeights) => attribution with
    {
        Slot0 = new SceneSkinSlotIdentity(indices[0], writtenWeights[0]),
        Slot1 = new SceneSkinSlotIdentity(indices[1], writtenWeights[1]),
        Slot2 = new SceneSkinSlotIdentity(indices[2], writtenWeights[2]),
        Slot3 = new SceneSkinSlotIdentity(indices[3], writtenWeights[3])
    };

    /// <summary>Compares the authoritative raw point or range with the witness's independently bounded destination only.</summary>
    private static double Difference(IReadOnlyList<Bound> source, SceneHierarchyPositionError destination,
        ModelGltfHierarchyProgress? progress)
    {
        Span<double> errors = stackalloc double[3];
        var maximum = 0d;
        for (var axis = 0; axis < 3; axis++)
        {
            var difference = (source[axis] - destination.ReferencePosition[axis]).Magnitude();
            progress?.NativePositionAxis(axis, destination.ReferencePosition[axis], difference, destination.DestinationErrors[axis]);
            errors[axis] = (Bound.Exact(difference) +
                Bound.Exact(destination.DestinationErrors[axis])).High;
            maximum = Math.Max(maximum, errors[axis]);
        }
        if (!double.IsFinite(maximum)) return double.PositiveInfinity;
        if (!(maximum > 0)) return 0;
        var squared = Bound.Exact(0);
        foreach (var error in errors) squared += (Bound.Exact(error) / Bound.Exact(maximum)).Square();
        return (squared.Sqrt() * Bound.Exact(maximum)).High;
    }
}
