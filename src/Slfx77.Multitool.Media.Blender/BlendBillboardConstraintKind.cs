// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     The constraint <c>Python/import_model.py</c> builds for one typed billboard (
///     <c>_typed_billboard_constraints</c>).
/// </summary>
internal enum BlendBillboardConstraintKind
{
    /// <summary>No constraint: the aim, rotation policy, front, up or roll is unresolved, or an axis cannot be placed.</summary>
    None,

    /// <summary>A <c>LOCKED_TRACK</c> about the node axis that the declared locked axis maps to.</summary>
    LockedTrack,

    /// <summary>A <c>DAMPED_TRACK</c> of the front axis (minimum-arc tracking, or an approximation of a rigid rule).</summary>
    DampedTrack,

    /// <summary>A <c>TRACK_TO</c> of the front axis with an up axis (rigid camera-position aim).</summary>
    TrackTo,

    /// <summary>A world-space <c>COPY_ROTATION</c> of the target (rigid camera-plane aim, default +Z front and +Y up).</summary>
    CopyRotation,

    /// <summary>
    ///     A locked axis on a singular rest world: the axis has no node-space image here, while the importer's Float32
    ///     <c>inverted_safe</c> may still place a <c>LOCKED_TRACK</c>, so whether a constraint exists is not determined. Every
    ///     consumer treats it as a possible locked track (conservative for the fidelity report).
    /// </summary>
    Undetermined
}
