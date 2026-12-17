// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers admitted Gamebryo rotations through the shared bounded quaternion exporter.</summary>
internal static class ModelGltfGamebryoRotation
{
    /// <summary>Counts derived keys and records a continuous error bound before allocating output buffers.</summary>
    /// <param name="track">The structurally validated original source track.</param>
    /// <param name="clipIndex">Its source clip index.</param>
    /// <param name="trackIndex">Its source transform-track index.</param>
    /// <param name="budget">The document-wide aggregate derived-key budget.</param>
    /// <param name="limitations">Receives blocking failures without hiding successful sibling diagnostics.</param>
    /// <param name="token">Cancels analysis and remains an operation cancellation rather than a fidelity failure.</param>
    /// <returns>A bounded conversion row or a source-indexed refusal.</returns>
    internal static ModelFidelityRow Plan(SceneTransformTrack track, int clipIndex, int trackIndex,
        ModelGltfSplineBudget budget, List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/transform-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) +
                      "/interpolation";
        try
        {
            var analysis = Analyze(track, token);
            if (!analysis.IsSupported)
            {
                throw new NotSupportedException(analysis.Reason);
            }

            budget.Reserve(analysis.KeyCount);
            return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Approximated,
                "animation.gamebryo-rotation-converted",
                "Normalized Gamebryo rotation becomes adaptive LINEAR spherical keys, or a single STEP hold. " +
                "The continuous 0.1-degree bound includes analytic controls, source Float32 arithmetic and normalization, " +
                "output quaternion precision, shortest-path spherical interpolation and output key-time rounding. " +
                "Authored signs and keys remain unchanged in the source document and exact dump; the original interpolation remains in GLB metadata.",
                new ModelFidelityBounds("normalized Gamebryo rotation", "degrees", 0.1, analysis.MaximumErrorDegrees));
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                              or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                "animation.gamebryo-rotation-unrepresentable", exception.Message);
        }
    }

    /// <summary>Emits only admitted derived keys, retaining the original track's source policy.</summary>
    /// <param name="track">The original clock-free source track.</param>
    /// <param name="token">Cancels analysis or emission before a derived track escapes.</param>
    /// <returns>A fresh LINEAR or single-key STEP track; no source array is modified.</returns>
    internal static SceneTransformTrack Lower(SceneTransformTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (track.Times.Count == 1)
        {
            var value = SingleValue(track, token);
            return new SceneTransformTrack(track.NodeIndex, track.Property, track.Times, value, SceneInterpolation.Step,
                sourcePolicy: track.SourcePolicy);
        }

        var output = ModelGltfQuaternionSpline.Emit(new ModelGltfGamebryoCurve(track), token);
        return new SceneTransformTrack(track.NodeIndex, track.Property, output.Times, output.Values,
            output.Interpolation, sourcePolicy: track.SourcePolicy);
    }

    /// <summary>Uses the shared continuous certificate, with a bounded normalization-only case for one held key.</summary>
    /// <param name="track">The source track, retaining exact times and components.</param>
    /// <param name="token">Cancels before normalization or traversal.</param>
    /// <returns>The derived count and conservative angular bound.</returns>
    private static ModelGltfQuaternionSplineAnalysis Analyze(SceneTransformTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (track.Times.Count != 1)
        {
            return ModelGltfQuaternionSpline.Analyze(new ModelGltfGamebryoCurve(track), token);
        }

        _ = SingleValue(track, token);
        // Both the normalized source and interpretation of the emitted Float32 quaternion are
        // within this allowance of the exact direction; sum them without claiming bit identity.
        return new ModelGltfQuaternionSplineAnalysis(true, 1,
            Math.BitIncrement(2 * SceneGamebryoSegments.NormalizedRoundingErrorRadians), null);
    }

    /// <summary>Normalizes a single held unit key without fabricating neighbors or altering its authored sign.</summary>
    /// <param name="track">
    ///     A single-key source rotation; its time may be signed only under a clock, which the clock stage
    ///     retimes.
    /// </param>
    /// <param name="token">Cancels before allocating the four output components.</param>
    /// <returns>The normalized derived X, Y, Z and W components.</returns>
    /// <exception cref="NotSupportedException">The source requires clock conversion or is not a valid unit hold.</exception>
    private static float[] SingleValue(SceneTransformTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (track.Clock is not null || track.State != SceneAnimationChannelState.Keyed ||
            track.Property != SceneTransformProperty.Rotation ||
            track.Interpolation != SceneInterpolation.GamebryoCounterWarpedNlerp || track.Times.Count != 1 ||
            track.Values.Count != 4 ||
            !float.IsFinite(track.Times[0]))
        {
            throw new NotSupportedException("A held Gamebryo rotation requires one clock-free finite source key.");
        }

        double squared = 0;
        foreach (var value in track.Values)
        {
            squared += (double)value * value;
        }

        if (!double.IsFinite(squared) || Math.Abs(squared - 1) > 0.0001)
        {
            throw new NotSupportedException("A held Gamebryo rotation requires a finite unit source key.");
        }

        var length = Math.Sqrt(squared);
        return
        [
            (float)(track.Values[0] / length), (float)(track.Values[1] / length),
            (float)(track.Values[2] / length), (float)(track.Values[3] / length)
        ];
    }
}
