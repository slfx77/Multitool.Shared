// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reserves exact native report identities and completes them only from the write's owned geometry result.</summary>
internal static class BlendNativeFidelity
{
    internal const string PendingReason = "native-geometry-preparation-required";
    private const string PositionFeature = "geometry/native-position";
    private const string NormalFeature = "geometry/native-normal";
    private const string AmplitudeFeature = "geometry/native-normal-amplitude";
    private const string ZeroFeature = "geometry/native-zero-normals";
    private static readonly string[] PhaseFeatures = [PositionFeature, NormalFeature, AmplitudeFeature, ZeroFeature];

    /// <summary>Declares outstanding native work without claiming an approximation or changing the feature identity.</summary>
    internal static ModelFidelityRow Pending(SceneElementRef target, string feature, string description)
    {
        return new ModelFidelityRow(target, feature, null, PendingReason, description);
    }

    /// <summary>Reserves every original measured binding while retaining an explicit absence of static projections.</summary>
    internal static ReadOnlyCollection<BlendBindProjection?> AddSkins(ModelDocument document,
        List<ModelFidelityRow> rows, CancellationToken token)
    {
        if (document.Skins.Count > 65_536)
        {
            throw SceneBoundResourceFailure.Create(
                "Native Blender skin planning exceeds its bounded original palette domain.");
        }

        for (var skin = 0; skin < document.Skins.Count; skin++)
        {
            token.ThrowIfCancellationRequested();
            rows.Add(Pending(new SceneElementRef(SceneElementKind.Skin, skin), "bind",
                "Native bone rests and helper factors must be measured and included in complete geometry preparation before this bind can be assessed."));
        }

        return Array.AsReadOnly(new BlendBindProjection?[document.Skins.Count]);
    }

    /// <summary>Reserves independent true-rest and every original-clip geometry identity before native execution.</summary>
    internal static void AddPhases(ModelDocument document, List<ModelFidelityRow> rows, CancellationToken token)
    {
        for (var phase = 0; phase <= document.Animations.Count; phase++)
        {
            token.ThrowIfCancellationRequested();
            var target = phase == 0
                ? new SceneElementRef(SceneElementKind.Document)
                : new SceneElementRef(SceneElementKind.Animation, phase - 1);
            rows.Add(Pending(target, PositionFeature,
                "Complete original-placement position comparison requires native write-time preparation."));
            rows.Add(Pending(target, NormalFeature,
                "Complete original-placement normal-direction comparison requires native write-time preparation."));
            rows.Add(Pending(target, AmplitudeFeature,
                "Raw stored normal amplitude remains unmeasured until complete phase preparation."));
            rows.Add(Pending(target, ZeroFeature,
                "Undefined stored-zero normal pairs remain uncounted until complete phase preparation."));
            if (rows.Count > ModelFidelityReport.MaximumRows)
            {
                throw new InvalidDataException("The complete native phase report exceeds the shared row allowance.");
            }
        }
    }

    /// <summary>Completes only the reserved native rows while retaining every unrelated row and original target.</summary>
    /// <param name="plan">The immutable pending plan with its original layout and candidate owner.</param>
    /// <param name="recipe">The write's completed recipe with real native static factors and complete geometry.</param>
    /// <param name="token">Cancels exact ownership checks and report publication.</param>
    /// <returns>The same feature identities with no pending rows and unchanged shared report budgets.</returns>
    /// <exception cref="ArgumentException">A completed owner does not belong to this exact pending plan.</exception>
    /// <exception cref="InvalidOperationException">The recipe is incomplete, stale, or an unknown row remains pending.</exception>
    internal static ModelFidelityReport Resolve(BlendWritePlan plan, BlendRecipe recipe, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (plan.NativeLayout is null || !ReferenceEquals(plan.NativeLayout, recipe.NativeHierarchyLayout) ||
            !ReferenceEquals(plan.Recipe.GrannySrtPreparation, recipe.GrannySrtPreparation))
        {
            throw new ArgumentException("Native resolution requires the exact planned layout and candidate owner.",
                nameof(recipe));
        }

        recipe.RequireNativeSource(plan.Document, plan.Options.Scale, token);
        var geometry = recipe.NativeGeometryResult ??
                       throw new InvalidOperationException(
                           "Native resolution requires completed position and normal geometry evidence.");
        geometry.RequireSource(plan.Document, recipe.NativeHierarchyResult, recipe.GrannySrtPreparation);
        var rows = new ModelFidelityRow[plan.Fidelity.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = plan.Fidelity.Rows[index];
            rows[index] = row.IsPending ? Complete(row, geometry, plan.Options.Scale) : row;
        }

        token.ThrowIfCancellationRequested();
        geometry.RequireSource(plan.Document, recipe.NativeHierarchyResult, recipe.GrannySrtPreparation);
        var report = new ModelFidelityReport(rows, token);
        RequireComplete(geometry, report, plan.Options.Scale, token);
        return report;
    }

