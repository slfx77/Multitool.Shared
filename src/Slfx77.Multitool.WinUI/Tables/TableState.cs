using System.Collections;
using System.Globalization;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.UI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;
using static Slfx77.Multitool.WinUI.Tables.FileTableBehavior;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>Owns one mounted native table's column, sort and copy interactions while borrowing its source rows.</summary>
internal sealed class TableState : IDisposable
{
    private const double SplitterWidth = 8;
    private const double CellFitPadding = 8;
    private const double SortGlyphAllowance = 18;
    private readonly List<(ColumnDefinition Column, long Token)> _columnCallbacks = [];
    private readonly Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> _galleryCopyItem;
    private readonly List<HeaderRegistration> _headers = [];
    private readonly HashSet<LocalizationController> _languageOwners = [];

    private readonly Grid _host;
    private readonly List<GridSplitter> _splitters = [];
    private bool _ascending = true;
    private bool _changingSource;
    private bool _enabled;
    private ThumbnailGallery? _gallery;
    private Grid? _header;
    private ListViewBase? _listView;
    private LocalizationController? _localization;
    private Predicate<object?>? _rowFilter;
    private SortedTableView? _sortedView;
    private string? _sortProperty;
    private IList? _sourceItems;
    private bool _started;
    private IStringCatalog _strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
    private bool _syncQueued;

    /// <summary>Borrows a native host; mounting attaches interactions to its current header and item view.</summary>
    /// <param name="host">The existing native table host.</param>
    public TableState(Grid host)
    {
        _host = host;
        _galleryCopyItem = CreateGalleryCopyItem;
    }

    /// <summary>Identifies source replacement and synchronous or deferred projection notifications.</summary>
    public bool IsUpdating => _changingSource || _sortedView?.IsUpdating == true;

    /// <summary>The borrowed owner's callback after a successful projection publication; released on disable.</summary>
    public Action? ProjectionChangedHandler { get; set; }

    /// <summary>Releases owned subscriptions; borrowed source rows remain caller-owned.</summary>
    public void Dispose()
    {
        Disable();
    }

    /// <summary>Subscribes to mounting and starts immediately when the host is already loaded.</summary>
    public void Enable()
    {
        if (_enabled)
        {
            return;
        }

        _enabled = true;
        _host.Loaded += Host_Loaded;
        _host.Unloaded += Host_Unloaded;
        if (_host.IsLoaded)
        {
            Start();
        }
    }

    /// <summary>
    ///     Unsubscribes native handlers, removes owned splitters and returns the original source before disposing its
    ///     projection.
    /// </summary>
    private void Disable()
    {
        if (!_enabled)
        {
            return;
        }

        _enabled = false;
        ProjectionChangedHandler = null;
        _host.Loaded -= Host_Loaded;
        _host.Unloaded -= Host_Unloaded;
        Stop();
        if (_header != null)
        {
            foreach (var splitter in _splitters)
            {
                splitter.DoubleTapped -= Splitter_DoubleTapped;
                _header.Children.Remove(splitter);
            }
        }

        _splitters.Clear();

        if (_sortedView != null)
        {
            _changingSource = true;
            try
            {
                if (_listView != null && _sourceItems != null)
                    _listView.ItemsSource = _sourceItems;
            }
            finally
            {
                RetireProjection();
                _changingSource = false;
            }
        }

        _sourceItems = null;
    }

    /// <summary>Starts interaction subscriptions when the retained host is mounted.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    private void Host_Loaded(object sender, RoutedEventArgs e)
    {
        Start();
    }

    /// <summary>Detaches mounted interaction callbacks while retaining sort and source state.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    private void Host_Unloaded(object sender, RoutedEventArgs e)
    {
        Stop();
    }

