// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     One ordered source texture layer with the shared combination algebra: swizzle, times constant, equations,
///     times result scale, optional clamp.
/// </summary>
/// <param name="Role">The <c>SceneTextureLayerRole</c> member name.</param>
/// <param name="Binding">The exact image, sampler, UV set and optional transform.</param>
/// <param name="Swizzle">
///     Four <c>SceneTextureChannel</c> member names supplying red, green, blue and alpha of the sampled
///     input.
/// </param>
/// <param name="ColorOp">The equation supplying RGB from the transformed sample and the accumulated value.</param>
/// <param name="AlphaOp">The independent equation supplying alpha.</param>
/// <param name="ResultScale">Componentwise multipliers applied after both equations.</param>
/// <param name="Constant">Componentwise multipliers applied after the swizzle and before the equations.</param>
/// <param name="ClampResult">Whether the scaled RGBA result is clamped to [0, 1].</param>
public sealed record BlenderPackageTextureLayerManifest(
    string Role,
    BlenderPackageTextureBindingManifest Binding,
    IReadOnlyList<string> Swizzle,
    BlenderPackageBlendEquationManifest ColorOp,
    BlenderPackageBlendEquationManifest AlphaOp,
    IReadOnlyList<float> ResultScale,
    IReadOnlyList<float> Constant,
    bool ClampResult);
