// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Associates one inspectable source object with its authoritative node declaration and original static world.</summary>
/// <param name="Node">Exact index into the unchanged source node table, which supplies name, parent, children and raw rest declaration.</param>
/// <param name="LocalMatrix">Effective static local matrix after native component flags; the unchanged node declaration retains its raw rest.</param>
/// <param name="WorldMatrix">Original executed document-space rest matrix, before the output units/basis root.</param>
public sealed record BlenderPackageDirectNodeManifest(int Node, IReadOnlyList<float> LocalMatrix, IReadOnlyList<float> WorldMatrix);
