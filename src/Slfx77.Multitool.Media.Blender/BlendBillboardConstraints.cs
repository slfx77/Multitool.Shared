// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Restates which camera-facing constraint the importer builds, so admission and fidelity rows agree with it.</summary>
/// <remarks>
///     Mirrors <c>_typed_billboard_constraints</c>, <c>_legacy_billboard_constraints</c> and <c>_axis</c> in
///     <c>Python/import_model.py</c>. The importer puts the constraint on a node's presentation child
///     (<c>&lt;name&gt;.mt_facing</c>), never on the node's controller object. The shared vector file
///     <c>tests/Slfx77.Multitool.Media.Blender.Tests/Python/billboard_constraint_vectors.json</c> pins this restatement
///     and the
///     importer's builder to the same table.
/// </remarks>
internal static class BlendBillboardConstraints
{
    /// <summary>Whether explicit semantics require the extended package schema rather than a legacy declaration.</summary>
    /// <param name="billboard">The complete retained source declaration.</param>
    /// <returns>True when a legacy constraint would discard an axis frame, reflection, fallback or roll rule.</returns>
    internal static bool RequiresFacingLowering(SceneBillboard billboard)
    {
        return billboard.LockedAxisFrame is not null || billboard.Reflection is not null ||
               billboard.PlaneFallbackCosine is not null || billboard.UnfacedDistanceSquared is not null ||
               billboard.Roll is SceneBillboardRoll.NodeUp or SceneBillboardRoll.CameraSwung;
    }

    /// <summary>
    ///     Classifies the declared facing rule for version-six stock constraints without inferring missing source
    ///     semantics.
    /// </summary>
    /// <param name="billboard">The exact source declaration; provenance never changes the selected construction.</param>
    /// <returns>The implemented construction, or none for unresolved or unsupported directions and rules.</returns>
    internal static BlendTypedBillboardKind ExtendedKind(SceneBillboard billboard)
    {
        if (billboard.Aim is not { } aim || billboard.Rigid is not { } rigid ||
            billboard.Front is not { } declaredFront || AxisOf(declaredFront) is not { } front ||
            (billboard.Reflection is { } reflection && AxisOf(reflection) is null))
        {
            return BlendTypedBillboardKind.None;
        }

        if (billboard.LockedAxis is { } locked)
        {
            if (billboard.LockedAxisFrame == SceneBillboardAxisFrame.Node)
            {
                return AxisOf(locked) is { } axis && axis.Axis != front.Axis
                    ? BlendTypedBillboardKind.NodeLocked
                    : BlendTypedBillboardKind.None;
            }

            return billboard.LockedAxisFrame == SceneBillboardAxisFrame.Document &&
                   billboard.Up is { } lockedUp && AxisOf(lockedUp) is { } upAxis && upAxis.Axis != front.Axis
                ? BlendTypedBillboardKind.DocumentLocked
                : BlendTypedBillboardKind.None;
        }

        if (!rigid)
        {
            return aim == SceneBillboardAim.CameraPlane
                ? BlendTypedBillboardKind.PlaneMinimumArc
                : BlendTypedBillboardKind.PositionMinimumArc;
        }

        if (billboard.Up is not { } declaredUp || AxisOf(declaredUp) is not { } up || up.Axis == front.Axis)
        {
            return BlendTypedBillboardKind.None;
        }

        return (aim, billboard.Roll) switch
        {
            (SceneBillboardAim.CameraPlane, SceneBillboardRoll.NodeUp) => BlendTypedBillboardKind.PlaneNodeUp,
            (SceneBillboardAim.CameraPosition, SceneBillboardRoll.NodeUp) => BlendTypedBillboardKind.PositionNodeUp,
            (SceneBillboardAim.CameraPlane, SceneBillboardRoll.Camera) => BlendTypedBillboardKind.PlaneCamera,
            (SceneBillboardAim.CameraPosition, SceneBillboardRoll.CameraSwung) => BlendTypedBillboardKind
                .PositionCameraSwung,
            (SceneBillboardAim.CameraPlane, SceneBillboardRoll.FixedUp) => BlendTypedBillboardKind.PlaneFixedUp,
            (SceneBillboardAim.CameraPosition, SceneBillboardRoll.FixedUp) => BlendTypedBillboardKind.PositionFixedUp,
            _ => BlendTypedBillboardKind.None
        };
    }

    /// <summary>Whether a node is camera-facing: a typed billboard, or a legacy presentation billboard other than none.</summary>
    /// <param name="node">The validated source node.</param>
    /// <returns>True when the importer splits the node into a controller object and a presentation child.</returns>
    internal static bool IsCameraFacing(SceneNode node)
    {
        return node.Billboard is not null || node.Presentation is { Billboard: not SceneBillboardMode.None };
    }

    /// <summary>Whether the importer may build a facing constraint for a node's presentation child.</summary>
    /// <param name="node">The validated source node.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>
    ///     True for a legacy billboard or supported <see cref="ExtendedKind" />, or a typed fallback whose
    ///     <see cref="Typed" /> kind is not none (an
    ///     <see cref="BlendBillboardConstraintKind.Undetermined" /> kind counts, conservatively); false for a node that is not
    ///     camera-facing.
    /// </returns>
    internal static bool EmitsConstraint(SceneNode node, Matrix4x4 world)
    {
        return node.Billboard is { } billboard
            ? ExtendedKind(billboard) != BlendTypedBillboardKind.None ||
              Typed(billboard, world) != BlendBillboardConstraintKind.None
            : node.Presentation is { Billboard: not SceneBillboardMode.None };
    }