    /// <summary>
    ///     Uses explicit native composition or legacy descendant discovery, then attaches mounted localization, sizing,
    ///     sorting and copy handlers.
    /// </summary>
    private void Start()
    {
        if (_started)
        {
            return;
        }

        _listView = GetItemsView(_host) ?? _host.Children.OfType<ListViewBase>().FirstOrDefault()
            ?? FindDescendant<ListViewBase>(_host);
        _header = GetHeader(_host) ?? _host.Children.OfType<Grid>()
                .FirstOrDefault(grid => grid.ColumnDefinitions.Count > 1)
            ?? FindDescendant<Grid>(_host, grid => grid.ColumnDefinitions.Count > 1 && !GetIsRow(grid));

        if (_listView == null || _header == null || _header.ColumnDefinitions.Count < 2)
        {
            return;
        }

        _started = true;
        _localization = Localization.Localization.GetContext(_host);
        RegisterHeaders();
        _localization ??= _headers.Select(header => header.Localization).FirstOrDefault(owner => owner is not null);
        RefreshStringCatalog();
        if (_localization is not null) _languageOwners.Add(_localization);
        foreach (var owner in _languageOwners) owner.Language.Changed += DisplayLanguage_Changed;
        UpdateHeaderIndicators();

        if (_sourceItems is not null || _rowFilter is not null) EnsureSortedView();

        EnsureSplitters();
        RegisterColumnCallbacks();

        _header.SizeChanged += Header_SizeChanged;
        _listView.ContainerContentChanging += ListView_ContainerContentChanging;
        _listView.RightTapped += ListView_RightTapped;
        AttachGallery();
        QueueColumnSync();
    }

    /// <summary>Offers the cell Copy to a shared gallery whose native item view is this table's, if one owns it.</summary>
    /// <remarks>Tables over an application's own list view find no gallery and keep their own Copy menu.</remarks>
    private void AttachGallery()
    {
        var view = _listView;
        _gallery = view == null
            ? null
            : FindAncestor(view, element =>
                element is ThumbnailGallery gallery && ReferenceEquals(gallery.ItemsView, view)) as ThumbnailGallery;
        _gallery?.AttachTableCopy(_galleryCopyItem);
    }

    /// <summary>Detaches mounted localization, header, item-view and width callbacks without mutating source rows.</summary>
    private void Stop()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        foreach (var owner in _languageOwners) owner.Language.Changed -= DisplayLanguage_Changed;
        _languageOwners.Clear();
        _localization = null;

        if (_header != null)
        {
            _header.SizeChanged -= Header_SizeChanged;
        }

        if (_listView != null)
        {
            _listView.ContainerContentChanging -= ListView_ContainerContentChanging;
            _listView.RightTapped -= ListView_RightTapped;
        }

        _gallery?.DetachTableCopy(_galleryCopyItem);
        _gallery = null;

        foreach (var registration in _headers)
        {
            registration.Button.Click -= Header_Click;
        }

        _headers.Clear();

        foreach (var (column, token) in _columnCallbacks)
        {
            column.UnregisterPropertyChangedCallback(ColumnDefinition.WidthProperty, token);
        }

