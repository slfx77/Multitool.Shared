// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Records one animated skinned primitive whose admitted Float32 weights do not sum exactly to one.</summary>
/// <param name="MeshIndex">The original mesh index.</param>
/// <param name="PrimitiveIndex">The original primitive index within the mesh.</param>
/// <param name="VertexCount">How many of the primitive's vertices have a weight sum other than exactly one.</param>
/// <param name="MaximumSumDeviation">
///     The largest |s - 1| over those vertices, s being the sequential double sum of the
///     vertex's written Float32 weights (the lanes the package writes, <see cref="BlendSkinLaneLowering" />).
/// </param>
/// <param name="MaximumRelativePositionError">
///     The largest |1 - 1/s|: the relative change Blender's armature
///     normalization makes to a deformed armature-space position that those written weights give when applied as written.
/// </param>
internal sealed record BlendAnimationWeightNormalization(
    int MeshIndex,
    int PrimitiveIndex,
    int VertexCount,
    double MaximumSumDeviation,
    double MaximumRelativePositionError);
