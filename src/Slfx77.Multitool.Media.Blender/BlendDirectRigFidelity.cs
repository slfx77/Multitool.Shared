// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Resolves original report identities exclusively from complete direct-action preparation.</summary>
internal static class BlendDirectRigFidelity
{
    internal static ModelFidelityReport Resolve(BlendWritePlan plan, BlendDirectRigPreparation preparation,
        CancellationToken token)
    {
        preparation.Require(plan, token);
        var joints = plan.Document.Skins.SelectMany(static skin => skin.JointNodeIndices).ToHashSet();
        var rows = new ModelFidelityRow[plan.Fidelity.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = plan.Fidelity.Rows[index];
            rows[index] = row.IsPending ? Complete(row, preparation, joints, plan.Options.Scale) : row;
        }
        var report = new ModelFidelityReport(rows, token);
        BlendBindProjectionReceipt.RequireResolvedIdentities(plan.Fidelity, report, token);
        return report;
    }

    /// <summary>Requires package observations to equal this complete owner's report, not caller-supplied approximations.</summary>
    internal static void Require(BlendDirectRigPreparation preparation, ModelFidelityReport report,
        CancellationToken token)
    {
        var expected = preparation.ResolveFidelity(token);
        if (report.Rows.Count != expected.Rows.Count || !report.Rows.SequenceEqual(expected.Rows))
        {
            throw new ArgumentException("Direct package fidelity must retain its completed source-owned observations.", nameof(report));
        }
    }

    private static ModelFidelityRow Complete(ModelFidelityRow row, BlendDirectRigPreparation preparation,
        HashSet<int> joints, double scale)
    {
        if (row.ReasonCode != BlendNativeFidelity.PendingReason)
        {
            throw new InvalidOperationException("Direct preparation cannot resolve an unrelated pending feature.");
        }
        if (row.Target.Kind == SceneElementKind.Node && row.Target.Index is { } node)
        {
            if (row.FeatureId == "transform/world-composition")
            {
                var error = preparation.WorldErrors[node];
                return Row(row, ModelFidelityOutcome.Approximated, "direct-world-composition-bounded",
                    joints.Contains(node)
                        ? "Actual native pose-bone world matrices are compared with this original node over true rest and every complete clip, including unweighted joints. The observed matrix difference includes the intentional edit-bone rest-axis change; it is not skin displacement. Surface rows independently bound deformation. Action blending is not certified."
                        : "The inspectable original helper uses its stored effective local matrix and actual native parent products under the measured output root. Complete original phases bound its world matrix difference independently of skin deformation.",
                    new ModelFidelityBounds("maximum absolute output-space world matrix-component error over rest and every clip",
                        "matrix-component", error, error));
            }
            if (row.FeatureId == "transform")
            {
                return Row(row, ModelFidelityOutcome.Converted, "direct-native-transform",
                    joints.Contains(node)
                        ? "The original joint is represented by an editable pose bone with a measured stored rest basis and location, quaternion and scale channels. Any stored key-time conversion is reported on its animation rows. The edit-bone axes may differ from the original frame; raw source declarations remain retained and world differences are reported separately."
                        : "The original helper or mesh carrier retains its full effective local matrix in an inspectable empty under its original helper parent. Raw source declarations and links to the actual mesh and rig remain retained; helpers do not transform the skin twice.");
            }
        }
        if (row.Target.Kind == SceneElementKind.Skin && row.FeatureId == "bind")
        {
            return Row(row, ModelFidelityOutcome.Converted, "direct-bind-measured",
                "Every direct edit-bone rest, local parenting operand and output root was measured and is checked during final import. Original inverse binds remain retained; complete phase surface rows bound actual deformation without static projection.");
        }
        if (row.Target.Kind == SceneElementKind.Primitive && row.FeatureId is "skin/weightSum" or "skin/vertexGroups")
        {
            return Row(row, ModelFidelityOutcome.Converted, "direct-geometry-raw-weights",
                "Complete direct surface comparison includes original ordered skin slots and the emitted accumulated native groups, modifier normalization and original-slot normal transport. Original weight declarations remain retained.");
        }
        if (row.Target.Kind == SceneElementKind.Animation && (row.FeatureId == "clip" ||
            row.FeatureId.StartsWith("animation/matrix-tracks/", StringComparison.Ordinal) &&
            row.FeatureId.EndsWith("/components", StringComparison.Ordinal)))
        {
            var actions = preparation.Set.Rigs.SelectMany(static rig => rig.Actions)
                .Where(action => action.SourceClip == row.Target.Index).ToArray();
            var chords = actions.SelectMany(static action => action.Channels)
                .Where(static channel => channel.UsesLinearChords).ToArray();
            if (chords.Length != 0)
            {
                var deviation = chords.Max(static channel => channel.MaximumLinearChordDeviation);
                return Row(row, ModelFidelityOutcome.Approximated, "direct-native-actions-linear-chords",
                    "Original mapped quadratic spans become editable LINEAR bone channels with added interior keys. Every original knot time, clip identity and raw quaternion amplitude is retained; source declarations remain unchanged. The component bound describes construction loss only. Complete geometry and world rows separately compare actual native playback against the original source over the entire clip, including key boundaries and missing-property rest resets. Action blending is not certified.",
                    new ModelFidelityBounds("maximum raw mapped-property component deviation from source quadratic controls",
                        "property-component", deviation, deviation));
            }
            if (actions.Any(static action => action.FrameLatticeStep > 0))
            {
                var displacement = actions.Max(static action => action.MaximumKeyTimeShiftSeconds);
                return Row(row, ModelFidelityOutcome.Approximated, "direct-native-actions-time-bounded",
                    "Editable native bone curves retain every value control, raw quaternion amplitude and key count. Stored key times use a common binary frame lattice with exact-third handles; original knots remain in the source declarations. Original clip duration and constant endpoint extrapolation are retained. Complete geometry and world rows compare with the original source at unchanged source times, including key boundaries and missing-property rest resets. Action blending is not certified.",
                    new ModelFidelityBounds("maximum stored-key displacement from the original authored knot time",
                        "s", displacement, displacement));
            }
            return Row(row, ModelFidelityOutcome.Converted, "direct-native-actions",
                "Original source-time channels become editable native bone location, quaternion and scale actions. Original knots, raw quaternion amplitudes and source declarations remain retained; complete geometry and world rows cover the entire independent clip, including missing-property rest resets. Action blending is not certified.");
        }
        if (row.Target.Kind is SceneElementKind.Document or SceneElementKind.Animation &&
            row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal))
        {
            var phase = preparation.Phases[row.Target.Kind == SceneElementKind.Document ? 0 : row.Target.Index!.Value + 1];
            var original = BlendNativeFidelity.CompletePhase(row, phase, scale, preparation.InverseProfile);
            return Row(original, original.Outcome!.Value,
                original.ReasonCode.Replace("native-geometry-", "direct-geometry-", StringComparison.Ordinal),
                "Editable direct armature: " + original.Description, original.Bounds);
        }
        throw new InvalidOperationException("Direct preparation encountered an unrecognized pending feature identity.");
    }

    private static ModelFidelityRow Row(ModelFidelityRow source, ModelFidelityOutcome outcome, string reason,
        string description, ModelFidelityBounds? bounds = null) =>
        new(source.Target, source.FeatureId, outcome, reason, description, bounds);
}
