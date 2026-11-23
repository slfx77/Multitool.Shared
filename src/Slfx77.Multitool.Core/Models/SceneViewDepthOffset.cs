// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares a camera-dependent depth adjustment without moving source geometry or changing raw depth biases.</summary>
/// <remarks>
///     For perspective projection, positive forward view distance d becomes
///     d' = PerspectiveScale * d + PerspectiveOffset before projection to the backend's test-depth domain.
///     Forward distance is measured along the camera direction, not as Euclidean distance from the camera.
///     Orthographic projection instead adds OrthographicOffset directly to normalized test depth, independently
///     of the perspective terms. The declaration does not alter vertex positions, clipping, normals or world-space
///     inspection coordinates. A backend must explicitly admit the projection and define its test-depth clamping;
///     this type neither clamps results nor imposes a graphics API's depth range.
/// </remarks>
public sealed class SceneViewDepthOffset
{
    /// <summary>Retains an affine perspective-distance rule and an independent normalized orthographic offset.</summary>
    /// <param name="perspectiveScale">Finite strictly positive multiplier of forward view distance.</param>
    /// <param name="perspectiveOffset">Finite additive distance in the same units as the evaluated view coordinates.</param>
    /// <param name="orthographicOffset">Finite additive normalized test-depth offset within [-1,1].</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A term is nonfinite, the scale is nonpositive or the orthographic offset
    ///     is outside [-1,1].
    /// </exception>
    public SceneViewDepthOffset(double perspectiveScale, double perspectiveOffset, double orthographicOffset)
    {
        if (!double.IsFinite(perspectiveScale) || perspectiveScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(perspectiveScale));
        }

        if (!double.IsFinite(perspectiveOffset))
        {
            throw new ArgumentOutOfRangeException(nameof(perspectiveOffset));
        }

        if (!double.IsFinite(orthographicOffset) || orthographicOffset is < -1 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(orthographicOffset));
        }

        PerspectiveScale = perspectiveScale;
        PerspectiveOffset = perspectiveOffset;
        OrthographicOffset = orthographicOffset;
    }

    /// <summary>The strictly positive scale of perspective forward view distance.</summary>
    public double PerspectiveScale { get; }

    /// <summary>The perspective forward-distance offset in the evaluated view-coordinate units.</summary>
    public double PerspectiveOffset { get; }

    /// <summary>The independent additive normalized test-depth offset for orthographic projection.</summary>
    public double OrthographicOffset { get; }
}
