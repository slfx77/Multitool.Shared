// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Proves a fixed mesh-node handedness across the emitted hierarchy and every retained clip.</summary>
internal static class ModelGltfReflectionParity
{
    /// <summary>Combines local signs after checking scale curves, including affine and coordinate helper nodes.</summary>
    /// <param name="document">The derived, ordinary GLB document after transform lowering.</param>
    /// <param name="token">Cancels node, edge and animation-key traversal.</param>
    /// <returns>Positive or negative one per node; zero means singular or not proven invariant.</returns>
    /// <exception cref="InvalidDataException">The hierarchy has invalid parents or a cycle.</exception>
    internal static int[] Evaluate(ModelDocument document, CancellationToken token)
    {
        var local = new int[document.Nodes.Count];
        var parents = new int[local.Length];
        Array.Fill(parents, -1);
        for (var index = 0; index < local.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            local[index] = Sign(document.Nodes[index].LocalTransform);
            foreach (var child in document.Nodes[index].Children)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)child >= (uint)local.Length || parents[child] >= 0)
                    throw new InvalidDataException("Reflection lowering requires an acyclic single-parent hierarchy.");
                parents[child] = index;
            }
        }
        foreach (var clip in document.Animations)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in clip.TransformTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Property == SceneTransformProperty.Scale &&
                    !PreservesScale(track, document.Nodes[track.NodeIndex], token)) local[track.NodeIndex] = 0;
            }
            // These source extensions should already be lowered or rejected; never infer their sign from keys.
            foreach (var track in clip.MatrixTracks) { token.ThrowIfCancellationRequested(); local[track.NodeIndex] = 0; }
            foreach (var basis in clip.TransformBases) { token.ThrowIfCancellationRequested(); local[basis.NodeIndex] = 0; }
        }
        var result = new int[local.Length];
        var pending = new Stack<int>();
        for (var index = 0; index < local.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (parents[index] < 0) pending.Push(index);
        }
        var visited = 0;
        while (pending.TryPop(out var index))
        {
            token.ThrowIfCancellationRequested();
            visited++;
            result[index] = local[index] * (parents[index] < 0 ? 1 : result[parents[index]]);
            foreach (var child in document.Nodes[index].Children) { token.ThrowIfCancellationRequested(); pending.Push(child); }
        }
        if (visited != local.Length) throw new InvalidDataException("Reflection lowering cannot traverse a cyclic hierarchy.");
        return result;
    }

    /// <summary>Bounds scale curves by their linear endpoints or cubic Bezier control hull, including rest and every clip.</summary>
    /// <param name="track">One ordinary emitted scale channel.</param>
    /// <param name="node">The unchanged target's rest transform.</param>
    /// <param name="token">Cancels before each key.</param>
    /// <returns>True when all components remain strictly in the same signed half-space as rest.</returns>
    private static bool PreservesScale(SceneTransformTrack track, SceneNode node, CancellationToken token)
    {
        if (track.State == SceneAnimationChannelState.NotDriven) return true;
        if (node.LocalTrs is not { } rest) return false;
        if (track.State == SceneAnimationChannelState.Constant)
            return track.StaticValue is { Count: 3 } value && SameSide(value[0], rest.Scale.X) &&
                SameSide(value[1], rest.Scale.Y) && SameSide(value[2], rest.Scale.Z);
        var cubic = track.Interpolation == SceneInterpolation.CubicSpline;
        if (!cubic && track.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step)) return false;
        if (track.Times.Count == 0) return false;
        var stride = cubic ? 9 : 3;
        for (var key = 0; key < track.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var axis = 0; axis < 3; axis++)
            {
                var expected = axis == 0 ? rest.Scale.X : axis == 1 ? rest.Scale.Y : rest.Scale.Z;
                var value = track.Values[key * stride + (cubic ? 3 : 0) + axis];
                if (!SameSide(value, expected)) return false;
                if (!cubic || key + 1 == track.Times.Count) continue;
                var duration = (double)track.Times[key + 1] - track.Times[key];
                var outgoing = value + duration * track.Values[key * stride + 6 + axis] / 3;
                var incoming = track.Values[(key + 1) * stride + 3 + axis] -
                    duration * track.Values[(key + 1) * stride + axis] / 3;
                if (!SameSide(outgoing, expected) || !SameSide(incoming, expected)) return false;
            }
        }
        return true;
    }

    /// <summary>Requires finite nonzero operands with the same sign; zero never proves a culling orientation.</summary>
    /// <param name="value">A key or Bezier hull value.</param><param name="rest">The corresponding rest scale component.</param>
    /// <returns>Whether both values lie strictly in the same finite signed half-space.</returns>
    private static bool SameSide(double value, double rest) =>
        double.IsFinite(value) && double.IsFinite(rest) && (value > 0 && rest > 0 || value < 0 && rest < 0);

    /// <summary>Computes a scale-resistant linear determinant sign, rejecting cancellation near singularity.</summary>
    /// <param name="matrix">The emitted affine local transform.</param>
    /// <returns>Positive or negative one, or zero when a reliable orientation cannot be established.</returns>
    private static int Sign(Matrix4x4 matrix)
    {
        double a = matrix.M11, b = matrix.M12, c = matrix.M13;
        double d = matrix.M21, e = matrix.M22, f = matrix.M23;
        double g = matrix.M31, h = matrix.M32, i = matrix.M33;
        // Float32 components' triple products fit in Double, including the subnormal range.
        var p0 = a * e * i; var p1 = b * f * g; var p2 = c * d * h;
        var n0 = c * e * g; var n1 = b * d * i; var n2 = a * f * h;
        var determinant = p0 + p1 + p2 - n0 - n1 - n2;
        var uncertainty = 32 * 2.220446049250313e-16 *
            (Math.Abs(p0) + Math.Abs(p1) + Math.Abs(p2) + Math.Abs(n0) + Math.Abs(n1) + Math.Abs(n2));
        return !double.IsFinite(determinant) || Math.Abs(determinant) <= uncertainty ? 0 : Math.Sign(determinant);
    }
}
