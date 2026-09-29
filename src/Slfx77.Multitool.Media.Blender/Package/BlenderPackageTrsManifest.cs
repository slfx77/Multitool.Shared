// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Explicit authored transform components of a node, present only when the source authored them.</summary>
/// <param name="Translation">The local position (x, y, z) in source units.</param>
/// <param name="Rotation">The authored unit quaternion as (x, y, z, w).</param>
/// <param name="Scale">The local scale (x, y, z), including zero and negative components.</param>
public sealed record BlenderPackageTrsManifest(
    IReadOnlyList<float> Translation,
    IReadOnlyList<float> Rotation,
    IReadOnlyList<float> Scale);
