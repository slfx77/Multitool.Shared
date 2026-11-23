// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains complete original-phase geometry evidence with the exact hierarchy and emitted lane preparation.</summary>
/// <remarks>
///     Published only after complete rest and every original clip satisfy the fixed position and angular limits.
///     The hierarchy's native revision must still be current when any package or output is published. Existing public
///     source admission and measured static armature checks remain independent prerequisites. Point and normal bounds
///     depend on their declared arithmetic profiles; they do not certify the final Blender renderer or pixels.
/// </remarks>
internal sealed class BlendNativeSceneGeometryResult
{
    /// <summary>Takes ownership of a complete private original-order phase array after the final candidate check.</summary>
    internal BlendNativeSceneGeometryResult(BlendNativeHierarchyResult hierarchy, BlendSkinLaneLowering skinLanes,
        BlendNativeSceneGeometryPhase[] phases, BlendInverseProfile? inverseProfile = null)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);
        ArgumentNullException.ThrowIfNull(skinLanes);
        ArgumentNullException.ThrowIfNull(phases);
        skinLanes.RequireSource(hierarchy.Source);
        if (phases.Length != (long)hierarchy.Source.Animations.Count + 1 || phases.Length != hierarchy.PhaseCount)
        {
            throw new ArgumentException("Completed geometry must retain true rest and every original animation phase.",
                nameof(phases));
        }

        for (var index = 0; index < phases.Length; index++)
        {
            var phase = phases[index];
            if (phase is null || phase.AnimationIndex != (index == 0 ? null : index - 1) ||
                phase.VertexCount < 0 || phase.VertexCount != phases[0].VertexCount ||
                phase.UndefinedZeroNormalCount < 0 || phase.UndefinedZeroNormalCount > phase.VertexCount ||
                !Within(phase.MaximumPositionError,
                    BlendFidelityBounds.PositionMaximumMeters * hierarchy.OptionScale) ||
                !Within(phase.MaximumNormalErrorDegrees, BlendFidelityBounds.AngleMaximumDegrees) ||
                !double.IsFinite(phase.MaximumRawNormalLengthChange) || phase.MaximumRawNormalLengthChange < 0)
            {
                throw new ArgumentException(
                    "Completed geometry must retain finite accepted bounds in original phase order.", nameof(phases));
            }
        }

        Hierarchy = hierarchy;
        SkinLanes = skinLanes;
        Phases = Array.AsReadOnly(phases);
        InverseProfile = inverseProfile ?? BlendInverseProfile.Admitted;
    }

    /// <summary>The inverse schedule under which every phase bound was established.</summary>
    internal BlendInverseProfile InverseProfile { get; }

    /// <summary>The exact complete hierarchy result whose native revision qualified every phase.</summary>
    internal BlendNativeHierarchyResult Hierarchy { get; }

    /// <summary>The exact original and emitted skin lanes used by both preparation and eventual package mapping.</summary>
    internal BlendSkinLaneLowering SkinLanes { get; }

    /// <summary>Independent true rest followed by every original clip, without merging names or object aliases.</summary>
    internal IReadOnlyList<BlendNativeSceneGeometryPhase> Phases { get; }

    /// <summary>Requires the exact completed hierarchy, source lanes and current candidate owner before packaging.</summary>
    /// <param name="source">The package's unchanged original document.</param>
    /// <param name="hierarchy">The exact completed hierarchy retained beside this geometry result.</param>
    /// <param name="preparation">The candidate owner used to map animations.</param>
    /// <exception cref="ArgumentException">The source, lane, layout or completed hierarchy owner differs.</exception>
    /// <exception cref="InvalidOperationException">Native candidate refinement invalidated the completed evidence.</exception>
    internal void RequireSource(ModelDocument source, BlendNativeHierarchyResult? hierarchy,
        BlendGrannySrtPreparation preparation)
    {
        if (!ReferenceEquals(Hierarchy, hierarchy) || !ReferenceEquals(Hierarchy.Source, source))
        {
            throw new ArgumentException("Completed geometry requires its exact source and completed hierarchy result.",
                nameof(hierarchy));
        }

        SkinLanes.RequireSource(source);
        Hierarchy.Layout.RequireSource(source);
        Hierarchy.RequireCurrentPreparation(preparation);
    }

    /// <summary>Whether a published nonnegative finite error obeys its fixed finite allowance.</summary>
    private static bool Within(double error, double maximum)
    {
        return double.IsFinite(error) && error >= 0 && double.IsFinite(maximum) && error <= maximum;
    }
}
