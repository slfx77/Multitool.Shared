// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Retains source reflection-culling semantics without claiming the importer implements them.</summary>
/// <param name="Rule">The invariant source face-rule name.</param>
/// <param name="Provenance">The supporting provenance category.</param>
/// <param name="Evidence">Verbatim source/platform evidence, or null.</param>
public sealed record BlenderPackageReflectedFacesManifest(string Rule, string Provenance, string? Evidence);