    /// <summary>
    ///     Whether the node's facing constraint discards the rotation its presentation child inherits: the legacy
    ///     camera plane (<c>COPY_ROTATION</c> REPLACE), the legacy axial billboard (a <c>COPY_ROTATION</c> REPLACE reset to
    ///     the
    ///     root before its locked track), or typed camera, fixed-up and document-lock frame replacements. A positive
    ///     unfaced-distance threshold prevents an unconditional replacement claim.
    /// </summary>
    /// <param name="node">The validated source node.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>False for inherited node-up, node-lock, minimum-arc, near-camera preservation and undetermined rules.</returns>
    internal static bool ReplacesRotation(SceneNode node, Matrix4x4 world)
    {
        if (node.Billboard is not { } billboard)
        {
            return node.Presentation is { Billboard: not SceneBillboardMode.None };
        }

        var kind = ExtendedKind(billboard);
        if (kind == BlendTypedBillboardKind.None)
        {
            return Typed(billboard, world) is BlendBillboardConstraintKind.CopyRotation
                or BlendBillboardConstraintKind.TrackTo;
        }

        return !(billboard.UnfacedDistanceSquared > 0) && kind is
            BlendTypedBillboardKind.DocumentLocked or BlendTypedBillboardKind.PlaneCamera or
            BlendTypedBillboardKind.PositionCameraSwung or BlendTypedBillboardKind.PlaneFixedUp
            or BlendTypedBillboardKind.PositionFixedUp;
    }

    /// <summary>The preserved version-two-through-five typed construction, also used as the version-six fallback.</summary>
    /// <param name="billboard">The exact source billboard.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>
    ///     The kind; <see cref="BlendBillboardConstraintKind.None" /> exactly where the importer adds no constraint, and
    ///     <see cref="BlendBillboardConstraintKind.Undetermined" /> for a locked axis on a singular world, where the
    ///     importer's
    ///     Float32 <c>inverted_safe</c> decides whether a locked track exists.
    /// </returns>
    internal static BlendBillboardConstraintKind Typed(SceneBillboard billboard, Matrix4x4 world)
    {
        if (RequiresFacingLowering(billboard))
        {
            return BlendBillboardConstraintKind.None;
        }

        if (billboard.Aim is not { } aim || billboard.Rigid is not { } rigid)
        {
            return BlendBillboardConstraintKind.None;
        }

        if (billboard.Front is not { } declaredFront || billboard.Up is not { } declaredUp)
        {
            return BlendBillboardConstraintKind.None;
        }

        if (AxisOf(declaredFront) is not { } front || AxisOf(declaredUp) is not { } up)
        {
            return BlendBillboardConstraintKind.None;
        }

        if (billboard.LockedAxis is { } locked)
        {
            if (!Matrix4x4.Invert(world, out var inverse))
            {
                return BlendBillboardConstraintKind.Undetermined;
            }

            return AxisOf(Vector3.TransformNormal(locked, inverse)) is { } lockedAxis && lockedAxis.Axis != front.Axis
                ? BlendBillboardConstraintKind.LockedTrack
                : BlendBillboardConstraintKind.None;
        }

        if (aim == SceneBillboardAim.CameraPosition && rigid)
        {
            if (billboard.Roll is null)
            {
                return BlendBillboardConstraintKind.None;
            }

            return up.Sign < 0 || up.Axis == front.Axis
                ? BlendBillboardConstraintKind.DampedTrack
                : BlendBillboardConstraintKind.TrackTo;
        }

        return aim == SceneBillboardAim.CameraPlane && rigid && front == (2, 1) && up == (1, 1)
            ? BlendBillboardConstraintKind.CopyRotation
            : BlendBillboardConstraintKind.DampedTrack;
    }

    /// <summary>Whether the importer may build a locked track whose lock axis is an owner (node) axis.</summary>
    /// <param name="billboard">The exact source billboard.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>
    ///     True for an explicit node-frame lock, or when the preserved <see cref="Typed" /> fallback is
    ///     <see cref="BlendBillboardConstraintKind.LockedTrack" /> or
    ///     <see cref="BlendBillboardConstraintKind.Undetermined" /> (a singular world, conservatively).
    /// </returns>
    internal static bool MayLockTrack(SceneBillboard billboard, Matrix4x4 world)
    {
        return ExtendedKind(billboard) == BlendTypedBillboardKind.NodeLocked ||
               (ExtendedKind(billboard) == BlendTypedBillboardKind.None &&
                Typed(billboard, world) is BlendBillboardConstraintKind.LockedTrack
                    or BlendBillboardConstraintKind.Undetermined);
    }

    /// <summary>
    ///     The axis index and sign when a direction lies on one coordinate axis after normalization (the other two
    ///     components within 1e-6, as the importer tests), else null.
    /// </summary>
    /// <param name="direction">The direction to classify.</param>
    /// <returns>(0, 1, 2 for X, Y, Z; +1 or -1), or null for a zero, nonfinite or oblique direction.</returns>
    internal static (int Axis, int Sign)? AxisOf(Vector3 direction)
    {
        var length = direction.Length();
        if (!(length > 0) || !float.IsFinite(length))
        {
            return null;
        }

        var unit = direction / length;
        var components = new[] { unit.X, unit.Y, unit.Z };
        for (var axis = 0; axis < 3; axis++)
        {
            var others = Enumerable.Range(0, 3).Where(other => other != axis).Max(other => Math.Abs(components[other]));
            if (others <= 1e-6f)
            {
                return (axis, components[axis] > 0 ? 1 : -1);
            }
        }

        return null;
    }
}
