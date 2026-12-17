// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Combines the factored source and destination terms with one operation and an optional final clamp.</summary>
/// <param name="SourceFactor">The affine factor multiplied by the source color.</param>
/// <param name="DestinationFactor">The affine factor multiplied by the destination color.</param>
/// <param name="Operation">
///     The <c>SceneBlendOperation</c> member name: <c>Add</c>, <c>Subtract</c>, <c>ReverseSubtract</c>
///     , <c>Min</c> or <c>Max</c>.
/// </param>
/// <param name="Clamp">Whether the finite result is clamped to [0, 1].</param>
public sealed record BlenderPackageBlendEquationManifest(
    BlenderPackageBlendTermManifest SourceFactor,
    BlenderPackageBlendTermManifest DestinationFactor,
    string Operation,
    bool Clamp);
