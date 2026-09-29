// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     An exact indexed document element, used by native-state rows and fidelity rows; display names never identify
///     it.
/// </summary>
/// <param name="Kind">The <c>SceneElementKind</c> member name.</param>
/// <param name="Index">
///     The top-level domain index (the mesh index for primitives and morph targets), or null for the
///     document.
/// </param>
/// <param name="PrimitiveIndex">The primitive within the mesh, present for <c>Primitive</c> and <c>MorphTarget</c>.</param>
/// <param name="MorphTargetIndex">The target within that primitive, present for <c>MorphTarget</c>.</param>
public sealed record BlenderPackageTargetManifest(string Kind, int? Index, int? PrimitiveIndex, int? MorphTargetIndex);
