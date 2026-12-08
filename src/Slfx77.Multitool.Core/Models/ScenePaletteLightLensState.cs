// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Per-draw controls for the depth scale and its original-art mapping.</summary>
/// <param name="Fade">Zero applies the stored depth scale. One draws the ordinary projection.</param>
/// <param name="Ahead">World direction defining the level lens axis. Zero uses the camera's forward direction.</param>
/// <param name="ArtFade">Zero applies the art map across its window. One uses the ordinary texture coordinates.</param>
public readonly record struct ScenePaletteLightLensState(float Fade, Vector3 Ahead, float ArtFade);
