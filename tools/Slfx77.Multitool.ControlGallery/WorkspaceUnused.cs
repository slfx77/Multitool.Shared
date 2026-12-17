// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Records;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Unused Content tab over the concept's sample: the options of an analysis, then its results.</summary>
internal sealed class WorkspaceUnused : IAsyncDisposable
{
    private static readonly string[] Steps = ["Scope", "Inventory", "Links", "Roots", "Mark", "Classify", "Compare", "Explain"];
    private readonly LocalizationController _localization;
    private readonly WorkspaceUnusedData _data;
    private readonly ItemTable _table = new();
    private readonly RecordHead _head = new();
    private readonly RecordView _details = new();
    private readonly ComboBox _kinds = new() { MinWidth = 170 };
    private readonly ContentControl _host = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private AnalysisWorkspace? _setup;
    private RecordWorkspace? _results;
    private RecordTable<UnusedItem>? _rows;
    private UnusedCategory? _category;

    private WorkspaceUnused(LocalizationController localization, JsonElement data)
    {
        (_localization, _data) = (localization, new WorkspaceUnusedData(data));
        _details.Initialize(localization);
        _kinds.SelectionChanged += (_, _) => Fill();
    }

    private sealed class Rows(IReadOnlyList<UnusedItem> items) : ITableRows<UnusedItem>
    {
        public IReadOnlyList<UnusedItem> Roots { get; } = items;
        public bool CanExpand(UnusedItem row) => false;
        public ValueTask<IReadOnlyList<UnusedItem>> ChildrenAsync(UnusedItem row, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<UnusedItem>>([]);
        public bool CanCheck(UnusedItem row) => false;
        public string? CheckBlockedReason(UnusedItem row) => null;
        public TableStatus? Status(UnusedItem row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }

    internal static async Task<(WorkspaceUnused Owner, FrameworkElement View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        await using var stream = File.OpenRead(Path.Combine(site, "unused", "unused.json"));
        using var json = await JsonDocument.ParseAsync(stream);
        var owner = new WorkspaceUnused(localization, json.RootElement.Clone());
        if (route.Contains("results", StringComparison.Ordinal)) owner.ShowResults();
        else owner.ShowSetup();
        return (owner, owner._host);
    }

    public ValueTask DisposeAsync()
    {
        _setup?.Dispose();
        _results?.Dispose();
        _table.Dispose();
        return ValueTask.CompletedTask;
    }

    private void ShowSetup()
    {
        _setup ??= Setup();
        _host.Content = _setup;
    }

    private AnalysisWorkspace Setup()
    {
        var view = new AnalysisWorkspace(_localization, new AnalysisWorkspaceParts
        {
            ListTitle = _ => "Unused Content", Title = _ => "Cut Content Engine", Categories = _data.Families(counted: false), Scope = "Scope: " + _data.Scope,
            Options =
            [
                new("named", "Named at all", "Tier 1 · anything a record, script or the game program names", "about 1 min", IsOn: true, IsEnabled: false),
                new("reachable", "Reachable from the start", "Tier 2 · walk out from the start quests and engine roots", "about 1 min more", IsOn: true),
                new("conditions", "Conditions and states", "Tier 3 · can the script run and its condition pass", IsEnabled: false),
                new("travel", "Player can get there", "Tier 4 · navigation and travel rules", IsEnabled: false),
                new("missing", "Named but not shipped", "The missing half: paths and ids that resolve nowhere", "about 1 min", IsOn: true)
            ],
            Comparisons = ["No comparison", @"Fallout 3 (E:\…\Fallout 3\Data)", "July 2010 Xbox 360 prototype (Sample/Builds)"], Comparison = 1
        });
        int run = 0;
        Estimate();
        view.OptionsChanged += (_, _) => Estimate();
        view.CancelRequested += (_, _) =>
        {
            run++;
            view.ShowStep(Steps, -1);
        };
        view.AnalyzeRequested += async (_, _) =>
        {
            int mine = ++run;
            for (int step = 0; step < Steps.Length; step++)
            {
                view.ShowStep(Steps, step);
                await Task.Delay(400);
                if (mine != run) return;
            }
            view.ShowStep(Steps, -1);
            ShowResults();
        };
        return view;

        void Estimate() => view.Estimate = (view.IsOn("missing") ? "About 3 minutes" : "About 2 minutes") + (view.Comparison > 0 ? ", plus the comparison" : string.Empty);
    }

    private void ShowResults()
    {
        if (_results is null)
        {
            _results = Results();
            _results.SelectedType = "missing";
            Open("missing");
        }
        _host.Content = _results;
    }

    private RecordWorkspace Results()
    {
        var again = new Button { Content = new FontIcon { Glyph = "\uE72C", FontSize = 14 }, Style = (Style)Application.Current.Resources["WorkspaceFoldButtonStyle"] };
        AutomationProperties.SetName(again, "Analyze again");
        ToolTipService.SetToolTip(again, "Analyze again");
        again.Click += (_, _) => ShowSetup();
        var page = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset), Children = { _head, _details } };
        var view = new RecordWorkspace(_localization, new RecordWorkspaceParts
        {
            Types = _data.Families(counted: true), Table = _table, Details = page, ListTitle = _ => "Unused Content", ListCommand = again,
            Commands = [_kinds, new Button { Content = "Export CSV…" }], Sizes = new WorkspaceColumnSizes(List: 234, Panel: 277, Main: 551)
        }, "Unused");
        view.TypeChanged += (_, _) => Open(view.SelectedType!);
        view.SearchChanged += (_, _) =>
        {
            _rows?.Binding.Projection.SetSearch(view.SearchText);
            Count();
        };
        return view;
    }

