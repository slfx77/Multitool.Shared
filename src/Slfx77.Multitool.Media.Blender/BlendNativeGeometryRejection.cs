// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains the first already measured excessive vertex bound without claiming complete primitive evidence.</summary>
/// <param name="IsNormal">Whether the refused bound measures normal direction in degrees rather than position.</param>
/// <param name="Bound">The finite conservative bound that caused the unchanged early refusal.</param>
/// <param name="Limit">The applicable unchanged admission limit in the same units.</param>
/// <param name="Position">The same vertex's already computed position diagnostic, including its original vertex index.</param>
/// <remarks>This fixed-size diagnostic retains no source, palette or array and performs no additional geometry evaluation.</remarks>
internal readonly record struct BlendNativeGeometryRejection(
    bool IsNormal,
    double Bound,
    double Limit,
    BlendNativePositionDiagnostic Position);
