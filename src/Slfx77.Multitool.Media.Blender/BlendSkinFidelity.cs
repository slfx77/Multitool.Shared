// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Classifies influence-lane changes, bind projections and animated weights with their original bounds.</summary>
internal static class BlendSkinFidelity
{
    /// <summary>
    ///     Measures the weight sums of the lanes the package writes (<see cref="BlendSkinLaneLowering" />), which are
    ///     the document's lanes except where the lane-lowering row says otherwise.
    /// </summary>
    internal static ModelFidelityRow WeightSumRow(SceneElementRef target, ScenePrimitive primitive,
        SceneSkinInfluences influences, CancellationToken cancellationToken)
    {
        double deviation = 0;
        var stride = influences.InfluencesPerVertex;
        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            if ((vertex & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            double sum = 0;
            for (var lane = 0; lane < stride; lane++)
            {
                sum += influences.Weights[vertex * stride + lane];
            }

            deviation = Math.Max(deviation, Math.Abs(sum - 1));
        }

        if (deviation == 0)
        {
            return Row(target, "skin/weightSum", ModelFidelityOutcome.Exact, BlendReasonCodes.WeightsNormalized,
                "Every vertex's weights sum to one.", BlendFidelityBounds.Weight(0));
        }

        if (deviation <= BlendFidelityBounds.WeightMaximum)
        {
            return Row(target, "skin/weightSum", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.WeightsRenormalized,
                F(
                    $"Weight sums deviate from one by at most {deviation:R}; the armature modifier normalizes at deform time."),
                BlendFidelityBounds.Weight(deviation));
        }

        return Row(target, "skin/weightSum", ModelFidelityOutcome.Degraded, BlendReasonCodes.WeightsUnnormalized,
            F(
                $"Weight sums deviate from one by up to {deviation:R}, above the weight bound; the source weights are stored as authored."),
            BlendFidelityBounds.Weight(deviation));
    }

    /// <summary>Reports the explicit lane lowering of one primitive and its measured skinned displacement.</summary>
    /// <param name="target">The primitive.</param>
    /// <param name="primitive">Its source.</param>
    /// <param name="lowered">What the lowering changed.</param>
    /// <param name="evidence">The displacement measurement, or null when none was made.</param>
    /// <param name="outputScale">The output scale, which scales the static rest-pose position allowance.</param>
    /// <param name="rootScale">Source meters per unit times the output scale.</param>
    /// <returns>Approximated within the bound, Degraded above it or when nothing could be measured.</returns>
    /// <remarks>
    ///     <para>
    ///         With a written clip, the bound is the displacement in output meters, measured at the poses Blender shows
    ///         (<see cref="BlendSkinLaneDisplacement" />); the allowance is scale-relative, 2^-11 of the model's rest extent
    ///         (<see cref="BlendFidelityBounds.SkinDisplacementExtentRatio" />, about 0.94 px when the model fills a 1,920 px
    ///         frame), framed by what the package shows (<see cref="BlendSkinLaneDisplacement.Frames" />), and a larger
    ///         displacement is stated as Degraded, never refused. The text states the model's rest extent, the
    ///         displacement as a fraction of it and in pixels of such a frame, and the primitive's own skinned rest extent.
    ///         The
    ///         ratio is independent of the output scale and the source units, which scale the displacement and the extent
    ///         alike. When nothing was measured the extent is unknown, so the row states an allowance of 0 m.
    ///     </para>
    ///     <para>
    ///         Without one (a static document, or a document written without native animation), the rest pose is the only
    ///         pose measured, and there the displacement r (p_z - p) of a dropped weight r is near zero by construction
    ///         whatever r
    ///         is, while the armature the package carries can be posed anywhere in Blender. A rest-pose distance therefore
    ///         bounds
    ///         nothing, and the bound is the pose-independent one the lanes themselves give: the skin weight moved between
    ///         joints
    ///         (<see cref="BlendSkinPrimitiveLanes.MaximumMovedWeight" />) against the writer's weight bound of one eight-bit
    ///         step
    ///         (<see cref="BlendFidelityBounds.WeightMaximum" />). The rest-pose distance is still stated, and the row is
    ///         Degraded
    ///         when it exceeds the position bound (a bind that differs from the rest pose).
    ///     </para>
    /// </remarks>
    internal static ModelFidelityRow LaneLoweringRow(SceneElementRef target, ScenePrimitive primitive,
        BlendSkinPrimitiveLanes lowered,
        SceneSkinLaneEvidence? evidence, double outputScale, double rootScale)
    {
        var reason = lowered.SignedVertices.Count != 0
            ? BlendReasonCodes.WeightsSignedEngineLane
            : BlendReasonCodes.WeightsWeldedLaneChoice;
        var text = new StringBuilder();
        var count = primitive.Vertices.Count;
        if (lowered.SignedVertices.Count != 0)
        {
            text.Append(F(
                $"{lowered.SignedVertices.Count} of {count} vertices carry a negative (signed) lane on a joint none of their positive lanes uses, and their lanes, the signed lane included, sum to one within the unchanged Float32 tolerance of 2^-17 per positive lane. Blender stores no negative vertex-group weight, so each such lane is written as weight 0 and the vertex's positive lanes are rescaled by the reciprocal of their binary64 sum (then Float32), so the written lanes sum to one within Float32 rounding; the largest dropped weight is {lowered.MaximumDroppedWeight:R}. "));
        }

        if (lowered.WeldedVertices.Count != 0)
        {
            text.Append(F(
                $"{lowered.WeldedVertices.Count} welded copies of a shared source point, whose lanes differ from the point's first copy only by a weight of at most {lowered.MaximumTransfer:R} moved between two joints (at most {BlendSkinLaneLowering.MaximumWeldTransfer:R}, 3 x 2^-13, the largest engine residual measured on a seam), take the first copy's written lanes, because a welded Blender vertex holds one set of vertex-group weights. "));
        }

        text.Append(F(
            $"The largest skin weight moved between joints on one vertex, from its source lanes applied as stored to its written lanes divided by their sum, is {lowered.MaximumMovedWeight:R}. "));
        if (evidence is not { IsMeasured: true } measure)
        {
            text.Append(F(
                $"The displacement could not be measured ({(evidence?.Failure is { } failure ? Clip(failure) : "no skinned node places the primitive")}), so no bound is claimed, and without the model's rest extent the allowance (2^-11 of that extent) is stated as 0 m; the lanes are still written as described."));
            return Row(target, "skin/laneLowering", ModelFidelityOutcome.Degraded, reason, text.ToString(),
                BlendFidelityBounds.SkinDisplacement(0));
        }

        var extent = measure.RestExtent is { } rest ? rest * rootScale : 0;
        var displacement = measure.MaximumDistance!.Value * rootScale;
        if (measure.PoseCount == 1)
        {
            // The static rule is unchanged by the scale-relative allowance: the moved weight is the bound, and the rest-pose
            // distance must stay within the writer's absolute position bound.
            var allowance = BlendFidelityBounds.PositionMaximumMeters * outputScale;
            var moved = lowered.MaximumMovedWeight;
            var restWithin = displacement <= allowance;
            var restOutcome = moved <= BlendFidelityBounds.WeightMaximum && restWithin
                ? ModelFidelityOutcome.Approximated
                : ModelFidelityOutcome.Degraded;
            text.Append(F(
                $"No clip is written, so the rest pose is the only pose measured, and there the displacement of a moved weight is near zero by construction whatever the weight; the armature can still be posed in Blender. The bound is therefore the moved weight itself, against the writer's weight bound of one eight-bit step ({BlendFidelityBounds.WeightMaximum:R}): at any pose an affected vertex moves by at most that weight times the largest distance between the positions its joints' matrices give it"));
            text.Append(extent > 0
                ? F(
                    $" ({moved * extent:R} m where they separate by the primitive's skinned rest extent of {extent:R} m). ")
                : ". ");
            text.Append(F(
                $"At the rest pose, measured against the source's own lanes (signed lanes applied as stored) through ScenePoseEvaluator joint matrices with Blender's division by the written weight sum, the displacement is {displacement:R} m, "));
            text.Append(restWithin
                ? F($"within the writer's position bound of {allowance:R} m. ")
                : F(
                    $"above the writer's position bound of {allowance:R} m (the bind is not the rest pose), so the row is Degraded. "));
            if (moved > BlendFidelityBounds.WeightMaximum)
            {
                text.Append("The moved weight exceeds the weight bound, so the row is Degraded. ");
            }

            text.Append(restOutcome == ModelFidelityOutcome.Approximated
                ? "The lanes are written as described."
                : "The lanes are still written as described.");
            return Row(target, "skin/laneLowering", restOutcome, reason, text.ToString(),
                new ModelFidelityBounds("skin weight moved between joints", "1", BlendFidelityBounds.WeightMaximum,
                    moved));
        }

        var model = measure.ModelRestExtent is { } modelRest ? modelRest * rootScale : 0;
        var bounds = BlendFidelityBounds.SkinDisplacement(model, displacement);
        var outcome = bounds.IsWithinLimit ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded;
        text.Append(F(
            $"Measured against the source's own lanes (signed lanes applied as stored) through ScenePoseEvaluator joint matrices at {measure.PoseCount} poses (the rest pose, and every 1/{BlendAnimationAdmission.FramesPerSecond} s frame and channel key time of each written clip), with Blender's division by the written weight sum: the largest displacement is {displacement:R} m"));
        text.Append(model > 0
            ? F(
                $", {displacement / model:R} of the model's rest extent of {model:R} m (the bounding-box diagonal at the rest pose of every render primitive the package shows in its one Blender scene under the layer selection, NoDraw nodes and primitives whose material culls both faces left out), {displacement / model * 1920:R} px when the model fills a 1,920 px frame")
            : ", and the model has no rest extent (the package shows no render primitive under the layer selection)");
        text.Append(extent > 0 ? F($"; the primitive's own skinned rest extent is {extent:R} m. ") : ". ");
        text.Append(F(
            $"The allowance is 2^-11 of the model's rest extent, {bounds.MaximumError:R} m (0.9375 px of such a frame). "));
        text.Append(outcome == ModelFidelityOutcome.Approximated
            ? "The displacement is within it."
            : "The displacement exceeds it; the lanes are still written as described.");
        return Row(target, "skin/laneLowering", outcome, reason, text.ToString(), bounds);
    }

    /// <summary>Records existing bind handling or a measured near-rigid static projection, retaining every original matrix.</summary>
    /// <param name="document">The validated source, including all skinned instances and hierarchy.</param>
    /// <param name="options">Output scale used by the positional budget.</param>
    /// <param name="rootScale">Source meters per unit multiplied by output scale, used by legacy diagnostics.</param>
    /// <param name="nativeAnimation">Selects full affine animated helpers instead of static rest preparation.</param>
    /// <param name="lanes">
    ///     The lanes the package writes (<see cref="BlendSkinLaneLowering" />), which the bind measurements
    ///     read, so they describe the lanes Blender deforms with.
    /// </param>
    /// <param name="rows">The feature rows receiving one bind classification per skin.</param>
    /// <param name="cancellationToken">Cancels hierarchy, joint and influenced-vertex analysis.</param>
    /// <returns>Skin-ordered projection decisions; null retains the existing rigid, singular or affine-helper path.</returns>
    internal static ReadOnlyCollection<BlendBindProjection?> AddSkinRows(ModelDocument document,
        ModelConvertOptions options, double rootScale,
        bool nativeAnimation, BlendSkinLaneLowering lanes, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        var projections = new BlendBindProjection?[document.Skins.Count];
        for (var index = 0; index < document.Skins.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var skin = document.Skins[index];
            var target = new SceneElementRef(SceneElementKind.Skin, index);
            if (nativeAnimation)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Converted, BlendReasonCodes.BindAnimatedAffine,
                    F(
                        $"Animated skin '{Clip(skin.Name)}' retains full source bind matrices on native helpers composed against Blender's stored bone rests. World-space constraints preserve joint transforms, inherited scale and affine remainders; complete admitted weights are deformed after morphs. Matrix storage and evaluation retain native floating-point rounding; static rest projection is not used.")));
                continue;
            }

