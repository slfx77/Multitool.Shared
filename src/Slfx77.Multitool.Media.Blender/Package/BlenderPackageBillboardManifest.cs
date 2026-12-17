// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     Exact source billboard state in the document's source basis; the script builds constraints from it and keeps
///     it in <c>mt_billboard</c>.
/// </summary>
/// <param name="Aim">The <c>SceneBillboardAim</c> member name, or null for an unresolved raw mode.</param>
/// <param name="LockedAxis">The exact optional rotation axis (x, y, z), magnitude preserved.</param>
/// <param name="Rigid">True for non-minimized rotation, false for minimum-arc rotation, null when unresolved.</param>
/// <param name="Pivot">The node-local point mapped to the facing anchor.</param>
/// <param name="Anchor">The document-coordinate offset from the node origin to the facing anchor.</param>
/// <param name="RawMode">The uninterpreted source mode number, or null.</param>
/// <param name="Front">The exact source front direction, or null when not established.</param>
/// <param name="Up">The exact source up direction used by the roll rule, or null.</param>
/// <param name="Roll">The <c>SceneBillboardRoll</c> member name, or null when absent or unresolved.</param>
public sealed record BlenderPackageBillboardManifest(
    string? Aim,
    IReadOnlyList<float>? LockedAxis,
    bool? Rigid,
    IReadOnlyList<float> Pivot,
    IReadOnlyList<float> Anchor,
    ulong? RawMode,
    IReadOnlyList<float>? Front,
    IReadOnlyList<float>? Up,
    string? Roll)
{
    /// <summary>The declared lock frame, or null when the source has not established it.</summary>
    public string? LockedAxisFrame { get; init; }

    /// <summary>The source-local reflection-plane normal, retained without normalization.</summary>
    public IReadOnlyList<float>? Reflection { get; init; }

    /// <summary>The source's camera-plane fallback cosine, without invented arithmetic margins.</summary>
    public double? PlaneFallbackCosine { get; init; }

    /// <summary>The squared anchor-to-camera distance below which facing is skipped.</summary>
    public double? UnfacedDistanceSquared { get; init; }

    /// <summary>An optional reader-established fallback-edge bound in radians.</summary>
    public double? PlaneFallbackEdge { get; init; }

    /// <summary>The declared facing provenance, omitted for Unknown.</summary>
    public string? FacingProvenance { get; init; }

    /// <summary>Verbatim source/platform evidence for facing.</summary>
    public string? FacingEvidence { get; init; }

    /// <summary>The declared evaluation-order provenance, omitted for Unknown.</summary>
    public string? ScheduleProvenance { get; init; }

    /// <summary>Verbatim source/platform evidence for evaluation order.</summary>
    public string? ScheduleEvidence { get; init; }

    /// <summary>The source occurrence's pre-facing rest-world scalar and evidence, retained as metadata only.</summary>
    public BlenderPackageBillboardSourceScaleManifest? SourceScale { get; init; }
}
