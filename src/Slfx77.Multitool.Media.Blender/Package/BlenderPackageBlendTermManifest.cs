// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>An affine blend factor of constant plus scale times input, per RGBA component and never clamped.</summary>
/// <param name="Constant">The componentwise constant (r, g, b, a).</param>
/// <param name="Scale">The componentwise multiplier of the selected input.</param>
/// <param name="Input">The <c>SceneBlendInput</c> member name selecting the source or destination expression.</param>
public sealed record BlenderPackageBlendTermManifest(
    IReadOnlyList<float> Constant,
    IReadOnlyList<float> Scale,
    string Input);
