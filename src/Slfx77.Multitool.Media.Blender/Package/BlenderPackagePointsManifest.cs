// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The mapping from split primitive vertices to the source point domain the script welds n-gons on.</summary>
/// <param name="PointCount">The explicit source point-domain size, including points this primitive never uses.</param>
/// <param name="Indices">The <c>Int32</c> stream with one source point index per primitive vertex.</param>
public sealed record BlenderPackagePointsManifest(int PointCount, BlenderPackageStreamManifest Indices);
