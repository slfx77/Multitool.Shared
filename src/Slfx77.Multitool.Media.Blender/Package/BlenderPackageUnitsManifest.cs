// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The document's meters-per-source-unit declaration as the script stores it in <c>mt_units</c>.</summary>
/// <param name="MetersPerUnit">The exact positive factor; one when the document declares none.</param>
/// <param name="Provenance">The <c>SceneValueProvenance</c> member name supporting the factor.</param>
/// <param name="Evidence">The reader's exact evidence text, or null.</param>
/// <param name="Declared">Whether the document carried a units declaration; false means the factor one is only a guard.</param>
public sealed record BlenderPackageUnitsManifest(
    double MetersPerUnit,
    string Provenance,
    string? Evidence,
    bool Declared);
