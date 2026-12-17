// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Documents;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Script Decompiler over the concept's trigger files; an export writes nothing.</summary>
internal sealed class WorkspaceScripts : IAsyncDisposable
{
    private readonly string _folder;
    private readonly LocalizationController _localization;
    private readonly List<ScriptFile> _all;
    private readonly ItemTable _fileTable = new();
    private readonly ItemTable _nodeTable = new();
    private readonly Rows<ScriptNode> _nodes = new();
    private readonly ItemTableBinding<ScriptNode> _nodeBinding;
    private readonly DocumentDetails _details;
    private readonly HexView _bytes = HexView.CreateDocumentView();
    private readonly ScriptWorkspace _page;
    private JsonElement _held;
    private readonly List<JsonElement> _targets = [];

    private WorkspaceScripts(string site, LocalizationController localization, List<ScriptFile> files)
    {
        (_folder, _localization, _all) = (Path.Combine(site, "models", "neversoft-scripts"), localization, files);
        var rows = new Rows<ScriptFile>();
        rows.Show(files);
        Files = _fileTable.Bind(
            [
                new TableColumn<ScriptFile>("name", "File name", TableColumnKind.Text, static file => file.Name) { Star = true, Width = 1, MinWidth = 100 },
                new TableColumn<ScriptFile>("format", "Format", TableColumnKind.Text, static file => file.Format) { Width = 76 },
                new TableColumn<ScriptFile>("items", "Items", TableColumnKind.Number, static file => file.Count) { Width = 72 },
                new TableColumn<ScriptFile>("status", "Status", TableColumnKind.Text, static file => file.Status) { Width = 80 }
            ], rows, new TableOptions { Selection = TableSelection.One, DefaultSort = new TableSort("name", true) }, localization,
            searchFields: static file => [file.Name, file.Format]);
        _nodeBinding = _nodeTable.Bind(
            [
                new TableColumn<ScriptNode>("index", "#", TableColumnKind.Text, static node => node.Index) { Width = 56, Text = static node => node.Display },
                new TableColumn<ScriptNode>("type", "Type", TableColumnKind.Text, static node => node.Type) { Width = 128 },
                new TableColumn<ScriptNode>("summary", "Summary", TableColumnKind.Text, static node => node.Summary) { Star = true, Width = 1, MinWidth = 130, ToolTip = static node => node.Summary }
            ], _nodes, new TableOptions { Selection = TableSelection.One, DefaultSort = new TableSort("index", true) }, localization,
            searchFields: static node => [node.Display, node.Type, node.Summary]);
        _details = new DocumentDetails(localization);
        _details.LinkInvoked += (_, target) =>
        {
            var node = _nodes.Roots[_targets[target.OccurrenceIndex].GetInt32()];
            _page!.NodeSearch.Text = string.Empty;
            _nodeBinding.SelectedItem = node;
            _nodeBinding.ShowSelected();
            Show(node.Detail);
        };
        _bytes.Initialize(localization, "Scripts.Contents");
        _page = new ScriptWorkspace(localization, new ScriptWorkspaceParts
        {
            Files = _fileTable, Nodes = _nodeTable, Pages = [new WorkspacePage("Details", "Workspace.Details", _details), new WorkspacePage("Contents", "Workspace.Contents", _bytes)]
        }) { FileCount = $"{files.Count:N0} files" };
        _page.FileSearch.TextChanged += (_, _) => Files.Projection.SetSearch(_page.FileSearch.Text);
        _page.NodeSearch.TextChanged += (_, _) => _nodeBinding.Projection.SetSearch(_page.NodeSearch.Text);
        Files.SelectionChanged += async (_, file) => { if (file is not null) await OpenAsync(file); };
        _nodeBinding.SelectionChanged += (_, node) => { if (node is not null) Show(node.Detail); };
        var export = WorkspaceTool.Command("Export", main: true);
        export.Click += (_, _) => _page.Status = $"{_all.Count:N0} files exported to TestOutput/scripts.";
        _page.Output.Show(localization, static _ => "Output", new TextBox { Text = "TestOutput/scripts", MinWidth = 0 }, WorkspaceTool.Command("Browse\u2026"), export);
    }

