// SPDX-License-Identifier: 0BSD
using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>The camera of model tiles in every application's browser, one rule per kind of subject.</summary>
/// <remarks>
///     An application states what a tile shows and which way its source faces; it does not choose an angle of its
///     own. The native tile style of the Direct3D12 scenes frames its tiles here, so a caller without that renderer
///     frames a tile exactly as a native tile is framed. A tile's light and background belong to the native style.
/// </remarks>
public static class ThumbnailFraming
{
    /// <summary>The smallest framing radius of a tile, in document units.</summary>
    public const double MinimumRadius = 0.01;

    /// <summary>Frames a prop or other object: true isometric with its front toward the lower left.</summary>
    /// <param name="bounds">Bounds of the complete posed object in document coordinates.</param>
    /// <param name="front">Nonzero direction from the object toward its front.</param>
    /// <param name="up">Nonzero object-up direction, not parallel to <paramref name="front" />.</param>
    /// <param name="aspectRatio">Positive finite output width divided by height.</param>
    /// <returns>An orthographic frame of the complete object.</returns>
    /// <exception cref="ArgumentException">Bounds, axes or aspect are invalid.</exception>
    public static CameraFrame FrameObject(Bounds3 bounds, Vector3 front, Vector3 up, float aspectRatio) =>
        PortraitFraming.Create(bounds, front, up, aspectRatio, MinimumRadius, region: null,
            orientation: PortraitFramingOrientation.ObjectFrontLowerLeft);

    /// <summary>Frames a figure: a shallow three-quarter view facing right.</summary>
    /// <param name="bounds">Bounds of the complete posed figure and its equipment in document coordinates.</param>
    /// <param name="front">Nonzero direction from the figure toward its front.</param>
    /// <param name="up">Nonzero figure-up direction, not parallel to <paramref name="front" />.</param>
    /// <param name="aspectRatio">Positive finite output width divided by height.</param>
    /// <param name="region">An optional resolved face region; without one the whole figure is framed.</param>
    /// <returns>An orthographic frame centred on the face when a region is given.</returns>
    /// <exception cref="ArgumentException">Bounds, axes or aspect are invalid.</exception>
    public static CameraFrame FrameCharacter(Bounds3 bounds, Vector3 front, Vector3 up, float aspectRatio,
        PortraitRegion? region = null) =>
        PortraitFraming.Create(bounds, front, up, aspectRatio, MinimumRadius, region,
            PortraitFramingOrientation.CharacterFacingRight);

    /// <summary>Frames a level or map: isometric from above.</summary>
    /// <param name="bounds">Bounds of the complete level in document coordinates.</param>
    /// <param name="up">Nonzero level-up direction; along a positive axis the eye is above the level.</param>
    /// <param name="aspectRatio">Positive finite output width divided by height.</param>
    /// <returns>An orthographic frame of the complete level.</returns>
    /// <exception cref="ArgumentException">Bounds, axis or aspect are invalid.</exception>
    public static CameraFrame FrameLevel(Bounds3 bounds, Vector3 up, float aspectRatio) =>
        // Every component positive is above the ground for any positive up axis.
        CameraFraming.Orthographic(bounds, Vector3.One, up, aspectRatio, MinimumRadius);
}
