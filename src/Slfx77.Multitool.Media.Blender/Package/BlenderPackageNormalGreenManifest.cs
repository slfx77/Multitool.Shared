// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The reader-declared normal-map green convention and its evidence; the pixels are never changed.</summary>
/// <param name="Green">The <c>SceneNormalGreen</c> member name: <c>Up</c> or <c>Down</c>.</param>
/// <param name="Provenance">The <c>SceneValueProvenance</c> member name supporting the declaration.</param>
/// <param name="Evidence">The reader's exact evidence, or null.</param>
public sealed record BlenderPackageNormalGreenManifest(string Green, string Provenance, string? Evidence);
