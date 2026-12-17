// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Builds the row of a clip whose Granny 2 tracks have no exact TRS form and are refined by sampled error.
/// </summary>
/// <remarks>
///     The row is Approximated when every probe of the last measurement is within the allowance, and Degraded when
///     a bound stopped the refinement first; either way its observed error is the largest sampled deviation. It names
///     how many tracks the clip has of this kind and why each one has no exact form. It states a sampled measure, not
///     a bound between probes; the saved-pose row states the measured vertex distance of the saved file.
/// </remarks>
internal static class ModelGltfGranny2SampledRow
{
    /// <summary>The feature identity of the row on each clip that has such tracks.</summary>
    internal const string FeatureId = "animation/granny2-sampled-tracks";

    /// <summary>The reason code when every probe is within the allowance.</summary>
    internal const string RefinedReason = "animation.granny2-sampled-refined";

    /// <summary>The reason code when a bound stopped the refinement with a probe beyond the allowance.</summary>
    internal const string BudgetReason = "animation.granny2-refinement-budget";

    private const int MaximumNamedTracks = 8;
    private const int MaximumQuotedLength = 512;

    private const string Domain =
        "largest sampled deviation of the written helper keys from the native local matrix, with rest reach";

    private const string Closing =
        " The saved-pose row states the measured vertex distance of the saved file.";

    /// <summary>Builds the clip's row from its last measurement.</summary>
    /// <param name="clipIndex">The original clip ordinal.</param>
    /// <param name="samples">The native samples of each track, which own the track and the clip.</param>
    /// <param name="reasons">Why each track has no exact form.</param>
    /// <param name="reach">Each node's rest reach, or null when one source unit is used.</param>
    /// <param name="allowance">The largest accepted sampled deviation, in source units.</param>
    /// <param name="measured">The last measurement.</param>
    /// <param name="passes">The number of refinement passes that ran.</param>
    /// <param name="instants">The clip's distinct key instants after the last pass.</param>
    /// <param name="stop">What stopped the refinement early, or null.</param>
    /// <returns>The Approximated or Degraded row.</returns>
    internal static ModelFidelityRow Create(int clipIndex, IReadOnlyList<SceneGranny2AnimationSamples> samples,
        IReadOnlyList<string> reasons, IReadOnlyList<double?> reach, double allowance,
        ModelGltfGranny2SampledMeasurement measured, int passes, int instants, string? stop)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(reasons);
        ArgumentNullException.ThrowIfNull(reach);
        ArgumentNullException.ThrowIfNull(measured);
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var method = string.Format(CultureInfo.InvariantCulture,
            "{0} Each interval between adjacent native sample times was probed at a quarter, a half and three " +
            "quarters of its length. The deviation is the Frobenius norm of the difference between the written and " +
            "the native 3x3 local matrix times the node's rest reach, plus the length of the translation " +
            "difference, in source units. The allowance, {1:R} source units, is the saved-pose limit in source " +
            "units over twice the largest number of such tracks on one root-to-leaf path. After {2} refinement " +
            "pass(es), with {3} distinct key instants in the clip, ", Names(samples, reasons, reach), allowance,
            passes, instants);
        if (!double.IsFinite(measured.Worst))
        {
            var cause = stop is null ? "." : ", and " + stop + ".";
            return new ModelFidelityRow(target, FeatureId, ModelFidelityOutcome.Degraded, BudgetReason,
                method + "a probe of the written keys or of the native matrix is not finite" + cause + Closing);
        }

        var worst = string.Format(CultureInfo.InvariantCulture,
            "the largest sampled deviation is {0:R} source units, on {1} at t = {2:R} s", measured.Worst,
            Ordinal(measured.Track), measured.Seconds);
        var bounds = new ModelFidelityBounds(Domain, "source units", allowance, measured.Worst);
        if (measured.IsWithin)
        {
            return new ModelFidelityRow(target, FeatureId, ModelFidelityOutcome.Approximated, RefinedReason,
                method + worst + ", within the allowance at every probe. The deviation is measured at the probes and " +
                "not bounded between them." + Closing, bounds);
        }

        return new ModelFidelityRow(target, FeatureId, ModelFidelityOutcome.Degraded, BudgetReason,
            method + "the refinement stopped before every probe was within the allowance, because " +
            (stop ?? "no pass remained") + "; " + worst + ". The keys are written as they are." + Closing, bounds);
    }

    /// <summary>Names the instant bound as the cause that stopped the refinement.</summary>
    /// <param name="maximumInstants">The clip's instant bound.</param>
    /// <returns>A clause for the row.</returns>
    internal static string InstantBound(int maximumInstants)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"the clip reached its bound of {maximumInstants} distinct key instants");
    }

    /// <summary>Bounds a quoted message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The message, cut to a fixed length.</returns>
    internal static string Quote(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return message.Length <= MaximumQuotedLength ? message : message[..MaximumQuotedLength] + "...";
    }

    /// <summary>Names the clip's such tracks, at most a fixed number of them, with node, reach and reason.</summary>
    private static string Names(IReadOnlyList<SceneGranny2AnimationSamples> samples, IReadOnlyList<string> reasons,
        IReadOnlyList<double?> reach)
    {
        var text = new StringBuilder(string.Format(CultureInfo.InvariantCulture,
            "{0} Granny 2 matrix track(s) of this clip have no exact TRS form, so their helper channels are LINEAR " +
            "factor keys refined by sampled error.", samples.Count));
        var clip = samples[0].Clip;
        var named = Math.Min(samples.Count, MaximumNamedTracks);
        for (var index = 0; index < named; index++)
        {
            var track = samples[index].Track;
            var ordinal = -1;
            for (var candidate = 0; candidate < clip.MatrixTracks.Count; candidate++)
            {
                if (ReferenceEquals(clip.MatrixTracks[candidate], track))
                {
                    ordinal = candidate;
                    break;
                }
            }

            text.Append(CultureInfo.InvariantCulture,
                $" {Ordinal(index)}: matrix track {ordinal} (node {track.NodeIndex}, ");
            text.Append(reach[index] is { } value
                ? string.Create(CultureInfo.InvariantCulture, $"rest reach {value:R} source units")
                : "no drawn vertex is posed at rest, so a reach of one source unit is used");
            var reason = Quote(reasons[index]);
            text.Append("): ").Append(reason);
            if (!reason.EndsWith('.'))
            {
                text.Append('.');
            }
        }

        if (samples.Count > named)
        {
            text.Append(CultureInfo.InvariantCulture, $" {samples.Count - named} more tracks are not named.");
        }

        return text.ToString();
    }

    /// <summary>Names a position in the list of such tracks, counting from one.</summary>
    private static string Ordinal(int index)
    {
        return string.Create(CultureInfo.InvariantCulture, $"#{index + 1}");
    }
}
