// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     The influence lanes a writer stores for chosen vertices of one skinned primitive, measured by
///     <see cref="SceneSkinLaneDisplacement" /> against the lanes the document itself carries for those vertices.
/// </summary>
/// <param name="MeshIndex">The original mesh index.</param>
/// <param name="PrimitiveIndex">The primitive index within the mesh.</param>
/// <param name="Lanes">
///     Complete vertex-major lanes over the primitive's vertex domain; only the lanes of
///     <paramref name="Vertices" /> are read, and their joints index the same palette as the document's lanes.
/// </param>
/// <param name="Vertices">The vertices whose stored lanes differ from the document's, each at most once.</param>
/// <param name="DividesBySum">
///     Whether the destination divides each vertex's deformation by the sum of its stored lanes
///     (Blender's armature modifier does), rather than applying the stored lanes as they are (a glTF skin does).
/// </param>
public sealed record SceneSkinLaneReplacement(
    int MeshIndex,
    int PrimitiveIndex,
    SceneSkinInfluences Lanes,
    IReadOnlyList<int> Vertices,
    bool DividesBySum);
