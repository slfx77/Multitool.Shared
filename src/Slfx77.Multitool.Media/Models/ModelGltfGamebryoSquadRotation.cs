// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Lowers Gamebryo Squad rotations through the nested FastNormalize certificate, mirroring the counter-warped
///     nlerp lowering.
/// </summary>
/// <remarks>
///     The certificate itself is Core's <see cref="SceneGamebryoSquadCertificate" />, shared with the Blender writer. Both
///     normalization policies convert: the PC Float32 policy against the Blow FastNormalize sampler, the Xbox 360 estimate
///     policy
///     against the unit-normalization center with the certificate's hardware-estimate term added to every leaf.
/// </remarks>
internal static class ModelGltfGamebryoSquadRotation
{
    /// <summary>Counts derived keys and records a continuous error bound before allocating output buffers.</summary>
    /// <param name="track">The structurally validated clock-free source track.</param>
    /// <param name="clipIndex">Its source clip index.</param>
    /// <param name="trackIndex">Its source transform-track index.</param>
    /// <param name="budget">The document-wide aggregate derived-key budget.</param>
    /// <param name="limitations">Receives blocking failures without hiding successful sibling diagnostics.</param>
    /// <param name="token">Cancels analysis and remains an operation cancellation rather than a fidelity failure.</param>
    /// <returns>A bounded conversion row for either normalization policy, or a source-indexed unrepresentable refusal.</returns>
    internal static ModelFidelityRow Plan(SceneTransformTrack track, int clipIndex, int trackIndex,
        ModelGltfSplineBudget budget, List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/transform-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) +
                      "/interpolation";
        try
        {
            var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
            if (!analysis.IsSupported)
            {
                throw new NotSupportedException(analysis.Reason);
            }

            budget.Reserve(analysis.KeyCount);
            return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Approximated,
                "animation.gamebryo-squad-converted",
                Description(track, analysis),
                new ModelFidelityBounds("Gamebryo Squad rotation", "degrees", 0.1, analysis.MaximumErrorDegrees));
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                              or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                "animation.gamebryo-squad-unrepresentable", exception.Message);
        }
    }

    /// <summary>
    ///     States what the converted row covers, naming the normalization policy and, for the Xbox 360 estimate policy,
    ///     the sampled center, the hardware-estimate term and its premises.
    /// </summary>
    /// <param name="track">The admitted source track.</param>
    /// <param name="analysis">Its certificate analysis.</param>
    /// <returns>The row description.</returns>
    private static string Description(SceneTransformTrack track, SceneGamebryoSquadAnalysis analysis)
    {
        const string retained =
            " Authored inner points, keys and signs remain unchanged in the source document and exact dump; the original " +
            "interpolation and normalization policy remain in GLB metadata.";
        if (track.GamebryoSquadPolicy != SceneGamebryoSquadPolicy.Xbox360Estimate)
        {
            return
                "Gamebryo Squad rotation becomes adaptive LINEAR spherical keys, or a single STEP hold, every key the normalized " +
                "PC Float32 sampler output at an exact Float32 source time. The continuous 0.1-degree bound covers the nested " +
                "FastNormalize curve and its Float32 rounding through interval Taylor arithmetic, the preceding-segment internal key, " +
                "unequal key magnitudes, output quaternion precision and shortest-path spherical interpolation." +
                retained;
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"Gamebryo Squad rotation under the Xbox 360 estimate policy becomes adaptive LINEAR spherical keys, or a single STEP hold, every key the normalized output of the sampled unit-normalization center (the RE-24 Float32 operations with each VMX128 reciprocal-square-root estimate replaced by an exactly rounded 1/sqrt) at an exact Float32 source time. The continuous 0.1-degree bound covers the nested normalization curve and its Float32 rounding through interval Taylor arithmetic, the preceding-segment internal key, unequal key magnitudes, output quaternion precision and shortest-path spherical interpolation, and adds to every accepted leaf the hardware-estimate term, the reach of the estimate's error from the center through the outer blend (largest {analysis.MaximumEstimateDegrees:G3} degrees). {SceneGamebryoSquadCertificate.Xbox360EstimatePremise}{retained}");
    }

    /// <summary>Emits only certified derived keys, retaining the original track's source policy.</summary>
    /// <param name="track">The original clock-free source track.</param>
    /// <param name="token">Cancels admission or emission before a derived track escapes.</param>
    /// <returns>A fresh LINEAR or single-key STEP track; no source array is modified.</returns>
    /// <exception cref="NotSupportedException">The track is not certifiable.</exception>
    internal static SceneTransformTrack Lower(SceneTransformTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var output = SceneGamebryoSquadCertificate.Emit(track, token);
        return new SceneTransformTrack(track.NodeIndex, track.Property, output.Times, output.Values,
            output.Interpolation, sourcePolicy: track.SourcePolicy);
    }
}
