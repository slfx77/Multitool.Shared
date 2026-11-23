// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Authored anisotropic trilinear minification, independent of magnification and wrapping.</summary>
/// <param name="Maximum">
///     The positive source maximum, or null when the source declares anisotropy without storing a maximum.
///     A native display policy may choose a device-supported maximum; that is not an authored value.
/// </param>
public readonly record struct SceneTextureAnisotropy(int? Maximum = null);
