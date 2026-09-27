// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Restates which camera-facing constraint the importer builds, so admission and fidelity rows agree with it.</summary>
/// <remarks>Mirrors <c>_typed_billboard_constraints</c>, <c>_legacy_billboard_constraints</c> and <c>_axis</c> in
/// <c>Python/import_model.py</c>. The importer puts the constraint on a node's presentation child
/// (<c>&lt;name&gt;.mt_facing</c>), never on the node's controller object. The shared vector file
/// <c>tests/Slfx77.Multitool.Media.Blender.Tests/Python/billboard_constraint_vectors.json</c> pins this restatement and the
/// importer's builder to the same table.</remarks>
internal static class BlendBillboardConstraints
{
    /// <summary>Whether explicit semantics require the extended facing construction, which this importer has not adopted.</summary>
    /// <param name="billboard">The complete retained source declaration.</param>
    /// <returns>True when a legacy constraint would discard an axis frame, reflection, fallback or roll rule.</returns>
    internal static bool RequiresFacingLowering(SceneBillboard billboard) =>
        billboard.LockedAxisFrame is not null || billboard.Reflection is not null ||
        billboard.PlaneFallbackCosine is not null || billboard.UnfacedDistanceSquared is not null ||
        billboard.Roll is SceneBillboardRoll.NodeUp or SceneBillboardRoll.CameraSwung;

    /// <summary>Whether a node is camera-facing: a typed billboard, or a legacy presentation billboard other than none.</summary>
    /// <param name="node">The validated source node.</param>
    /// <returns>True when the importer splits the node into a controller object and a presentation child.</returns>
    internal static bool IsCameraFacing(SceneNode node) =>
        node.Billboard is not null || node.Presentation is { Billboard: not SceneBillboardMode.None };

    /// <summary>Whether the importer may build a facing constraint for a node's presentation child.</summary>
    /// <param name="node">The validated source node.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>True for a legacy billboard, or a typed billboard whose <see cref="Typed"/> kind is not none (an
    /// <see cref="BlendBillboardConstraintKind.Undetermined"/> kind counts, conservatively); false for a node that is not
    /// camera-facing.</returns>
    internal static bool EmitsConstraint(SceneNode node, Matrix4x4 world) =>
        node.Billboard is { } billboard
            ? Typed(billboard, world) != BlendBillboardConstraintKind.None
            : node.Presentation is { Billboard: not SceneBillboardMode.None };

    /// <summary>Whether the node's facing constraint discards the rotation its presentation child inherits: the legacy
    /// camera plane (<c>COPY_ROTATION</c> REPLACE), the legacy axial billboard (a <c>COPY_ROTATION</c> REPLACE reset to the
    /// root before its locked track), and the typed <c>COPY_ROTATION</c> and <c>TRACK_TO</c> kinds, which rebuild the
    /// orientation from the target and keep only per-axis scale magnitudes.</summary>
    /// <param name="node">The validated source node.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>False for a damped or locked track (they turn the inherited orientation), for an undetermined kind and for a
    /// node with no constraint.</returns>
    internal static bool ReplacesRotation(SceneNode node, Matrix4x4 world) =>
        node.Billboard is { } billboard
            ? Typed(billboard, world) is BlendBillboardConstraintKind.CopyRotation or BlendBillboardConstraintKind.TrackTo
            : node.Presentation is { Billboard: not SceneBillboardMode.None };

    /// <summary>The constraint the importer builds for a typed billboard.</summary>
    /// <param name="billboard">The exact source billboard.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>The kind; <see cref="BlendBillboardConstraintKind.None"/> exactly where the importer adds no constraint, and
    /// <see cref="BlendBillboardConstraintKind.Undetermined"/> for a locked axis on a singular world, where the importer's
    /// Float32 <c>inverted_safe</c> decides whether a locked track exists.</returns>
    internal static BlendBillboardConstraintKind Typed(SceneBillboard billboard, Matrix4x4 world)
    {
        if (RequiresFacingLowering(billboard)) return BlendBillboardConstraintKind.None;
        if (billboard.Aim is not { } aim || billboard.Rigid is not { } rigid) return BlendBillboardConstraintKind.None;
        if (billboard.Front is not { } declaredFront || billboard.Up is not { } declaredUp) return BlendBillboardConstraintKind.None;
        if (AxisOf(declaredFront) is not { } front || AxisOf(declaredUp) is not { } up) return BlendBillboardConstraintKind.None;
        if (billboard.LockedAxis is { } locked)
        {
            if (!Matrix4x4.Invert(world, out var inverse)) return BlendBillboardConstraintKind.Undetermined;
            return AxisOf(Vector3.TransformNormal(locked, inverse)) is { } lockedAxis && lockedAxis.Axis != front.Axis
                ? BlendBillboardConstraintKind.LockedTrack
                : BlendBillboardConstraintKind.None;
        }
        if (aim == SceneBillboardAim.CameraPosition && rigid)
        {
            if (billboard.Roll is null) return BlendBillboardConstraintKind.None;
            return up.Sign < 0 || up.Axis == front.Axis ? BlendBillboardConstraintKind.DampedTrack : BlendBillboardConstraintKind.TrackTo;
        }
        return aim == SceneBillboardAim.CameraPlane && rigid && front == (2, 1) && up == (1, 1)
            ? BlendBillboardConstraintKind.CopyRotation
            : BlendBillboardConstraintKind.DampedTrack;
    }

    /// <summary>Whether the importer may build a locked track whose lock axis is an owner (node) axis.</summary>
    /// <param name="billboard">The exact source billboard.</param>
    /// <param name="world">The node's document-space rest world (row-vector convention, no output root).</param>
    /// <returns>True when <see cref="Typed"/> is <see cref="BlendBillboardConstraintKind.LockedTrack"/> or
    /// <see cref="BlendBillboardConstraintKind.Undetermined"/> (a singular world, conservatively).</returns>
    internal static bool MayLockTrack(SceneBillboard billboard, Matrix4x4 world) =>
        Typed(billboard, world) is BlendBillboardConstraintKind.LockedTrack or BlendBillboardConstraintKind.Undetermined;

    /// <summary>The axis index and sign when a direction lies on one coordinate axis after normalization (the other two
    /// components within 1e-6, as the importer tests), else null.</summary>
    /// <param name="direction">The direction to classify.</param>
    /// <returns>(0, 1, 2 for X, Y, Z; +1 or -1), or null for a zero, nonfinite or oblique direction.</returns>
    internal static (int Axis, int Sign)? AxisOf(Vector3 direction)
    {
        var length = direction.Length();
        if (!(length > 0) || !float.IsFinite(length)) return null;
        var unit = direction / length;
        var components = new[] { unit.X, unit.Y, unit.Z };
        for (var axis = 0; axis < 3; axis++)
        {
            var others = Enumerable.Range(0, 3).Where(other => other != axis).Max(other => Math.Abs(components[other]));
            if (others <= 1e-6f) return (axis, components[axis] > 0 ? 1 : -1);
        }
        return null;
    }
}
