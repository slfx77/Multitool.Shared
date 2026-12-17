// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One recorded display interpretation of an image, retained as evidence and never baked into the packed bytes.</summary>
/// <param name="Type">The shared implementation's type name, such as <c>SceneNormalZReconstruction</c>.</param>
/// <param name="Provenance">The <c>SceneValueProvenance</c> member name for the rule.</param>
/// <param name="Evidence">The reader's exact evidence, or null.</param>
/// <param name="InputSigned">For Z reconstruction, whether decoded R/G already lie in the signed domain; otherwise null.</param>
/// <param name="PositiveZ">For Z reconstruction, whether the positive hemisphere is selected; otherwise null.</param>
public sealed record BlenderPackageDisplayTransformManifest(
    string Type,
    string Provenance,
    string? Evidence,
    bool? InputSigned,
    bool? PositiveZ);
