// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     How the importer draws an enabled affine render-state blend in display space: the writer decides, the importer
///     draws (display-blend design 4.3).
/// </summary>
/// <param name="Family">
///     The display-blend family: <c>exact</c>, <c>additive</c>, <c>multiplicative</c>, <c>over</c> or
///     <c>other</c>.
/// </param>
/// <param name="Fit">The per-channel fit of E and T from the display-space terms.</param>
/// <param name="Bound">
///     The display error bound per channel in normalized [0, 1] units; the planned
///     <c>renderState/blend</c> row carries the same value as its observed error.
/// </param>
/// <param name="Lit">
///     The lit-route curve a lit surface draws, or null when the equation's terms admit no lit route (a lit
///     surface then draws the unlit color through the fit).
/// </param>
/// <remarks>Every enabled affine render-state blend carries one; the importer refuses the package when one is missing.</remarks>
public sealed record BlenderPackageBlendDisplayManifest(
    string Family,
    BlenderPackageBlendDisplayFitManifest Fit,
    double Bound,
    BlenderPackageBlendDisplayLitManifest? Lit);
