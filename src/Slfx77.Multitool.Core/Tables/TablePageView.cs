// SPDX-License-Identifier: 0BSD
// Owned NMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Collections;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     One page of a projection's shown rows, as a list control binds it: the rows of <see cref="Page" /> in display
///     order, each a <see cref="TableRow{TRow}" /> of the projection. It follows the projection, moving to the last page
///     when the shown rows no longer reach the current one, and starts again at the first page when the application
///     reports new rows, as NMT's hash candidates start again for each hash.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     Use on the projection's presentation thread. The page holds a copy of its rows taken after each publication of
///     the projection and each move, and reports each as one reset, so a list control never reads rows the projection
///     is still publishing. Sorting, filtering and checks stay with the projection; a search should start again at the
///     first page (<see cref="MoveFirst" />), as the table that draws pages does. After <see cref="Dispose" /> the page
///     stops following and the moves throw <see cref="ObjectDisposedException" />.
/// </remarks>
[SuppressMessage("Design", "CA1010:Generic interface should also be implemented",
    Justification =
        "WinUI item controls bind this non-generic IList with INotifyCollectionChanged, as for TableProjection.")]
public sealed class TablePageView<TRow> : IList, INotifyCollectionChanged, IDisposable where TRow : class
{
    private readonly TableProjection<TRow> _projection;
    private readonly ITableRows<TRow> _rows;
    private bool _disposed;
    private TableRow<TRow>[] _shown = [];

    /// <summary>Shows the first page of the projection's shown rows.</summary>
    /// <param name="projection">The shown rows.</param>
    /// <param name="rows">The application's rows the projection shows, whose new rows start again at the first page.</param>
    /// <param name="pageSize">The number of rows a page holds.</param>
    /// <exception cref="ArgumentNullException">The projection or the rows are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The page size is not positive.</exception>
    public TablePageView(TableProjection<TRow> projection, ITableRows<TRow> rows, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(rows);
        _projection = projection;
        _rows = rows;
        Page = new TablePage(0, pageSize, projection.Count);
        Take();
        projection.ProjectionChanged += Projection_ProjectionChanged;
        rows.RowsChanged += Rows_RowsChanged;
    }

    /// <summary>The page shown.</summary>
    public TablePage Page { get; private set; }

    /// <summary>The number of rows on the page.</summary>
    public int Count => _shown.Length;

    /// <summary>Always true: the page changes only through its moves and the projection.</summary>
    public bool IsReadOnly => true;

    /// <summary>Always true: the list cannot be changed through <see cref="IList" />.</summary>
    public bool IsFixedSize => true;

    /// <summary>Always false: use the page on its presentation thread.</summary>
    public bool IsSynchronized => false;

    /// <summary>A token kept for <see cref="ICollection" />; the page takes no lock.</summary>
    public object SyncRoot { get; } = new();

    /// <summary>The <see cref="TableRow{TRow}" /> at an index of the page; setting is not supported.</summary>
    /// <param name="index">A zero-based index within the page.</param>
    /// <exception cref="NotSupportedException">A value is set.</exception>
    public object? this[int index]
    {
        get => _shown[index];
        set => throw new NotSupportedException();
    }

    /// <summary>Raised on the presentation thread as one reset after the page's rows changed.</summary>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>Raised after the page or its rows changed, once <see cref="Page" /> and the rows are current.</summary>
    public event EventHandler? PageChanged;

    /// <summary>Shows the page before this one.</summary>
    /// <returns>Whether the page moved; false on the first page.</returns>
    /// <exception cref="ObjectDisposedException">The page was disposed.</exception>
    public bool MovePrevious() => Move(Page.Previous());

    /// <summary>Shows the page after this one.</summary>
    /// <returns>Whether the page moved; false when no rows follow it.</returns>
    /// <exception cref="ObjectDisposedException">The page was disposed.</exception>
    public bool MoveNext() => Move(Page.Next());

    /// <summary>Shows the first page, as after a new search.</summary>
    /// <returns>Whether the page moved; false on the first page.</returns>
    /// <exception cref="ObjectDisposedException">The page was disposed.</exception>
    public bool MoveFirst() => Move(Page.FirstPage());

    /// <summary>Stops following the projection and the rows.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _projection.ProjectionChanged -= Projection_ProjectionChanged;
        _rows.RowsChanged -= Rows_RowsChanged;
    }

    /// <summary>Whether this <see cref="TableRow{TRow}" /> is on the page.</summary>
    /// <param name="value">A value.</param>
    public bool Contains(object? value) => IndexOf(value) >= 0;

    /// <summary>The index of a <see cref="TableRow{TRow}" /> on the page, or -1.</summary>
    /// <param name="value">A value.</param>
    public int IndexOf(object? value) => value is TableRow<TRow> row ? Array.IndexOf(_shown, row) : -1;

    /// <summary>Copies the page's rows into an array.</summary>
    /// <param name="array">The destination.</param>
    /// <param name="index">The first destination index.</param>
    public void CopyTo(Array array, int index) => _shown.CopyTo(array, index);

    /// <summary>Enumerates the page's rows.</summary>
    public IEnumerator GetEnumerator() => _shown.GetEnumerator();

    /// <summary>Not supported: the page is read-only.</summary>
    /// <param name="value">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public int Add(object? value) => throw new NotSupportedException();

    /// <summary>Not supported: the page is read-only.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Clear() => throw new NotSupportedException();

    /// <summary>Not supported: the page is read-only.</summary>
    /// <param name="index">Unused.</param>
    /// <param name="value">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Insert(int index, object? value) => throw new NotSupportedException();

    /// <summary>Not supported: the page is read-only.</summary>
    /// <param name="value">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Remove(object? value) => throw new NotSupportedException();

    /// <summary>Not supported: the page is read-only.</summary>
    /// <param name="index">Unused.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void RemoveAt(int index) => throw new NotSupportedException();

    /// <summary>Shows another page, unless it is the one shown.</summary>
    /// <param name="page">The page to show.</param>
    /// <returns>Whether the page moved.</returns>
    private bool Move(TablePage page)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (page == Page)
        {
            return false;
        }

        Page = page;
        Publish();
        return true;
    }

    /// <summary>Copies the page's rows, then reports them as one reset and the page as changed.</summary>
    private void Publish()
    {
        Take();
        CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        PageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Copies the rows of <see cref="Page" /> from the projection.</summary>
    private void Take()
    {
        var page = Page;
        var shown = new TableRow<TRow>[page.Count];
        for (var index = 0; index < shown.Length; index++)
        {
            shown[index] = _projection.RowAt(page.First + index);
        }

        _shown = shown;
    }

    /// <summary>Follows a publication: the same page over the new number of rows, read again.</summary>
    /// <param name="sender">The projection.</param>
    /// <param name="args">Unused.</param>
    private void Projection_ProjectionChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        Page = Page.WithTotal(_projection.Count);
        Publish();
    }

    /// <summary>Starts again at the first page after the application reported new rows.</summary>
    /// <param name="sender">The rows adapter.</param>
    /// <param name="args">Unused.</param>
    private void Rows_RowsChanged(object? sender, EventArgs args)
    {
        if (!_disposed)
        {
            Move(Page.FirstPage());
        }
    }
}
