// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The formula a texture-coordinate generator evaluates per vertex.</summary>
public enum SceneTextureCoordinateGeneratorKind
{
    /// <summary>
    ///     A sphere-map term from a per-vertex vector plus a view-space screen term:
    ///     U = (Origin.X + VectorScale (N . r) + ScreenScale.X ProjectionScale.X x / z) / TexelSize.X, and V likewise
    ///     with the camera's down axis and the Y members.
    /// </summary>
    ViewSphereScreen = 0
}
