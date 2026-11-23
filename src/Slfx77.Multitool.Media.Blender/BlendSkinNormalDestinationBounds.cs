// SPDX-License-Identifier: 0BSD

using System.Numerics;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses the saved native normal-transport graph for one original corner and one conditional palette window.</summary>
/// <remarks>
///     Blender 5.1.1 TransformDirection consumes the upper-left matrix view with ordered columns from positive zero:
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/BLI_math_matrix.hh#L1659 .
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/BLI_math_matrix_types.hh#L653 .
///     Vector Math SCALE/ADD use componentwise Float32 operations; NORMALIZE uses an ordered squared length,
///     a strict 1.0e-35f cutoff, square root and component division:
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/nodes/NOD_math_functions.hh#L235 .
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/BLI_math_vector.hh#L424 .
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/BLI_math_vector.hh#L520 .
///     FREE/CORNER Set Mesh Normal stores that Float3 field without another normalization or zero fallback:
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/nodes/geometry/nodes/node_geo_set_mesh_normal.cc#L142
///     .
///     The arithmetic profile includes nearest-even Float32 storage, optional scalar contraction and subnormal
///     flushing, without reassociating the reduction. Mandatory node output stores separate transform, scale and add.
///     Inputs are conditional actual chan_mat bounds in scene row-vector order. The caller must establish their
///     common window, palette identity and the installer's identity-child/common-parent object contract. Modifier
///     object-space factors are not used by this graph. This is neither source-normal evaluation nor a fidelity
///     certificate.
/// </remarks>
internal static class BlendSkinNormalDestinationBounds
{
    internal const int MaximumJoints = 1024;
    private static readonly float NormalizationThreshold = BitConverter.Int32BitsToSingle(0x0554AD2E);

    /// <summary>Encloses original ordered slot transport and its stored normalized result in mesh-local coordinates.</summary>
    /// <param name="normal">The finite original Float32 corner normal, retaining its authored amplitude.</param>
    /// <param name="joints">One through four original ordered palette indices; duplicates and zero-weight slots remain.</param>
    /// <param name="weights">Matching finite Float32 weights in [0,1]; their sum is unrestricted.</param>
    /// <param name="palette">One through 1,024 actual runtime channel matrix enclosures for the same window.</param>
    /// <param name="rawDestination">Receives three raw weighted lanes atomically, retaining any trailing lanes.</param>
    /// <param name="normalizedDestination">
    ///     Receives three normalized-or-zero lanes atomically; must not overlap the raw
    ///     output.
    /// </param>
    /// <param name="token">Cancels bounded validation and constant-storage arithmetic before either output changes.</param>
    /// <exception cref="ArgumentException">The normal, slots or destination spans are malformed.</exception>
    /// <exception cref="NotSupportedException">A palette exceeds the graph limit or an intermediate may be nonfinite.</exception>
    /// <remarks>
    ///     Every slot executes its transform before scaling, including weight zero. Raw slots are never merged, sorted,
    ///     normalized or pruned. A squared-length interval crossing the native cutoff retains both output branches.
    ///     Only fixed three-lane stack storage is used; no allocation or traversal scales with mesh or palette size.
    /// </remarks>
    internal static void Enclose(Vector3 normal, ReadOnlySpan<int> joints, ReadOnlySpan<float> weights,
        BlendArmatureDestinationPalette palette, Span<B> rawDestination, Span<B> normalizedDestination,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(palette);
        token.ThrowIfCancellationRequested();
        if (rawDestination.Length < 3)
        {
            throw new ArgumentException("A raw normal enclosure requires three output lanes.", nameof(rawDestination));
        }

        if (normalizedDestination.Length < 3)
        {
            throw new ArgumentException("A normalized enclosure requires three output lanes.",
                nameof(normalizedDestination));
        }

        if (rawDestination.Overlaps(normalizedDestination))
        {
            throw new ArgumentException("Raw and normalized normal destinations must not overlap.",
                nameof(normalizedDestination));
        }

        if (!float.IsFinite(normal.X) || !float.IsFinite(normal.Y) || !float.IsFinite(normal.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(normal));
        }

        ValidateSlots(joints, weights, palette.Channels.Count, token);

        Span<B> source = stackalloc B[3];
        source[0] = A.Input(B.Exact(normal.X));
        source[1] = A.Input(B.Exact(normal.Y));
        source[2] = A.Input(B.Exact(normal.Z));
        Span<B> raw = stackalloc B[3];
        for (var slot = 0; slot < joints.Length; slot++)
        {
            token.ThrowIfCancellationRequested();
            var lanes = palette.Channels[joints[slot]].Components;
            var weight = A.Input(B.Exact(weights[slot]));
            for (var axis = 0; axis < 3; axis++)
            {
                var transformed = B.Exact(0);
                for (var component = 0; component < 3; component++)
                {
                    transformed = A.Store(A.Input(transformed) +
                                          A.Optional(source[component] * A.Input(lanes[component * 4 + axis])));
                }

                var weighted = A.Store(A.Input(transformed) * weight);
                raw[axis] = slot == 0 ? weighted : A.Store(A.Input(raw[axis]) + A.Input(weighted));
            }
        }

        Span<B> normalized = stackalloc B[3];
        Normalize(raw, normalized, token);
        token.ThrowIfCancellationRequested();
        raw.CopyTo(rawDestination);
        normalized.CopyTo(normalizedDestination);
    }

