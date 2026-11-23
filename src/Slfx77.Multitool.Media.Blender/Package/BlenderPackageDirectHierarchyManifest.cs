// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Declares inspectable static source objects, separately from the direct armature's deformation graph.</summary>
/// <param name="Version">Version one retains every nonjoint source node with its original local parent relation.</param>
/// <param name="Nodes">Complete nonjoint node rows in source index order; bone nodes remain actual bones.</param>
public sealed record BlenderPackageDirectHierarchyManifest(int Version, IReadOnlyList<BlenderPackageDirectNodeManifest> Nodes);
