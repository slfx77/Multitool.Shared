// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     Source polygon topology of one primitive: sizes and flattened corners, independent of the reader's
///     triangulation.
/// </summary>
/// <param name="FaceCount">The number of source polygons.</param>
/// <param name="CornerCount">The sum of face sizes and the length of the corner stream.</param>
/// <param name="Sizes">The <c>Int32</c> stream of corners per face, at least three each.</param>
/// <param name="Corners">The <c>Int32</c> stream of primitive-vertex indices in face order.</param>
public sealed record BlenderPackageFacesManifest(
    int FaceCount,
    int CornerCount,
    BlenderPackageStreamManifest Sizes,
    BlenderPackageStreamManifest Corners);
