// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>How a map view turns one mouse wheel event into a zoom factor.</summary>
public enum MapWheelZoomMode
{
    /// <summary>
    ///     The factor is raised to the number of detents the event reports (delta / 120), so a high-resolution wheel
    ///     zooms smoothly; the shared preview's original behavior.
    /// </summary>
    PerDetent,

    /// <summary>
    ///     Every event zooms by the factor, inward for a positive delta and outward otherwise, whatever its magnitude;
    ///     the behavior of Bethesda Multitool's World tab.
    /// </summary>
    PerEvent
}
