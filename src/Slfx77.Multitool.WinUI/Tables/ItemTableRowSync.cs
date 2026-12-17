// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     Keeps the realized rows in step with the header: it shows each row the gallery realizes or recycles, fits the
///     automatic columns once rows first show, fits a column when its resize handle is double-tapped, and after every
///     change of column set, width, size or shown rows gives the rows the header's widths and the gallery the table's
///     extent. Layout requests made during a layout pass run once, after it.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>Split out of <see cref="ItemTableBinding{TRow}" />, which owns it. Use on the UI thread.</remarks>
internal sealed class ItemTableRowSync<TRow> where TRow : class
{
    private readonly ItemTableColumns<TRow> _columns;
    private readonly ItemTableRowFactory<TRow> _factory;
    private readonly ThumbnailGallery _gallery;
    private readonly ItemTableHeader<TRow> _header;
    private readonly ItemTableRowLayout _layout;
    private readonly TableProjection<TRow> _projection;
    private bool _autoFitPending;
    private bool _queued;
    private bool _stopped;

    /// <summary>Creates the row sync of one binding; it listens once attached.</summary>
    /// <param name="gallery">The presenter.</param>
    /// <param name="header">The header cells.</param>
    /// <param name="columns">The header's column geometry.</param>
    /// <param name="factory">The row cells.</param>
    /// <param name="projection">The shown rows.</param>
    internal ItemTableRowSync(ThumbnailGallery gallery, ItemTableHeader<TRow> header, ItemTableColumns<TRow> columns,
        ItemTableRowFactory<TRow> factory, TableProjection<TRow> projection)
    {
        _gallery = gallery;
        _header = header;
        _columns = columns;
        _factory = factory;
        _projection = projection;
        _layout = new ItemTableRowLayout(gallery, header.Strip);
    }

    /// <summary>Starts following the header's columns and size and the gallery's containers.</summary>
    internal void Attach()
    {
        _columns.Changed += Columns_Changed;
        _columns.FitRequested += Columns_FitRequested;
        _header.Strip.SizeChanged += Header_SizeChanged;
        _gallery.ItemsView.ContainerContentChanging += Rows_ContainerContentChanging;
    }

    /// <summary>Stops following, and stops every realized row following its row objects.</summary>
    internal void Stop()
    {
        _stopped = true;
        _columns.Changed -= Columns_Changed;
        _columns.FitRequested -= Columns_FitRequested;
        _header.Strip.SizeChanged -= Header_SizeChanged;
        _gallery.ItemsView.ContainerContentChanging -= Rows_ContainerContentChanging;
        foreach (var (_, row) in _layout.RealizedRows())
        {
            _factory.Release(row);
        }
    }

    /// <summary>After a new column set: its automatic columns are fitted once rows show, and the rows are laid out.</summary>
    internal void ColumnsApplied()
    {
        _autoFitPending = _columns.AutoColumns().Count > 0;
        Synchronize(refill: false);
    }

    /// <summary>Lays the rows out once the current layout pass has run; repeated requests coalesce.</summary>
    internal void QueueSync()
    {
        if (_queued || _stopped)
        {
            return;
        }

        _queued = true;
        if (!_header.Strip.DispatcherQueue.TryEnqueue(() =>
            {
                _queued = false;
                Synchronize(refill: false);
            }))
        {
            _queued = false;
        }
    }

    /// <summary>
    ///     Rebuilds realized rows of an older column set, fits the automatic columns the first time rows show, then
    ///     gives the rows the header's widths and the gallery the table's extent.
    /// </summary>
    /// <param name="refill">Whether every realized row reads its cells again.</param>
    internal void Synchronize(bool refill)
    {
        if (_stopped)
        {
            return;
        }

        var rows = _layout.RealizedRows();
        var widths = _layout.LaidOutWidths();
        foreach (var (container, row) in rows)
        {
            _factory.Show(row, _gallery.ItemsView.ItemFromContainer(container) as TableRow<TRow>, widths, refill);
        }

        if (_autoFitPending && widths is not null && rows.Length > 0 && _projection.Count > 0)
        {
            _autoFitPending = false;
            foreach (var index in _columns.AutoColumns())
            {
                FitColumn(index, remember: false);
            }

            // The fitted widths reach the header in the next layout pass; its size change lays the rows out.
            return;
        }

        _layout.Apply(rows, _columns.MinimumExtent());
    }

    /// <summary>Shows a row template root's new row.</summary>
    /// <param name="row">The root.</param>
    /// <param name="value">Its data context.</param>
    internal void ShowRow(Grid row, object? value)
    {
        if (!_stopped)
        {
            _factory.Show(row, value as TableRow<TRow>, _layout.LaidOutWidths(), refill: false);
        }
    }

    /// <summary>Lets a row follow its objects while loaded, and lays the rows out when one arrives.</summary>
    /// <param name="row">The root.</param>
    /// <param name="loaded">Whether it is in the visual tree.</param>
    internal void RowLoaded(Grid row, bool loaded)
    {
        if (_stopped)
        {
            return;
        }

        _factory.SetLive(row, loaded);
        if (loaded)
        {
            QueueSync();
        }
    }

    /// <summary>
    ///     Fits a column to the header cell, the realized cells and, unless the table measures only realized rows
    ///     (<see cref="ItemTable.MeasuresUnrealizedRows" />), the text of every shown row.
    /// </summary>
    /// <param name="index">The column.</param>
    /// <param name="remember">Whether the width is kept as the user's choice.</param>
    private void FitColumn(int index, bool remember)
    {
        var width = Math.Max(_header.MeasureCell(index), _layout.MeasureColumn(index));
        if (_gallery.MeasuresUnrealizedRows)
        {
            width = Math.Max(width, _factory.MeasureTexts(index, _projection.Rows));
        }

        _columns.Fit(index, width, remember);
    }

    /// <summary>Names a newly bound container after its row and lays the rows out.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The container's binding notification; only the first phase of a live container is used.</param>
    private void Rows_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (_stopped || args.InRecycleQueue || args.Phase != 0 ||
            args.Item is not TableRow<TRow> row || args.ItemContainer is not GridViewItem container)
        {
            return;
        }

        _factory.NameContainer(container, row);
        QueueSync();
    }

    /// <summary>Lays the rows out after a header column changed width.</summary>
    private void Columns_Changed(object? sender, EventArgs args) => QueueSync();

    /// <summary>Fits a double-tapped handle's column and keeps the width as the user's choice.</summary>
    private void Columns_FitRequested(object? sender, int index)
    {
        if (!_stopped)
        {
            FitColumn(index, remember: true);
        }
    }

    /// <summary>Lays the rows out after the header's size changed, such as when the window is resized.</summary>
    private void Header_SizeChanged(object sender, SizeChangedEventArgs args) => QueueSync();
}
