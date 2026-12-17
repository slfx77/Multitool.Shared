// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Qualifies source point identities before animated skin vertices become native welded vertices.</summary>
internal static class BlendAnimationPointWelding
{
    /// <summary>Bounds sorting scratch to 128 MiB plus one 256-entry integer histogram.</summary>
    internal const int MaximumVertices = 16 * 1024 * 1024;

    /// <summary>Requires position, morph-position and complete ordered influence correspondence at each shared point.</summary>
    /// <param name="primitive">A structurally validated primitive with explicit skin influences.</param>
    /// <param name="influences">
    ///     The lanes compared at each shared point: the lanes the package writes
    ///     (<see cref="BlendSkinLaneLowering" />), or the source lanes of a primitive the admission refuses.
    /// </param>
    /// <param name="token">Cancels sorting and group traversal without publishing a partial qualification.</param>
    /// <remarks>
    ///     Distinct point identities are never merged by position. Sparse and unused source point IDs do not
    ///     determine allocation size. Normal, UV, color and tangent seams remain per corner; source arrays are unchanged.
    ///     The only welded copies whose written lanes differ from their source lanes are the ones the lowering chose and
    ///     measured; every other disagreement refuses exactly as before.
    /// </remarks>
    /// <exception cref="NotSupportedException">
    ///     Scratch exceeds its bound or one source point would acquire competing
    ///     deformation.
    /// </exception>
    /// <exception cref="OperationCanceledException">Qualification was canceled.</exception>
    internal static void Validate(ScenePrimitive primitive, SceneSkinInfluences influences, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(influences);
        token.ThrowIfCancellationRequested();
        if (primitive.PointIndices is not { } points)
        {
            return;
        }

        var count = primitive.Vertices.Count;
        if (count > MaximumVertices)
        {
            throw new NotSupportedException("Animated Blender point correspondence exceeds its bounded vertex domain.");
        }

        var ordered = Order(points.Values, token);
        var representative = -1;
        var point = -1;
        foreach (var vertex in ordered)
        {
            token.ThrowIfCancellationRequested();
            if (points.Values[vertex] != point)
            {
                point = points.Values[vertex];
                representative = vertex;
                continue;
            }

            if (primitive.Vertices[vertex].Position != primitive.Vertices[representative].Position)
            {
                throw Conflict(point, representative, vertex, "positions");
            }

            foreach (var morph in primitive.MorphTargets)
            {
                token.ThrowIfCancellationRequested();
                var positions = morph.AbsolutePositions ?? morph.PositionDeltas;
                if (positions[vertex] != positions[representative])
                {
                    throw Conflict(point, representative, vertex, "morph positions");
                }
            }

            var lanes = influences.InfluencesPerVertex;
            var offset = vertex * lanes;
            var first = representative * lanes;
            for (var lane = 0; lane < lanes; lane++)
            {
                if ((lane & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                if (influences.JointIndices[offset + lane] != influences.JointIndices[first + lane] ||
                    influences.Weights[offset + lane] != influences.Weights[first + lane])
                {
                    throw Conflict(point, representative, vertex, "ordered skin influences");
                }
            }
        }
    }

    /// <summary>Sorts vertex ordinals by nonnegative source point ID using four cancellable stable byte passes.</summary>
    /// <param name="points">One validated source point ID per vertex.</param>
    /// <param name="token">Cancels bounded work batches inside every pass.</param>
    /// <returns>Vertex indices ordered by point ID then original vertex order, using O(V) time and 8V+1024 scratch bytes.</returns>
    private static int[] Order(IReadOnlyList<int> points, CancellationToken token)
    {
        var current = new int[points.Count];
        var next = new int[points.Count];
        for (var vertex = 0; vertex < current.Length; vertex++)
        {
            if ((vertex & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            current[vertex] = vertex;
        }

        Span<int> counts = stackalloc int[256];
        for (var shift = 0; shift < 32; shift += 8)
        {
            counts.Clear();
            for (var index = 0; index < current.Length; index++)
            {
                if ((index & 4095) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                counts[(points[current[index]] >> shift) & 255]++;
            }

            var offset = 0;
            for (var bucket = 0; bucket < counts.Length; bucket++)
            {
                var size = counts[bucket];
                counts[bucket] = offset;
                offset += size;
            }

            for (var index = 0; index < current.Length; index++)
            {
                if ((index & 4095) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var vertex = current[index];
                next[counts[(points[vertex] >> shift) & 255]++] = vertex;
            }

            (current, next) = (next, current);
        }

        return current;
    }

    /// <summary>Reports incompatible point correspondence without averaging or silently splitting source point identities.</summary>
    /// <param name="point">The unchanged source point identity.</param>
    /// <param name="first">The first primitive vertex mapped to that point.</param>
    /// <param name="vertex">The conflicting primitive vertex.</param>
    /// <param name="data">The incompatible deformation channel.</param>
    /// <returns>A refusal identifying the source correspondence that cannot be welded.</returns>
    private static NotSupportedException Conflict(int point, int first, int vertex, string data)
    {
        return new NotSupportedException(FormattableString.Invariant(
            $"Animated Blender point {point}: vertices {first} and {vertex} must agree on {data}; source deformation is not averaged."));
    }
}