            if (skin.BindMode == SceneSkinBindMode.JointLocalIdentity)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Exact, BlendReasonCodes.BindJointLocalIdentity,
                    F(
                        $"Joint-local identity skin '{Clip(skin.Name)}' with {skin.JointNodeIndices.Count} joints{(skin.InverseBindMatrices.Count == 0 ? " and no inverse binds" : " and identity inverse binds")}: the static package retains joint-derived rests and identity-bind helpers. mt_bind = jointLocalIdentity.")));
                continue;
            }

            if (BlendBindProjectionAnalysis.TryCreate(document, index, options.Scale, lanes, cancellationToken) is
                { } projection)
            {
                projections[index] = projection;
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Approximated, BlendReasonCodes.BindProjected,
                    F(
                        $"Near-rigid binds of '{Clip(skin.Name)}' use explicit orthonormalized rest matrices with a modeled static world-position error of {projection.MaximumErrorMeters:R} m. Original inverse binds remain in mt_bind_matrices. Blender must measure actual evaluated positions within {projection.MaximumAllowedErrorMeters:R} m before saving; posed error is not established."),
                    BlendFidelityBounds.Position(options.Scale, projection.MaximumErrorMeters)));
                continue;
            }

            var analysis = BlendBindAnalysis.Analyze(document, index, lanes, cancellationToken);
            if (analysis.Singular)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Degraded, BlendReasonCodes.BindSingular,
                    F(
                        $"Skin '{Clip(skin.Name)}' has a singular inverse bind matrix with no bind pose; the exact matrices stay in mt_bind.")));
                continue;
            }

            if (analysis.Rigid)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Exact, BlendReasonCodes.BindRigid,
                    F(
                        $"All {skin.JointNodeIndices.Count} inverse binds of '{Clip(skin.Name)}' are rigid within {BlendBindAnalysis.RigidTolerance:R} and become bone rest poses; the exact matrices stay in mt_bind.")));
                continue;
            }

            rows.Add(Row(target, "bind", ModelFidelityOutcome.Degraded, BlendReasonCodes.BindHelperEmpty,
                F(
                    $"Non-rigid binds of '{Clip(skin.Name)}' retain the full affine remainder on helper empties and exact matrices in mt_bind_matrices. Blender constraint evaluation has no established output-space error bound; the axis-scale decomposition's rest residual of {analysis.MaximumResidual * rootScale:R} m is not used as that bound."),
                BlendFidelityBounds.Position(options.Scale)));
        }

        return Array.AsReadOnly(projections);
    }

    /// <summary>
    ///     Reports Blender's armature normalization of admitted animated skins whose Float32 weight sums are not exactly
    ///     one.
    /// </summary>
    /// <param name="document">The validated source.</param>
    /// <param name="nativeAnimation">Whether native animated armatures are built; static skins keep the weight-sum row only.</param>
    /// <param name="rows">Receives one approximation row per affected primitive.</param>
    /// <param name="cancellationToken">Cancels the weight scan.</param>
    /// <remarks>
    ///     The sums are those of the lanes the package writes (<see cref="BlendSkinLaneLowering" />). Blender divides
    ///     each deformation by the vertex's written weight sum s, while those lanes applied as written do not divide, so the
    ///     evaluated armature-space position is theirs divided by s: a relative change of |1 - 1/s| that does not depend on
    ///     the pose. The written lanes are the document's own except where a skin/laneLowering row reports the
    ///     source-to-written
    ///     change and measures it.
    /// </remarks>
    internal static void AddAnimatedWeightRows(ModelDocument document, bool nativeAnimation, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        if (!nativeAnimation)
        {
            return;
        }

        foreach (var normalization in BlendAnimationSkinAdmission.Create(document, cancellationToken)
                     .WeightNormalizations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.Add(Row(
                new SceneElementRef(SceneElementKind.Primitive, normalization.MeshIndex, normalization.PrimitiveIndex),
                "skin/weightNormalization", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.WeightsArmatureNormalized,
                F(
                    $"The written Float32 weights of {normalization.VertexCount} vertices sum within {normalization.MaximumSumDeviation:R} of one, inside the admitted Float32 storage tolerance of 64 ulps of 1.0 per positive lane (never more than 2^-12). Blender's armature modifier divides each vertex's deformation by its written weight sum s, while those lanes applied as written do not divide, so each deformed armature-space position (measured from the conversion root's origin) differs from theirs by the relative factor |1 - 1/s|, at most {normalization.MaximumRelativePositionError:R} here, in every pose. The written lanes are the document's own, except where this primitive's skin/laneLowering row reports the change from the source lanes and its measured displacement; native Float32 evaluation is separate."),
                new ModelFidelityBounds(
                    "skinned armature-space position change relative to its distance from the conversion root", "ratio",
                    BlendAnimationSkinAdmission.MaximumRelativePositionError,
                    normalization.MaximumRelativePositionError)));
        }
    }
}
