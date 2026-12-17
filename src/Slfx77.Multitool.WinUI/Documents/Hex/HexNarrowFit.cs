// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The widths that let the whole hex view fit a pane of <see cref="PaneWidth" /> device-independent pixels: the
///     bytes column's floor, the minimap's width for the view's width, and the offset box's width for the toolbar's.
/// </summary>
/// <remarks>
///     <para>
///         The view adapts to its pane rather than asking a host to widen its column (BMT's preview column is the
///         user's to size). Since the columns scroll sideways (<see cref="HexSideScroll" />), the bytes column no
///         longer needs room for the offset, hex and ASCII columns, so its floor is what is left of the narrowest pane
///         beside the splitter and the minimap at its minimum: 288 - 1 - 100 = 187. Below
///         <see cref="RoomyMain" /> plus the splitter and the minimap's default width, the minimap takes its minimum,
///         so the bytes keep as much room as the pane allows; at or above it the view looks as it did before.
///     </para>
///     <para>
///         The offset box keeps its default width while the toolbar has room for it beside Go, and narrows to the
///         room left otherwise, never below <see cref="OffsetBoxMinimum" />, which still shows a 16-digit 0x offset.
///         Widths are device-independent pixels. Every member is pure and may be used from any thread; this file
///         depends only on the base class library, so it is linked into the WinUI test project.
///     </para>
/// </remarks>
internal static class HexNarrowFit
{
    /// <summary>The narrowest pane the whole view fits: BMT's asset preview column at its minimum.</summary>
    public const double PaneWidth = 288;

    /// <summary>The splitter between the bytes and the minimap.</summary>
    public const double SplitterWidth = 1;

    /// <summary>The minimap's narrowest width, which the user's splitter drag also stops at.</summary>
    public const double MinimapMinimum = 100;

    /// <summary>The minimap's width when the view has room for it.</summary>
    public const double MinimapDefault = 120;

    /// <summary>The bytes column's floor: the narrowest pane less the splitter and the minimap at its minimum.</summary>
    public const double MainMinimum = PaneWidth - SplitterWidth - MinimapMinimum;

    /// <summary>The bytes column's floor before the columns scrolled sideways, kept as the "roomy" threshold.</summary>
    public const double RoomyMain = 240;

    /// <summary>The offset box's width when the toolbar has room: its hint and a 16-digit 0x offset.</summary>
    public const double OffsetBoxDefault = 240;

    /// <summary>The offset box's narrowest width: a 16-digit 0x offset still shows whole.</summary>
    public const double OffsetBoxMinimum = 160;

    /// <summary>
    ///     How far a column's width read back may be from the width set and still be that width: 0.01. WinUI keeps a
    ///     column's width as a 32-bit float; a splitter drag moves a column by at least one physical pixel.
    /// </summary>
    public const double WidthTolerance = 0.01;

    /// <summary>Whether two widths are the same within <see cref="WidthTolerance" />.</summary>
    /// <param name="first">One width, such as a column's width read back.</param>
    /// <param name="second">The other, such as the width last set.</param>
    /// <returns>True when they differ by no more than <see cref="WidthTolerance" />.</returns>
    public static bool SameWidth(double first, double second) => Math.Abs(first - second) <= WidthTolerance;

    /// <summary>Minimum drag target for a document strip whose zoom controls are in the legend.</summary>
    public const double DocumentStripMinimum = 44;

    /// <summary>The minimap's width for a view of the given width.</summary>
    /// <param name="viewWidth">The view's laid-out width.</param>
    /// <param name="document">True when the slider and its label live outside the minimap.</param>
    /// <returns>
    ///     Documents reserve 7% of the width, between 44 and 96 DIP. Asset previews use
    ///     <see cref="MinimapMinimum" /> when the view is narrower than <see cref="RoomyMain" /> plus the splitter and
    ///     <see cref="MinimapDefault" />; otherwise <see cref="MinimapDefault" />, which is also the answer while the
    ///     width is not a positive finite number (the view is not laid out yet).
    /// </returns>
    public static double MinimapWidthFor(double viewWidth, bool document = false)
    {
        if (document)
        {
            return double.IsFinite(viewWidth)
                ? Math.Clamp(Math.Round(viewWidth * 0.07), DocumentStripMinimum, 96)
                : DocumentStripMinimum;
        }

        if (!double.IsFinite(viewWidth) || viewWidth <= 0)
        {
            return MinimapDefault;
        }

        return viewWidth < RoomyMain + SplitterWidth + MinimapDefault ? MinimapMinimum : MinimapDefault;
    }

    /// <summary>The offset box's width for a toolbar row of the given width.</summary>
    /// <param name="rowWidth">The toolbar row's laid-out width.</param>
    /// <param name="goWidth">Go's laid-out width; a negative or non-finite width counts as zero.</param>
    /// <param name="spacing">The gap between the box and Go; a negative or non-finite gap counts as zero.</param>
    /// <returns>
    ///     The room left beside Go, between <see cref="OffsetBoxMinimum" /> and <see cref="OffsetBoxDefault" />;
    ///     <see cref="OffsetBoxDefault" /> while the row width is not a positive finite number.
    /// </returns>
    public static double OffsetBoxWidthFor(double rowWidth, double goWidth, double spacing)
    {
        if (!double.IsFinite(rowWidth) || rowWidth <= 0)
        {
            return OffsetBoxDefault;
        }

        var go = double.IsFinite(goWidth) && goWidth > 0 ? goWidth : 0;
        var gap = double.IsFinite(spacing) && spacing > 0 ? spacing : 0;
        return Math.Clamp(rowWidth - go - gap, OffsetBoxMinimum, OffsetBoxDefault);
    }
}
