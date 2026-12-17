// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Diagnostics page over one recorded resource snapshot.</summary>
internal sealed class WorkspaceDiagnostics : IAsyncDisposable
{
    private static readonly Dictionary<string, string> Families = new(StringComparer.Ordinal)
    {
        ["CpuCache"] = "CPU cache", ["GpuResident"] = "GPU", ["GpuAttributed"] = "GPU (attributed)", ["GpuMeta"] = "GPU meta", ["Queue"] = "Queue"
    };
    private readonly ItemTable _table = new();
    private readonly ToolWorkspace _page;

    private WorkspaceDiagnostics(LocalizationController localization) => _page = new ToolWorkspace(localization, "Workspace.Diagnostics", hasOptions: false);

    internal static async Task<(WorkspaceDiagnostics Owner, ToolWorkspace Page)> CreateAsync(string site, LocalizationController localization)
    {
        var owner = new WorkspaceDiagnostics(localization);
        var page = owner._page;
        var run = await WorkspaceTool.ReadAsync(site, "models", "bethesda-diagnostics.json");
        page.Bar.Add(WorkspaceTool.Check("Pause refresh"));
        page.Bar.Add(WorkspaceTool.Check("Show hits and misses"));
        page.Bar.Add(WorkspaceTool.Command("Copy snapshot"));
        page.Bar.Add(WorkspaceTool.Command("Save TSV"));

        var metrics = new MetricStrip(localization, "Workspace.Diagnostics");
        foreach (var (id, name) in new[] { ("workingSet", "Working set"), ("gcHeap", "GC heap"), ("collections", "GC collections"), ("trackedCpu", "Tracked CPU cache") })
        {
            metrics.Add(id, _ => name);
            metrics.Show(id, run.GetProperty(id).GetString());
        }
        var families = run.GetProperty("rows").EnumerateArray().GroupBy(row => row.GetProperty("category").GetString()!)
            .Select(family => new Resource(Families[family.Key], null, [.. family.Select(row => new Resource(row.GetProperty("name").GetString()!, row, []))])).ToArray();
        var binding = owner._table.Bind(
            [
                new TableColumn<Resource>("name", "Resource", TableColumnKind.Text, static row => row.Name) { Star = true, Width = 1, MinWidth = 240, ToolTip = static row => row.Name },
                Column("bytes", "Size", 93), Column("entries", "Entries", 71), Column("rate", "Hit rate", 77), Column("evictions", "Evictions", 84),
                Column("queue", "Queued / active", 130), Column("processed", "Processed", 92), Column("failures", "Failures", 76)
            ], new Rows(families), new TableOptions { Expansion = TableExpansion.Groups }, localization);
        await binding.ExpandAllAsync();

        var body = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        Grid.SetRow(owner._table, 1);
        body.Children.Add(metrics);
        body.Children.Add(owner._table);
        page.Body = body;
        page.Status.Text = "Updated 3:03:11 AM";
        foreach (string command in new[] { "Save log", "Copy log path", "Open log" }) page.Actions.Children.Add(WorkspaceTool.Command(command));
        return (owner, page);
    }

    public ValueTask DisposeAsync()
    {
        _table.Dispose();
        _page.Dispose();
        return ValueTask.CompletedTask;
    }

    private static TableColumn<Resource> Column(string id, string name, double width) =>
        new(id, name, TableColumnKind.Number, row => row.Number(id)) { Width = width, Text = row => row.Text(id) };

    private sealed record Resource(string Name, JsonElement? Data, IReadOnlyList<Resource> Children)
    {
        internal double? Number(string id) =>
            Data is { } data && data.TryGetProperty(id == "queue" ? "queueDepth" : id, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

        internal string? Text(string id)
        {
            if (Data is null) return null;
            if (Number(id) is not { } value) return "\u2014";
            return id switch
            {
                "bytes" => WorkspaceToolTable.Size((long)value),
                "rate" => value.ToString("0.0", CultureInfo.CurrentCulture) + " %",
                "queue" => $"{value:N0} / {Number("inFlight"):N0}",
                _ => value.ToString("N0", CultureInfo.CurrentCulture)
            };
        }
    }

    private sealed class Rows(IReadOnlyList<Resource> families) : ITableRows<Resource>
    {
        public IReadOnlyList<Resource> Roots => families;
        public bool CanExpand(Resource row) => row.Children.Count > 0;
        public ValueTask<IReadOnlyList<Resource>> ChildrenAsync(Resource row, CancellationToken cancellationToken) => ValueTask.FromResult(row.Children);
        public bool CanCheck(Resource row) => false;
        public string? CheckBlockedReason(Resource row) => null;
        public TableStatus? Status(Resource row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }
}
