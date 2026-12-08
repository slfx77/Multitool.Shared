// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The one table control: a header and rows built from the same <see cref="TableColumn{TRow}" /> list, over a
///     <see cref="TableProjection{TRow}" /> of the application's <see cref="ITableRows{TRow}" />. It sorts from the header
///     with unknown values last, resizes and fits columns, offers a cell Copy, selects one row or none, activates a row
///     on double-click or Enter, and shows check boxes with an optional header check-all.
/// </summary>
/// <remarks>
///     <para>
///         Bind a source with <see cref="Bind{TRow}" />; the returned <see cref="ItemTableBinding{TRow}" /> carries the
///         projection, the sort, the selection, the checks and the row events, typed by the application's row. A new
///         source is a new binding: binding again replaces the previous one. The table's look is BMT's Assets Details
///         list until the owner's mock-ups replace it.
///     </para>
///     <para>
///         The presenter is the Shared <c>ThumbnailGallery</c> in List mode, as plan B.2 keeps both view modes on it:
///         its virtualized GridView with an ItemsStackPanel of CacheLength 2.0, its per-mode scroll offsets and its List
///         header geometry, which scrolls a wide table and its header sideways together. List mode only for now; checks
///         in a tree, expansion, status and icon cells, the Thumbnail mode and the application's row menu items are not
///         drawn, and <see cref="Bind{TRow}" /> refuses options and columns that need them.
///     </para>
///     <para>
///         Automation identities derive from this control's AutomationId (or "Table"): <c>{id}.Header</c>,
///         <c>{id}.Sort.{column}</c>, <c>{id}.Caption.{column}</c>, <c>{id}.Resize.{column}</c>, <c>{id}.CheckAll</c>,
///         <c>{id}.Rows</c>, <c>{id}.Row</c>, <c>{id}.Check</c> and <c>{id}.Copy.*</c>. Set it before binding. Use on the
///         UI thread.
///     </para>
/// </remarks>
public sealed partial class ItemTable : UserControl, IDisposable
{
    private IDisposable? _binding;
    private bool _disposed;
    private Action<Grid, bool>? _rowLoaded;
    private Action<Grid, object?>? _showRow;
    private ItemTableStyles? _styles;

    /// <summary>Creates an empty table.</summary>
    public ItemTable()
    {
        InitializeComponent();
    }

    /// <summary>
    ///     Whether fitting a column also measures the text of rows that are not realized; true by default. Set false for
    ///     a lazy or very large source, as BMT's Assets and NMT's Files lists set it on their gallery, so a fit reads
    ///     only the header and the realized cells.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Set after the table was disposed.</exception>
    public bool MeasuresUnrealizedRows
    {
        get => Presenter.MeasuresUnrealizedRows;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            Presenter.MeasuresUnrealizedRows = value;
        }
    }

    /// <summary>The table's look, read on first use.</summary>
    internal ItemTableStyles Styles => _styles ??= new ItemTableStyles(Resources);

    /// <summary>
    ///     Shows a source's rows, replacing the current binding. The table owns the projection it creates and disposes it
    ///     with the binding.
    /// </summary>
    /// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
    /// <param name="columns">The columns in display order; hidden ones are kept for later.</param>
    /// <param name="rows">The application's rows.</param>
    /// <param name="options">Checks, check-all, selection and the tie-break column.</param>
    /// <param name="localization">The window's live localization; captions are catalog keys.</param>
    /// <param name="cellTemplates">The template of each <see cref="TableColumnKind.Custom" /> column by identity; each gets the application's row as its data.</param>
    /// <param name="searchFields">A row's searchable texts, or null to search every shown text column.</param>
    /// <param name="siblingGroup">A row's group among its siblings, lower first in both directions, or null.</param>
    /// <returns>The binding: the projection, sort, selection, checks and row events.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Two columns share an identity, a check column is in a table without checks, a custom column has no template,
    ///     or a header check-all has no check column.
    /// </exception>
    /// <exception cref="NotSupportedException">The options expand rows, or a column is a status or icon column.</exception>
    /// <exception cref="ObjectDisposedException">The table was disposed.</exception>
    public ItemTableBinding<TRow> Bind<TRow>(IReadOnlyList<TableColumn<TRow>> columns, ITableRows<TRow> rows,
        TableOptions options, LocalizationController localization,
        IReadOnlyDictionary<string, DataTemplate>? cellTemplates = null,
        Func<TRow, IEnumerable<string?>>? searchFields = null, Func<TRow, int>? siblingGroup = null)
        where TRow : class
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(localization);
        var templates = cellTemplates is null
            ? new Dictionary<string, DataTemplate>(StringComparer.Ordinal)
            : new Dictionary<string, DataTemplate>(cellTemplates, StringComparer.Ordinal);
        ItemTableRowFactory<TRow>.Validate(columns, options, templates);
        Unbind();
        return new ItemTableBinding<TRow>(this, Presenter, Styles, columns, rows, options, localization, templates,
            searchFields, siblingGroup);
    }

    /// <summary>Disposes the current binding, leaving the table empty.</summary>
    public void Unbind()
    {
        var binding = _binding;
        _binding = null;
        _showRow = null;
        _rowLoaded = null;
        binding?.Dispose();
    }

    /// <summary>Disposes the binding and the presenter. Repeated disposal is harmless.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unbind();
        Presenter.Dispose();
    }

    /// <summary>Makes a binding the one whose rows this table's row template reports to.</summary>
    /// <param name="binding">The new binding.</param>
    /// <param name="showRow">Shows a row template root's new data.</param>
    /// <param name="rowLoaded">Reports a row template root entering or leaving the visual tree.</param>
    internal void Adopt(IDisposable binding, Action<Grid, object?> showRow, Action<Grid, bool> rowLoaded)
    {
        _binding = binding;
        _showRow = showRow;
        _rowLoaded = rowLoaded;
    }

    /// <summary>Forgets a binding that is disposing, if it is still the current one.</summary>
    /// <param name="binding">The disposing binding.</param>
    internal void Release(IDisposable binding)
    {
        if (!ReferenceEquals(_binding, binding))
        {
            return;
        }

        _binding = null;
        _showRow = null;
        _rowLoaded = null;
    }

    /// <summary>Exposes the table as one group that keeps the peers of its header and rows.</summary>
    /// <returns>The table's automation peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new ItemTableAutomationPeer(this);
    }

    /// <summary>Gives a row template root its new row, a new one or a recycled one.</summary>
    /// <param name="sender">The row template root.</param>
    /// <param name="args">The new data context: a projection row, or null.</param>
    private void OnRowDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is Grid row)
        {
            _showRow?.Invoke(row, args.NewValue);
        }
    }

    /// <summary>Lets a row follow its data while it is in the visual tree.</summary>
    /// <param name="sender">The row template root.</param>
    /// <param name="args">Unused.</param>
    private void OnRowLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is Grid row)
        {
            _rowLoaded?.Invoke(row, true);
        }
    }

    /// <summary>Stops a row following its data once it leaves the visual tree.</summary>
    /// <param name="sender">The row template root.</param>
    /// <param name="args">Unused.</param>
    private void OnRowUnloaded(object sender, RoutedEventArgs args)
    {
        if (sender is Grid row)
        {
            _rowLoaded?.Invoke(row, false);
        }
    }
}