    private ItemTableBinding<ScriptFile> Files { get; }

    internal static async Task<(WorkspaceScripts Owner, ScriptWorkspace Page)> CreateAsync(string site, LocalizationController localization, string source)
    {
        var catalog = await WorkspaceTool.ReadAsync(site, "models", "neversoft-scripts", "catalog.json");
        var entries = catalog.GetProperty("files").EnumerateArray().ToDictionary(file => file.GetProperty("id").GetString()!);
        var chosen = catalog.GetProperty("sources").EnumerateArray().First(entry => entry.GetProperty("id").GetString() == source);
        var owner = new WorkspaceScripts(site, localization, [.. chosen.GetProperty("files").EnumerateArray().Select(id => ScriptFile.Read(entries[id.GetString()!]))]);
        owner._held = await WorkspaceTool.ReadAsync(site, "models", "neversoft-scripts", "bytes.json");
        var first = owner._all.Find(file => file.Id == SampleNames.Get("script.id")) ?? owner._all[0];
        owner.Files.SelectedItem = first;
        await owner.OpenAsync(first);
        return (owner, owner._page);
    }

    public async ValueTask DisposeAsync()
    {
        _page.Dispose();
        _fileTable.Dispose();
        _nodeTable.Dispose();
        await _bytes.DisposeAsync();
    }

    private async Task OpenAsync(ScriptFile file)
    {
        await using var stream = File.OpenRead(Path.Combine(_folder, file.Model));
        using var json = await JsonDocument.ParseAsync(stream);
        var model = json.RootElement.Clone();
        ScriptNode[] nodes = [.. model.GetProperty("nodes").EnumerateArray().Select(ScriptNode.Read)];
        _nodes.Show(nodes);
        _page.NodeCount = $"{nodes.Length:N0} nodes";
        Show(model.GetProperty("detail"));
        if (_held.TryGetProperty(file.Id, out var held)) _ = _bytes.SetSourceAsync(new MemoryByteSource(held.GetBytesFromBase64()));
    }

    private void Show(JsonElement detail) => _details.Show(WorkspaceInspection.Read(detail, this, _targets));

    private sealed record ScriptFile(string Id, string Name, string Format, int Count, string Status, string Model)
    {
        internal static ScriptFile Read(JsonElement file) => new(file.GetProperty("id").GetString()!, file.GetProperty("name").GetString()!, file.GetProperty("format").GetString()!,
            file.GetProperty("count").GetInt32(), file.GetProperty("status").GetString()!, file.GetProperty("model").GetString()!);
    }

    private sealed record ScriptNode(int Index, string Display, string Type, string Summary, JsonElement Detail)
    {
        internal static ScriptNode Read(JsonElement node) => new(node.GetProperty("index").GetInt32(),
            node.TryGetProperty("indexDisplay", out var display) ? display.GetString()! : node.GetProperty("index").GetInt32().ToString(CultureInfo.InvariantCulture),
            node.GetProperty("type").GetString()!, node.GetProperty("summary").GetString()!, node.GetProperty("detail"));
    }

    private sealed class Rows<T> : ITableRows<T> where T : class
    {
        public IReadOnlyList<T> Roots { get; private set; } = [];
        public event EventHandler? RowsChanged;
        internal void Show(IReadOnlyList<T> rows)
        {
            Roots = rows;
            RowsChanged?.Invoke(this, EventArgs.Empty);
        }
        public bool CanExpand(T row) => false;
        public ValueTask<IReadOnlyList<T>> ChildrenAsync(T row, CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<T>>([]);
        public bool CanCheck(T row) => false;
        public string? CheckBlockedReason(T row) => null;
        public TableStatus? Status(T row) => null;
    }
}
