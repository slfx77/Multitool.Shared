// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>States a GLB hierarchy node bound that is not finite or exceeds its allowance, without claiming it.</summary>
/// <remarks>
///     A bound is an upper limit computed for the arithmetic, not a measurement of the file, so a bound above its
///     allowance refuses nothing. The row keeps its feature identity, so the feature census holds, and becomes
///     Metadata with no bounds and an "-unproved" reason: no bound within an allowance exists to be Approximated, and
///     nothing is measured to be wrong to call it Degraded. Its text names the computed value and the saved-file rows
///     that measure the file: <see cref="ModelGlbSavedRestFidelity" /> at rest, the saved-pose rows in each clip.
/// </remarks>
internal static class ModelGltfHierarchyStatement
{
    /// <summary>The sentence naming the saved-file position rows.</summary>
    internal const string PositionRows =
        "The saved file's vertex positions are measured instead, against 0.5 mm times the export scale: at rest in " +
        "the document row " + ModelGlbSavedRestFidelity.PositionFeatureId + " and in each sampled clip in " +
        ModelGlbSavedPoseFidelity.FeatureId + ".";

    /// <summary>The sentence naming the saved-file normal rows.</summary>
    internal const string DirectionRows =
        "The saved file's vertex normals are measured instead, against 0.1 degree: at rest in the document row " +
        ModelGlbSavedRestFidelity.NormalFeatureId + " and in each sampled clip in " +
        ModelGlbSavedNormalFidelity.FeatureId + ".";

    /// <summary>Creates the statement row of one node's bound.</summary>
    /// <param name="target">The node.</param>
    /// <param name="feature">The unchanged feature identity.</param>
    /// <param name="reason">The "-unproved" reason code.</param>
    /// <param name="bound">What the bound measures, for the text.</param>
    /// <param name="value">The computed bound, possibly not finite.</param>
    /// <param name="allowance">The allowance it misses, worded for the text.</param>
    /// <param name="restUnproved">Whether the rest phase already exceeded an allowance for this node.</param>
    /// <param name="measured">The sentence naming the saved-file rows that measure the file.</param>
    /// <returns>A Metadata row with no bounds.</returns>
    internal static ModelFidelityRow Create(SceneElementRef target, string feature, string reason, string bound,
        double value, string allowance, bool restUnproved, string measured)
    {
        var phase = restUnproved
            ? "The rest phase already exceeds an allowance for this node, so the clip admission checks leave it out and its clip maxima are stated as computed."
            : "The rest phase is within its allowances for this node.";
        return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Metadata, reason,
            string.Create(CultureInfo.InvariantCulture,
                $"Not proved: the complete {bound} computed for this node over rest and the covered clips is {value:R}, not within {allowance}. A bound is not a measurement of the file, so the file is not refused, and no bound is claimed here; none is implied. {phase} {measured}"));
    }
}
