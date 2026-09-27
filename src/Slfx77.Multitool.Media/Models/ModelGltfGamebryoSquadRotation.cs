// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers Gamebryo Squad rotations through the nested FastNormalize certificate, mirroring the counter-warped nlerp lowering.</summary>
/// <remarks>The certificate itself is Core's <see cref="SceneGamebryoSquadCertificate"/>, shared with the Blender writer.</remarks>
internal static class ModelGltfGamebryoSquadRotation
{
    /// <summary>Counts derived keys and records a continuous error bound before allocating output buffers.</summary>
    /// <param name="track">The structurally validated clock-free source track.</param>
    /// <param name="clipIndex">Its source clip index.</param>
    /// <param name="trackIndex">Its source transform-track index.</param>
    /// <param name="budget">The document-wide aggregate derived-key budget.</param>
    /// <param name="limitations">Receives blocking failures without hiding successful sibling diagnostics.</param>
    /// <param name="token">Cancels analysis and remains an operation cancellation rather than a fidelity failure.</param>
    /// <returns>A bounded conversion row, the explicit Xbox 360 policy refusal, or a source-indexed unrepresentable refusal.</returns>
    internal static ModelFidelityRow Plan(SceneTransformTrack track, int clipIndex, int trackIndex,
        ModelGltfSplineBudget budget, List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/transform-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) + "/interpolation";
        if (track.GamebryoSquadPolicy != SceneGamebryoSquadPolicy.PcFloat32)
        {
            const string reason = "Gamebryo Squad with the Xbox 360 estimate policy has no implemented hardware estimate sampler; " +
                "no PC FastNormalize or exact-normalization substitute is used, and a mixed clip is not published partially.";
            limitations.Add(reason);
            return new(target, feature, ModelFidelityOutcome.Degraded, "animation.gamebryo-squad-unsupported", reason);
        }
        try
        {
            var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
            if (!analysis.IsSupported) throw new NotSupportedException(analysis.Reason);
            budget.Reserve(analysis.KeyCount);
            return new(target, feature, ModelFidelityOutcome.Approximated, "animation.gamebryo-squad-converted",
                "Gamebryo Squad rotation becomes adaptive LINEAR spherical keys, or a single STEP hold, every key the normalized " +
                "PC Float32 sampler output at an exact Float32 source time. The continuous 0.1-degree bound covers the nested " +
                "FastNormalize curve and its Float32 rounding through interval Taylor arithmetic, the preceding-segment internal key, " +
                "unequal key magnitudes, output quaternion precision and shortest-path spherical interpolation. Authored inner points, " +
                "keys and signs remain unchanged in the source document and exact dump; the original interpolation and normalization " +
                "policy remain in GLB metadata.",
                new("Gamebryo Squad rotation", "degrees", 0.1, analysis.MaximumErrorDegrees));
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new(target, feature, ModelFidelityOutcome.Degraded, "animation.gamebryo-squad-unrepresentable", exception.Message);
        }
    }

    /// <summary>Emits only certified derived keys, retaining the original track's source policy.</summary>
    /// <param name="track">The original clock-free source track.</param>
    /// <param name="token">Cancels admission or emission before a derived track escapes.</param>
    /// <returns>A fresh LINEAR or single-key STEP track; no source array is modified.</returns>
    /// <exception cref="NotSupportedException">The track is not certifiable or declares the Xbox 360 policy.</exception>
    internal static SceneTransformTrack Lower(SceneTransformTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var output = SceneGamebryoSquadCertificate.Emit(track, token);
        return new(track.NodeIndex, track.Property, output.Times, output.Values, output.Interpolation, sourcePolicy: track.SourcePolicy);
    }
}
