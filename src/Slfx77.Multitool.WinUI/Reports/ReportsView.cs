// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Presentation.Reports;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;

using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Reports;

/// <summary>Lists an application's reports and previews one generated report in the read-only text viewer.</summary>
public sealed class ReportsView : UserControl, IAsyncDisposable
{
    private const int ShortType = 5;
    private readonly ContentPresenter _options = new() { Visibility = Visibility.Collapsed, HorizontalContentAlignment = HorizontalAlignment.Stretch };

    // Most types are file extensions; an application with longer names gets a wider column.
    private static TableColumn<ReportEntry>[] CreateColumns(DisplayLanguage language, IReadOnlyList<ReportEntry> reports) =>
    [
        new("check", "Reports.Check", TableColumnKind.Check, _ => null),
        new("file", "Reports.File", TableColumnKind.Text, entry => entry.FileName) { MinWidth = 160, ToolTip = entry => entry.FileName },
        new("type", "Reports.Type", TableColumnKind.Text, entry => entry.Type) { Width = reports.Any(static entry => entry.Type.Length > ShortType) ? 108 : 50 },
        new("size", "Reports.Size", TableColumnKind.Bytes, entry => entry.SizeBytes)
        {
            Width = 80, Visible = reports.Any(static entry => entry.SizeBytes is not null), Text = entry => entry.SizeBytes is { } size ? SizeText.Format(size, language.Catalog) : null
        }
    ];

    private readonly ItemTable _table = new();
    private readonly BrowserFilterToolbar _filter = new();
    private readonly WorkspaceColumns _workspace;
    private readonly HexView _preview;
    private readonly Button? _inspect;
    private readonly TextBlock? _count;
    private bool _inspecting;
    private readonly TextBlock _heading = WorkspacePane.Title(string.Empty);
    private readonly TextBlock _facts = new() { Style = (Style)Application.Current.Resources["ExploreMetadataStyle"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0) };
    private readonly Button _selected = new();
    private readonly Button _all = new();
    private readonly Button _find = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly LatestOnlyJob _previewJobs = new(1);
    private readonly LocalizationController _localization;
    private readonly Func<BrowserSnapshot, IReadOnlyList<ReportEntry>, CancellationToken, Task> _export;
    private readonly CancellationTokenSource _exportLifetime = new();
    private BrowserSnapshot? _snapshot;
    private ItemTableBinding<ReportEntry>? _binding;
    private IReadOnlyList<ReportEntry> _reports = [];
    private ReportEntry? _shown;
    private Task? _exportTask;
    private Task? _retirement;
    private bool _disposed;

    /// <summary>Creates the view using the window's localization and the application's export action.</summary>
    public ReportsView(LocalizationController localization,
        Func<BrowserSnapshot, IReadOnlyList<ReportEntry>, CancellationToken, Task> export)
        : this(localization, export, useReader: false) { }

