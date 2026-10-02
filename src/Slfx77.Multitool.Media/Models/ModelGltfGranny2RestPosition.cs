// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one stored source skin and optionally tightens over-limit rest positions with destination-only evidence.</summary>
/// <remarks>The coordinator owns the borrowed joint/bind lists for this skin visit. Source palette construction,
/// native byte arithmetic and every zero slot remain mandatory. The optional four-entry witness preserves slots
/// and uses only its reference and destination errors; its generic source execution is never a raw-source claim.</remarks>
internal sealed class ModelGltfGranny2RestPosition
{
    private static readonly int[] LocalSlots = [0, 1, 2, 3];
    private readonly IReadOnlyList<SceneHierarchyNodeError> _joints;
    private readonly IReadOnlyList<Matrix4x4> _binds;
    private readonly SceneHierarchyOutputTransform _output;
    private readonly Action<int> _chargeWork;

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

        // Four transient palettes, one influence proof and fixed arithmetic scratch fit beside the
        // conservative primary-palette estimate and its existing cache. No second cache is retained.
        var workingBytes = checked((_joints.Count + (long)indices.Length) * 4096 +
            ModelGltfSkinInfluenceCache.MaximumRetainedBytes + 8192 + 64 * 1024);
        if (workingBytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes) return error;
        // Four palette preparations, four influence preparations, four point visits and one comparison.
        // Callback failures must propagate, including a NotSupportedException from the persistent budget.
        _chargeWork(checked(indices.Length * 3 + 1));
        token.ThrowIfCancellationRequested();
        try
        {
            var joints = new SceneHierarchyNodeError[4];
            var binds = new Matrix4x4[4];
            for (var slot = 0; slot < 4; slot++)
            {
                token.ThrowIfCancellationRequested();
                joints[slot] = _joints[indices[slot]];
                binds[slot] = _binds[indices[slot]];
            }
            var destination = SceneSkinPositionCertificate.Prepare(joints, binds, _output, token);
            var witness = SceneSkinPositionCertificate.Enclose(destination, LocalSlots, writtenWeights,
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
