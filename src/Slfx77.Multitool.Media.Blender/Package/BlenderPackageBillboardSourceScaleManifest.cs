// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Retains reader-declared pre-facing rest-world scale without deriving it from matrix orientation.</summary>
/// <param name="RestWorldScale">The exact finite signed source-world uniform scalar at rest.</param>
/// <param name="Provenance">The invariant source evidence-category name, including Unknown.</param>
/// <param name="Evidence">Exact optional source evidence; null leaves the field absent.</param>
public sealed record BlenderPackageBillboardSourceScaleManifest(
    double RestWorldScale,
    string Provenance,
    string? Evidence);
