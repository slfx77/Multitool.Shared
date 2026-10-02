// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one stored source skin and optionally tightens over-limit rest positions with destination-only evidence.</summary>
/// <remarks>The coordinator owns the borrowed joint/bind lists for this skin visit. Source palette construction,
/// native byte arithmetic and every zero slot remain mandatory. The optional four-entry witness preserves slots
/// and uses only its reference and destination errors; its generic source execution is never a raw-source claim.
/// At most 128 ordered four-slot destination palettes are reused within this immutable rest pose. Weights,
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

    /// <summary>The same stored source palette consumed by the existing normal and influence paths.</summary>
    internal SceneSkinPositionPalette Palette { get; }

    /// <summary>Completes the original raw proof before any optional work, preserving all original finite admission.</summary>
    internal double Enclose(ReadOnlySpan<int> indices, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double limit, CancellationToken token)
    {
        var original = SceneSkinPositionCertificate.EncloseGranny2Stored(Palette, indices, bytes,
            writtenWeights, position, token);
        var error = original.MaximumEuclideanDisplacement;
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
        // points and compares the result; source proof work remains unchanged above.
        // Callback failures must propagate, including a NotSupportedException from the persistent budget.
        _chargeWork(checked(indices.Length * (retained ? 2 : 3) + 1));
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
                writtenWeights, position, token).Position;
            var candidate = Difference(original.ReferencePosition, witness);
            token.ThrowIfCancellationRequested();
            return Math.Min(error, candidate);
        }
        catch (NotSupportedException)
        {
            // Optional generic arithmetic may be unsupported even though the authoritative proof completed.
            token.ThrowIfCancellationRequested();
            return error;
        }
    }

    /// <summary>Compares the original stored raw point with the witness's independently bounded destination only.</summary>
    private static double Difference(IReadOnlyList<Bound> source, SceneHierarchyPositionError destination)
    {
        Span<double> errors = stackalloc double[3];
        var maximum = 0d;
        for (var axis = 0; axis < 3; axis++)
        {
            errors[axis] = (Bound.Exact((source[axis] - destination.ReferencePosition[axis]).Magnitude()) +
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
