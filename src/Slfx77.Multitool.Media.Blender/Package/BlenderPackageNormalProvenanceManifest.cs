// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Whether a primitive's normals were authored or generated, with the exact smoothing recipe when derived.</summary>
/// <param name="Kind">
///     The <c>SceneNormalProvenanceKind</c> member name: <c>Authored</c>, <c>DerivedSmooth</c> or
///     <c>Flat</c>.
/// </param>
/// <param name="RuleId">The reader's smoothing recipe, present only for derived smooth normals.</param>
public sealed record BlenderPackageNormalProvenanceManifest(string Kind, string? RuleId);
