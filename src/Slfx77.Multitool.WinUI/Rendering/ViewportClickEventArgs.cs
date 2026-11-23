// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Windows.Foundation;
using Windows.System;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     One click of a <see cref="ViewportPointerBinding.Look" /> button: a press released within the click limit.
/// </summary>
/// <remarks>
///     The camera is the one the last applied frame produced, the camera the click was aimed through; input still
///     waiting for the next frame is not in it. The input performs no picking: the host casts a ray through
///     <see cref="NormalizedPosition" /> with <see cref="CameraNavigationState.CreateFrame" /> and its own scene.
/// </remarks>
public sealed class ViewportClickEventArgs : EventArgs
{
    /// <summary>Retains one click.</summary>
    /// <param name="position">The release point in DIPs from the surface's top-left corner.</param>
    /// <param name="viewportSize">The surface's laid-out size in DIPs.</param>
    /// <param name="camera">The camera of the last applied frame.</param>
    /// <param name="mode">The navigation mode at the click.</param>
    /// <param name="modifiers">The modifier keys held at the release.</param>
    /// <exception cref="ArgumentNullException">The camera is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The size is not positive and finite, or the point lies outside it.
    /// </exception>
    public ViewportClickEventArgs(Point position, Size viewportSize, CameraNavigationState camera,
        CameraMotionMode mode, VirtualKeyModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (!ViewportCameraInputPolicy.IsInside(position.X, position.Y, viewportSize.Width, viewportSize.Height))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        Position = position;
        ViewportSize = viewportSize;
        NormalizedPosition = new Vector2((float)(position.X / viewportSize.Width),
            (float)(position.Y / viewportSize.Height));
        Camera = camera;
        Mode = mode;
        Modifiers = modifiers;
    }

    /// <summary>Gets the release point in DIPs from the surface's top-left corner.</summary>
    public Point Position { get; }

    /// <summary>Gets the surface's laid-out size in DIPs.</summary>
    public Size ViewportSize { get; }

    /// <summary>Gets the release point as right and down fractions of the surface, each from zero to one.</summary>
    public Vector2 NormalizedPosition { get; }

    /// <summary>Gets the camera of the last applied frame.</summary>
    public CameraNavigationState Camera { get; }

    /// <summary>Gets the navigation mode at the click.</summary>
    public CameraMotionMode Mode { get; }

    /// <summary>Gets the modifier keys held at the release, for hosts that extend or cycle a selection.</summary>
    public VirtualKeyModifiers Modifiers { get; }
}
