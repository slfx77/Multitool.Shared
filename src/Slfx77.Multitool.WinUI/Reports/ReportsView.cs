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
using Slfx77.Multitool.Core.Presentation.Reports;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Reports;

/// <summary>Lists an application's reports and previews one generated report in the read-only text viewer.</summary>
public sealed class ReportsView : UserControl, IAsyncDisposable
{
    private static readonly TableColumn<ReportEntry>[] Columns =
    [
        new("check", "Reports.Check", TableColumnKind.Check, _ => null) { Width = 36 },
        new("file", "Reports.File", TableColumnKind.Text, entry => entry.FileName) { Width = 1, Star = true },
        new("type", "Reports.Type", TableColumnKind.Text, entry => entry.Type) { Width = 90 },
        new("size", "Reports.Size", TableColumnKind.Bytes, entry => entry.SizeBytes) { Width = 90 }
    ];

    private readonly ItemTable _table = new();
    private readonly BrowserFilterToolbar _filter = new();
    private readonly BrowserWorkspace _workspace = new();
    private readonly HexView _preview = new();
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
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(export);
        _localization = localization;
        _export = export;
        _filter.InitializeSearch(localization);
        _table.Toolbar = _filter;
        _workspace.Initialize(localization, "Reports.List", "Reports.Preview", "Reports");
        _workspace.BrowserContent = _table;
        _workspace.PreviewContent = _preview;
        _preview.Initialize(localization, "Reports.Preview");
        AutomationProperties.SetAutomationId(_table, "Reports.Table");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        BindCommand(_selected, "Reports.ExportSelected");
        BindCommand(_all, "Reports.ExportAll");
        BindCommand(_find, "Reports.Find");
        _selected.Click += OnExportClicked;
        _all.Click += OnExportClicked;
        _find.Click += OnFindClicked;

        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        commands.Children.Add(_selected);
        commands.Children.Add(_all);
        commands.Children.Add(_find);
        commands.Children.Add(_status);
        var root = new Grid { RowSpacing = 8, Padding = new Thickness(8) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(commands);
        Grid.SetRow(_workspace, 1);
        root.Children.Add(_workspace);
        Content = root;
        UpdateCommands();
    }

    /// <summary>Replaces the report list and retires the previous preview. A null source empties the view.</summary>
    public Task SetReportsAsync(BrowserSnapshot? snapshot, IReadOnlyList<ReportEntry> reports)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reports);
        var drained = _previewJobs.CancelAndDrainAsync();
        _shown = null;
        _status.Text = string.Empty;
        Unbind();
        var retired = _preview.ClearAsync();
        _snapshot = snapshot;
        _reports = snapshot is null ? [] : reports.ToArray();
        if (snapshot is not null && _reports.Count > 0)
        {
            var options = new TableOptions
            {
                Checks = TableCheckMode.Rows, Selection = TableSelection.One, DefaultSort = new TableSort("file", true)
            };
            _binding = _table.Bind(Columns, new ReportRows(_reports), options, _localization,
                searchFields: entry => [entry.FileName, entry.Type]);
            _binding.AttachChecks(snapshot, entry => new AssetReference(snapshot.Source.Id, entry.Key)).Changed += OnChecksChanged;
            _binding.SelectionChanged += OnSelectionChanged;
        }

        UpdateCommands();
        return Task.WhenAll(retired, drained);
    }

    /// <summary>Suspends the preview when its containing Reports tab is hidden.</summary>
    public void SetPresentationActive(bool active) => _preview.SetPresentationActive(active);

    private void BindCommand(Button button, string key)
    {
        AutomationProperties.SetAutomationId(button, key);
        _localization.Bind(button, ContentControl.ContentProperty, key);
    }

    private void OnChecksChanged(object? sender, EventArgs args) => UpdateCommands();
    private void OnFindClicked(object sender, RoutedEventArgs args) => _preview.OpenSearch();

    private async void OnSelectionChanged(object? sender, ReportEntry? report)
    {
        var snapshot = _snapshot;
        _previewJobs.Cancel();
        _shown = null;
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
                var prepared = await Task.Run(() => ReportContent.Prepare(report, token, token), token);
                if (token.IsCancellationRequested)
                {
                    await prepared.DisposeAsync();
                    return;
                }

                await _preview.SetSourceAsync(prepared, new HexViewSetup
                {
                    Mode = HexViewMode.Text, Encoding = AssetContentEncoding.Utf8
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
            snapshot.CancellationToken.IsCancellationRequested) return;
        var reports = ReferenceEquals(sender, _all) ? _reports.ToArray() : CheckedReports();
        if (reports.Length == 0) return;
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

    private ReportEntry[] CheckedReports() => _binding?.Checks is { } checks
        ? _reports.Where(entry => checks.GetState(entry) == true).ToArray()
        : [];

    private void UpdateCommands()
    {
        var available = _snapshot is { CancellationToken.IsCancellationRequested: false } && !_disposed;
        var canExport = available && _exportTask is not { IsCompleted: false };
        _selected.IsEnabled = canExport && _binding?.Checks is { SelectedCount: > 0 };
        _all.IsEnabled = canExport && _reports.Count > 0;
        _find.IsEnabled = available && _shown is not null;
    }

    private void Unbind()
    {
        if (_binding is { } binding)
        {
            binding.SelectionChanged -= OnSelectionChanged;
            if (binding.Checks is { } checks) checks.Changed -= OnChecksChanged;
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
