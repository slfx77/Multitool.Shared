// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Resolves the pending rows of a direct editable-action plan before its saved file is sampled.</summary>
/// <remarks>
///     No proof runs before the file is written. Geometry and node world rows take their pre-sampling form
///     (<see cref="BlendSavedPoseRows" />); after the save, <see cref="BlendSavedPoseMeasurement" /> replaces each clip
///     position row and each sampled world row with the measurement. Every other row is final here.
/// </remarks>
internal static class BlendDirectRigFidelity
{
    /// <summary>Resolves every pending row of the plan for its direct preparation.</summary>
    /// <param name="plan">The exact plan the preparation was built for.</param>
    /// <param name="preparation">The direct construction.</param>
    /// <param name="token">Cancels row traversal.</param>
    /// <returns>The plan's identities in plan order with no pending row.</returns>
    /// <exception cref="InvalidOperationException">A pending row is not a native preparation row.</exception>
    internal static ModelFidelityReport Resolve(BlendWritePlan plan, BlendDirectRigPreparation preparation,
        CancellationToken token)
    {
        preparation.Require(plan, token);
        var joints = plan.Document.Skins.SelectMany(static skin => skin.JointNodeIndices).ToHashSet();
        var placing = BlendSavedPoseRows.PlacingNodes(plan.Document, token);
        var clips = plan.Document.Animations.Count != 0;
        var rows = new ModelFidelityRow[plan.Fidelity.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = plan.Fidelity.Rows[index];
            rows[index] = row.IsPending ? Complete(row, joints, placing, clips, plan.Options.Scale) : row;
        }

        var report = new ModelFidelityReport(rows, token);
        BlendBindProjectionReceipt.RequireResolvedIdentities(plan.Fidelity, report, token);
        return report;
    }

    /// <summary>Requires a package report to equal this preparation's own pre-sampling report.</summary>
    /// <param name="preparation">The direct construction.</param>
    /// <param name="report">The report a package carries.</param>
    /// <param name="token">Cancels the comparison.</param>
    /// <exception cref="ArgumentException">The report differs from the preparation's.</exception>
    internal static void Require(BlendDirectRigPreparation preparation, ModelFidelityReport report,
        CancellationToken token)
    {
        var expected = preparation.ResolveFidelity(token);
        if (report.Rows.Count != expected.Rows.Count || !report.Rows.SequenceEqual(expected.Rows))
        {
            throw new ArgumentException(
                "Direct package fidelity must retain the preparation's own rows pending the saved-file sample.",
                nameof(report));
        }
    }

    private static ModelFidelityRow Complete(ModelFidelityRow row, HashSet<int> joints, bool[] placing, bool clips,
        double scale)
    {
        if (row.ReasonCode != BlendNativeFidelity.PendingReason)
        {
            throw new InvalidOperationException("Direct preparation cannot resolve an unrelated pending feature.");
        }

        if (row.Target.Kind == SceneElementKind.Node && row.Target.Index is { } node)
        {
            if (row.FeatureId == BlendSavedPoseRows.WorldFeature)
            {
                return BlendSavedPoseRows.World(row, BlendExportRoute.DirectActions,
                    clips && (uint)node < (uint)placing.Length && placing[node]);
            }

            if (row.FeatureId == "transform")
            {
                return Row(row, ModelFidelityOutcome.Converted, "direct-native-transform",
                    joints.Contains(node)
                        ? "The original joint is represented by an editable pose bone with a measured stored rest " +
                          "basis and location, quaternion and scale channels. The edit-bone axes may differ from " +
                          "the original frame; raw source declarations remain retained. The saved file's sampled " +
                          "vertex positions are reported on the clip and world rows."
                        : "The original helper or mesh carrier retains its full effective local matrix in an " +
                          "inspectable empty under its original helper parent. Raw source declarations and links to " +
                          "the actual mesh and rig remain retained; helpers do not transform the skin twice.");
            }
        }

        if (row.Target.Kind == SceneElementKind.Skin && row.FeatureId == "bind")
        {
            return Row(row, ModelFidelityOutcome.Converted, "direct-bind-measured",
                "Every direct edit-bone rest, local parenting operand and output root was measured and is checked " +
                "during final import. Original inverse binds remain retained without static projection; the saved " +
                "file's sampled clip positions measure the resulting deformation.");
        }

        if (row.Target.Kind == SceneElementKind.Primitive && row.FeatureId is "skin/weightSum" or "skin/vertexGroups")
        {
            return Row(row, ModelFidelityOutcome.Converted, "direct-geometry-raw-weights",
                "Original ordered skin slots become accumulated native vertex groups with modifier normalization and " +
                "original-slot normal transport. Original weight declarations remain retained; the saved file's " +
                "sampled clip positions include the effect of the emitted groups.");
        }

        if (row.Target.Kind == SceneElementKind.Animation && (row.FeatureId == "clip" ||
                                                              row.FeatureId.StartsWith("animation/matrix-tracks/",
                                                                  StringComparison.Ordinal) &&
                                                              row.FeatureId.EndsWith("/components",
                                                                  StringComparison.Ordinal)))
        {
            return Row(row, ModelFidelityOutcome.Converted, "direct-native-actions",
                "Original source-time channels become editable native bone location, quaternion and scale actions " +
                "keyed at the original knots. Raw quaternion amplitudes and source declarations remain retained. The " +
                "saved file is sampled at every key time and between key times; this clip's position row states the " +
                "measured worst distance. Action blending is not certified.");
        }

        if (row.Target.Kind is SceneElementKind.Document or SceneElementKind.Animation &&
            row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal))
        {
            return BlendSavedPoseRows.Phase(row, BlendExportRoute.DirectActions, scale);
        }

        throw new InvalidOperationException("Direct preparation encountered an unrecognized pending feature identity.");
    }

    private static ModelFidelityRow Row(ModelFidelityRow source, ModelFidelityOutcome outcome, string reason,
        string description) =>
        new(source.Target, source.FeatureId, outcome, reason, description);
}