    private void Open(string id)
    {
        _category = null;
        var category = _data.Read(id);
        _results!.SearchHint = category.Hint;
        _results.SearchText = string.Empty;
        _kinds.ItemsSource = category.Kinds.Prepend(category.AllKinds).ToList();
        _category = category;
        _kinds.SelectedIndex = 0;
        Fill();
    }

    private void Fill()
    {
        if (_category is not { } category || _kinds.SelectedIndex < 0) return;
        string? kind = _kinds.SelectedIndex == 0 ? null : ((string)_kinds.SelectedItem).Split(" (")[0];
        if (_rows is not null) _rows.Binding.SelectionChanged -= OnSelectionChanged;
        _rows = new RecordTable<UnusedItem>(_table, [.. category.Columns.Select(Column)],
            new Rows([.. category.Items.Where(item => kind is null || item.Kind == kind)]), item => item.Cells.Values, _localization);
        _rows.Binding.SelectionChanged += OnSelectionChanged;
        Show(null);
        Count();
    }

    private static TableColumn<UnusedItem> Column(string name)
    {
        bool number = name is "Uses" or "Files" or "Size";
        double width = name switch
        {
            "Uses" => 56, "Files" => 80, "Size" => 70, "Line" => 90, "Form ID" or "In Fallout 3" => 100, "Type" => 64, "Voice type" => 150,
            "Named by" or "Verdict" => 200, "Folder" => 280, _ => double.NaN
        };
        return new TableColumn<UnusedItem>(name, name, number ? TableColumnKind.Number : TableColumnKind.Text, item => number ? Amount(item.Cells[name]) : item.Cells[name])
        {
            Width = double.IsNaN(width) ? 1 : width, Star = double.IsNaN(width), MinWidth = double.IsNaN(width) ? 174 : 40, Text = item => item.Cells[name]
        };
    }

    // The number at the start of a shown amount, for example 1,804 or 95 KB, so the column sorts by it.
    private static double Amount(string text) => double.Parse(text.Split(' ')[0], NumberStyles.Number, CultureInfo.CurrentCulture);

    private void Count() =>
        _results!.Status = _category is null ? string.Empty : string.Create(CultureInfo.CurrentCulture, $"{_rows!.Binding.Projection.Count:N0} of {_category.Total:N0}");

    private void OnSelectionChanged(object? sender, UnusedItem? item) => Show(item);

    private void Show(UnusedItem? item)
    {
        _head.Visibility = item is null ? Visibility.Collapsed : Visibility.Visible;
        if (item is not null) _head.Show(item.Name, null, null, new Button { Content = item.OpensRecord ? "Open in Records" : "Show in Assets" });
        _details.Show(new RecordDocument(string.Empty, null, item?.Sections ?? _category!.Summary));
        _results!.ScrollDetailsToTop();
    }
}
