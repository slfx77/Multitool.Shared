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
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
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
    private readonly List<(ColumnDefinition Column, DependencyProperty Property, long Token)> _columnCallbacks = [];
    private readonly Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> _galleryCopyItem;

    private readonly Dictionary<Grid, (object Value, Binding? Binding, object Alignment)> _galleryRowWidths =
        new(ReferenceEqualityComparer.Instance);

    private readonly List<HeaderRegistration> _headers = [];

    private readonly Grid _host;
    private readonly HashSet<LocalizationController> _languageOwners = [];
    private readonly List<GridSplitter> _splitters = [];
    private readonly HashSet<Grid> _treeRows = new(ReferenceEqualityComparer.Instance);
    private bool _ascending = true;
    private bool _changingSource;
    private bool _enabled;
    private ThumbnailGallery? _gallery;
    private double[]? _appliedGalleryColumnWidths;
    private Grid? _header;
    private ListViewBase? _listView;
    private LocalizationController? _localization;
    private Predicate<object?>? _rowFilter;
    private string? _sortProperty;
    private Func<string, bool, bool>? _sortRequested;
    private SortedTableView? _sortedView;
    private IList? _sourceItems;
    private bool _started;
    private IStringCatalog _strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
    private bool _syncQueued;
    private double _treeAppliedMinimum;
    private double? _treeFirstColumnMinimum;
    private long? _treeFlowDirectionToken;
    private TreeView? _treeView;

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
        _sortRequested = null;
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
                {
                    _listView.ItemsSource = _sourceItems;
                }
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

        _treeView = GetTreeView(_host);
        _treeView?.ApplyTemplate();
        _listView = _treeView is not null
            ? FindDescendant<ListViewBase>(_treeView)
            : GetItemsView(_host) ?? _host.Children.OfType<ListViewBase>().FirstOrDefault()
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
        if (_localization is not null)
        {
            _languageOwners.Add(_localization);
        }

        foreach (var owner in _languageOwners)
        {
            owner.Language.Changed += DisplayLanguage_Changed;
        }

        UpdateHeaderIndicators();

        if (_sourceItems is not null || _rowFilter is not null)
        {
            EnsureSortedView();
        }

        EnsureSplitters();
        RegisterColumnCallbacks();

        _header.SizeChanged += Header_SizeChanged;
        _listView.ContainerContentChanging += ListView_ContainerContentChanging;
        _listView.ContextRequested += ListView_ContextRequested;
        if (_treeView is not null)
        {
            _treeFlowDirectionToken =
                _host.RegisterPropertyChangedCallback(FrameworkElement.FlowDirectionProperty, ColumnWidthChanged);
        }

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
        if (_gallery is not null && _header is { } header)
        {
            _gallery.ViewModeChanged += Gallery_ViewModeChanged;
            header.LayoutUpdated += GalleryHeader_LayoutUpdated;
        }
    }

    /// <summary>Reapplies finite row geometry only after the gallery has changed its native presentation.</summary>
    private void Gallery_ViewModeChanged(object? sender, EventArgs args)
    {
        QueueColumnSync();
    }

    /// <summary>Observes column allocations that change while the whole gallery header stays the same size.</summary>
    private void GalleryHeader_LayoutUpdated(object? sender, object args)
    {
        if (_syncQueued || _gallery is not { ViewMode: BrowserViewMode.List } gallery ||
            _header is not { } header || !ReferenceEquals(gallery.ListHeader, header))
        {
            return;
        }

        var columns = header.ColumnDefinitions;
        if (columns.Count < 2 || columns.Any(column => !IsCollapsed(column) && column.ActualWidth <= 0))
        {
            return;
        }

        if (_appliedGalleryColumnWidths is not { } applied || applied.Length != columns.Count)
        {
            QueueColumnSync();
            return;
        }

        for (var index = 0; index < applied.Length; index++)
        {
            if (Math.Abs(columns[index].ActualWidth - applied[index]) >
                ThumbnailGalleryViewport.GeometryToleranceDips)
            {
                QueueColumnSync();
                return;
            }
        }
    }

    /// <summary>Detaches mounted localization, header, item-view and width callbacks without mutating source rows.</summary>
    private void Stop()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        foreach (var owner in _languageOwners)
        {
            owner.Language.Changed -= DisplayLanguage_Changed;
        }

        _languageOwners.Clear();
        _localization = null;

        if (_header != null)
        {
            _header.SizeChanged -= Header_SizeChanged;
        }

        if (_listView != null)
        {
            _listView.ContainerContentChanging -= ListView_ContainerContentChanging;
            _listView.ContextRequested -= ListView_ContextRequested;
        }

        _gallery?.DetachTableCopy(_galleryCopyItem);
        if (_gallery is not null)
        {
            _gallery.ViewModeChanged -= Gallery_ViewModeChanged;
            if (_header is not null)
            {
                _header.LayoutUpdated -= GalleryHeader_LayoutUpdated;
                _gallery.DetachTableLayout(_header);
            }
        }

        _gallery = null;
        _appliedGalleryColumnWidths = null;
        RestoreGalleryRowWidths();
        foreach (var row in _treeRows.ToArray())
        {
            DetachTreeRow(row);
        }

        if (_header is not null && _treeFirstColumnMinimum is { } minimum &&
            Math.Abs(_header.ColumnDefinitions[0].MinWidth - _treeAppliedMinimum) < 0.000001)
        {
            _header.ColumnDefinitions[0].MinWidth = minimum;
        }

        _treeFirstColumnMinimum = null;
        if (_treeFlowDirectionToken is { } flowToken)
        {
            _host.UnregisterPropertyChangedCallback(FrameworkElement.FlowDirectionProperty, flowToken);
        }

        _treeFlowDirectionToken = null;

        foreach (var registration in _headers)
        {
            registration.Button.Click -= Header_Click;
        }

        _headers.Clear();

        foreach (var (column, property, token) in _columnCallbacks)
        {
            column.UnregisterPropertyChangedCallback(property, token);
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
            var cell = FindAncestor(button, element => ReferenceEquals(VisualTreeHelper.GetParent(element), _header));
            if (cell is not FrameworkElement headerCell)
            {
                continue;
            }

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
            _headers.Add(new HeaderRegistration(button, label, property, owner, headerCell));
            if (owner is not null)
            {
                _languageOwners.Add(owner);
            }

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
            if (column.MinWidth <= 0 && !IsCollapsed(column))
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
        if (lastColumn.MinWidth <= 0 && !IsCollapsed(lastColumn))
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
                MeasureColumnContents(row, columnIndex, false) + (columnIndex == 0 ? GetTreeRowInset(row) : 0));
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
        var fittedWidth = _gallery is not null && ReferenceEquals(_gallery.ListHeader, _header)
            ? Math.Max(minimum, Math.Ceiling(desiredWidth + CellFitPadding))
            : Math.Clamp(Math.Ceiling(desiredWidth + CellFitPadding), minimum, Math.Max(minimum, availableWidth));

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
        if (_listView == null || _treeView is not null)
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
            items = TableSourceItems.SnapshotForMeasurement(source,
                GetMeasuresUnrealizedRows(_host) && _gallery?.MeasuresUnrealizedRows != false);
        }
        catch (InvalidOperationException)
        {
            // A producer may be publishing a scan result on the same turn.
            // Realized rows still provide a useful best-effort fit.
            return 0;
        }

        if (items.Length == 0)
        {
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
            foreach (var property in new[]
                     {
                         ColumnDefinition.WidthProperty, ColumnDefinition.MinWidthProperty,
                         ColumnDefinition.MaxWidthProperty
                     })
            {
                var token = column.RegisterPropertyChangedCallback(property, ColumnWidthChanged);
                _columnCallbacks.Add((column, property, token));
            }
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
        if (!args.InRecycleQueue || _treeView is not null)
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

    /// <summary>Copies header geometry into realized rows; gallery tables keep every cell in their native scroll extent.</summary>
    private void SynchronizeRealizedRows()
    {
        if (!_started || _header == null || _listView == null)
        {
            return;
        }

        var rows = DescendantsAndSelf(_listView).OfType<Grid>()
            .Where(row => GetIsRow(row) && row.ColumnDefinitions.Count == _header.ColumnDefinitions.Count).ToArray();
        var galleryTable = UpdateGalleryLayout(rows);
        UpdateTreeRows(rows);
        var currentRows = new HashSet<Grid>(rows, ReferenceEqualityComparer.Instance);
        foreach (var oldRow in _galleryRowWidths.Keys.Where(row => !galleryTable || !currentRows.Contains(row))
                     .ToArray())
        {
            RestoreGalleryRowWidth(oldRow);
        }

        var widths = _header.ColumnDefinitions.Select(column => column.ActualWidth).ToArray();
        // A collapsed column (MaxWidth 0) is copied into the rows at zero width; any other column must be laid out.
        if (widths.Length < 2 ||
            _header.ColumnDefinitions.Where((column, index) => !IsCollapsed(column) && widths[index] <= 0).Any())
        {
            return;
        }

        if (galleryTable)
        {
            _appliedGalleryColumnWidths = widths;
        }

        var cellWidth = widths.Sum();
        var gapCount = widths.Length - 1;
        foreach (var row in rows)
        {
            var columns = row.ColumnDefinitions;
            for (var index = 0; index < widths.Length - (galleryTable ? 0 : 1); index++)
            {
                var inset = index == 0 ? GetTreeRowInset(row) : 0;
                columns[index].Width = new GridLength(Math.Max(0, widths[index] - inset), GridUnitType.Pixel);
            }

            if (galleryTable)
            {
                // The native GridView remains viewport-sized. Only its row content receives a finite width,
                // including the final cell, so horizontal scrolling never expands the vertical viewport.
                if (!_galleryRowWidths.ContainsKey(row))
                {
                    _galleryRowWidths.Add(row, (row.ReadLocalValue(FrameworkElement.WidthProperty),
                        row.GetBindingExpression(FrameworkElement.WidthProperty)?.ParentBinding,
                        row.ReadLocalValue(FrameworkElement.HorizontalAlignmentProperty)));
                    row.Loaded += GalleryRow_Loaded;
                    row.SizeChanged += GalleryRow_SizeChanged;
                }

                // A finite width in a stretched container is centred, which ties the row's start to its width and
                // the header's leading inset (read from that start) back to the width: each pass moved the left
                // edge by half the remaining error, a visible slide when a listing opened. The start is fixed.
                row.HorizontalAlignment = HorizontalAlignment.Left;

                row.Width = cellWidth + row.Padding.Left + row.Padding.Right + row.ColumnSpacing * gapCount;
            }
            else
            {
                // Standalone ListViews retain their existing fluid final cell and viewport policy.
                columns[^1].Width = new GridLength(1, GridUnitType.Star);
            }
        }
    }

    /// <summary>Accounts for native tree indentation without depending on an SDK template-part name or depth constant.</summary>
    /// <param name="row">A currently realized schema row.</param>
    /// <returns>The leading distance between the header and row cell origins, in device-independent pixels.</returns>
    private double GetTreeRowInset(Grid row)
    {
        if (_treeView is null || _header is null || row.ActualWidth <= 0 ||
            row.XamlRoot is null || !ReferenceEquals(row.XamlRoot, _header.XamlRoot) ||
            FindAncestor(row, element => ReferenceEquals(element, _treeView)) is null)
        {
            return 0;
        }

        var bounds = row.TransformToVisual(_header).TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight));
        return Math.Max(0, _header.FlowDirection == FlowDirection.RightToLeft
            ? _header.ActualWidth - _header.Padding.Right - bounds.Right + row.Padding.Right
            : bounds.Left + row.Padding.Left - _header.Padding.Left);
    }

    /// <summary>Tracks only realized tree rows and reserves their indentation before fitting the first column.</summary>
    /// <param name="rows">The current matching native rows; no source nodes are retained by this tracking.</param>
    private void UpdateTreeRows(Grid[] rows)
    {
        if (_treeView is null || _header is null)
        {
            return;
        }

        var current = new HashSet<Grid>(rows, ReferenceEqualityComparer.Instance);
        foreach (var row in _treeRows.Where(row => !current.Contains(row)).ToArray())
        {
            DetachTreeRow(row);
        }

        var column = _header.ColumnDefinitions[0];
        _treeFirstColumnMinimum ??= column.MinWidth;
        var minimum = _treeFirstColumnMinimum.Value;
        foreach (var row in rows)
        {
            if (_treeRows.Add(row))
            {
                row.Loaded += TreeRow_Loaded;
                row.Unloaded += TreeRow_Unloaded;
                row.SizeChanged += TreeRow_SizeChanged;
            }

            minimum = Math.Max(minimum, GetTreeRowInset(row) + row.ColumnDefinitions[0].MinWidth);
        }

        _treeAppliedMinimum = Math.Min(column.MaxWidth, minimum);
        if (Math.Abs(column.MinWidth - _treeAppliedMinimum) > 0.1)
        {
            column.MinWidth = _treeAppliedMinimum;
        }

        _treeAppliedMinimum = column.MinWidth;
    }

    /// <summary>Reconciles indentation after a retained row enters the native tree.</summary>
    /// <param name="sender">The mounted schema row.</param>
    /// <param name="args">The native load notification.</param>
    private void TreeRow_Loaded(object sender, RoutedEventArgs args)
    {
        QueueColumnSync();
    }

    /// <summary>Releases rows removed by collapse, filtering or source replacement, including the final realized row.</summary>
    /// <param name="sender">The retiring schema row.</param>
    /// <param name="args">The native unload notification.</param>
    private void TreeRow_Unloaded(object sender, RoutedEventArgs args)
    {
        if (sender is Grid row)
        {
            DetachTreeRow(row);
        }

        QueueColumnSync();
    }

    /// <summary>Reconciles indentation when native recycling or depth changes alter a row's available width.</summary>
    /// <param name="sender">The resized schema row.</param>
    /// <param name="args">The native size notification.</param>
    private void TreeRow_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        QueueColumnSync();
    }

    /// <summary>Releases layout subscriptions when a tree row is recycled or the table is unmounted.</summary>
    /// <param name="row">A previously tracked native row.</param>
    private void DetachTreeRow(Grid row)
    {
        row.Loaded -= TreeRow_Loaded;
        row.Unloaded -= TreeRow_Unloaded;
        row.SizeChanged -= TreeRow_SizeChanged;
        _treeRows.Remove(row);
    }

    /// <summary>Derives scrollable schema space from retained GridLengths rather than overwriting user widths.</summary>
    /// <param name="rows">Only the currently realized matching schema rows.</param>
    /// <returns>Whether the gallery is currently displaying this table.</returns>
    private bool UpdateGalleryLayout(Grid[] rows)
    {
        if (_gallery is null || _header is null || _listView is null ||
            !ReferenceEquals(_gallery.ListHeader, _header))
        {
            return false;
        }

        var headerColumns = _header.ColumnDefinitions;
        var minimum = headerColumns.Sum(MinimumColumnWidth);
        minimum += _header.ColumnSpacing * (headerColumns.Count - 1);
        double? leading = null;
        double? trailing = null;
        if (_host.IsLoaded && _gallery.IsLoaded && _listView.IsLoaded && _listView.XamlRoot is { } root &&
            _listView.ItemsPanelRoot is ItemsStackPanel { IsLoaded: true, FirstVisibleIndex: >= 0 } panel &&
            FindAncestor(panel, element => ReferenceEquals(element, _listView)) is not null &&
            FindAncestor(_listView, element => ReferenceEquals(element, _gallery)) is not null)
        {
            foreach (var row in rows)
            {
                // A retained template root can report IsLoaded=false after native remount despite valid layout.
                // Require its loaded current container, connected ancestry and visible geometry instead.
                if (row.ActualWidth <= 0 || row.ActualHeight <= 0 || row.Visibility != Visibility.Visible ||
                    !ReferenceEquals(row.XamlRoot, root) ||
                    row.ColumnDefinitions.Where((column, index) =>
                        !IsCollapsed(headerColumns[index]) && column.ActualWidth <= 0).Any() ||
                    FindAncestor(row, element => element is GridViewItem) is not GridViewItem
                    {
                        IsLoaded: true
                    } container ||
                    !ReferenceEquals(container.XamlRoot, root) ||
                    FindAncestor(container, element => ReferenceEquals(element, panel)) is null)
                {
                    continue;
                }

                var index = _listView.IndexFromContainer(container);
                if (index < panel.FirstVisibleIndex || index > panel.LastVisibleIndex ||
                    index >= _listView.Items.Count ||
                    !ReferenceEquals(_listView.ContainerFromIndex(index), container) ||
                    !ReferenceEquals(_listView.ItemFromContainer(container), _listView.Items[index]))
                {
                    continue;
                }

                var bounds = row.TransformToVisual(_listView)
                    .TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight));
                if (bounds.Right <= 0 || bounds.Left >= _listView.ActualWidth ||
                    bounds.Bottom <= 0 || bounds.Top >= _listView.ActualHeight)
                {
                    continue;
                }

                leading = Math.Max(0, row.TransformToVisual(_listView)
                    .TransformPoint(new Point(row.Padding.Left, 0)).X + _gallery.TableHorizontalOffset);
                trailing = _listView.Padding.Right + container.Margin.Right + container.Padding.Right +
                           container.BorderThickness.Right + row.Margin.Right + row.Padding.Right;
                break;
            }
        }

        return _gallery.UpdateTableLayout(_header, minimum, leading, trailing);
    }

    /// <summary>
    ///     Whether the view collapsed a header column by setting its MaxWidth to zero, for example a column that shows
    ///     only in some listings. Rows get it at zero width, and it gets no minimum.
    /// </summary>
    /// <param name="column">A header column.</param>
    /// <returns>True when the column is collapsed.</returns>
    private static bool IsCollapsed(ColumnDefinition column) => column.MaxWidth <= 0;

    /// <summary>Reserves fixed or automatic column content while keeping star columns at their authored minimum.</summary>
    /// <param name="column">A retained caller-owned header column whose GridLength must not be changed.</param>
    /// <returns>The minimum finite content allocation after the column's native bounds apply.</returns>
    private static double MinimumColumnWidth(ColumnDefinition column)
    {
        var width = column.MinWidth;
        if (column.Width.IsAbsolute)
        {
            width = column.Width.Value;
        }
        else if (column.Width.IsAuto)
        {
            width = column.ActualWidth;
        }

        return Math.Max(column.MinWidth, Math.Min(column.MaxWidth, width));
    }

    /// <summary>Reconciles native cell insets after a newly realized row reaches the visual tree.</summary>
    private void GalleryRow_Loaded(object sender, RoutedEventArgs args)
    {
        if (_started && sender is Grid row && _galleryRowWidths.ContainsKey(row))
        {
            QueueColumnSync();
        }
    }

    /// <summary>Reconciles actual row geometry after phase-zero column changes have reached native arrangement.</summary>
    private void GalleryRow_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (_started && sender is Grid row && _galleryRowWidths.ContainsKey(row))
        {
            QueueColumnSync();
        }
    }

    /// <summary>Restores borrowed row roots when the table stops owning their finite gallery widths.</summary>
    private void RestoreGalleryRowWidths()
    {
        foreach (var row in _galleryRowWidths.Keys.ToArray())
        {
            RestoreGalleryRowWidth(row);
        }
    }

    /// <summary>Restores an authored width or binding before forgetting a recycled or detached row.</summary>
    /// <param name="row">A row previously sized by this table.</param>
    private void RestoreGalleryRowWidth(Grid row)
    {
        if (!_galleryRowWidths.Remove(row, out var original))
        {
            return;
        }

        row.Loaded -= GalleryRow_Loaded;
        row.SizeChanged -= GalleryRow_SizeChanged;
        if (ReferenceEquals(original.Alignment, DependencyProperty.UnsetValue))
        {
            row.ClearValue(FrameworkElement.HorizontalAlignmentProperty);
        }
        else
        {
            row.SetValue(FrameworkElement.HorizontalAlignmentProperty, original.Alignment);
        }

        if (original.Binding is { } binding)
        {
            row.SetBinding(FrameworkElement.WidthProperty, binding);
        }
        else if (ReferenceEquals(original.Value, DependencyProperty.UnsetValue))
        {
            row.ClearValue(FrameworkElement.WidthProperty);
        }
        else
        {
            row.SetValue(FrameworkElement.WidthProperty, original.Value);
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
        EnsureListProjectionAllowed();
        _rowFilter = filter;
        if (_sortedView is not null)
        {
            _sortedView.SetRowFilter(filter);
        }
        else if (filter is not null)
        {
            EnsureSortedView();
        }
    }

    /// <summary>Adopts a complete borrowed source under one guarded native ItemsSource replacement.</summary>
    /// <param name="source">Original rows whose order remains independent of the displayed projection.</param>
    public void SetSource(IList source)
    {
        ArgumentNullException.ThrowIfNull(source);
        EnsureListProjectionAllowed();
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
            if (_sortProperty is { } property)
            {
                replacement.SetSort(property, _ascending, false);
            }

            if (_rowFilter is not null)
            {
                replacement.SetRowFilter(_rowFilter);
            }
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
            {
                _listView.SelectedItem = selected;
            }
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
        if (!_changingSource && ReferenceEquals(sender, _sortedView))
        {
            ProjectionChangedHandler?.Invoke();
        }
    }

    /// <summary>Releases the old projection and suppresses its queued work without disposing borrowed rows.</summary>
    private void RetireProjection()
    {
        if (_sortedView is null)
        {
            return;
        }

        _sortedView.ProjectionChanged -= Projection_Changed;
        _sortedView.Dispose();
        _sortedView = null;
    }

    /// <summary>Sorts the shared projection and restores an existing selected object when it remains present.</summary>
    /// <param name="property">The invariant public-property path or changed dependency property.</param>
    /// <param name="ascending">Whether comparison order is ascending.</param>
    private bool SortItems(string property, bool ascending)
    {
        if (_treeView is not null)
        {
            return _sortRequested?.Invoke(property, ascending) == true;
        }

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
        EnsureListProjectionAllowed();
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

    /// <summary>Rejects flat projection APIs before they could replace the native tree's private flattened node list.</summary>
    /// <exception cref="InvalidOperationException">The host borrows a native hierarchy.</exception>
    private void EnsureListProjectionAllowed()
    {
        if (GetTreeView(_host) is not null)
        {
            throw new InvalidOperationException("A tree table's owner must filter and sort its original nodes.");
        }
    }

    /// <summary>Retains the tree owner's sort callback and already applied key without reordering nodes.</summary>
    /// <param name="handler">The owner callback, or null to disable sorting.</param>
    /// <param name="property">The current invariant key, or null.</param>
    /// <param name="ascending">The current direction.</param>
    public void SetSortRequestedHandler(Func<string, bool, bool>? handler, string? property, bool ascending)
    {
        _sortRequested = handler;
        _sortProperty = property;
        _ascending = ascending;
        UpdateHeaderIndicators();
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
                registration.Localization?.Resolve(registration.Button, ContentControl.ContentProperty,
                    registration.Label) ??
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

    /// <summary>Opens cell or keyboard column copying without changing focus, selection or export checks.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    /// <remarks>
    ///     A gallery whose application adds item commands composes the one menu for its tiles and asks for this Copy
    ///     through <see cref="CreateGalleryCopyItem" />, so the table opens nothing there.
    /// </remarks>
    private void ListView_ContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (e.Handled || e.OriginalSource is not DependencyObject source ||
            _gallery?.HandlesItemContext(source) == true)
        {
            return;
        }

        var target = ResolveCopyTarget(e);
        if (target is not { } current || CreateContextCopy(e, current.Row, current.IsCurrent) is not { } copy)
        {
            return;
        }

        if (copy is MenuFlyoutItem)
        {
            AutomationProperties.SetHelpText(copy, string.Empty);
        }

        var flyout = new MenuFlyout();
        flyout.Items.Add(copy);
        var options = new FlyoutShowOptions { ShowMode = FlyoutShowMode.Transient };
        if (e.TryGetPosition(current.Anchor, out var position))
        {
            options.Position = position;
        }

        flyout.ShowAt(current.Anchor, options);
        e.Handled = true;
    }

    /// <summary>Creates cell or column copying inside the gallery's single composed context menu.</summary>
    /// <param name="args">The gallery's validated gesture on one of its current tiles.</param>
    /// <returns>
    ///     One cell action or a column submenu, with exact captured values in help text; null for a retired or empty row.
    /// </returns>
    private MenuFlyoutItemBase? CreateGalleryCopyItem(ContextRequestedEventArgs args)
    {
        return ResolveCopyTarget(args) is { } target ? CreateContextCopy(args, target.Row, target.IsCurrent) : null;
    }

    /// <summary>Resolves only a realized current row and captures its identity for later clipboard activation.</summary>
    /// <param name="args">The native context gesture; keyboard gestures carry no position.</param>
    /// <returns>The current container, marked row and retirement check, or null without changing the native view.</returns>
    private (FrameworkElement Anchor, Grid? Row, Func<bool> IsCurrent)? ResolveCopyTarget(
        ContextRequestedEventArgs args)
    {
        if (!_started || IsUpdating || _listView is not { } view ||
            args.OriginalSource is not DependencyObject source)
        {
            return null;
        }

        var targetSource = source;
        // Only a gesture on the owning view itself may fall back to its selected realized row.
        if (!args.TryGetPosition(view, out _) && (ReferenceEquals(source, view) || ReferenceEquals(source, _treeView)))
        {
            var focused = FocusManager.GetFocusedElement(_host.XamlRoot) as DependencyObject;
            if (ReferenceEquals(focused, view) || (_treeView is not null && ReferenceEquals(focused, _treeView)))
            {
                targetSource = view.SelectedItem is { } selected ? view.ContainerFromItem(selected) : null;
            }
            else
            {
                targetSource = focused;
            }
        }

        if (FindAncestor(targetSource, element => element is TextBox or RichEditBox or PasswordBox or
                TextBlock { IsTextSelectionEnabled: true }) is not null)
        {
            return null;
        }

        var container =
            FindAncestor(targetSource, element => element is SelectorItem or TreeViewItem) as FrameworkElement;
        if (container is null || !container.IsLoaded)
        {
            return null;
        }

        var index = view.IndexFromContainer(container);
        if (index < 0 || !ReferenceEquals(view.ContainerFromIndex(index), container))
        {
            return null;
        }

        var item = view.ItemFromContainer(container);
        if (item is null)
        {
            return null;
        }

        var row = FindAncestor(targetSource, element => element is Grid grid && GetIsRow(grid)) as Grid
                  ?? FindDescendant<Grid>(container, GetIsRow);
        if (row is not null && !ReferenceEquals(FindAncestor(row, element => element is SelectorItem or TreeViewItem),
                container))
        {
            return null;
        }

        var tree = _treeView;
        var node = tree?.NodeFromContainer(container);
        var rowContext = row?.DataContext;

        // <summary>Revalidates the captured copy target against the current container, item, row and optional tree or gallery.</summary>
        // <returns>True only while the exact occurrence remains attached to this active table and has not been recycled.</returns>
        // <remarks>Used again when the captured copy command runs; this check does not write to the clipboard or realize rows.</remarks>
        bool IsCurrent()
        {
            // Native remounts can retain a connected template root whose IsLoaded flag is false.
            // The loaded current container, row ancestry and shared XamlRoot establish its lifetime.
            if (!_started || IsUpdating || !ReferenceEquals(_listView, view) || !container.IsLoaded ||
                !ReferenceEquals(view.ItemFromContainer(container), item) ||
                !ReferenceEquals(view.ContainerFromItem(item), container) ||
                (row is not null && (row.XamlRoot is null || !ReferenceEquals(row.XamlRoot, container.XamlRoot) ||
                                     !ReferenceEquals(row.DataContext, rowContext) ||
                                     !ReferenceEquals(
                                         FindAncestor(row, element => element is SelectorItem or TreeViewItem),
                                         container))))
            {
                return false;
            }

            if (tree is not null)
            {
                return node is not null && ReferenceEquals(_treeView, tree) &&
                       ReferenceEquals(tree.NodeFromContainer(container), node) &&
                       ReferenceEquals(tree.ContainerFromNode(node), container) && IsAttachedNode(tree, node) &&
                       (row is null || ReferenceEquals(row, node.Content) ||
                        ReferenceEquals(rowContext, node.Content) ||
                        ReferenceEquals(rowContext, node));
            }

            return (row is null || ReferenceEquals(row, item) || ReferenceEquals(rowContext, item)) &&
                   (_gallery is not null
                       ? _gallery.IsCurrentTableItem(container, item, _sourceItems)
                       : _sourceItems is null || TableSourceItems.ContainsReference(_sourceItems, item));
        }

        return IsCurrent() ? (container, row, IsCurrent) : null;
    }

    /// <summary>Checks exact native parent membership without expanding, realizing or selecting tree nodes.</summary>
    /// <param name="tree">The borrowed hierarchy owner.</param>
    /// <param name="node">The node captured for this gesture.</param>
    private static bool IsAttachedNode(TreeView tree, TreeViewNode node)
    {
        while (true)
        {
            if (tree.RootNodes.Any(root => ReferenceEquals(root, node)))
            {
                return true;
            }

            if (node.Parent is not { } parent || !parent.Children.Any(child => ReferenceEquals(child, node)))
            {
                return false;
            }

            node = parent;
        }
    }

    /// <summary>Captures displayed cell text for pointer input or offers named columns for keyboard input.</summary>
    /// <param name="args">The original native gesture.</param>
    /// <param name="row">The current marked schema row, if present.</param>
    /// <param name="isCurrent">Rejects retired or recycled targets when a captured command is invoked.</param>
    private MenuFlyoutItemBase? CreateContextCopy(ContextRequestedEventArgs args, Grid? row, Func<bool> isCurrent)
    {
        if (_listView is not { } view)
        {
            return null;
        }

        if (!args.TryGetPosition(view, out _))
        {
            return row is null ? null : CreateColumnCopy(row, isCurrent);
        }

        var value = row is not null && args.TryGetPosition(row, out var point)
            ? GetCellValue(row, point, _treeView is not null)
            : GetDisplayedString(FindAncestor(args.OriginalSource as DependencyObject, IsTextualElement));
        return string.IsNullOrEmpty(value) ? null : CreateCopyItem(value, isCurrent);
    }

    /// <summary>Offers each named textual column with a frozen payload and live localized caption.</summary>
    /// <param name="row">The realized schema row; checkbox-only columns are omitted.</param>
    /// <param name="isCurrent">The captured row's native ownership check.</param>
    private MenuFlyoutSubItem? CreateColumnCopy(Grid row, Func<bool> isCurrent)
    {
        if (_header is null)
        {
            return null;
        }

        var menu = new MenuFlyoutSubItem { Text = _strings.GetString("Table.Copy") };
        AutomationProperties.SetAutomationId(menu, "Table.Copy.Columns");
        if (_localization is { } localization)
        {
            localization.Bind(menu, MenuFlyoutSubItem.TextProperty, catalog =>
                SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString("Table.Copy"));
        }

        foreach (var header in _headers)
        {
            // The caller-owned schema can remain valid after its gallery detaches the header's visual tree.
            // Retain the actual cell, while rejecting cells or buttons removed from that schema.
            if (!_header.Children.Contains(header.Cell) ||
                (!ReferenceEquals(header.Button, header.Cell) &&
                 FindAncestor(header.Button, element => ReferenceEquals(element, header.Cell)) is null))
            {
                continue;
            }

            var column = Grid.GetColumn(header.Cell);
            if (GetColumnValue(row, column, _treeView is not null, true) is not { Length: > 0 } value)
            {
                continue;
            }

            var entry = new MenuFlyoutItem
            {
                Text = header.Localization?.Resolve(header.Button, ContentControl.ContentProperty, header.Label) ??
                       header.Label
            };
            if (header.Localization is { } owner)
            {
                owner.Bind(entry, MenuFlyoutItem.TextProperty, catalog =>
                    owner.Resolve(header.Button, ContentControl.ContentProperty, header.Label, catalog));
            }

            AutomationProperties.SetAutomationId(entry, $"Table.Copy.Column.{column}");
            AutomationProperties.SetHelpText(entry, value);
            entry.Click += (_, _) =>
            {
                if (isCurrent())
                {
                    CopyText(value);
                }
            };
            menu.Items.Add(entry);
        }

        return menu.Items.Count == 0 ? null : menu;
    }

    /// <summary>Creates the localized Copy item that follows the display language and copies one exact value.</summary>
    /// <param name="value">The displayed cell text captured when the gesture occurred.</param>
    /// <param name="isCurrent">Rejects retired or recycled source rows before touching the clipboard.</param>
    /// <returns>A new, unparented menu item.</returns>
    private MenuFlyoutItem CreateCopyItem(string value, Func<bool> isCurrent)
    {
        var copyItem = new MenuFlyoutItem { Text = _strings.GetString("Table.Copy") };
        if (_localization is { } localization)
        {
            localization.Bind(copyItem, MenuFlyoutItem.TextProperty, catalog =>
                SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString("Table.Copy"));
        }

        AutomationProperties.SetHelpText(copyItem, value);
        copyItem.Click += (_, _) =>
        {
            if (isCurrent())
            {
                CopyText(value);
            }
        };
        return copyItem;
    }

    /// <summary>Finds the pointer column and returns the first available displayed text from a cell spanning that column.</summary>
    /// <param name="row">The native Grid containing schema cells.</param>
    /// <param name="point">The pointer position relative to that row.</param>
    /// <param name="treeRow">Whether the leading cell combines a tree's selection check and label.</param>
    private static string? GetCellValue(Grid row, Point point, bool treeRow = false)
    {
        if (row.ColumnDefinitions.Count == 0)
        {
            return GetDisplayedString(row);
        }

        var x = Math.Max(0, row.FlowDirection == FlowDirection.RightToLeft
            ? row.ActualWidth - row.Padding.Right - point.X
            : point.X - row.Padding.Left);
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

            edge += row.ColumnSpacing;
        }

        return GetColumnValue(row, columnIndex, treeRow, false);
    }

    /// <summary>Reads a displayed column, optionally omitting bare checkbox state tokens for keyboard copying.</summary>
    /// <param name="row">The realized schema grid.</param>
    /// <param name="columnIndex">The logical column independent of reading direction.</param>
    /// <param name="treeRow">Whether the first cell combines a selection check and filename.</param>
    /// <param name="textOnly">Whether only textual content, excluding bare check state, is eligible.</param>
    private static string? GetColumnValue(Grid row, int columnIndex, bool treeRow, bool textOnly)
    {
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
            // A tree's leading cell may contain a check action beside its filename. Copy its displayed
            // label, retaining the existing check-state fallback for a checkbox-only column.
            var label = treeRow && columnIndex == 0 && !IsTextualElement(cell)
                ? DescendantsAndSelf(cell).FirstOrDefault(element =>
                    element is TextBlock { Text.Length: > 0 } or TextBox { Text.Length: > 0 })
                : null;
            var value = textOnly && cell is ToggleButton toggle
                ? toggle.Content switch
                {
                    string content => content,
                    DependencyObject content => GetDisplayedString(content),
                    _ => null
                }
                : GetDisplayedString(label ?? cell);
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
                return FileNameLabel.CopyText(textBlock);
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
            TextBlock textBlock => FileNameLabel.CopyText(textBlock),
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
