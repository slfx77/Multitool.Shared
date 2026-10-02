// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains complete original-phase geometry evidence with the exact hierarchy and emitted lane preparation.</summary>
/// <remarks>Published only after complete rest and every original clip satisfy the fixed position and angular limits.
/// The hierarchy's native revision must still be current when any package or output is published. Existing public
/// source admission and measured static armature checks remain independent prerequisites. Point and normal bounds
/// depend on their declared arithmetic profiles; they do not certify the final Blender renderer or pixels.</remarks>
internal sealed class BlendNativeSceneGeometryResult
{
    /// <summary>Takes ownership of a complete private original-order phase array after the final candidate check.</summary>
    internal BlendNativeSceneGeometryResult(BlendNativeHierarchyResult hierarchy, BlendSkinLaneLowering skinLanes,
        BlendNativeSceneGeometryPhase[] phases)
    {
        Hierarchy = hierarchy;
        SkinLanes = skinLanes;
        Phases = Array.AsReadOnly(phases);
    }

    /// <summary>The exact complete hierarchy result whose native revision qualified every phase.</summary>
    internal BlendNativeHierarchyResult Hierarchy { get; }

    /// <summary>The exact original and emitted skin lanes used by both preparation and eventual package mapping.</summary>
    internal BlendSkinLaneLowering SkinLanes { get; }

    /// <summary>Independent true rest followed by every original clip, without merging names or object aliases.</summary>
    internal IReadOnlyList<BlendNativeSceneGeometryPhase> Phases { get; }
}