    /// <summary>Requires the exact completed phase observations before a package can select native execution.</summary>
    /// <param name="geometry">The complete source and native-candidate-associated geometry owner.</param>
    /// <param name="report">The actual report that will accompany the package.</param>
    /// <param name="optionScale">The unchanged scale defining the fixed position allowance.</param>
    /// <param name="token">Cancels report traversal and correspondence checks.</param>
    /// <exception cref="ArgumentException">The report substitutes, omits or adds native phase observations.</exception>
    /// <exception cref="NotSupportedException">
    ///     An undefined stored-zero normal pair has no qualified Blender fallback
    ///     direction.
    /// </exception>
    internal static void RequireComplete(BlendNativeSceneGeometryResult geometry, ModelFidelityReport report,
        double optionScale, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(report);
        token.ThrowIfCancellationRequested();
        if (report.PendingCount != 0)
        {
            throw new InvalidOperationException(
                "Native package execution requires a completely resolved fidelity report.");
        }

        if (BitConverter.DoubleToInt64Bits(optionScale) !=
            BitConverter.DoubleToInt64Bits(geometry.Hierarchy.OptionScale))
        {
            throw new ArgumentException("Native geometry report scale differs from its completed evidence.",
                nameof(optionScale));
        }

        var rows = new Dictionary<(SceneElementRef Target, string Feature), ModelFidelityRow>();
        foreach (var row in report.Rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal))
            {
                rows.Add((row.Target, row.FeatureId), row);
            }
        }

        if (rows.Count != geometry.Phases.Count * 4L)
        {
            throw new ArgumentException("Native geometry reports require the exact complete original phase domain.",
                nameof(report));
        }

        foreach (var phase in geometry.Phases)
        {
            token.ThrowIfCancellationRequested();
            if (phase.UndefinedZeroNormalCount != 0)
            {
                throw new NotSupportedException(
                    "Native Blender output cannot certify the automatic fallback direction of stored-zero normal pairs.");
            }

            var target = phase.AnimationIndex is { } animation
                ? new SceneElementRef(SceneElementKind.Animation, animation)
                : new SceneElementRef(SceneElementKind.Document);
            foreach (var feature in PhaseFeatures)
            {
                var expected = CompletePhase(Pending(target, feature, "Pending native phase."), phase, optionScale,
                    geometry.InverseProfile);
                if (!rows.TryGetValue((target, feature), out var actual) || actual.Outcome != expected.Outcome ||
                    actual.ReasonCode != expected.ReasonCode || actual.Description != expected.Description ||
                    !SameBounds(actual.Bounds, expected.Bounds))
                {
                    throw new ArgumentException(
                        "Native geometry report observations must equal their exact completed phase evidence.",
                        nameof(report));
                }
            }
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Compares exact finite observations and limits without granting a tolerance to substituted evidence.</summary>
    private static bool SameBounds(ModelFidelityBounds? actual, ModelFidelityBounds? expected)
    {
        return actual is null
            ? expected is null
            : expected is not null && actual.Domain == expected.Domain && actual.Unit == expected.Unit &&
              BitConverter.DoubleToInt64Bits(actual.MaximumError) ==
              BitConverter.DoubleToInt64Bits(expected.MaximumError) &&
              actual.ObservedError is { } observed && expected.ObservedError is { } expectedObserved &&
              BitConverter.DoubleToInt64Bits(observed) == BitConverter.DoubleToInt64Bits(expectedObserved);
    }

    /// <summary>
    ///     Maps the closed set of pending features to complete phase or node evidence, never accepting caller
    ///     observations.
    /// </summary>
    private static ModelFidelityRow Complete(ModelFidelityRow row, BlendNativeSceneGeometryResult result, double scale)
    {
        if (row.ReasonCode != PendingReason)
        {
            throw new InvalidOperationException("Native preparation cannot resolve an unrelated pending fidelity row.");
        }

        var target = row.Target;
        if (target.Kind == SceneElementKind.Node && target.Index is { } node)
        {
            if (row.FeatureId == "transform/world-composition")
            {
                var observed = result.Hierarchy.MaximumAbsoluteComponentErrors[node];
                return Row(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.NodeWorldCompositionBounded,
                    "Complete true rest and every original clip include native source arithmetic, the selected Blender hierarchy and output-root rounding. This matrix bound is separate from the complete geometry bounds and does not certify rendering or action blending.",
                    new ModelFidelityBounds(
                        "maximum absolute output-space world matrix-component error over rest and every clip",
                        "matrix-component", observed, observed));
            }

            if (row.FeatureId == "transform")
            {
                if (result.Hierarchy.Source.Nodes[node].RigidSkinBinding is not null)
                {
                    return Row(row, ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix,
                        "The rigid palette association uses its selected inverse bind or joint-local identity under the original joint, without vertex skinning. Original declarations remain retained; complete world and geometry errors are reported separately.");
                }

                return Row(row, ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix,
                    result.Hierarchy.Layout.IsDirectMatrix(node)
                        ? "The complete stored local matrix uses identity components and the native parent-inverse matrix; original declarations remain retained. Complete world and geometry errors are reported separately."
                        : "Authored local components retain their source representation within the measured mixed native hierarchy. Complete world and geometry errors are reported separately.");
            }
        }

        if (target.Kind == SceneElementKind.Skin && row.FeatureId == "bind")
        {
            return Row(row, ModelFidelityOutcome.Converted, "bind-native-measured",
                "Every native bone rest and helper factor was measured before complete phase analysis and must match again during final import. Original binds are retained without static projection; the phase geometry rows bound resulting positions and normals.");
        }

        if (target.Kind == SceneElementKind.Primitive && row.FeatureId is "skin/weightSum" or "skin/vertexGroups")
        {
            return Row(row, ModelFidelityOutcome.Converted, "native-geometry-raw-weights",
                "Original four-byte skin inputs and decoded lanes remain retained. Complete geometry compares source raw slot arithmetic against the exact emitted Blender groups, including group accumulation and modifier normalization; no near-one source weight-sum assumption is used.");
        }

        if (target.Kind == SceneElementKind.Animation && row.FeatureId == "clip")
        {
            return Row(row, ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves,
                "This original clip retains its complete native channels, clocks, controls and source identity. Complete geometry covers its entire playback interval, including absent-track reset and zero-duration phases; independent playback does not certify action blending.");
        }

        if (target.Kind == SceneElementKind.Animation &&
            row.FeatureId.StartsWith("animation/matrix-tracks/", StringComparison.Ordinal) &&
            row.FeatureId.EndsWith("/components", StringComparison.Ordinal))
        {
            return Row(row, ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixComponents,
                "Raw Granny 2 samples use the final retained Float32 matrix keys and original source clocks without TRS decomposition. Complete hierarchy and geometry comparisons include every native-key refinement; controls and source precision policies remain retained.");
        }

        if (target.Kind is SceneElementKind.Document or SceneElementKind.Animation)
        {
            var phase = result.Phases[target.Kind == SceneElementKind.Document ? 0 : target.Index!.Value + 1];
            return CompletePhase(row, phase, scale, result.InverseProfile);
        }

        throw new InvalidOperationException("Native preparation encountered an unrecognized pending feature identity.");
    }

    /// <summary>Reports the fixed geometry tolerances and independent amplitude/undefined-direction observations.</summary>
    /// <remarks>Position and normal rows state a qualified inverse profile's executable premise.</remarks>
    internal static ModelFidelityRow CompletePhase(ModelFidelityRow row, BlendNativeSceneGeometryPhase phase,
        double scale,
        BlendInverseProfile profile)
    {
        return row.FeatureId switch
        {
            PositionFeature => Row(row, ModelFidelityOutcome.Approximated, "native-geometry-position-bounded",
                "Every original vertex at every placement satisfies the fixed position allowance over this complete phase under the declared point-arithmetic profile." +
                profile.Scope,
                BlendFidelityBounds.Position(scale, phase.MaximumPositionError)),
            NormalFeature => Row(row, ModelFidelityOutcome.Approximated, "native-geometry-normal-bounded",
                "Every defined nonzero original normal direction satisfies the fixed angular allowance over this complete phase under the declared normal-arithmetic profile. Stored-zero pairs have no defined angular reference and are counted separately; renderer, tangents and pixels are not certified." +
                profile.Scope,
                BlendFidelityBounds.Angle(phase.MaximumNormalErrorDegrees)),
            AmplitudeFeature => Row(row,
                phase.MaximumRawNormalLengthChange > 0 ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Exact,
                "native-geometry-normal-amplitude",
                string.Create(CultureInfo.InvariantCulture,
                    $"Normal transport changes original raw length toward unit length by at most {phase.MaximumRawNormalLengthChange:R}. This is a conservative change observation, not an admission allowance. Original source normals remain retained separately; directional fidelity does not imply preserved amplitude."),
                new ModelFidelityBounds("stored raw normal length versus emitted unit length", "normal-length",
                    phase.MaximumRawNormalLengthChange, phase.MaximumRawNormalLengthChange)),
            ZeroFeature => Row(row, ModelFidelityOutcome.Metadata, "native-geometry-zero-normals",
                string.Create(CultureInfo.InvariantCulture,
                    $"At most {phase.UndefinedZeroNormalCount} of {phase.VertexCount} original placed vertices have explicit stored-zero normal pairs in a phase window. Their angular reference is undefined, not exact."),
                new ModelFidelityBounds("undefined stored-zero normal pairs", "count",
                    phase.UndefinedZeroNormalCount, phase.UndefinedZeroNormalCount)),
            _ => throw new InvalidOperationException(
                "Native preparation encountered an unrecognized pending phase feature.")
        };
    }

    /// <summary>Preserves the original target and feature key while replacing only its native assessment.</summary>
    private static ModelFidelityRow Row(ModelFidelityRow original, ModelFidelityOutcome outcome, string reason,
        string description, ModelFidelityBounds? bounds = null)
    {
        return new ModelFidelityRow(original.Target, original.FeatureId, outcome, reason, description, bounds);
    }
}
