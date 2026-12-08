// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>The minimap's viewport frame in canvas pixels, as <see cref="HexMinimapSampler.Viewport" /> places it.</summary>
/// <param name="Left">The frame's left edge.</param>
/// <param name="Top">The frame's top edge.</param>
/// <param name="Width">The frame's width.</param>
/// <param name="Height">The frame's height, at least <see cref="HexMinimapSampler.MinimumViewportHeight" />.</param>
public readonly record struct HexMinimapViewport(double Left, double Top, double Width, double Height)
{
    /// <summary>The frame's bottom edge.</summary>
    public double Bottom => Top + Height;

    /// <summary>The frame's vertical center.</summary>
    public double Center => Top + (Height / 2);

    /// <summary>Whether a pointer at a height is on the frame, edges included, as a press that starts a drag needs.</summary>
    /// <param name="y">The pointer's height in canvas pixels.</param>
    /// <returns>True when Top &lt;= y &lt;= Bottom.</returns>
    public bool Contains(double y) => y >= Top && y <= Bottom;
}
