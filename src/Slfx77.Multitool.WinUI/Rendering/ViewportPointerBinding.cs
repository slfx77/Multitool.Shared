// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>What one pointer button does in a <see cref="ViewportCameraInput" />.</summary>
/// <remarks>
///     A press that moves no more than the drag threshold before release is a click; anything further is a drag. Touch
///     and pen contact report the left button.
/// </remarks>
public enum ViewportPointerBinding
{
    /// <summary>The button does nothing and its events stay unhandled, so they reach the rest of the page.</summary>
    None,

    /// <summary>
    ///     Dragging turns the view: mouse look in fly and walk modes, an orbit around the pivot in orbit mode. A click
    ///     raises <see cref="ViewportCameraInput.Click" /> for picking.
    /// </summary>
    Look,

    /// <summary>
    ///     Dragging moves the eye and pivot together in the view plane from the press on; it never clicks.
    /// </summary>
    Pan,

    /// <summary>
    ///     A click raises <see cref="ViewportKeyCommand.SelectPrevious" /> (the World tab's right click); a drag does
    ///     nothing and the pointer is not captured.
    /// </summary>
    Back
}
