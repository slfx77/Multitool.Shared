// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Separate source RGB and alpha blend equations, including an explicitly disabled declaration.</summary>
/// <param name="ColorEquation">The equation supplying the RGB output.</param>
/// <param name="AlphaEquation">The equation supplying the alpha output.</param>
/// <param name="Enabled">Whether blending is active; a disabled state still retains both equations.</param>
/// <param name="Display">
///     How the importer draws the state in display space; present exactly when the state is enabled
///     and affine, null otherwise.
/// </param>
public sealed record BlenderPackageBlendStateManifest(
    BlenderPackageBlendEquationManifest ColorEquation,
    BlenderPackageBlendEquationManifest AlphaEquation,
    bool Enabled,
    BlenderPackageBlendDisplayManifest? Display);
