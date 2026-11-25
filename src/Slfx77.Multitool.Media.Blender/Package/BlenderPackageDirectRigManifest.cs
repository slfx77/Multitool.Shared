// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One prepared native armature in original skin and joint order, without constraint controllers.</summary>
/// <param name="Skin">Original skin index.</param>
/// <param name="BoneNodes">Original source node for each deform bone.</param>
/// <param name="BoneParents">Parent palette indices; null identifies a root bone.</param>
/// <param name="RestMatrices">Requested source-space row-vector edit-bone rest matrices.</param>
/// <param name="StoredRestMatrices">Measured Float32 edit-bone rest matrices after native parent construction.</param>
/// <param name="BoneLengths">Positive display lengths retained from that same construction.</param>
/// <param name="RestLocal">True source-rest local pose defaults, distinct from the first animation frame.</param>
/// <param name="Animations">Every original clip in source order, including clips that retain only rest defaults.</param>
public sealed record BlenderPackageDirectRigManifest(int Skin, IReadOnlyList<int> BoneNodes,
    IReadOnlyList<int?> BoneParents, IReadOnlyList<IReadOnlyList<float>> RestMatrices,
    IReadOnlyList<IReadOnlyList<float>> StoredRestMatrices, IReadOnlyList<float> BoneLengths,
    IReadOnlyList<BlenderPackageDirectPoseManifest> RestLocal,
    IReadOnlyList<BlenderPackageDirectActionManifest> Animations)
{
    /// <summary>Optional exact native output-root storage, rechecked before constructing the final direct armature.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<float>? EvaluatedRoot { get; init; }

    /// <summary>Optional complete native local rest storage; omission supplies no native-parenting evidence.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BlenderPackageDirectParentingManifest? NativeParenting { get; init; }

    /// <summary>
    ///     Per joint, the Granny 1 bind frame its rest was read from, as source-only JSON text (policy and the sixteen
    ///     component bit patterns), or null for a joint without one; the importer stores it as mt_granny1_bind on the
    ///     bone. Omitted for a rig without Granny 1 binds.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string?>? Granny1Binds { get; init; }
}