        _columnCallbacks.Clear();
    }

    /// <summary>Captures invariant property paths and original English labels before attaching header activation.</summary>
    private void RegisterHeaders()
    {
        if (_header == null)
        {
            return;
        }

        foreach (var button in DescendantsAndSelf(_header).OfType<Button>())
        {
            var property = GetSortProperty(button);
            if (string.IsNullOrWhiteSpace(property))
            {
                continue;
            }

            var owner = Localization.Localization.GetContext(button) ?? _localization;
            var label = (owner?.Resolve(button, ContentControl.ContentProperty,
                    button.Content?.ToString() ?? property,
                    GetEnglishCatalog(_host)) ?? button.Content?.ToString() ?? property)
                .TrimEnd()
                .TrimEnd('▲', '▼')
                .TrimEnd();
            _headers.Add(new HeaderRegistration(button, label, property, owner));
            if (owner is not null) _languageOwners.Add(owner);
            button.Click += Header_Click;
        }
    }

    /// <summary>Creates one owned resize handle between adjacent header columns while retaining a fluid final column.</summary>
    private void EnsureSplitters()
    {
        if (_header == null || _splitters.Count > 0)
        {
            return;
        }

        for (var index = 0; index < _header.ColumnDefinitions.Count - 1; index++)
        {
            var column = _header.ColumnDefinitions[index];
            if (column.MinWidth <= 0)
            {
                var declaredWidth = column.Width.IsAbsolute ? column.Width.Value : 0;
                column.MinWidth = declaredWidth is > 0 and <= 40 ? 28 : 44;
            }

            var splitter = new GridSplitter
            {
                Width = SplitterWidth,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Stretch,
                ResizeDirection = GridSplitter.GridResizeDirection.Columns,
                ResizeBehavior = GridSplitter.GridResizeBehavior.CurrentAndNext,
                Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                IsTabStop = true,
                IsDoubleTapEnabled = true
            };

            Grid.SetColumn(splitter, index);
            Canvas.SetZIndex(splitter, 100);
            splitter.DoubleTapped += Splitter_DoubleTapped;
            ToolTipService.SetToolTip(splitter, _strings.GetString("Table.ResizeHint"));
            AutomationProperties.SetName(splitter, _strings.Format("Table.ResizeColumn", index + 1));
            AutomationProperties.SetHelpText(
                splitter,
                _strings.GetString("Table.ResizeHelp"));
            _header.Children.Add(splitter);
            _splitters.Add(splitter);
        }

        var lastColumn = _header.ColumnDefinitions[^1];
        if (lastColumn.MinWidth <= 0)
        {
            lastColumn.MinWidth = 44;
        }
    }

    /// <summary>Fits the activated column to source and realized cell text without changing row order.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    private void Splitter_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (sender is not GridSplitter splitter || _header == null)
        {
            return;
        }

        var columnIndex = Grid.GetColumn(splitter);
        if (columnIndex < 0 || columnIndex >= _header.ColumnDefinitions.Count - 1)
        {
            return;
        }

        FitColumnToContents(columnIndex);
        e.Handled = true;
    }

    /// <summary>Measures one column and borrows available width from a fluid neighbor while preserving the table width.</summary>
    /// <param name="columnIndex">The zero-based header column to inspect or resize.</param>
    private void FitColumnToContents(int columnIndex)
    {
        if (_header == null || _listView == null)
        {
            return;
        }

        var desiredWidth = MeasureColumnContents(_header, columnIndex, true);
        foreach (var row in DescendantsAndSelf(_listView).OfType<Grid>().Where(GetIsRow))
        {
            desiredWidth = Math.Max(
                desiredWidth,
                MeasureColumnContents(row, columnIndex, false));
        }

        desiredWidth = Math.Max(desiredWidth, MeasureSourceContents(columnIndex));

        if (desiredWidth <= 0)
        {
            return;
        }

        var column = _header.ColumnDefinitions[columnIndex];
        var fluidIndex = Enumerable.Range(0, _header.ColumnDefinitions.Count)
            .FirstOrDefault(index => index != columnIndex &&
                                     _header.ColumnDefinitions[index].Width.IsStar, -1);
        if (fluidIndex < 0)
        {
            fluidIndex = columnIndex == _header.ColumnDefinitions.Count - 1
                ? 0
                : _header.ColumnDefinitions.Count - 1;
        }

        var fluidColumn = _header.ColumnDefinitions[fluidIndex];
        var availableWidth = column.ActualWidth +
                             Math.Max(0, fluidColumn.ActualWidth - fluidColumn.MinWidth);
        if (availableWidth <= 0)
        {
            return;
        }

        // Let the table's fluid column absorb the change. This can borrow
        // spare filename width for a long Format value and, unlike turning
        // both sides of the clicked separator into pixels, keeps the table
        // responsive when its window is resized.
        var minimum = Math.Max(0, column.MinWidth);
        var fittedWidth = Math.Clamp(
            Math.Ceiling(desiredWidth + CellFitPadding),
            minimum,
            Math.Max(minimum, availableWidth));

        column.Width = new GridLength(fittedWidth, GridUnitType.Pixel);
        if (!fluidColumn.Width.IsStar)
        {
            fluidColumn.Width = new GridLength(1, GridUnitType.Star);
        }

        QueueColumnSync();
    }

    /// <summary>Measures existing source display values so unrealized rows can contribute to a requested column fit.</summary>
    /// <param name="columnIndex">The zero-based header column to inspect or resize.</param>
    private double MeasureSourceContents(int columnIndex)
    {
        if (_listView == null)
        {
            return 0;
        }

        var registration = _headers.FirstOrDefault(header =>
            Grid.GetColumn(header.Button) == columnIndex);
        if (registration == null)
        {
            return 0;
        }

        var source = _sourceItems ?? _listView.ItemsSource as IList;
        if (source == null)
        {
            return 0;
        }

        object?[] items;
        try
        {
            items = source.Cast<object?>().ToArray();
        }
        catch (InvalidOperationException)
        {
            // A producer may be publishing a scan result on the same turn.
            // Realized rows still provide a useful best-effort fit.
            return 0;
        }

        var probe = new TextBlock { TextWrapping = TextWrapping.NoWrap };
        var width = 0d;
        foreach (var item in items)
        {
            var text = GetSourceDisplayText(item, registration);
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            probe.Text = text;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            width = Math.Max(width, probe.DesiredSize.Width);
        }

        return width;
    }

    /// <summary>Resolves the original caption-derived display property before falling back to the invariant sorting path.</summary>
    /// <param name="item">The source row or native object being inspected.</param>
    /// <param name="registration">The header caption and invariant row-property mapping.</param>
    private static string? GetSourceDisplayText(object? item, HeaderRegistration registration)
    {
        if (item == null)
        {
            return null;
        }

        var labelProperty = string.Concat(registration.Label.Where(char.IsLetterOrDigit)) + "Display";
        var leafProperty = registration.Property.Split('.', StringSplitOptions.RemoveEmptyEntries)[^1];
        var value = TablePropertyValue.Get(item, labelProperty)
                    ?? TablePropertyValue.Get(item, leafProperty + "Display");
        if (value == null && leafProperty.Equals("DurationSec", StringComparison.Ordinal))
        {
            value = TablePropertyValue.Get(item, "DurationDisplay");
        }

        value ??= TablePropertyValue.Get(item, registration.Property);

        return value switch
        {
            null => null,
            string text => text,
            byte or sbyte or short or ushort or int or uint or long or ulong =>
                ((IFormattable)value).ToString("N0", CultureInfo.CurrentCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.CurrentCulture),
            _ => value.ToString()
        };
    }

    /// <summary>Measures eligible single-column native cells and reserves room for a sortable header glyph.</summary>
    /// <param name="grid">The native header or row Grid.</param>
    /// <param name="columnIndex">The zero-based header column to inspect or resize.</param>
    /// <param name="includeSortGlyph">Whether width measurement reserves a header direction glyph.</param>
    private static double MeasureColumnContents(Grid grid, int columnIndex, bool includeSortGlyph)
    {
        var width = 0d;
        foreach (var element in grid.Children.OfType<FrameworkElement>())
        {
            if (element is GridSplitter ||
                Grid.GetColumn(element) != columnIndex ||
                Grid.GetColumnSpan(element) != 1)
            {
                continue;
            }

            element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var elementWidth = element.DesiredSize.Width;
            if (includeSortGlyph &&
                element is Button button &&
                !string.IsNullOrWhiteSpace(GetSortProperty(button)) &&
                button.Content?.ToString()?.Contains('▲') != true &&
                button.Content?.ToString()?.Contains('▼') != true)
            {
                elementWidth += SortGlyphAllowance;
            }

            width = Math.Max(width, elementWidth);
        }

        return width;
    }

    /// <summary>Observes each header width so realized row boundaries stay synchronized.</summary>
    private void RegisterColumnCallbacks()
    {
        if (_header == null)
        {
            return;
        }

        foreach (var column in _header.ColumnDefinitions)
        {
            var token = column.RegisterPropertyChangedCallback(
                ColumnDefinition.WidthProperty,
                ColumnWidthChanged);
            _columnCallbacks.Add((column, token));
        }
    }

    /// <summary>Coalesces row-width synchronization after a header width changes.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="property">The invariant public-property path or changed dependency property.</param>
    private void ColumnWidthChanged(DependencyObject sender, DependencyProperty property)
    {
        QueueColumnSync();
    }

    /// <summary>Coalesces row-width synchronization after native header layout changes.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    private void Header_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        QueueColumnSync();
    }

    /// <summary>Requests column synchronization for a newly bound native container outside the recycle queue.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="args">The current native notification.</param>
    private void ListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (!args.InRecycleQueue)
        {
            QueueColumnSync();
        }
    }

    /// <summary>Queues at most one pending native width synchronization and clears the flag if dispatch is refused.</summary>
    private void QueueColumnSync()
    {
        if (_syncQueued || !_started)
        {
            return;
        }

        _syncQueued = true;
        if (!_host.DispatcherQueue.TryEnqueue(() =>
            {
                _syncQueued = false;
                SynchronizeRealizedRows();
            }))
        {
            _syncQueued = false;
        }
    }

    /// <summary>Copies positive header widths into matching realized row schemas while retaining a fluid final cell.</summary>
    private void SynchronizeRealizedRows()
    {
        if (_header == null || _listView == null)
        {
            return;
        }

        var widths = _header.ColumnDefinitions.Select(column => column.ActualWidth).ToArray();
        if (widths.Length < 2 || widths.Any(width => width <= 0))
        {
            return;
        }

        foreach (var columns in DescendantsAndSelf(_listView)
                     .OfType<Grid>()
                     .Where(GetIsRow)
                     .Select(row => row.ColumnDefinitions))
        {
            if (columns.Count != widths.Length)
            {
                continue;
            }

            // Pixel widths keep every boundary aligned with the header. The
            // last column stays fluid so a visible scrollbar cannot force
            // the row wider than the ListView viewport.
            for (var index = 0; index < widths.Length - 1; index++)
            {
                columns[index].Width = new GridLength(widths[index], GridUnitType.Pixel);
            }

            columns[^1].Width = new GridLength(1, GridUnitType.Star);
        }
    }

    /// <summary>Toggles the activated invariant sort key and refreshes its localized direction indicator.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    private void Header_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
        {
            return;
        }

        var property = GetSortProperty(button);
        if (string.IsNullOrWhiteSpace(property))
        {
            return;
        }

        var nextAscending = !string.Equals(_sortProperty, property, StringComparison.Ordinal) || !_ascending;
        if (!SortItems(property, nextAscending))
        {
            return;
        }

        _sortProperty = property;
        _ascending = nextAscending;
        UpdateHeaderIndicators();
        QueueColumnSync();
    }

    /// <summary>Filters the displayed projection by whole parent groups without mutating source or export scope.</summary>
    /// <param name="filter">The parent-row predicate, or null to include every source group.</param>
    public void SetRowFilter(Predicate<object?>? filter)
    {
        _rowFilter = filter;
        if (_sortedView is not null) _sortedView.SetRowFilter(filter);
        else if (filter is not null) EnsureSortedView();
    }

    /// <summary>Adopts a complete borrowed source under one guarded native ItemsSource replacement.</summary>
    /// <param name="source">Original rows whose order remains independent of the displayed projection.</param>
    public void SetSource(IList source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_listView is null)
        {
            _sourceItems = source;
            return;
        }

        var selected = _listView.SelectedItem;
        var replacement = new SortedTableView(source,
            action => _host.DispatcherQueue.TryEnqueue(() => action()), () => _listView?.SelectedItem);
        try
        {
            if (_sortProperty is { } property) replacement.SetSort(property, _ascending, false);
            if (_rowFilter is not null) replacement.SetRowFilter(_rowFilter);
        }
        catch
        {
            replacement.Dispose();
            throw;
        }

        _changingSource = true;
        try
        {
            RetireProjection();
            _sourceItems = source;
            _sortedView = replacement;
            replacement.ProjectionChanged += Projection_Changed;
            _listView.ItemsSource = replacement;
            if (selected is not null && replacement.Cast<object?>().Any(row => ReferenceEquals(row, selected)))
                _listView.SelectedItem = selected;
        }
        finally
        {
            _changingSource = false;
        }

        UpdateHeaderIndicators();
        RefreshSplitterText();
        QueueColumnSync();
        ProjectionChangedHandler?.Invoke();
    }

    /// <summary>Forwards completed publication after native selection events have left the guarded interval.</summary>
    /// <param name="sender">The current shared projection.</param>
    /// <param name="args">The completed update.</param>
    private void Projection_Changed(object? sender, EventArgs args)
    {
        if (!_changingSource && ReferenceEquals(sender, _sortedView)) ProjectionChangedHandler?.Invoke();
    }

    /// <summary>Releases the old projection and suppresses its queued work without disposing borrowed rows.</summary>
    private void RetireProjection()
    {
        if (_sortedView is null) return;
        _sortedView.ProjectionChanged -= Projection_Changed;
        _sortedView.Dispose();
        _sortedView = null;
    }

    /// <summary>Sorts the shared projection and restores an existing selected object when it remains present.</summary>
    /// <param name="property">The invariant public-property path or changed dependency property.</param>
    /// <param name="ascending">Whether comparison order is ascending.</param>
    private bool SortItems(string property, bool ascending)
    {
        if (_listView == null)
        {
            return false;
        }

        var selectedItem = _listView.SelectedItem;
        var view = EnsureSortedView();
        if (view == null)
        {
            return false;
        }

        view.SetSort(property, ascending);
        if (selectedItem != null && view.Contains(selectedItem))
        {
            _listView.SelectedItem = selectedItem;
        }

        return true;
    }

    /// <summary>
    ///     Materializes the read-only view wrapper on first use — by the
    ///     first header sort or the first row filter, whichever comes
    ///     first — so both features share one ItemsSource swap and cannot
    ///     fight over it.
    /// </summary>
    private SortedTableView? EnsureSortedView()
    {
        if (_sortedView != null)
        {
            return _sortedView;
        }

        if (_listView == null)
        {
            return null;
        }

        var source = _sourceItems ?? _listView.ItemsSource as IList;
        if (source == null)
        {
            return null;
        }

        SetSource(source);
        return _sortedView;
    }

    /// <summary>Refreshes header text and accessibility descriptions without changing sort keys or rows.</summary>
    private void DisplayLanguage_Changed(object? sender, EventArgs args)
    {
        RefreshStringCatalog();
        UpdateHeaderIndicators();
        RefreshSplitterText();
    }

    /// <summary>Captures the shared vocabulary using the mounted owner's current culture and pseudo-language choice.</summary>
    private void RefreshStringCatalog()
    {
        _strings = _localization is null
            ? SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))
            : SharedStrings.Create(_localization.Language.Culture, _localization.Language.IsPseudoLocalized);
    }

    /// <summary>Refreshes existing splitter labels after a language change without changing column widths.</summary>
    private void RefreshSplitterText()
    {
        foreach (var splitter in _splitters)
        {
            ToolTipService.SetToolTip(splitter, _strings.GetString("Table.ResizeHint"));
            AutomationProperties.SetName(splitter, _strings.Format("Table.ResizeColumn", Grid.GetColumn(splitter) + 1));
            AutomationProperties.SetHelpText(splitter, _strings.GetString("Table.ResizeHelp"));
        }
    }

    /// <summary>Decorates current localized labels using invariant sort state.</summary>
    private void UpdateHeaderIndicators()
    {
        foreach (var registration in _headers)
        {
            var active = string.Equals(registration.Property, _sortProperty, StringComparison.Ordinal);
            var glyph = _ascending ? "▲" : "▼";
            var label =
                registration.Localization?.Resolve(registration.Button, ContentControl.ContentProperty, registration.Label) ??
                registration.Label;
            var strings = registration.Localization is { } owner
                ? SharedStrings.Create(owner.Language.Culture, owner.Language.IsPseudoLocalized)
                : _strings;
            registration.Button.Content = active ? $"{label} {glyph}" : label;
            ToolTipService.SetToolTip(registration.Button, strings.Format("Table.SortBy", label));
            var sortedDescriptionKey = _ascending ? "Table.SortedAscending" : "Table.SortedDescending";
            AutomationProperties.SetHelpText(registration.Button, active
                ? strings.GetString(sortedDescriptionKey)
                : strings.Format("Table.SortBy", label));
        }
    }

    /// <summary>Opens a localized Copy action for the actual cell under the pointer without changing its text payload.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    /// <remarks>
    ///     A gallery whose application adds item commands composes the one menu for its tiles and asks for this Copy
    ///     through <see cref="CreateGalleryCopyItem" />, so the table opens nothing there.
    /// </remarks>
    private void ListView_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (_listView == null || e.OriginalSource is not DependencyObject source ||
            _gallery?.HandlesItemContext(source) == true)
        {
            return;
        }

        var row = FindAncestor(source, element => element is Grid grid && GetIsRow(grid)) as Grid;
        var value = row == null
            ? GetDisplayedString(FindAncestor(source, IsTextualElement))
            : GetCellValue(row, e.GetPosition(row));
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        var anchor = (FrameworkElement?)row ??
                     FindAncestor(source, element => element is FrameworkElement) as FrameworkElement;
        if (anchor == null)
        {
            return;
        }

        var flyout = new MenuFlyout();
        flyout.Items.Add(CreateCopyItem(value));
        flyout.ShowAt(anchor, new FlyoutShowOptions
        {
            Position = e.GetPosition(anchor),
            ShowMode = FlyoutShowMode.Transient
        });
        e.Handled = true;
    }

    /// <summary>Creates the table's localized Copy item for the cell under a gallery-composed pointer gesture.</summary>
    /// <param name="args">The gallery's validated gesture on one of its current tiles.</param>
    /// <returns>
    ///     The Copy item, whose help text is the exact value it copies, or null for a keyboard gesture, which names no
    ///     cell, or when no text lies under the pointer.
    /// </returns>
    private MenuFlyoutItem? CreateGalleryCopyItem(ContextRequestedEventArgs args)
    {
        if (!_started || _listView == null || args.OriginalSource is not DependencyObject source ||
            !args.TryGetPosition(_listView, out _))
        {
            return null;
        }

        string? value = null;
        if (FindAncestor(source, element => element is Grid grid && GetIsRow(grid)) is not Grid row)
        {
            value = GetDisplayedString(FindAncestor(source, IsTextualElement));
        }
        else if (args.TryGetPosition(row, out var point))
        {
            value = GetCellValue(row, point);
        }

        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        // Beside the application's own copy commands, the help text tells which value this Copy takes.
        var copyItem = CreateCopyItem(value);
        AutomationProperties.SetHelpText(copyItem, value);
        return copyItem;
    }

    /// <summary>Creates the localized Copy item that follows the display language and copies one exact value.</summary>
    /// <param name="value">The displayed cell text captured when the gesture occurred.</param>
    /// <returns>A new, unparented menu item.</returns>
    private MenuFlyoutItem CreateCopyItem(string value)
    {
        var copyItem = new MenuFlyoutItem { Text = _strings.GetString("Table.Copy") };
        if (_localization is { } localization)
            localization.Bind(copyItem, MenuFlyoutItem.TextProperty, catalog =>
                SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString("Table.Copy"));
        copyItem.Click += (_, _) => CopyText(value);
        return copyItem;
    }

    /// <summary>Finds the pointer column and returns the first available displayed text from a cell spanning that column.</summary>
    /// <param name="row">The native Grid containing schema cells.</param>
    /// <param name="point">The pointer position relative to that row.</param>
    private static string? GetCellValue(Grid row, Point point)
    {
        if (row.ColumnDefinitions.Count == 0)
        {
            return GetDisplayedString(row);
        }

        var x = Math.Max(0, point.X - row.Padding.Left);
        var columnIndex = row.ColumnDefinitions.Count - 1;
        var edge = 0d;
        for (var index = 0; index < row.ColumnDefinitions.Count; index++)
        {
            edge += row.ColumnDefinitions[index].ActualWidth;
            if (x <= edge)
            {
                columnIndex = index;
                break;
            }
        }

        foreach (var cell in row.Children.Where(child =>
                 {
                     if (child is not FrameworkElement element)
                     {
                         return false;
                     }

                     var first = Grid.GetColumn(element);
                     var last = first + Math.Max(1, Grid.GetColumnSpan(element)) - 1;
                     return columnIndex >= first && columnIndex <= last;
                 }))
        {
            var value = GetDisplayedString(cell);
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>Identifies native controls eligible for displayed text or check-state copying.</summary>
    /// <param name="element">The current native object, if present.</param>
    private static bool IsTextualElement(DependencyObject element)
    {
        return element is TextBlock or TextBox or ToggleButton or ContentControl;
    }

    /// <summary>
    ///     Returns displayed native text or the original English check-state token, then searches descendants when
    ///     needed.
    /// </summary>
    /// <param name="element">The current native object, if present.</param>
    private static string? GetDisplayedString(DependencyObject? element)
    {
        switch (element)
        {
            case null:
                return null;
            case TextBlock textBlock:
                return textBlock.Text;
            case TextBox textBox:
                return textBox.Text;
            case ToggleButton { Content: string content }:
                return content;
            case ToggleButton toggle:
                return toggle.IsChecked switch
                {
                    true => "Checked",
                    false => "Unchecked",
                    null => "Indeterminate"
                };
            case ContentControl { Content: string content }:
                return content;
        }

        foreach (var descendant in DescendantsAndSelf(element).Skip(1))
        {
            var value = GetDisplayedStringDirect(descendant);
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>Reads text directly from a native text or string-content control without descending.</summary>
    /// <param name="element">The current native object, if present.</param>
    private static string? GetDisplayedStringDirect(DependencyObject element)
    {
        return element switch
        {
            TextBlock textBlock => textBlock.Text,
            TextBox textBox => textBox.Text,
            ContentControl { Content: string content } => content,
            _ => null
        };
    }

    /// <summary>Places the exact captured cell text on the system clipboard.</summary>
    /// <param name="value">The existing row reference or display text.</param>
    private static void CopyText(string value)
    {
        var package = new DataPackage();
        package.SetText(value);
        Clipboard.SetContent(package);
    }


    /// <summary>Finds the first matching native descendant in depth-first visual order, excluding the supplied root.</summary>
    /// <param name="root">The native subtree root.</param>
    /// <param name="predicate">Accepts the first matching native node; null accepts any node of the requested type.</param>
    private static T? FindDescendant<T>(DependencyObject root, Func<T, bool>? predicate = null)
        where T : DependencyObject
    {
        return DescendantsAndSelf(root)
            .Skip(1)
            .OfType<T>()
            .FirstOrDefault(element => predicate == null || predicate(element));
    }

    /// <summary>Walks visual parents until the predicate accepts a node or the root is reached.</summary>
    /// <param name="element">The current native object, if present.</param>
    /// <param name="predicate">Accepts the first matching native node; null accepts any node of the requested type.</param>
    private static DependencyObject? FindAncestor(
        DependencyObject? element,
        Func<DependencyObject, bool> predicate)
    {
        while (element != null)
        {
            if (predicate(element))
            {
                return element;
            }

            element = VisualTreeHelper.GetParent(element);
        }

        return null;
    }

    /// <summary>Enumerates the root and native visual descendants in depth-first order without creating a flattened copy.</summary>
    /// <param name="root">The native subtree root.</param>
    private static IEnumerable<DependencyObject> DescendantsAndSelf(DependencyObject root)
    {
        yield return root;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            foreach (var descendant in DescendantsAndSelf(child))
            {
                yield return descendant;
            }
        }
    }
}
