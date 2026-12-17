// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The hex scroll bar's arithmetic between rows and slider values: the slider's maximum for the last top row, the
///     value that shows a row, the row a moved thumb stands for, and the Page Up and Page Down step.
/// </summary>
/// <remarks>
///     <para>
///         BMT Raw View scrolled with a reversed vertical Slider whose value was the top row and whose maximum was the
///         total rows minus the visible rows (HexViewerControl InitializeAfterLoad and VirtualScrollBar_ValueChanged).
///         Rows here are longs, so a source above 4 GiB or with more than 2^31 rows scrolls. A slider value is a
///         double, which holds every row up to <see cref="ExactRows" /> exactly; past that (a source above 128 PiB) a
///         value names a row near the wanted one, and the result is still kept within the rows.
///     </para>
///     <para>
///         This file depends only on the base class library, so it is linked into the WinUI test project. Every member
///         is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexScrollRange
{
    /// <summary>The row count (2^53) up to which every row is held exactly by a slider value.</summary>
    public const long ExactRows = 1L << 53;

    /// <summary>The slider's maximum for the last top row.</summary>
    /// <param name="maxTopRow">The total rows minus the visible rows, zero or more.</param>
    /// <returns>The row as a slider value; zero when every row fits.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The row is negative.</exception>
    public static double Maximum(long maxTopRow)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxTopRow);
        return maxTopRow;
    }

    /// <summary>The slider value that shows a top row.</summary>
    /// <param name="row">The top row; kept from 0 through <paramref name="maxTopRow" />.</param>
    /// <param name="maxTopRow">The last top row, zero or more.</param>
    /// <returns>The kept row as a slider value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The last top row is negative.</exception>
    public static double ValueFor(long row, long maxTopRow)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxTopRow);
        return Math.Clamp(row, 0, maxTopRow);
    }

    /// <summary>The top row a slider value stands for, after the user moved the thumb or pressed a key on it.</summary>
    /// <param name="value">The slider's new value.</param>
    /// <param name="maxTopRow">The last top row, zero or more.</param>
    /// <returns>
    ///     The nearest row (a half rounds away from zero), kept from 0 through <paramref name="maxTopRow" />; 0 for a
    ///     value that is not a number.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The last top row is negative.</exception>
    public static long RowFor(double value, long maxTopRow)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxTopRow);
        if (double.IsNaN(value) || value <= 0)
        {
            return 0;
        }

        var rounded = Math.Round(value, MidpointRounding.AwayFromZero);
        return rounded >= maxTopRow ? maxTopRow : (long)rounded;
    }

    /// <summary>
    ///     The slider's Page Up and Page Down step: one screen of rows, as the view's own Page keys step.
    /// </summary>
    /// <param name="visibleRows">The rows the hex area shows.</param>
    /// <returns>The visible rows, at least one.</returns>
    public static double PageStep(int visibleRows) => Math.Max(1, visibleRows);
}
