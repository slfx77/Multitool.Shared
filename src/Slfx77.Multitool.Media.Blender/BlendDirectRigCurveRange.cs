// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses raw stored F-curve components, with explicit loss of native Bezier time correlation.</summary>
/// <remarks>Quaternion components remain unnormalized WXYZ. A finite enclosure is not a pose,
/// hierarchy, source-equivalence or complete geometry certificate. Refused results have no components.</remarks>
internal sealed record BlendDirectRigCurveRange(IReadOnlyList<SceneClockInterval> Components,
    bool UsesWholeBezierSegments, bool IncludesBezierFailureZero, string? Refusal)
{
    /// <summary>Whether every component has a finite conservative native scalar enclosure.</summary>
    internal bool IsBounded => Refusal is null;
}