    /// <summary>Optionally offer a reading layout and a separate byte inspection command.</summary>
    public ReportsView(LocalizationController localization,
        Func<BrowserSnapshot, IReadOnlyList<ReportEntry>, CancellationToken, Task> export, bool useReader)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(export);
        _localization = localization;
        _export = export;
        _preview = useReader ? HexView.CreateReportView() : new HexView();
        _filter.InitializeSearch(localization);
        _filter.SetSearchCaption(localization.Shared("Reports.Search"));
        _table.Toolbar = _filter;
        var list = new Grid();
        list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        list.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _filter.Margin = new Thickness(WorkspaceMetrics.Inset, 8, WorkspaceMetrics.Inset, 8);
        list.Children.Add(_filter);
        Grid.SetRow(_table, 1);
        list.Children.Add(_table);
        var title = WorkspacePane.Title(string.Empty);
        localization.Bind(title, TextBlock.TextProperty, "Reports.List");
        var reports = new WorkspacePane { Header = title, Body = list };
        reports.EnableFold(localization, localization.Shared("Reports.List"), "Reports.List.Fold", foldsRight: false);
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(_heading);
        Grid.SetColumn(_facts, 1);
        header.Children.Add(_facts);
        if (useReader)
        {
            _count = new TextBlock { Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] };
            AutomationProperties.SetAutomationId(_count, "Reports.Count");
            reports.Footer = _count;
            _inspect = new Button { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0) };
            AutomationProperties.SetAutomationId(_inspect, "Reports.Inspect");
            _inspect.Click += OnInspectClicked;
            Grid.SetColumn(_inspect, 2);
            header.Children.Add(_inspect);
        }
        var reader = new WorkspacePane { Header = header, Body = _preview };
        reader.UseCanvas();
        _workspace = new WorkspaceColumns(reports, reader, null, new WorkspaceColumnSizes(List: 362, ListMinimum: 260));
        _preview.Initialize(localization, "Reports.Preview");
        AutomationProperties.SetAutomationId(_table, "Reports.Table");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        BindCommand(_selected, "Reports.ExportSelected");
        BindCommand(_all, "Reports.ExportAll");
        BindCommand(_find, "Reports.Find");
        _selected.Click += OnExportClicked;
        _all.Click += OnExportClicked;
        _find.Click += OnFindClicked;

        var commands = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0) };
        commands.Children.Add(_selected);
        commands.Children.Add(_all);
        commands.Children.Add(_find);
        commands.Children.Add(_status);
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(_options);
        var bar = new Grid { Style = (Style)Application.Current.Resources["WorkspaceBarStyle"], Children = { commands } };
        Grid.SetRow(bar, 1);
        root.Children.Add(bar);
        Grid.SetRow(_workspace, 2);
        root.Children.Add(_workspace);
        Content = root;
        UpdateCommands();
    }

    /// <summary>The application's own line over the commands, such as an output folder in an <see cref="OutputBar" />, or null.</summary>
    public UIElement? Options
    {
        get => _options.Content as UIElement;
        set
        {
            _options.Content = value;
            _options.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Replaces the report list and retires the previous preview. A null source empties the view.</summary>
    public Task SetReportsAsync(BrowserSnapshot? snapshot, IReadOnlyList<ReportEntry> reports) =>
        SetReportsAsync(snapshot, reports, null);

    /// <summary>Opens the supplied report as soon as the new source is available.</summary>
    public Task SetReportsAsync(BrowserSnapshot? snapshot, IReadOnlyList<ReportEntry> reports, ReportEntry? initialSelection)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reports);
        var drained = _previewJobs.CancelAndDrainAsync();
        if (_inspecting)
        {
            _inspecting = false;
            _preview.ShowReportBytes(false);
        }
        _shown = null;
        _heading.Text = _localization.Language.Catalog.GetString("Reports.Preview");
        _facts.Text = string.Empty;
        _status.Text = string.Empty;
        _preview.Visibility = Visibility.Collapsed;
        Unbind();
        var retired = _preview.ClearAsync();
        _snapshot = snapshot;
        _reports = snapshot is null ? [] : reports.ToArray();
        if (snapshot is not null && _reports.Count > 0)
        {
            var options = new TableOptions
            {
                Checks = TableCheckMode.Rows,
                CheckAll = TableCheckAll.Header,
                Selection = TableSelection.One,
                DefaultSort = new TableSort("file", true)
            };
            _binding = _table.Bind(CreateColumns(_localization.Language, _reports), new ReportRows(_reports), options, _localization,
                searchFields: entry => [entry.FileName, entry.Type]);
            _binding.AttachChecks(snapshot, entry => new AssetReference(snapshot.Source.Id, entry.Key)).Changed += OnChecksChanged;
            _binding.SelectionChanged += OnSelectionChanged;
            if (_count is not null)
            {
                _binding.Projection.ProjectionChanged += OnProjectionChanged;
            }
            if (initialSelection is not null && _reports.Contains(initialSelection))
            {
                _binding.SelectedItem = initialSelection;
                _binding.ShowSelected();
                OnSelectionChanged(this, initialSelection);
            }
        }

        UpdateCommands();
        return Task.WhenAll(retired, drained);
    }

    /// <summary>Suspends the preview when its containing Reports tab is hidden.</summary>
    public void SetPresentationActive(bool active) => _preview.SetPresentationActive(active);

    /// <summary>Lets applications that save a focused report export it when the user has checked no rows.</summary>
    public bool ExportFocusedWhenUnchecked { get; init; }

    private void BindCommand(Button button, string key)
    {
        AutomationProperties.SetAutomationId(button, key);
        _localization.Bind(button, ContentControl.ContentProperty, key);
    }

    private void OnInspectClicked(object sender, RoutedEventArgs args)
    {
        _inspecting = !_inspecting;
        _preview.ShowReportBytes(_inspecting);
        UpdateCommands();
    }

    private void OnProjectionChanged(object? sender, EventArgs args) => UpdateCommands();
    private void OnChecksChanged(object? sender, EventArgs args) => UpdateCommands();
    private void OnFindClicked(object sender, RoutedEventArgs args) => _preview.OpenSearch();

    private async void OnSelectionChanged(object? sender, ReportEntry? report)
    {
        var snapshot = _snapshot;
        _previewJobs.Cancel();
        if (_inspecting)
        {
            _inspecting = false;
            _preview.ShowReportBytes(false);
        }
        _shown = null;
        _heading.Text = report?.FileName ?? _localization.Language.Catalog.GetString("Reports.Preview");
        _preview.Visibility = report is null ? Visibility.Collapsed : Visibility.Visible;
        _facts.Text = report is null ? string.Empty
            : report.SizeBytes is { } size ? $"{report.Type} · {_localization.Language.Format("Reports.Bytes", size)}" : report.Type;
        _status.Text = string.Empty;
        UpdateCommands();
        var retired = _preview.ClearAsync();
        try
        {
            if (report is null || snapshot is null || snapshot.CancellationToken.IsCancellationRequested)
            {
                await retired;
                return;
            }

            await _previewJobs.RunOwnedRetainedOnContextAsync(async token =>
            {
                await retired;
                // The viewer can keep reading after this selection job has finished.
                var prepared = await Task.Run(() => ReportContent.Prepare(report, snapshot.CancellationToken, token), token);
                if (token.IsCancellationRequested)
                {
                    await prepared.DisposeAsync();
                    return;
                }

                await _preview.SetSourceAsync(prepared, new HexViewSetup
                {
                    Mode = HexViewMode.Text,
                    Encoding = AssetContentEncoding.Utf8
                });
                if (!token.IsCancellationRequested)
                {
                    _shown = report;
                    UpdateCommands();
                }
            }, snapshot.AcquireLease(), snapshot.CancellationToken);
        }
        catch (OperationCanceledException) { }
        catch (Exception failure)
        {
            if (ReferenceEquals(snapshot, _snapshot) && ReferenceEquals(report, _binding?.SelectedItem))
            {
                _status.Text = _localization.Language.Format("Reports.PreviewFailed", failure.Message);
            }
        }
    }

    private async void OnExportClicked(object sender, RoutedEventArgs args)
    {
        if (_exportTask is { IsCompleted: false } || _snapshot is not { } snapshot ||
            snapshot.CancellationToken.IsCancellationRequested)
        {
            return;
        }
        var reports = ReferenceEquals(sender, _all) ? _reports.ToArray() : SelectedReports();
        if (reports.Length == 0)
        {
            return;
        }
        _status.Text = string.Empty;
        _exportTask = ExportAsync(snapshot, reports);
        UpdateCommands();
        await _exportTask;
        UpdateCommands();
    }

    private async Task ExportAsync(BrowserSnapshot snapshot, ReportEntry[] reports)
    {
        try
        {
            await using var lease = snapshot.AcquireLease();
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(snapshot.CancellationToken, _exportLifetime.Token);
            await _export(snapshot, reports, lifetime.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception failure)
        {
            if (ReferenceEquals(snapshot, _snapshot))
            {
                _status.Text = _localization.Language.Format("Reports.ExportFailed", failure.Message);
            }
        }
    }

    private ReportEntry[] SelectedReports()
    {
        if (_binding?.Checks is { SelectedCount: > 0 } checks)
        {
            return _reports.Where(entry => checks.GetState(entry) == true).ToArray();
        }
        return ExportFocusedWhenUnchecked && _binding?.SelectedItem is { } focused ? [focused] : [];
    }

    private void UpdateCommands()
    {
        var available = _snapshot is { CancellationToken.IsCancellationRequested: false } && !_disposed;
        var canExport = available && _exportTask is not { IsCompleted: false };
        _selected.IsEnabled = canExport && (_binding?.Checks is { SelectedCount: > 0 }
            || ExportFocusedWhenUnchecked && _binding?.SelectedItem is not null);
        _all.IsEnabled = canExport && _reports.Count > 0;
        _find.IsEnabled = available && _shown is not null;
        if (_inspect is not null && _count is not null)
        {
            _inspect.IsEnabled = _find.IsEnabled;
            _inspect.Content = _localization.Language.Catalog.GetString(_inspecting ? "Reports.Read" : "Reports.Inspect");
            var projection = _binding?.Projection;
            var checks = projection?.Checks;
            int selected = checks?.SelectedCount ?? 0;
            _count.Text = _localization.Language.Format("Reports.Count", projection?.Count ?? 0, _reports.Count, selected);
            if (selected > 0 && projection is not null && checks is not null && projection.Count < _reports.Count)
            {
                int hidden = selected - projection.Rows.Count(row => checks.GetState(row.Item) == true);
                if (hidden > 0)
                {
                    _count.Text += " · " + _localization.Language.Format("Reports.HiddenChecks", hidden);
                }
            }
        }
    }

    private void Unbind()
    {
        if (_binding is { } binding)
        {
            binding.SelectionChanged -= OnSelectionChanged;
            binding.Projection.ProjectionChanged -= OnProjectionChanged;
            if (binding.Checks is { } checks)
            {
                checks.Changed -= OnChecksChanged;
            }
        }

        _binding = null;
        _table.Unbind();
    }

    /// <summary>Stops report selection and drains the preview, export and table.</summary>
    public ValueTask DisposeAsync() => new(_retirement ??= RetireAsync());

    private async Task RetireAsync()
    {
        _disposed = true;
        _snapshot = null;
        await _exportLifetime.CancelAsync();
        _selected.Click -= OnExportClicked;
        _all.Click -= OnExportClicked;
        _find.Click -= OnFindClicked;
        if (_inspect is not null)
        {
            _inspect.Click -= OnInspectClicked;
        }
        Unbind();
        _table.Dispose();
        _workspace.Dispose();
        try
        {
            await Task.WhenAll(_previewJobs.DisposeAsync().AsTask(), _preview.DisposeAsync().AsTask(),
                _filter.DisposeAsync().AsTask(), _exportTask ?? Task.CompletedTask);
        }
        finally { _exportLifetime.Dispose(); }
    }

    private sealed class ReportRows(IReadOnlyList<ReportEntry> reports) : ITableRows<ReportEntry>
    {
        public IReadOnlyList<ReportEntry> Roots => reports;
        public bool CanExpand(ReportEntry row) => false;
        public ValueTask<IReadOnlyList<ReportEntry>> ChildrenAsync(ReportEntry row, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<ReportEntry>>([]);
        public bool CanCheck(ReportEntry row) => true;
        public string? CheckBlockedReason(ReportEntry row) => null;
        public TableStatus? Status(ReportEntry row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }
}
