// SPDX-License-Identifier: 0BSD
// Owned NMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     One page of a paged table, as NMT's hash candidates page ten at a time: which page is shown, how many rows a page
///     holds and how many rows there are. A page index past the last page is clamped to the last page, so a page never
///     starts after the rows end.
/// </summary>
/// <remarks>
///     Previous is possible on every page but the first; Next while rows follow the page (NMT's rule: the page's first
///     row plus the page size is less than the number of rows). With no rows there is no page to show:
///     <see cref="PageCount" /> and <see cref="Count" /> are 0 and neither move is possible.
/// </remarks>
public sealed record TablePage
{
    /// <summary>Describes a page, clamping the index to the last page.</summary>
    /// <param name="index">The zero-based page index.</param>
    /// <param name="size">The number of rows a page holds.</param>
    /// <param name="total">The number of rows in all pages.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The size is not positive, or the index or the number of rows is negative.
    /// </exception>
    public TablePage(int index, int size, int total)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        Size = size;
        Total = total;
        Index = Math.Min(index, Math.Max(0, PageCount - 1));
    }

    /// <summary>The zero-based page index; at most the last page's.</summary>
    public int Index { get; }

    /// <summary>The number of rows a page holds.</summary>
    public int Size { get; }

    /// <summary>The number of rows in all pages.</summary>
    public int Total { get; }

    /// <summary>The number of pages: 0 with no rows, else the rows divided by the page size, rounded up.</summary>
    public int PageCount => (int)(((long)Total + Size - 1) / Size);

    /// <summary>The zero-based index of the page's first row among all rows.</summary>
    public int First => Index * Size;

    /// <summary>The number of rows the page shows: the page size, fewer on the last page, 0 with no rows.</summary>
    public int Count => Math.Min(Size, Total - First);

    /// <summary>The index after the page's last row, which is also the one-based number of its last row.</summary>
    public int End => First + Count;

    /// <summary>Whether a page comes before this one.</summary>
    public bool CanMovePrevious => Index > 0;

    /// <summary>Whether rows follow this page.</summary>
    public bool CanMoveNext => (long)First + Size < Total;

    /// <summary>The page before this one, or this page when it is the first.</summary>
    /// <returns>The page.</returns>
    public TablePage Previous() => CanMovePrevious ? new TablePage(Index - 1, Size, Total) : this;

    /// <summary>The page after this one, or this page when no rows follow it.</summary>
    /// <returns>The page.</returns>
    public TablePage Next() => CanMoveNext ? new TablePage(Index + 1, Size, Total) : this;

    /// <summary>The first page of the same rows.</summary>
    /// <returns>The page.</returns>
    public TablePage FirstPage() => Index == 0 ? this : new TablePage(0, Size, Total);

    /// <summary>The same page over another number of rows, moved to the last page when the rows no longer reach it.</summary>
    /// <param name="total">The new number of rows.</param>
    /// <returns>The page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The number of rows is negative.</exception>
    public TablePage WithTotal(int total) => total == Total ? this : new TablePage(Index, Size, total);
}
