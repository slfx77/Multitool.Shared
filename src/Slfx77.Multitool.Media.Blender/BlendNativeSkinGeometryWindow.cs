// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Complete original-vertex skin geometry maxima for one exact prepared source and destination window.</summary>
/// <param name="VertexCount">Every original vertex visited, including vertices after an excessive earlier error.</param>
/// <param name="MaximumPositionError">Outward Euclidean displacement in the window's output coordinate units.</param>
/// <param name="MaximumNormalErrorDegrees">Outward authored-normal direction difference after each side's output map.</param>
/// <param name="MaximumRawNormalLengthChange">
///     Original raw document-space normal length versus unit length, reported
///     separately.
/// </param>
/// <param name="UndefinedZeroNormalCount">
///     Vertices where both original and written normals are exactly zero, with
///     undefined direction.
/// </param>
/// <remarks>
///     This record is conditional on measured static armature factors. It does not certify other primitives,
///     complete clips, generated normals, morphs, tangents, material lighting or pixels.
/// </remarks>
internal sealed record BlendNativeSkinGeometryWindow(
    int VertexCount,
    double MaximumPositionError,
    double MaximumNormalErrorDegrees,
    double MaximumRawNormalLengthChange,
    int UndefinedZeroNormalCount)
{
    /// <summary>One maximum original vertex's comparison operands, absent only for an empty primitive.</summary>
    internal BlendNativePositionDiagnostic? PositionDiagnostic { get; init; }
}
