// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers node-visibility property tracks to KHR_node_visibility animated through KHR_animation_pointer.</summary>
/// <remarks>
///     Each animated node carries a <c>KHR_node_visibility</c> extension object at its rest value (visible, which
///     the schema default already states) and one pointer channel on
///     <c>/nodes/{i}/extensions/KHR_node_visibility/visible</c>.
///     The Khronos KHR_animation_pointer specification requires a <c>bool</c> target's output accessor to use unsigned
///     bytes
///     (0 false, any other value true) and its sampler to use STEP; the pinned SharpGLTF
///     <c>Animation.CreateVisibilityChannel</c> writes exactly that, a SCALAR UNSIGNED_BYTE accessor of 0 and 1. The
///     node's
///     visibility hides it and every descendant, which is the inherited visibility the source evaluator's consumers apply
///     to its local result. The extension is declared used but not required; a viewer without it loses both authored
///     hidden
///     rest and animated hiding. Source-node rest values are retained by static hierarchy emission.
/// </remarks>
internal static class ModelGltfVisibilityChannels
{
    /// <summary>The extension name written on animated nodes.</summary>
    internal const string ExtensionName = "KHR_node_visibility";

    /// <summary>Plans every visibility track of one clip, charging its keys to the shared expansion budget.</summary>
    /// <param name="clip">The original clip.</param>
    /// <param name="clipIndex">The original clip ordinal.</param>
    /// <param name="budget">The document-wide derived-key and numeric budget.</param>
    /// <param name="limitations">Receives the reason of any refused track.</param>
    /// <param name="token">Cancels curve conversion and clock retiming.</param>
    /// <returns>A pointer row and a viewer-support row for each admitted track, or one refusal row.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(SceneAnimation clip, int clipIndex, ModelGltfSplineBudget budget,
        List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Target.Kind != ScenePropertyKind.NodeVisibility)
            {
                continue;
            }

            var node = track.Target.Index.ToString(CultureInfo.InvariantCulture);
            var feature = "animation/property-targets/" + node + "/" + nameof(ScenePropertyKind.NodeVisibility) + "/" +
                          track.Target.LayerIndex.ToString(CultureInfo.InvariantCulture);
            var keys = 0;
            string? failure = null;
            try
            {
                var curve = Build(clip, track, token);
                budget.Reserve(curve.Times.Count);
                budget.ReserveMorphBytes(WorkingBytes(curve));
                keys = curve.Times.Count;
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                                  or InvalidDataException)
            {
                failure = exception.Message;
            }

            if (failure is not null)
            {
                limitations.Add(failure);
                yield return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                    "animation.property-unsupported", failure);
                continue;
            }

            yield return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Converted,
                "animation.node-visibility-pointer",
                "Node " + node + " carries KHR_node_visibility at its authored rest value and a " +
                "KHR_animation_pointer channel on /nodes/" + node + "/extensions/KHR_node_visibility/visible with " +
                keys.ToString(CultureInfo.InvariantCulture) + " STEP keys stored as unsigned bytes 0 and 1. " +
                "Source transitions are exact, including those retimed by clip and track clocks; hiding a node also hides its " +
                "descendants. The source declaration remains metadata.");
            yield return new ModelFidelityRow(target, feature + "/viewer-support", ModelFidelityOutcome.Converted,
                "animation.node-visibility-viewer-support",
                "KHR_node_visibility is listed in extensionsUsed but not extensionsRequired. A viewer without " +
                "KHR_node_visibility shows the node and its descendants always visible, including hidden rest states; the file still " +
                "requires KHR_animation_pointer, like every property channel this writer emits, so a viewer without pointer " +
                "support refuses the file.");
        }
    }

    /// <summary>Emits the same admitted keys as planning, preserving original clip and node identities.</summary>
    /// <param name="plan">The admitted source-bound GLB plan.</param>
    /// <param name="token">Cancels between clips, tracks and keys.</param>
    /// <returns>Every visibility channel, never a partial set.</returns>
    internal static IReadOnlyList<ModelGltfVisibilityChannel> Lower(ModelGlbPlan plan, CancellationToken token)
    {
        var result = new List<ModelGltfVisibilityChannel>();
        var budget = new ModelGltfSplineBudget();
        for (var index = 0; index < plan.Document.Animations.Count; index++)
        {
            var clip = plan.Document.Animations[index];
            foreach (var track in clip.PropertyTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Target.Kind != ScenePropertyKind.NodeVisibility)
                {
                    continue;
                }

                var curve = Build(clip, track, token);
                budget.Reserve(curve.Times.Count);
                budget.ReserveMorphBytes(WorkingBytes(curve));
                result.Add(new ModelGltfVisibilityChannel(index, track.Target.Index, curve));
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Converts one visibility curve through the shared property lowering and clock retiming.</summary>
    /// <param name="clip">The original clip supplying the outer clock and optional authored duration.</param>
    /// <param name="track">The node-visibility track.</param>
    /// <param name="token">Cancels conversion and retiming.</param>
    /// <returns>Nonnegative, strictly increasing STEP keys whose values are exactly zero or one.</returns>
    /// <exception cref="NotSupportedException">The lowered curve is not binary STEP data or exceeds its key limit.</exception>
    private static ModelGltfNumericCurve Build(SceneAnimation clip, ScenePropertyTrack track, CancellationToken token)
    {
        var curve = ModelGltfPropertyCurves.Lower(track.Curve, clip.DurationSeconds, token);
        if (track.Curve.State == SceneAnimationChannelState.Keyed &&
            (clip.Clock is not null || track.Clock is not null))
        {
            curve = ModelGltfClockLowering.RetimeProperty(curve, clip, track,
                ModelGltfClockLowering.Window(clip, token), token);
        }

        if (curve.Width != 1 || curve.Interpolation != SceneInterpolation.Step || curve.Times.Count == 0 ||
            curve.Values.Count != curve.Times.Count)
        {
            throw new NotSupportedException("Node visibility requires binary STEP keys.");
        }

        if (curve.Times.Count > ModelGltfPropertyCurves.MaximumKeys)
        {
            throw new NotSupportedException("A node-visibility curve exceeds the 65,536-key preparation limit.");
        }

        for (var key = 0; key < curve.Times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var time = curve.Times[key];
            if (!float.IsFinite(time) || time < 0 || (key > 0 && time <= curve.Times[key - 1]))
            {
                throw new NotSupportedException(
                    "Node-visibility key times must be finite, nonnegative and strictly increasing.");
            }

            if (curve.Values[key] is not (0 or 1))
            {
                throw new NotSupportedException("Node-visibility keys must remain exactly zero or one.");
            }
        }

        return curve;
    }

    /// <summary>Charges the Float32 times, the output bytes and the key dictionary conservatively.</summary>
    private static long WorkingBytes(ModelGltfNumericCurve curve)
    {
        return checked(16L * curve.Times.Count);
    }
}
