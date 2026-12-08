// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The legend's wrapping rule: items left to right at their own widths with a gap between them, a new row when the
///     next item would pass the pane's width, and a gap between rows.
/// </summary>
/// <remarks>
///     <para>
///         BMT Raw View laid its legend out with the Community Toolkit's WrapPanel (12 px across, 4 px down). Shared
///         takes no toolkit package for it, so <see cref="HexLegendPanel" /> measures and arranges with this rule
///         instead. Each row is as tall as its tallest item, and every item of a row is given the row's height, so an
///         item centered in its slot stays level with a taller neighbor. An item wider than the pane takes a row of its
///         own at its own width, which the pane clips. An empty item (zero wide and zero tall, as a collapsed element
///         measures) takes no place and no gap. An unbounded width keeps one row.
///     </para>
///     <para>
///         A row may pass the width by up to <see cref="FitTolerance" /> and still fit, so a pane arranged at its
///         measured width after layout rounding keeps the rows it measured. This file depends only on the base class
///         library, so it is linked into the WinUI test project. Every member is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexLegendFlow
{
    /// <summary>
    ///     How far a row may pass the width and still fit: the most layout rounding moves an edge, half a pixel.
    /// </summary>
    public const double FitTolerance = 0.5;

    /// <summary>The size the items take in rows within a width.</summary>
    /// <param name="items">Each item's desired width and height, in display order.</param>
    /// <param name="availableWidth">
    ///     The pane's width; infinity or a value that is not a number keeps one row, and a negative width counts as
    ///     zero.
    /// </param>
    /// <param name="horizontalSpacing">The gap between two items of a row.</param>
    /// <param name="verticalSpacing">The gap between two rows.</param>
    /// <returns>The widest row's width, and the rows' heights with the gaps between them; zero for no items.</returns>
    /// <exception cref="ArgumentNullException">The items are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A spacing is negative, infinite or not a number.</exception>
    public static (double Width, double Height) Measure(IReadOnlyList<(double Width, double Height)> items,
        double availableWidth, double horizontalSpacing, double verticalSpacing)
    {
        var width = 0.0;
        var height = 0.0;
        foreach (var slot in Arrange(items, availableWidth, horizontalSpacing, verticalSpacing))
        {
            width = Math.Max(width, slot.Left + slot.Width);
            height = Math.Max(height, slot.Top + slot.Height);
        }

        return (width, height);
    }

    /// <summary>Where each item goes in rows within a width.</summary>
    /// <param name="items">Each item's desired width and height, in display order.</param>
    /// <param name="availableWidth">
    ///     The pane's width; infinity or a value that is not a number keeps one row, and a negative width counts as
    ///     zero.
    /// </param>
    /// <param name="horizontalSpacing">The gap between two items of a row.</param>
    /// <param name="verticalSpacing">The gap between two rows.</param>
    /// <returns>
    ///     One slot per item, in the items' order: its left and top edges, its own width and its row's height. An empty
    ///     item's slot is empty and at the origin.
    /// </returns>
    /// <exception cref="ArgumentNullException">The items are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A spacing is negative, infinite or not a number.</exception>
    public static IReadOnlyList<(double Left, double Top, double Width, double Height)> Arrange(
        IReadOnlyList<(double Width, double Height)> items, double availableWidth, double horizontalSpacing,
        double verticalSpacing)
    {
        ArgumentNullException.ThrowIfNull(items);
        RequireSpacing(horizontalSpacing, nameof(horizontalSpacing));
        RequireSpacing(verticalSpacing, nameof(verticalSpacing));
        var limit = double.IsNaN(availableWidth)
            ? double.PositiveInfinity
            : Math.Max(0, availableWidth) + FitTolerance;
        var slots = new (double Left, double Top, double Width, double Height)[items.Count];
        var top = 0.0;
        var start = 0;
        var firstRow = true;
        while (start < items.Count)
        {
            var end = RowEnd(items, start, limit, horizontalSpacing, out var rowHeight, out var placed);
            if (placed == 0)
            {
                // Only empty items remain; their slots stay empty.
                break;
            }

            if (!firstRow)
            {
                top += verticalSpacing;
            }

            var left = 0.0;
            var gap = false;
            for (var index = start; index < end; index++)
            {
                var item = items[index];
                if (IsEmpty(item))
                {
                    continue;
                }

                if (gap)
                {
                    left += horizontalSpacing;
                }

                slots[index] = (left, top, item.Width, rowHeight);
                left += item.Width;
                gap = true;
            }

            top += rowHeight;
            firstRow = false;
            start = end;
        }

        return slots;
    }

    /// <summary>Refuses a gap the rule cannot lay out.</summary>
    /// <param name="spacing">A gap between items or rows.</param>
    /// <param name="parameterName">The caller's parameter name for the exception.</param>
    /// <exception cref="ArgumentOutOfRangeException">The gap is negative, infinite or not a number.</exception>
    public static void RequireSpacing(double spacing, string parameterName)
    {
        if (!double.IsFinite(spacing) || spacing < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, spacing,
                "A spacing must be a finite length of zero or more.");
        }
    }

    /// <summary>
    ///     The end, exclusive, of the row that starts at an item: as many items as fit within the limit, and always the
    ///     first item that is not empty, however wide it is.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="start">The row's first item.</param>
    /// <param name="limit">The width a row may take, tolerance included.</param>
    /// <param name="horizontalSpacing">The gap between two items of a row.</param>
    /// <param name="rowHeight">The tallest item of the row.</param>
    /// <param name="placed">How many items of the row are not empty; zero when only empty items remain.</param>
    /// <returns>The index after the row's last item.</returns>
    private static int RowEnd(IReadOnlyList<(double Width, double Height)> items, int start, double limit,
        double horizontalSpacing, out double rowHeight, out int placed)
    {
        var rowWidth = 0.0;
        rowHeight = 0;
        placed = 0;
        var end = start;
        while (end < items.Count)
        {
            var item = items[end];
            if (!IsEmpty(item))
            {
                var width = placed == 0 ? item.Width : rowWidth + horizontalSpacing + item.Width;
                if (placed > 0 && width > limit)
                {
                    break;
                }

                rowWidth = width;
                rowHeight = Math.Max(rowHeight, item.Height);
                placed++;
            }

            end++;
        }

        return end;
    }

    /// <summary>Whether an item takes no place: zero wide and zero tall, as a collapsed element measures.</summary>
    /// <param name="item">The item's desired size.</param>
    private static bool IsEmpty((double Width, double Height) item) => item.Width <= 0 && item.Height <= 0;
}
