// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Complete original-placement geometry bounds for one original phase and its final native candidates.</summary>
/// <param name="AnimationIndex">Null identifies true rest; every integer retains its exact original clip index.</param>
/// <param name="VertexCount">Original vertices across all node/primitive placements, including shared mesh instances.</param>
/// <param name="MaximumPositionError">Finite outward position bound in output meters, within the fixed scaled limit.</param>
/// <param name="MaximumNormalErrorDegrees">Finite outward direction bound within the fixed angular limit.</param>
/// <param name="MaximumRawNormalLengthChange">Original stored normal amplitude versus unit length, reported independently.</param>
/// <param name="UndefinedZeroNormalCount">Largest number of explicit stored-zero normal pairs in an accepted phase window.</param>
/// <remarks>
///     Accepted diagnostic points may conservatively increase these maxima. Rejected attempts and previous
///     native candidates never contribute. Geometry bounds do not certify tangents, materials, lighting or pixels.
/// </remarks>
internal sealed record BlendNativeSceneGeometryPhase(
    int? AnimationIndex,
    int VertexCount,
    double MaximumPositionError,
    double MaximumNormalErrorDegrees,
    double MaximumRawNormalLengthChange,
    int UndefinedZeroNormalCount);
