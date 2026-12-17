// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Classifies local and world transforms, billboard construction and animation-order evidence.</summary>
internal static class BlendNodeFidelity
{
    /// <summary>
    ///     The shared sentence of every Degraded billboard row, matching its
    ///     <see cref="BlendFidelityBounds.BillboardOrientation" /> bound.
    /// </summary>
    private const string UnfacedCard =
        "The card does not reproduce the declared facing, so its orientation can be up to 180 degrees from a camera-facing card (the conservative worst case, stated as the bound); it is not visually lossless while the facing rule is missing or unsupported.";

    /// <summary>
    ///     Reports node presentation and all-phase hierarchy bounds without changing source transforms or clip
    ///     identities.
    /// </summary>
    /// <param name="document">The unchanged source.</param>
    /// <param name="nativeAnimation">Whether native animation requires direct matrix layout.</param>
    /// <param name="optionScale">The selected scale used by the actual conversion root.</param>
    /// <param name="rows">The source-indexed report receiving complete bounds or explicit limitations.</param>
    /// <param name="nativeLayout">
    ///     The proposed native layout, whose transform evidence remains pending until write-time
    ///     preparation.
    /// </param>
    /// <param name="linearTargets">
    ///     Linear-slot targets, whose object TRS is their written components and whose shared linear-rest rows replace the
    ///     transform row; untargeted linear-slot nodes keep the matrix rows.
    /// </param>
    /// <param name="cancellationToken">Cancels local and hierarchy certification and node reporting.</param>
    internal static void AddNodeRows(ModelDocument document, bool nativeAnimation, double optionScale,
        List<ModelFidelityRow> rows,
        BlendNativeHierarchyLayout? nativeLayout, IReadOnlyList<int> linearTargets, CancellationToken cancellationToken)
    {
        var worlds = nativeLayout is null ? WorldMatrices(document) : Array.Empty<Matrix4x4>();
        var world = nativeLayout is null
            ? BlendWorldComposition.Analyze(document, optionScale, cancellationToken)
            : null;
        var targets = new HashSet<int>(linearTargets);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            var target = new SceneElementRef(SceneElementKind.Node, index);
            if (!node.Visible)
            {
                rows.Add(Row(target, "visibility/rest", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeHiddenRest,
                    "Authored hidden rest is retained on the transform controller. Native visibility drivers hide its geometry and descendants; animation can change the local value and restores this rest between clips."));
            }

            if (nativeLayout is not null)
            {
                rows.Add(BlendNativeFidelity.Pending(target, "transform",
                    "The selected mixed native layout requires complete write-time source and destination comparison."));
                rows.Add(BlendNativeFidelity.Pending(target, "transform/world-composition",
                    "True rest and every original clip require independent complete hierarchy comparison under the selected native layout."));
            }
            else
            {
                var ordinaryWorld =
                    world ?? throw new InvalidOperationException("Ordinary hierarchy admission is missing.");
                // A target's matrix branch would describe a direct or shear-residual layout the importer does not build.
                if (!targets.Contains(index))
                {
                    rows.Add(TransformRow(target, node, nativeAnimation || ordinaryWorld.Proof is not null,
                        ordinaryWorld.Proof is not null));
                }

                if (ordinaryWorld.Limitations.TryGetValue(index, out var worldLimitation))
                {
                    rows.Add(Row(target, "transform/world-composition", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.NodeWorldCompositionUnsupported, worldLimitation));
                }
                else if (ordinaryWorld.Proof is { SampledClipCount: 0 } proof)
                {
                    rows.Add(Row(target, "transform/world-composition", ModelFidelityOutcome.Approximated,
                        BlendReasonCodes.NodeWorldCompositionBounded,
                        F(
                            $"The complete rest phase and all {proof.PhaseCount - 1} original clips have an analytic output-space matrix bound. True rest is restored for absent tracks. Qualified source parent arithmetic is completed before ideal output conversion; Blender executes identity basis times parent-inverse times its actual parent world. The bound includes every local source/clock/native-curve loss, hierarchy amplification and Float32 products, and the output root's component allowance verified before save. It covers independent clip playback, not action blending, skins, vertices or pixels. Raw source policies and controls remain retained."),
                        new ModelFidelityBounds(
                            "maximum absolute output-space world matrix-component error over rest and every clip",
                            "matrix-component", proof.MaximumAbsoluteComponentErrors[index],
                            proof.MaximumAbsoluteComponentErrors[index])));
                }
                else if (ordinaryWorld.Proof is { } partial)
                {
                    var clips = partial.PhaseCount - 1;
                    rows.Add(Row(target, "transform/world-composition", ModelFidelityOutcome.Approximated,
                        BlendReasonCodes.NodeWorldCompositionPartlyBounded,
                        F(
                            $"The complete rest phase and {clips - partial.SampledClipCount} of {clips} original clips have an analytic output-space matrix bound. The other {partial.SampledClipCount} clip(s) have Granny SRT channels sampled by measured deviation, which carry no local bound, so no world bound is stated for them and they are not refused; their channel rows state the sampled deviation. True rest is restored for absent tracks. Qualified source parent arithmetic is completed before ideal output conversion; Blender executes identity basis times parent-inverse times its actual parent world. The bound includes every local source/clock/native-curve loss of the covered phases, hierarchy amplification and Float32 products, and the output root's component allowance verified before save. It covers independent clip playback, not action blending, skins, vertices or pixels. Raw source policies and controls remain retained."),
                        new ModelFidelityBounds(
                            "maximum absolute output-space world matrix-component error over rest and the certified clips",
                            "matrix-component", partial.MaximumAbsoluteComponentErrors[index],
                            partial.MaximumAbsoluteComponentErrors[index])));
                }
            }

            if (node.Role is { } role && role != SceneNodeRole.Transform)
            {
                rows.Add(Row(target, "role", ModelFidelityOutcome.Metadata, BlendReasonCodes.NodeRole,
                    F($"Role {role} kept as mt_role; the object is created like any other node.")));
            }

            if (node.Presentation is { } presentation)
            {
                rows.Add(Row(target, "presentation", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.PresentationProperties,
                    F(
                        $"Sky {presentation.IsSky}{(presentation.Flipbook is { } frame ? ", flipbook '" + Clip(frame.GroupIdentity) + "' frame " + frame.FrameIndex.ToString(CultureInfo.InvariantCulture) + " of " + frame.FrameCount.ToString(CultureInfo.InvariantCulture) : "")} kept as mt_presentation; offsets stay world-space under the scaled root.")));
            }

            if (node.Billboard is { } billboard)
            {
                if (BlendBillboardConstraints.ExtendedKind(billboard) is var typedKind &&
                    typedKind != BlendTypedBillboardKind.None)
                {
                    AddTypedBillboardRows(rows, target, billboard, typedKind);
                }
                else if (BlendBillboardConstraints.RequiresFacingLowering(billboard))
                {
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardUnresolved,
                        F(
                            $"The declared axis frame, reflection, distance fallback or roll has no supported extended construction for these directions and rules. No legacy facing constraint is substituted; the declaration remains in mt_billboard. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                }
                else if (billboard.Aim is not { } aim)
                {
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardUnresolved,
                        F(
                            $"Unresolved billboard mode {billboard.RawMode}: no constraint; the raw mode stays in mt_native. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                }
                else if (billboard.Rigid is not { } rigid)
                {
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardUnresolved,
                        F(
                            $"Billboard aim {aim} with an unresolved rotation policy: no constraint; the state stays in mt_native. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                }
                else if (!BillboardIsExact(billboard, aim, rigid, worlds[index]))
                {
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardApproximated,
                        F(
                            $"Aim {aim}, {(rigid ? "non-minimized" : "minimum-arc")} rotation{(billboard.LockedAxis is null ? "" : " with a locked axis")}: the importer approximates it with a damped or locked track, or cannot place it; the exact state stays in mt_billboard. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                }
                else
                {
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Converted,
                        BlendReasonCodes.BillboardConstraint,
                        F(
                            $"Aim {aim}, {(rigid ? "non-minimized" : "minimum-arc")} rotation{(billboard.LockedAxis is { } axis ? ", locked axis (" + axis.X.ToString("R", CultureInfo.InvariantCulture) + ", " + axis.Y.ToString("R", CultureInfo.InvariantCulture) + ", " + axis.Z.ToString("R", CultureInfo.InvariantCulture) + ")" : "")} as a constraint toward mt_billboard_target; the stored rest pose differs and the aim is reproduced at evaluation.")));
                }

                if (billboard.Anchor != Vector3.Zero)
                {
                    rows.Add(Row(target, "billboard/anchor", ModelFidelityOutcome.Converted,
                        BlendReasonCodes.BillboardAnchorConstraint,
                        F(
                            $"Anchor ({billboard.Anchor.X:R}, {billboard.Anchor.Y:R}, {billboard.Anchor.Z:R}) in document coordinates: the presentation child's first constraint, 'mt_billboard_anchor', is a COPY_LOCATION with offset in mt_root's custom space toward the empty '.mt_anchor' placed at the anchor under mt_root, so the facing anchor stays that document offset from the sampled node origin under any animated or camera-facing basis, in Blender's Float32 constraint arithmetic.")));
                }
            }
            else if (node.Presentation is { Billboard: not SceneBillboardMode.None } legacy)
            {
                rows.Add(Row(target, "billboard", ModelFidelityOutcome.Converted, BlendReasonCodes.BillboardConstraint,
                    F(
                        $"Legacy {legacy.Billboard} billboard as a constraint toward mt_billboard_target in the normalized +Y-up, +Z-front convention.")));
            }

            // The composition order matters only where a facing constraint may exist and something can animate under it;
            // an unconstrained camera-facing node's presentation child carries no facing and needs no order row.
            if (nativeLayout is null && nativeAnimation &&
                BlendBillboardConstraints.EmitsConstraint(node, worlds[index]))
            {
                rows.Add(Row(target, "presentation/animation-order", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.BillboardAnimationOrder,
                    "The node's controller object keeps its exact transform and every action; the camera-facing constraint is on its presentation child '.mt_facing', which Blender evaluates after the animated local transforms of the node and its ancestors and before the node's children and primitives. " +
                    BillboardSchedule(node.Billboard)));
            }
        }
    }

    /// <summary>Records implemented ideal facing separately from uncertified source, numerical and degenerate behavior.</summary>
    /// <param name="rows">The ordered report being built.</param>
    /// <param name="target">The exact source node.</param>
    /// <param name="billboard">The retained declaration and evidence.</param>
    /// <param name="kind">The implemented stock-constraint route.</param>
    private static void AddTypedBillboardRows(List<ModelFidelityRow> rows, SceneElementRef target,
        SceneBillboard billboard, BlendTypedBillboardKind kind)
    {
        var construction = kind switch
        {
            BlendTypedBillboardKind.NodeLocked =>
                "LOCKED_TRACK about the declared node axis, with live determinant-sign compensation",
            BlendTypedBillboardKind.DocumentLocked =>
                "DAMPED_TRACK toward the document-axis helper followed by LOCKED_TRACK toward the aim target",
            BlendTypedBillboardKind.PlaneNodeUp or BlendTypedBillboardKind.PositionNodeUp =>
                "LOCKED_TRACK followed by DAMPED_TRACK toward the aim target, using inherited node-up",
            BlendTypedBillboardKind.PlaneCamera =>
                "DAMPED_TRACK and LOCKED_TRACK toward two camera-frame helpers, without COPY_ROTATION",
            BlendTypedBillboardKind.PositionCameraSwung =>
                "a camera-frame DAMPED_TRACK/LOCKED_TRACK pair followed by DAMPED_TRACK toward the camera position",
            BlendTypedBillboardKind.PlaneFixedUp or BlendTypedBillboardKind.PositionFixedUp =>
                "document-up helper constraints followed by the declared facing direction",
            BlendTypedBillboardKind.PlaneMinimumArc or BlendTypedBillboardKind.PositionMinimumArc =>
                "DAMPED_TRACK from the inherited front toward the aim target",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var switching = billboard.PlaneFallbackCosine is not null || billboard.UnfacedDistanceSquared is not null
            ? " Declared cone and distance thresholds select constraint stacks with simple 0/1 influence drivers; no runtime Python callback or source-format constant is substituted."
            : "";
        var reflection = billboard.Reflection is null
            ? ""
            : " A separate local mirror follows facing and precedes pivot placement.";
        rows.Add(Row(target, "billboard", ModelFidelityOutcome.Converted, BlendReasonCodes.BillboardConstraint,
            F(
                $"Typed {kind}: {construction}.{switching}{reflection} The controller retains source transforms and actions; facing evaluates after its sampled world transform and before descendants. This constructs the ideal declared rule; separate evaluation rows retain its limits.")));
        rows.Add(Row(target, "billboard/evaluation", ModelFidelityOutcome.Degraded,
            BlendReasonCodes.BillboardEvaluationLimits,
            F(
                $"The stock constraints implement the declared ideal rule, but Blender Float32 arithmetic, nearly parallel axes, antipodal directions, zero or sheared bases, threshold-edge branch selection and source-specific degeneracies do not have a certified tighter bound here. Camera and source arithmetic premises are not inferred. Facing provenance: {billboard.FacingProvenance}; facing evidence excerpt (complete value retained in mt_billboard): {Clip(billboard.FacingEvidence ?? "(none)")}. PlaneFallbackEdge: {(billboard.PlaneFallbackEdge is { } edge ? edge.ToString("R", CultureInfo.InvariantCulture) : "undeclared")} radians is retained as reader evidence, not promoted to a Blender error certificate. The stated 180-degree orientation bound is the conservative worst case, not a rendered measurement."),
            BlendFidelityBounds.BillboardOrientation()));
    }

    /// <summary>Describes the source's declared scheduling evidence without inventing an engine-specific inference.</summary>
    /// <param name="billboard">The source rule, or null for a legacy presentation.</param>
    /// <returns>The schedule category and bounded evidence excerpt, or an explicit absence of an established source order.</returns>
    private static string BillboardSchedule(SceneBillboard? billboard)
    {
        return billboard is null
            ? "For a legacy presentation billboard the source engine's order is not established; facing fidelity remains separate from the Blender construction order."
            : F(
                  $"Source schedule provenance: {billboard.ScheduleProvenance}; source schedule evidence excerpt (complete value retained in mt_billboard): {Clip(billboard.ScheduleEvidence ?? "(none)")}. ") +
              (billboard.ScheduleProvenance is SceneValueProvenance.Authored or SceneValueProvenance.ReverseEngineered
                  ? "The adapter declares sampled local transforms, world composition, facing, then descendants; its evidence is retained independently from numerical validation."
                  : "The matching source order is not established by this declaration; no source-engine update schedule is inferred.");
    }

    /// <summary>One clip's Degraded row for a constrained camera-facing node whose inherited basis the clip changes.</summary>
    /// <param name="target">The clip.</param>
    /// <param name="document">The validated source.</param>
    /// <param name="effect">The node, and the nearest rotated node and non-uniformly scaled strict ancestor.</param>
    /// <param name="worlds">The document's rest worlds.</param>
    /// <returns>
    ///     A Degraded row with the hypothesis-free <see cref="BlendFidelityBounds.BillboardOrientation" /> bound, whose text
    ///     says what the node's constraint does with the animated basis (overrides it, turns a node-mapped lock axis with it,
    ///     or
    ///     tracks on top of it) and that the source's composition is not established.
    /// </returns>
    internal static ModelFidelityRow CameraFacingEffectRow(SceneElementRef target, ModelDocument document,
        BlendCameraFacingAnimationEffect effect, Matrix4x4[] worlds)
    {
        var node = document.Nodes[effect.Node];
        var world = worlds[effect.Node];
        var reach = effect.RotatedNode < 0 ? ""
            : effect.RotatedNode == effect.Node ? "rotates the node itself"
            : F($"rotates its ancestor node {effect.RotatedNode}");
        if (effect.ScaledAncestor >= 0)
        {
            reach += (reach.Length == 0 ? "" : " and ") +
                     F($"scales its ancestor node {effect.ScaledAncestor} non-uniformly");
        }

        var typedKind = node.Billboard is { } source
            ? BlendBillboardConstraints.ExtendedKind(source)
            : BlendTypedBillboardKind.None;
        var consequence = typedKind != BlendTypedBillboardKind.None
            ? F(
                $"Its version-six {typedKind} stock-constraint stack evaluates the sampled basis before descendant placement. Camera-frame, fixed-up and document-lock branches rebuild the frame; node-up, node-lock and minimum-arc branches retain their declared dependence on that basis. Any declared unfaced-distance branch retains the original basis. Near-singular or sheared bases and source-specific numerical behavior remain uncertified.")
            : BlendBillboardConstraints.ReplacesRotation(node, world)
                ? "Its presentation child's facing constraint (a legacy billboard's COPY_ROTATION, or a typed COPY_ROTATION or TRACK_TO) replaces the inherited rotation and keeps only per-axis scale magnitudes, so in Blender that animation moves and scales the card but never turns it, and any skew from an ancestor's non-uniform scale is discarded; the track itself is overridden by the facing."
                : node.Billboard is { } billboard && BlendBillboardConstraints.MayLockTrack(billboard, world)
                    ? "Its locked axis is mapped into the node frame at the rest pose (a LOCKED_TRACK about a node axis), so the animation turns the lock axis with the node: a node-local reading of an axis the source declares in document coordinates, whose frame is not established."
                    : "Its presentation child's DAMPED_TRACK applies on top of the inherited orientation, so the animation still turns the card about its tracked axis.";
        return Row(target, F($"animation/camera-facing/{effect.Node}"), ModelFidelityOutcome.Degraded,
            BlendReasonCodes.BillboardAnimatedBasis,
            F(
                $"Camera-facing node {effect.Node} ('{Clip(node.Name)}'): the clip {reach}. {consequence} {BillboardSchedule(node.Billboard)} Until the relevant basis and numerical behavior have a tighter certificate, orientation can differ by up to 180 degrees, the conservative worst-case bound; the controller retains its exact translation curve."),
            BlendFidelityBounds.BillboardOrientation());
    }

    /// <summary>Describes the actual authored-TRS, direct-matrix or decomposed static layout selected by the importer.</summary>
    /// <param name="target">The exact original node identity.</param>
    /// <param name="node">Its unchanged local declaration.</param>
    /// <param name="directMatrixLayout">
    ///     Whether native animation or a certified native hierarchy selects evaluation layout
    ///     four.
    /// </param>
    /// <param name="certifiedNativeHierarchy">
    ///     Whether every rest/clip phase uses the certified complete-matrix layout,
    ///     retaining authored TRS as metadata.
    /// </param>
    /// <returns>The corresponding local-transform fidelity row.</returns>
    private static ModelFidelityRow TransformRow(SceneElementRef target, SceneNode node, bool directMatrixLayout,
        bool certifiedNativeHierarchy)
    {
        if (certifiedNativeHierarchy && node.LocalTrs is not null)
        {
            return Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix,
                "The exact authored local matrix is stored in the object's native parent-inverse matrix with identity local components. Original translation, rotation and scale remain in the manifest and saved source metadata; no component, Euler or basis animation is admitted by this hierarchy profile.");
        }

        if (node.LocalTrs is { } trs)
        {
            return trs.Scale.X < 0 || trs.Scale.Y < 0 || trs.Scale.Z < 0
                ? Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeReflection,
                    F(
                        $"Authored scale ({trs.Scale.X:R}, {trs.Scale.Y:R}, {trs.Scale.Z:R}) carries a reflection as negative object scale."))
                : Row(target, "transform", ModelFidelityOutcome.Exact, BlendReasonCodes.NodeTrs,
                    "Authored translation, rotation and scale set directly.");
        }

        // A camera-facing node keeps its decomposed controller in every package version: its facing constraint must see an
        // unsheared basis, so a shear residual stays on the constant pivot empty below the constraint (as in a static package).
        var facing = BlendBillboardConstraints.IsCameraFacing(node);
        if (directMatrixLayout && !facing)
        {
            return Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix,
                "The complete affine matrix is stored in the object's native parent-inverse matrix with identity local components, retaining shear, reflection and singular scale.");
        }

        var m = node.LocalTransform;
        double[] r1 = [m.M11, m.M12, m.M13];
        double[] r2 = [m.M21, m.M22, m.M23];
        double[] r3 = [m.M31, m.M32, m.M33];
        var determinant = r1[0] * (r2[1] * r3[2] - r2[2] * r3[1]) - r1[1] * (r2[0] * r3[2] - r2[2] * r3[0]) +
                          r1[2] * (r2[0] * r3[1] - r2[1] * r3[0]);
        if (determinant < 0)
        {
            return Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeReflection,
                "Authored matrix with a negative determinant carries its reflection as negative object scale.");
        }

        return HasShear(r1, r2) || HasShear(r1, r3) || HasShear(r2, r3)
            ? Row(target, "transform", ModelFidelityOutcome.Exact, BlendReasonCodes.NodeShearParentInverse,
                facing
                    ? "Authored matrix with shear on a camera-facing node: the controller holds its decomposed translation, rotation and scale, and the shear residual is applied through the matrix_parent_inverse of the constant pivot empty '.mt_pivot' below the presentation child's facing constraint, which no action keys."
                    : "Authored matrix with shear applied through the children's matrix_parent_inverse.")
            : Row(target, "transform", ModelFidelityOutcome.Exact, BlendReasonCodes.NodeMatrix,
                facing
                    ? "Authored matrix without shear or reflection set as the camera-facing controller's decomposed local transform."
                    : "Authored matrix without shear or reflection set as the local matrix.");
    }

    /// <summary>Tests two three-component rows for nonorthogonality using a relative 1e-6 dot-product threshold.</summary>
    /// <remarks>Zero-length rows return false; callers supply arrays with at least three components.</remarks>
    private static bool HasShear(double[] a, double[] b)
    {
        var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        var scale = Math.Sqrt((a[0] * a[0] + a[1] * a[1] + a[2] * a[2]) * (b[0] * b[0] + b[1] * b[1] + b[2] * b[2]));
        return scale > 0 && Math.Abs(dot) > 1e-6 * scale;
    }

    /// <summary>Whether <c>Python/import_model.py</c> reproduces this billboard's aim exactly.</summary>
    /// <remarks>
    ///     Mirrors <c>_typed_billboard_constraints</c>. Exact: a camera-position billboard whose locked axis, taken
    ///     into node space, lies on a node axis other than the front (a locked track); a rigid camera-plane billboard with the
    ///     default +Z front and +Y up (a world-space rotation copy); and a rigid camera-position billboard with axis-aligned
    ///     front and up, a positive up not parallel to the front and a fixed-up roll (a track-to constraint). Everything else
    ///     the importer builds is a damped-track approximation or no constraint.
    /// </remarks>
    private static bool BillboardIsExact(SceneBillboard billboard, SceneBillboardAim aim, bool rigid, Matrix4x4 world)
    {
        if (billboard.Front is not { } declaredFront || billboard.Up is not { } declaredUp)
        {
            return false;
        }

        var front = BlendBillboardConstraints.AxisOf(declaredFront);
        var up = BlendBillboardConstraints.AxisOf(declaredUp);
        if (front is null || up is null)
        {
            return false;
        }

        if (billboard.LockedAxis is { } locked)
        {
            if (aim != SceneBillboardAim.CameraPosition || !Matrix4x4.Invert(world, out var inverse))
            {
                return false;
            }

            var lockedAxis = BlendBillboardConstraints.AxisOf(Vector3.TransformNormal(locked, inverse));
            return lockedAxis is not null && lockedAxis.Value.Axis != front.Value.Axis;
        }

        if (!rigid)
        {
            return false;
        }

        return aim switch
        {
            SceneBillboardAim.CameraPlane => front == (2, 1) && up == (1, 1),
            SceneBillboardAim.CameraPosition => up.Value.Sign > 0 && up.Value.Axis != front.Value.Axis
                                                                  && billboard.Roll == SceneBillboardRoll.FixedUp,
            _ => false
        };
    }

    /// <summary>Document-space world matrices (row-vector convention, no output root), parents before children.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <returns>One rest world per node, also used by the camera-facing animation qualification.</returns>
    internal static Matrix4x4[] WorldMatrices(ModelDocument document)
    {
        var parent = new int[document.Nodes.Count];
        Array.Fill(parent, -1);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            foreach (var child in document.Nodes[index].Children)
            {
                parent[child] = index;
            }
        }

        var worlds = new Matrix4x4[document.Nodes.Count];
        var done = new bool[document.Nodes.Count];
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            Resolve(index);
        }

        return worlds;

        // <summary>Memoizes one rest world matrix, resolving its parent first under the row-vector convention.</summary>
        // <remarks>Captures the validated acyclic hierarchy and shared parent, world and completion arrays.</remarks>
        Matrix4x4 Resolve(int node)
        {
            if (done[node])
            {
                return worlds[node];
            }

            var local = document.Nodes[node].LocalTransform;
            worlds[node] = parent[node] < 0 ? local : local * Resolve(parent[node]);
            done[node] = true;
            return worlds[node];
        }
    }
}