    /// <summary>Checks every original identity and raw scalar, including slots whose weight is zero.</summary>
    private static void ValidateSlots(ReadOnlySpan<int> joints, ReadOnlySpan<float> weights,
        int jointCount, CancellationToken token)
    {
        if (jointCount is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("Native normal transport requires one through 1,024 palette joints.");
        }

        if (joints.Length is < 1 or > 4 || joints.Length != weights.Length)
        {
            throw new ArgumentException("Original normal transport requires one through four matching ordered slots.",
                nameof(joints));
        }

        for (var slot = 0; slot < joints.Length; slot++)
        {
            token.ThrowIfCancellationRequested();
            if (joints[slot] < 0 || joints[slot] >= jointCount)
            {
                throw new ArgumentOutOfRangeException(nameof(joints),
                    "Every original normal slot must reference a palette joint.");
            }

            if (!float.IsFinite(weights[slot]) || weights[slot] < 0 || weights[slot] > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(weights),
                    "Original normal weights must be finite stored values in [0,1].");
            }
        }
    }

    /// <summary>Encloses the native Float32 dot, strict cutoff, square root and component divisions.</summary>
    private static void Normalize(ReadOnlySpan<B> raw, Span<B> normalized, CancellationToken token)
    {
        var squared = A.Optional(A.Input(raw[0]).Square());
        for (var axis = 1; axis < 3; axis++)
        {
            squared = A.Store(squared + A.Optional(A.Input(raw[axis]).Square()));
        }

        squared = B.FromBounds(Math.Max(0, squared.Low), squared.High);
        normalized.Clear();
        if (squared.High <= NormalizationThreshold)
        {
            return;
        }

        // The comparison consumes a stored Float32, so equality belongs only to the zero branch.
        var active = B.FromBounds(Math.Max(squared.Low, MathF.BitIncrement(NormalizationThreshold)), squared.High);
        var length = A.Store(active.Sqrt());
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var direction = A.Store(A.Input(raw[axis]) / A.Input(length));
            normalized[axis] = squared.Low > NormalizationThreshold ? direction : A.Union(B.Exact(0), direction);
        }
        // The graph also tests LENGTH(raw) > 0. Above the positive cutoff that predicate is necessarily
        // true; below it NORMALIZE already produces zero. FREE/CORNER storage adds no further arithmetic.
    }
}
