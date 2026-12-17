// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     One texture occurrence's UV transform, applied by the script through a Mapping node: scale, then rotation,
///     then offset.
/// </summary>
/// <param name="Offset">The translation (u, v) applied after scaling and rotation.</param>
/// <param name="Scale">Independent U/V scales; zero and negative values are valid.</param>
/// <param name="Rotation">Counterclockwise rotation in radians about the UV origin.</param>
/// <param name="TextureCoordinateOverride">A replacement coordinate-set index, or null to keep the binding's set.</param>
public sealed record BlenderPackageTextureTransformManifest(
    IReadOnlyList<float> Offset,
    IReadOnlyList<float> Scale,
    float Rotation,
    int? TextureCoordinateOverride);
