// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Projects exact package skin lanes into the groups Blender actually stores, retaining the raw source
///     separately.
/// </summary>
/// <remarks>
///     Matches import_model.py _write_weights: per-joint binary64 sums in source-lane order, ascending joint
///     insertion, zero-sum omission, Float32 conversion and [0,1] RNA clamp. This owner neither normalizes source bytes
///     nor treats their decoded weights as the engine's arithmetic. It borrows immutable buffers and uses fixed stack
///     storage per query. Point-weld correspondence, palette matrices and deformation fidelity remain caller obligations.
/// </remarks>
internal sealed class BlendNativeSkinWeights
{
    /// <summary>Maximum original vertices traversed by one bounded preparation.</summary>
    internal const int MaximumVertices = 1_048_576;

    /// <summary>Both the qualified source profile and its emitted package lane domain have four slots.</summary>
    internal const int Slots = 4;

    /// <summary>Retains exact source/package associations after complete domain and group preflight.</summary>
    private BlendNativeSkinWeights(SceneSkinInfluences source, SceneSkinInfluences emitted, int vertices, int joints)
    {
        Source = source;
        Emitted = emitted;
        VertexCount = vertices;
        JointCount = joints;
    }

    /// <summary>Original ordered byte slots and native policy; zero and repeated lanes remain untouched.</summary>
    internal SceneSkinInfluences Source { get; }

    /// <summary>The exact immutable floating-point lane buffers supplied to the package writer.</summary>
    internal SceneSkinInfluences Emitted { get; }

    /// <summary>The complete original vertex domain, before any separately checked point welding.</summary>
    internal int VertexCount { get; }

    /// <summary>The bound skin's original joint-palette domain.</summary>
    internal int JointCount { get; }

    /// <summary>Validates every original slot and actual emitted group without making a second full influence-buffer copy.</summary>
    /// <param name="source">The qualified raw four-weight source.</param>
    /// <param name="emitted">The exact four-lane package input, independently retained even when it equals the source.</param>
    /// <param name="vertexCount">Original primitive vertices, capped before any traversal.</param>
    /// <param name="jointCount">Original palette size, including joints referenced only by zero source lanes.</param>
    /// <param name="token">Cancels bounded validation before the owner is published.</param>
    /// <param name="chargeWork">Optional persistent accounting, charged before each block and never rolled back.</param>
    /// <returns>A constant-size immutable owner whose queries reproduce destination memberships.</returns>
    /// <exception cref="ArgumentException">Source policy, lane shape, weights or joint identities are invalid.</exception>
    /// <exception cref="NotSupportedException">A merged group cannot be converted to a finite stored Float32 value.</exception>
    internal static BlendNativeSkinWeights Prepare(SceneSkinInfluences source, SceneSkinInfluences emitted,
        int vertexCount, int jointCount, CancellationToken token, Action<int>? chargeWork = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(emitted);
        token.ThrowIfCancellationRequested();
        if (vertexCount is < 0 or > MaximumVertices)
        {
            throw new ArgumentOutOfRangeException(nameof(vertexCount));
        }

        if (jointCount is < 1 or > 65_536)
        {
            throw new ArgumentOutOfRangeException(nameof(jointCount));
        }

        if (source.Granny2FourWeightBytes is not { } bytes || bytes.Count != (long)vertexCount * Slots)
        {
            throw new ArgumentException("Native Blender skin comparison requires every original four-byte row.",
                nameof(source));
        }

        RequireShape(source, vertexCount);
        RequireShape(emitted, vertexCount);
        var result = new BlendNativeSkinWeights(source, emitted, vertexCount, jointCount);
        Span<BlendNativeSkinGroup> scratch = stackalloc BlendNativeSkinGroup[Slots];
        for (var vertex = 0; vertex < vertexCount; vertex++)
        {
            if ((vertex & 255) == 0)
            {
                token.ThrowIfCancellationRequested();
                chargeWork?.Invoke(Math.Min(256, vertexCount - vertex));
                token.ThrowIfCancellationRequested();
            }

            var offset = vertex * Slots;
            for (var lane = 0; lane < Slots; lane++)
            {
                if ((uint)source.JointIndices[offset + lane] >= (uint)jointCount ||
                    (uint)emitted.JointIndices[offset + lane] >= (uint)jointCount)
                {
                    throw new ArgumentException(
                        "Every original and emitted joint slot must address the bound palette.");
                }

                if (!float.IsFinite(emitted.Weights[offset + lane]))
                {
                    throw new ArgumentException("An emitted Blender skin weight is nonfinite.", nameof(emitted));
                }
            }

            result.CopyGroups(vertex, scratch, token);
        }

        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Copies the actual destination groups in insertion order into caller-owned fixed storage.</summary>
    /// <param name="vertex">Original vertex index; source point identity never replaces this index.</param>
    /// <param name="destination">At least four slots; only the returned prefix is populated on success.</param>
    /// <param name="token">Cancels before any destination writes and before the completed prefix is returned.</param>
    /// <returns>Zero through four groups; zero means Blender's no-weight deformation branch.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The vertex or destination extent is invalid.</exception>
    /// <exception cref="NotSupportedException">The exact duplicate sum overflows Float32 before clamping.</exception>
    internal int CopyGroups(int vertex, Span<BlendNativeSkinGroup> destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if ((uint)vertex >= (uint)VertexCount)
        {
            throw new ArgumentOutOfRangeException(nameof(vertex));
        }

        if (destination.Length < Slots)
        {
            throw new ArgumentOutOfRangeException(nameof(destination));
        }

        Span<int> joints = stackalloc int[Slots];
        Span<double> sums = stackalloc double[Slots];
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[Slots];
        var count = 0;
        for (var lane = 0; lane < Slots; lane++)
        {
            var offset = vertex * Slots + lane;
            var joint = Emitted.JointIndices[offset];
            var index = 0;
            while (index < count && joints[index] < joint)
            {
                index++;
            }

            if (index < count && joints[index] == joint)
            {
                sums[index] += Emitted.Weights[offset];
            }
            else
            {
                for (var move = count; move > index; move--)
                {
                    joints[move] = joints[move - 1];
                    sums[move] = sums[move - 1];
                }

                joints[index] = joint;
                sums[index] = Emitted.Weights[offset];
                count++;
            }
        }

        var written = 0;
        for (var index = 0; index < count; index++)
        {
            if (sums[index].Equals(0d))
            {
                continue;
            }

            var value = (float)sums[index];
            if (!float.IsFinite(value))
            {
                throw new NotSupportedException("A merged Blender vertex group cannot be stored as finite Float32.");
            }

            groups[written++] = new BlendNativeSkinGroup(joints[index], Math.Clamp(value, 0f, 1f));
        }

        token.ThrowIfCancellationRequested();
        groups[..written].CopyTo(destination);
        return written;
    }

    /// <summary>Checks the complete borrowed lane domain before any indexed source or destination visit.</summary>
    private static void RequireShape(SceneSkinInfluences influences, int vertices)
    {
        if (influences.InfluencesPerVertex != Slots || influences.JointIndices.Count != (long)vertices * Slots ||
            influences.Weights.Count != (long)vertices * Slots)
        {
            throw new ArgumentException(
                "Native Blender skin lanes must retain the complete original four-slot vertex domain.",
                nameof(influences));
        }
    }
}
