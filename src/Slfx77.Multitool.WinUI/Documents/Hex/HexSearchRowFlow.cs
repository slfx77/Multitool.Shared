// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The search row's layout rule: the search field, Search, the match count and Cancel on one line while they fit;
///     in a narrower pane the query box narrows first, and below that Search stays beside the field while the count and
///     Cancel go to the next line, so Search and the count stay in view. Where even the narrowest box leaves Search no
///     room beside it (the view's narrowest panes, <see cref="HexNarrowFit" />), Search takes a line of its own. The
///     progress bar on the options line below sits under the count, as in BMT's bar.
/// </summary>
/// <remarks>
///     <para>
///         BMT Raw View's search row is a field holding a 220 px query box with its Find buttons, the Search button and
///         the count, and the merged bar adds AWE's Cancel at the right (<see cref="HexSearchPanel" />). For a pane
///         narrower than the columns the owner chose to scroll the columns sideways and keep Search and the count in
///         view (BMT review update 141); the search row does not scroll with the columns. <see cref="QueryWidthFor" />
///         gives the box <see cref="QueryWidth" /> while everything fits, narrows it down to
///         <see cref="OneLineQueryWidth" /> to keep one line, and below that sizes it to share its line with Search
///         alone, from <see cref="MinimumQueryWidth" /> (the text box's own minimum) through
///         <see cref="OneLineQueryWidth" />, so the box only ever narrows as the bar narrows and never grows back
///         when the row wraps. <see cref="Arrange" /> then places the four parts, in this order: the field, Search,
///         the count and Cancel; Search goes below the field only when the two do not fit on one line even at
///         <see cref="MinimumQueryWidth" />. The count takes its line's spare width, so Cancel stays at the right edge,
///         as in the wide bar; Cancel alone on a line goes to the right edge too. <see cref="ProgressLeft" /> puts the progress
///         bar under the count while the count shares the field's line, and after the options otherwise.
///     </para>
///     <para>
///         The count is planned at least <see cref="CountReserve" /> wide, so the box keeps its width, and the row its
///         lines, while counts come and go: every search step empties the count before it shows the next one. Each
///         part's width includes its own margins. A line may pass the width by <see cref="FitTolerance" /> and still
///         fit, so a row arranged at its rounded width keeps the lines it measured. An unbounded width keeps one line.
///         This file depends only on the base class library, so it is linked into the WinUI test project. Every member
///         is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexSearchRowFlow
{
    /// <summary>
    ///     How far a line may pass the width and still fit: the most layout rounding moves an edge, half a pixel.
    /// </summary>
    public const double FitTolerance = 0.5;

    /// <summary>The query box's width while the bar has room: BMT's 220 px.</summary>
    public const double QueryWidth = 220;

    /// <summary>
    ///     The narrowest box kept on one line; a narrower bar puts the count and Cancel on the next line, and the box
    ///     stays no wider than this there, so it never grows as the bar narrows.
    /// </summary>
    public const double OneLineQueryWidth = 120;

    /// <summary>The narrowest box at all: the WinUI text box's own minimum (TextControlThemeMinWidth).</summary>
    public const double MinimumQueryWidth = 64;

    /// <summary>The width the count is planned with even while it is empty or short, such as "3 of 12".</summary>
    public const double CountReserve = 96;

    /// <summary>The gap between two lines, as between the search row and the options below it.</summary>
    public const double LineSpacing = 6;

    /// <summary>The row's parts: the field, Search, the count and Cancel.</summary>
    public const int PartCount = 4;

    private const int Field = 0;
    private const int Search = 1;
    private const int Count = 2;
    private const int Cancel = 3;

    /// <summary>The query box's width for a bar width.</summary>
    /// <param name="fieldChrome">The field's width without the box: its border, divider and Find buttons.</param>
    /// <param name="searchWidth">The Search button's width, margin included.</param>
    /// <param name="countWidth">
    ///     The count's width, margins included; planned at least <see cref="CountReserve" />.
    /// </param>
    /// <param name="cancelWidth">The Cancel button's width, margin included.</param>
    /// <param name="availableWidth">
    ///     The bar's width inside its padding; infinity or a value that is not a number keeps one line, and a negative
    ///     width counts as zero.
    /// </param>
    /// <returns>
    ///     <see cref="QueryWidth" /> while everything fits; the width that fills one line while that is at least
    ///     <see cref="OneLineQueryWidth" />; otherwise the width beside Search, from <see cref="MinimumQueryWidth" />
    ///     through <see cref="OneLineQueryWidth" />.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">A part's width is negative, infinite or not a number.</exception>
    public static double QueryWidthFor(double fieldChrome, double searchWidth, double countWidth, double cancelWidth,
        double availableWidth)
    {
        RequireLength(fieldChrome, nameof(fieldChrome));
        RequireLength(searchWidth, nameof(searchWidth));
        RequireLength(countWidth, nameof(countWidth));
        RequireLength(cancelWidth, nameof(cancelWidth));
        if (double.IsNaN(availableWidth) || double.IsPositiveInfinity(availableWidth))
        {
            return QueryWidth;
        }

        var available = Math.Max(0, availableWidth);
        var oneLine = available - fieldChrome - searchWidth - Math.Max(countWidth, CountReserve) - cancelWidth;
        if (oneLine >= OneLineQueryWidth)
        {
            return Math.Min(oneLine, QueryWidth);
        }

        return Math.Clamp(available - fieldChrome - searchWidth, MinimumQueryWidth, OneLineQueryWidth);
    }

    /// <summary>The size the row takes within a width.</summary>
    /// <param name="parts">The four parts' desired widths and heights, in order, the field at its box's width.</param>
    /// <param name="availableWidth">The bar's width; infinity or a value that is not a number keeps one line.</param>
    /// <returns>
    ///     The widest line's own width (without spare width) and the lines' heights with the gaps between.
    /// </returns>
    /// <exception cref="ArgumentNullException">The parts are null.</exception>
    /// <exception cref="ArgumentException">There are not exactly <see cref="PartCount" /> parts.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A part's size is negative, infinite or not a number.</exception>
    public static (double Width, double Height) Measure(IReadOnlyList<(double Width, double Height)> parts,
        double availableWidth)
    {
        var widths = PlannedWidths(parts);
        var width = 0.0;
        var height = 0.0;
        var first = true;
        foreach (var line in Lines(widths, Limit(availableWidth)))
        {
            width = Math.Max(width, line.Sum(index => widths[index]));
            height += (first ? 0 : LineSpacing) + line.Max(index => parts[index].Height);
            first = false;
        }

        return (width, height);
    }

    /// <summary>Where each part goes within a width.</summary>
    /// <param name="parts">The four parts' desired widths and heights, in order, the field at its box's width.</param>
    /// <param name="availableWidth">
    ///     The bar's width; infinity or a value that is not a number keeps one line and spreads no spare width, and a
    ///     negative width counts as zero.
    /// </param>
    /// <returns>
    ///     One slot per part, in the parts' order: its left and top edges, its width and its line's height. The count's
    ///     slot is at least <see cref="CountReserve" /> wide and takes its line's spare width; Cancel on a line without
    ///     the count goes to the right edge.
    /// </returns>
    /// <exception cref="ArgumentNullException">The parts are null.</exception>
    /// <exception cref="ArgumentException">There are not exactly <see cref="PartCount" /> parts.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A part's size is negative, infinite or not a number.</exception>
    public static IReadOnlyList<(double Left, double Top, double Width, double Height)> Arrange(
        IReadOnlyList<(double Width, double Height)> parts, double availableWidth)
    {
        var widths = PlannedWidths(parts);
        var bounded = !double.IsNaN(availableWidth) && !double.IsPositiveInfinity(availableWidth);
        var width = bounded ? Math.Max(0, availableWidth) : 0;
        var slots = new (double Left, double Top, double Width, double Height)[PartCount];
        var top = 0.0;
        var first = true;
        foreach (var line in Lines(widths, Limit(availableWidth)))
        {
            if (!first)
            {
                top += LineSpacing;
            }

            var height = line.Max(index => parts[index].Height);
            var spare = bounded ? Math.Max(0, width - line.Sum(index => widths[index])) : 0;
            var left = 0.0;
            foreach (var index in line)
            {
                var slotWidth = widths[index];
                if (index == Count)
                {
                    slotWidth += spare;
                }
                else if (index == Cancel && !line.Contains(Count))
                {
                    left += spare;
                }

                slots[index] = (left, top, slotWidth, height);
                left += slotWidth;
            }

            top += height;
            first = false;
        }

        return slots;
    }

    /// <summary>
    ///     Where the progress bar starts on the options line under the row: under the count while the count shares the
    ///     field's line, as in BMT's bar, where it sat in the count's column; after the options when they are wider,
    ///     or when the count went to a line of its own.
    /// </summary>
    /// <param name="slots">The row's slots (<see cref="Arrange" />).</param>
    /// <param name="optionsWidth">The options' width, margins included.</param>
    /// <returns>The progress bar's left edge, its own margin not included.</returns>
    /// <exception cref="ArgumentNullException">The slots are null.</exception>
    /// <exception cref="ArgumentException">There are not exactly <see cref="PartCount" /> slots.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The options' width is negative, infinite or not a number.
    /// </exception>
    public static double ProgressLeft(IReadOnlyList<(double Left, double Top, double Width, double Height)> slots,
        double optionsWidth)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (slots.Count != PartCount)
        {
            throw new ArgumentException("The search row has exactly four parts.", nameof(slots));
        }

        RequireLength(optionsWidth, nameof(optionsWidth));
        var count = slots[Count];
        return count.Top > slots[Field].Top ? optionsWidth : Math.Max(count.Left, optionsWidth);
    }

    /// <summary>
    ///     The lines: all four parts on one when they fit; otherwise the field and Search together when they fit, else
    ///     each on its own line, then the count and Cancel together when they fit, else each on its own line.
    /// </summary>
    /// <param name="widths">The planned widths.</param>
    /// <param name="limit">The width a line may take, tolerance included.</param>
    private static int[][] Lines(double[] widths, double limit)
    {
        if (widths.Sum() <= limit)
        {
            return [[Field, Search, Count, Cancel]];
        }

        int[][] countLines = widths[Count] + widths[Cancel] <= limit ? [[Count, Cancel]] : [[Count], [Cancel]];
        return widths[Field] + widths[Search] <= limit
            ? [[Field, Search], .. countLines]
            : [[Field], [Search], .. countLines];
    }

    /// <summary>
    ///     The width a line may take: the width plus the tolerance, unbounded for infinity or not a number.
    /// </summary>
    /// <param name="availableWidth">The bar's width.</param>
    private static double Limit(double availableWidth) =>
        double.IsNaN(availableWidth) || double.IsPositiveInfinity(availableWidth)
            ? double.PositiveInfinity
            : Math.Max(0, availableWidth) + FitTolerance;

    /// <summary>The parts' widths as planned: the count at least <see cref="CountReserve" /> wide.</summary>
    /// <param name="parts">The four parts.</param>
    private static double[] PlannedWidths(IReadOnlyList<(double Width, double Height)> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Count != PartCount)
        {
            throw new ArgumentException("The search row has exactly four parts.", nameof(parts));
        }

        var widths = new double[PartCount];
        for (var index = 0; index < PartCount; index++)
        {
            var (partWidth, partHeight) = parts[index];
            RequireLength(partWidth, nameof(parts));
            RequireLength(partHeight, nameof(parts));
            widths[index] = index == Count ? Math.Max(partWidth, CountReserve) : partWidth;
        }

        return widths;
    }

    /// <summary>Refuses a length the rule cannot lay out.</summary>
    /// <param name="length">A width or height.</param>
    /// <param name="parameterName">The caller's parameter name for the exception.</param>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative, infinite or not a number.</exception>
    private static void RequireLength(double length, string parameterName)
    {
        if (!double.IsFinite(length) || length < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, length,
                "A part's size must be a finite length of zero or more.");
        }
    }
}
