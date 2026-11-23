// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses native direct pose bases from complete stored F-Curve windows or the true unanimated rest seed.</summary>
/// <remarks>
/// Blender 5.1.1 armature.cc BKE_pchan_rot_to_mat3 and BKE_pchan_to_mat4 use the same quaternion
/// normalization, binary64 rotation polynomial and rotation-times-diagonal-scale arithmetic already
/// enclosed by BlendOrdinaryLocalDestinationArithmetic. Direct bones have no object delta transforms;
/// the ordinary path's exact identity deltas add only conservative storage uncertainty here.
/// WXYZ properties are reordered explicitly for that shared XYZW arithmetic. Signed scale is retained.
/// This profile requires quaternion mode, unconnected bones and no constraints or action blending, as
/// enforced by the direct importer. It retains the shared arithmetic profile's rounding and contraction
/// assumptions; it does not derive a certificate from point samples or authorize writer selection.
/// An exact zero quaternion uses the native X-half-turn fallback. A box that includes both zero and
/// nonzero norms, or lacks a complete normal divisor floor, is refused rather than assuming unit lanes.
/// </remarks>
internal static class BlendDirectRigLocalBounds
{
    /// <summary>Returns every original-order local pose basis over one closed original clip window.</summary>
    /// <exception cref="NotSupportedException">A scalar range or complete native quaternion/TRS domain is unqualified.</exception>
    internal static BlendDirectRigLocalWindow Enclose(BlendDirectRigEvaluator evaluator, int sourceClip,
        float startSeconds, float stopSeconds, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        token.ThrowIfCancellationRequested();
        var matrices = Compose(evaluator, sourceClip, startSeconds, stopSeconds, out var alternatives, token);
        return BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, sourceClip, startSeconds, stopSeconds,
            matrices, token).WithAlternatives(alternatives, token);
    }

    /// <summary>Returns the true unanimated pose seed, including rigs with no clips and rest unlike any first key.</summary>
    /// <exception cref="NotSupportedException">The rest seed cannot establish finite native quaternion/TRS arithmetic.</exception>
    internal static BlendDirectRigLocalWindow EncloseRest(BlendDirectRigEvaluator evaluator,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        token.ThrowIfCancellationRequested();
        var matrices = Compose(evaluator, null, 0, 0, out var alternatives, token);
        return BlendDirectRigLocalWindow.FromQualifiedRestMatrices(evaluator, matrices, token).WithAlternatives(alternatives, token);
    }

    private static BlendMatrixEnvelope[] Compose(BlendDirectRigEvaluator evaluator, int? sourceClip,
        float startSeconds, float stopSeconds, out IReadOnlyList<BlendMatrixEnvelope>[] alternatives, CancellationToken token)
    {
        var matrices = new BlendMatrixEnvelope[evaluator.JointCount];
        alternatives = new IReadOnlyList<BlendMatrixEnvelope>[matrices.Length];
        for (var joint = 0; joint < matrices.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var translation = Property(evaluator, sourceClip, joint, "location", startSeconds, stopSeconds, token);
            var rotation = Property(evaluator, sourceClip, joint, "rotation_quaternion", startSeconds, stopSeconds, token);
            var scale = Property(evaluator, sourceClip, joint, "scale", startSeconds, stopSeconds, token);
            B[] xyzw = [rotation[1], rotation[2], rotation[3], rotation[0]];
            if (xyzw.All(value => value.Low == 0 && value.High == 0))
            {
                // Native normalize_qt's zero branch is exactly WXYZ=(0,1,0,0). Its unit norm
                // passes the common arithmetic without suppressing any unknown nonzero branch.
                xyzw[0] = B.Exact(1);
            }
            try
            {
                alternatives[joint] = BlendDirectRigLocalAlternatives.Enclose(translation, xyzw, scale,
                    out matrices[joint], token);
            }
            catch (NotSupportedException error)
            {
                throw new NotSupportedException($"Direct joint {joint} has no qualified native local pose range: {error.Message}", error);
            }
        }
        token.ThrowIfCancellationRequested();
        return matrices;
    }

    /// <summary>Keeps one root's stored quaternion outcomes distinct through the full descendant hierarchy.</summary>
    internal static IEnumerable<BlendDirectRigLocalWindow> PartitionRoot(BlendDirectRigLocalWindow local, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (local.SourceClip is not { } clip || local.Alternatives is null)
        {
            yield break;
        }
        var evaluator = local.Evaluator;
        for (var joint = 0; joint < evaluator.JointCount; joint++)
        {
            if (evaluator.Candidate.ParentJoints[joint] >= 0)
            {
                continue;
            }
            var rotation = Property(evaluator, clip, joint, "rotation_quaternion", local.StartSeconds, local.StopSeconds, token);
            B[] xyzw = [rotation[1], rotation[2], rotation[3], rotation[0]];
            var translation = Property(evaluator, clip, joint, "location", local.StartSeconds, local.StopSeconds, token);
            var scale = Property(evaluator, clip, joint, "scale", local.StartSeconds, local.StopSeconds, token);
            if (BlendDirectRigLocalAlternatives.TryPartitionComponent(translation, xyzw, scale, token) is { } partition)
            {
                var alternatives = local.Alternatives.ToArray();
                var matrices = local.Matrices.ToArray();
                foreach (var basis in partition)
                {
                    matrices[joint] = basis;
                    alternatives[joint] = new[] { basis };
                    yield return BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, clip, local.StartSeconds,
                        local.StopSeconds, matrices, token).WithAlternatives(alternatives, token);
                }
                // Other roots keep their complete intervals in each image. Splitting one root bounds memory.
                yield break;
            }
        }
    }

    private static IReadOnlyList<B> Property(BlendDirectRigEvaluator evaluator, int? sourceClip, int joint,
        string property, float startSeconds, float stopSeconds, CancellationToken token)
    {
        var range = sourceClip is { } clip
            ? evaluator.EncloseProperty(clip, joint, property, startSeconds, stopSeconds, token)
            : evaluator.EncloseRestProperty(joint, property, token);
        if (!range.Range.IsBounded)
        {
            throw new NotSupportedException($"Direct joint {joint} {property} has no qualified native range: {range.Range.Refusal}");
        }
        return range.Range.Components;
    }
}
