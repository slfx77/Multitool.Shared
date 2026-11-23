// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains one maximum vertex's dominant-axis operands without retaining a scene, palette or per-vertex array.</summary>
/// <param name="Vertex">Original vertex index within its primitive.</param>
/// <param name="Axis">Output comparison-space axis, zero through two.</param>
/// <param name="Source">Source position range, or the explicitly identified reference-relative error range.</param>
/// <param name="Destination">Destination position range, or its reference-relative error range.</param>
/// <param name="AxisBound">The unchanged certificate's absolute displacement bound on this axis.</param>
/// <param name="ReferenceRelative">Whether the ranges describe errors about a common reference rather than positions.</param>
/// <remarks>
///     Diagnostic only: these operands do not establish measured displacement or replace admission evidence.
///     The optional fixed-size armature stages and this value fit within the existing 16 KiB query reservation;
///     only the current primitive and scene maximum survive a vertex query.
/// </remarks>
internal readonly record struct BlendNativePositionDiagnostic(
    int Vertex,
    int Axis,
    B Source,
    B Destination,
    double AxisBound,
    bool ReferenceRelative)
{
    /// <summary>One influencing channel's local stage context, distinct from this diagnostic's output-space axis.</summary>
    internal BlendArmaturePointDiagnostic? Armature { get; init; }

    /// <summary>Copies the dominant axis's existing rigid error allowances without re-evaluating the point or hierarchy.</summary>
    internal static BlendNativePositionDiagnostic FromRigid(int vertex, SceneHierarchyPositionError error)
    {
        var axis = 0;
        for (var candidate = 1; candidate < 3; candidate++)
        {
            if (error.MaximumAbsoluteAxisErrors[candidate] > error.MaximumAbsoluteAxisErrors[axis])
            {
                axis = candidate;
            }
        }

        var source = error.SourceArithmeticErrors[axis];
        var destination = error.DestinationErrors[axis];
        return new BlendNativePositionDiagnostic(vertex, axis, B.FromBounds(-source, source),
            B.FromBounds(-destination, destination), error.MaximumAbsoluteAxisErrors[axis], true);
    }
}
