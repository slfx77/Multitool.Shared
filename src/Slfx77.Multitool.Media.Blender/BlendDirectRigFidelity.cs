// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Resolves the pending rows of a direct editable-action plan before its saved file is sampled.</summary>
/// <remarks>
///     No proof runs before the file is written. Geometry and node world rows take their pre-sampling form
///     (<see cref="BlendSavedPoseRows" />); after the save, <see cref="BlendSavedPoseMeasurement" /> replaces each clip
///     position and normal row and each sampled world row with the measurement. Every other row is final here. A Granny
///     1 plan states its knot-span Bezier channels, its folded split nodes and, per clip, the largest variation of its
///     held scale/shear (<see cref="BlendDirectRigGranny1Source" />).
/// </remarks>
internal static class BlendDirectRigFidelity
{
    private const string Granny2Actions =
        "Original source-time channels become editable native bone location, quaternion and scale actions keyed at " +
        "the original knots. Raw quaternion amplitudes and source declarations remain retained. The saved file is " +
        "sampled at every key time and between key times; this clip's position and normal rows state the measured " +
        "worst distance and angle. Action blending is not certified.";

    private const string Granny1Actions =
        "Each Granny 1 knot span becomes one editable segment of the pose-bone location and quaternion actions, keyed " +
        "at the source knots: a quadratic span is elevated exactly to cubic Bezier handles and a linear span is " +
        "LINEAR, with the bind-against-itself mapping folded into the constant bone maps. The held scale/shear is a " +
        "constant pose-bone scale; the clip's held scale/shear row states its largest variation. Source declarations " +
        "remain retained. The saved file is sampled at every key time and between key times; this clip's position and " +
        "normal rows state the measured worst distance and angle. Action blending is not certified.";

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
        var granny1 = BlendDirectRigGranny1Source.HasGranny1Tracks(plan.Document, token);
        var folded = BlendDirectRigSourceHierarchy.TryParents(plan.Document, joints, out _, out var marks, out _, token)
            ? marks
            : new bool[plan.Document.Nodes.Count];
        var rows = new ModelFidelityRow[plan.Fidelity.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = plan.Fidelity.Rows[index];
            rows[index] = row.IsPending
                ? Complete(row, plan.Document, joints, folded, placing, clips, granny1, plan.Options.Scale, token)
                : row;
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

    private static ModelFidelityRow Complete(ModelFidelityRow row, ModelDocument document, HashSet<int> joints,
        bool[] folded, bool[] placing, bool clips, bool granny1, double scale, CancellationToken token)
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
                        : (uint)node < (uint)folded.Length && folded[node]
                            ? "This identity split node between two Granny 1 joints is folded: its local matrix is " +
                              "the identity, so the child bone's parenting operand carries it and it has no object " +
                              "of its own. Its source declaration remains retained in the source table."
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
                granny1 ? Granny1Actions : Granny2Actions);
        }

        if (row.Target.Kind == SceneElementKind.Animation && row.Target.Index is { } clip &&
            (uint)clip < (uint)document.Animations.Count && row.FeatureId == BlendDirectRigGranny1Source.HeldFeature)
        {
            return Held(row, document.Animations[clip], token);
        }

        if (row.Target.Kind is SceneElementKind.Document or SceneElementKind.Animation &&
            row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal))
        {
            return BlendSavedPoseRows.Phase(row, BlendExportRoute.DirectActions, scale);
        }

        throw new InvalidOperationException("Direct preparation encountered an unrecognized pending feature identity.");
    }

    /// <summary>States the largest variation of a clip's held Granny 1 scale/shear rows.</summary>
    private static ModelFidelityRow Held(ModelFidelityRow row, SceneAnimation clip, CancellationToken token)
    {
        var (variation, track, scaleRow) = BlendDirectRigGranny1Source.HeldVariation(clip, token);
        var where = track < 0
            ? "No Granny 1 track of this clip has scale/shear rows, so the largest variation is 0."
            : string.Format(CultureInfo.InvariantCulture,
                "The largest variation of any control from its row's first control is {0:R} (track {1}, row {2}).",
                variation, track, scaleRow);
        return Row(row, ModelFidelityOutcome.Metadata, BlendDirectRigGranny1Source.HeldReason,
            "Every Granny 1 scale/shear row of this clip is held: each control is within 1e-6 of max(1, |first|) of " +
            "its row's first control, the GLB writer's rule for the same source. " + where + " The direct route " +
            "writes the scale/shear of clip time zero as a constant pose-bone scale; this row is a statement, not a " +
            "bound, and the clip's sampled position and normal rows measure its effect.");
    }

    private static ModelFidelityRow Row(ModelFidelityRow source, ModelFidelityOutcome outcome, string reason,
        string description) =>
        new(source.Target, source.FeatureId, outcome, reason, description);
}
