// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Documents;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>AMT's Records: a game folder's scripts and tables, what the open one holds, and its details; an export writes nothing.</summary>
internal sealed class WorkspaceAweRecords : IAsyncDisposable
{
    private const double WidestText = 240;
    private static readonly (string Id, string Name, string Items)[] Kinds =
    [
        ("level", "Level scripts", "Objects"), ("script-table", "Script tables", "Lines"), ("dialogue-table", "Dialogue tables", "Lines"),
        ("definition", "Entity definitions", "Properties"), ("script", "Generation-4 scripts", "Lines")
    ];

    private readonly LocalizationController _localization;
    private readonly JsonElement _held;
    private readonly Dictionary<string, JsonElement> _files;
    private readonly EntryList _list;
    private readonly CheckMenu _kinds;
    private readonly ItemTable _table = new();
    private readonly DocumentDetails _details;
    private readonly HexView _bytes = HexView.CreateDocumentView();
    private readonly Button _back = new() { IsEnabled = false };
    private readonly TextBlock _state = PanelRow.Note(string.Empty);
    private readonly Stack<(string File, int Item)> _trail = new();
    private readonly List<JsonElement> _targets = [];
    private readonly ScriptWorkspace _page;
    private ItemTableBinding<Item>? _items;
    private IReadOnlyList<Item> _rows = [];
    private JsonElement _open;
    private string _file = string.Empty;
    private int _item = -1;
    private readonly WorkspaceVoiceFile _voice;

    private WorkspaceAweRecords(LocalizationController localization, JsonElement[] files, JsonElement held)
    {
        (_localization, _held) = (localization, held);
        _voice = new WorkspaceVoiceFile(localization);
        _files = files.ToDictionary(file => Text(file, "id"));
        _list = new EntryList(localization, [], "Records.Files") { HasSearch = false };
        _list.SetEntries([.. files.Select(file => new WorkspaceEntry(Text(file, "id"), Text(file, "displayName"), Text(file, "summary"), Text(file, "kind")))]);
        _kinds = new CheckMenu(localization, [.. Kinds.Select(kind =>
        {
            int count = files.Count(file => Text(file, "kind") == kind.Id);
            return new CheckMenuItem(kind.Id, _ => $"{kind.Name} ({count:N0})", IsEnabled: count > 0);
        })], "Records.Files.Filters");
        localization.BindShared(_back, ContentControl.ContentProperty, "Records.Back");
        _details = new DocumentDetails(localization);
        _bytes.Initialize(localization, "Records.Contents");
        _page = new ScriptWorkspace(localization, new ScriptWorkspaceParts
        {
            Files = _list, FileCommand = _kinds, Nodes = _table, NodeCommand = _back,
            Pages =
            [
                new WorkspacePage("Details", "Workspace.Details", _details), new WorkspacePage("Contents", "Workspace.Contents", _bytes),
                new WorkspacePage("Export", "Workspace.ModelExport", new ScrollViewer { Content = Export() })
            ]
        }, "Records");
        _page.FileSearch.TextChanged += (_, _) => _list.SearchText = _page.FileSearch.Text;
        _page.NodeSearch.TextChanged += (_, _) => _items?.Projection.SetSearch(_page.NodeSearch.Text);
        _kinds.Changed += (_, _) => _list.Predicate = entry => _kinds.IsOn(entry.Kind!);
        _list.RowsChanged += (_, _) => Count();
        _list.SelectionChanged += (_, _) =>
        {
            _trail.Clear();
            Open(_list.Selected!.Id, -1);
        };
        _details.LinkInvoked += (_, target) =>
        {
            var place = _targets[target.OccurrenceIndex];
            _trail.Push((_file, _item));
            Open(Text(place, "file"), place.GetProperty("index").GetInt32());
        };
        _back.Click += (_, _) =>
        {
            var (file, item) = _trail.Pop();
            Open(file, item);
        };
        Count();
    }

    internal static async Task<(WorkspaceAweRecords Owner, ScriptWorkspace Page)> CreateAsync(string site, LocalizationController localization, string route)
    {
        string[] address = route.Split('?')[0].Split('/');
        string folder = address.ElementAtOrDefault(2) ?? "boy-genius";
        var source = (await WorkspaceTool.ReadAsync(site, "amt-tools", "records.json")).GetProperty("sources").GetProperty(folder);
        var held = await WorkspaceTool.ReadAsync(site, "models", "amt-records", folder + ".json");
        var owner = new WorkspaceAweRecords(localization, [.. source.GetProperty("files").EnumerateArray()], held);
        string file = address.ElementAtOrDefault(3) ?? Text(source, "defaultFile");
        owner.Open(file, int.TryParse(address.ElementAtOrDefault(4), CultureInfo.InvariantCulture, out int item) ? item : -1);
        if (address.ElementAtOrDefault(5) is { Length: > 0 } page) owner._page.ShowPage(char.ToUpperInvariant(page[0]) + page[1..]);
        return (owner, owner._page);
    }

    public async ValueTask DisposeAsync()
    {
        _page.Dispose();
        _table.Dispose();
        await _bytes.DisposeAsync();
        await _voice.DisposeAsync();
    }

    private void Open(string id, int item)
    {
        _back.IsEnabled = _trail.Count > 0;
        if (id != _file)
        {
            _file = id;
            var file = _files[id];
            string name = Kinds.First(kind => kind.Id == Text(file, "kind")).Items;
            _page.NameNodes(_ => name, _ => "Search " + name.ToLower(CultureInfo.CurrentCulture));
            _page.NodeSearch.Text = string.Empty;
            _list.Selected = _list.Shown.FirstOrDefault(entry => entry.Id == id);
            Fill(file, name);
        }
        _item = item;
        var row = _rows.FirstOrDefault(row => row.Index == item);
        if (_items is not null)
        {
            _items.SelectedItem = row;
            _items.ShowSelected();
        }
        Show(row);
    }

    private void Fill(JsonElement file, string name)
    {
        (_items, _rows, _open) = (null, [], default);
        if (_held.TryGetProperty(_file, out _open))
        {
            var model = _open.GetProperty("model");
            string[] columns = [.. model.GetProperty("columns").EnumerateArray().Select(column => column.GetString()!)];
            _rows = [.. model.GetProperty("rows").EnumerateArray().Select(row => new Item(row.GetProperty("index").GetInt32(),
                [.. row.GetProperty("cells").EnumerateArray().Select(cell => cell.GetString()!)], row.GetProperty("detail")))];
            _items = _table.Bind([.. columns.Select(Column)], new Rows(_rows), new TableOptions { Selection = TableSelection.One, DefaultSort = new TableSort(columns[0], true), SharesWidth = true },
                _localization, searchFields: static row => row.Cells);
            _items.SelectionChanged += (_, row) => { if (row is not null) Open(_file, row.Index); };
            // The larger files are in the sample without their bytes.
            _ = _open.TryGetProperty("bytes", out var bytes) ? _bytes.SetSourceAsync(new MemoryByteSource(bytes.GetBytesFromBase64())) : _bytes.ClearAsync();
        }
        _page.NodeCount = string.Create(CultureInfo.CurrentCulture, $"{file.GetProperty("count").GetInt32():N0} {name.ToLower(CultureInfo.CurrentCulture)}");
    }

    // A column is at least as wide as its widest text, up to a limit. The room that is left is shared.
    private TableColumn<Item> Column(string name, int at)
    {
        double width = Math.Min(WidestText, _rows.Take(200).Select(row => row.Cells[at]).Append(name).Max(Measure)) + WorkspaceMetrics.Inset;
        return new TableColumn<Item>(name, name, at == 0 ? TableColumnKind.Number : TableColumnKind.Text, at == 0 ? static row => row.Index : row => row.Cells[at])
        {
            Width = width, MinWidth = 40, AlignStart = at == 0, Text = row => row.Cells[at], ToolTip = row => row.Cells[at]
        };
    }

    private static double Measure(string text)
    {
        var block = new TextBlock { Text = text.Replace('\t', ' '), FontSize = 13 };
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Ceiling(block.DesiredSize.Width);
    }

    private void Show(Item? row)
    {
        _details.Below = [];
        if (_open.ValueKind != JsonValueKind.Object)
        {
            _details.Show(null);
            return;
        }
        _details.Show(WorkspaceInspection.Read(row?.Detail ?? _open.GetProperty("model").GetProperty("detail"), _file, _targets));
        if (row is null || !_open.TryGetProperty("voice", out var voice) || voice.ValueKind != JsonValueKind.Object) return;
        foreach (var line in voice.GetProperty("rows").EnumerateArray())
            if (line.GetProperty("lineIndex").GetInt32() == row.Index) _details.Below = [Voice(line), WorkspaceVoiceFile.Details(line)];
    }

    private PanelSection Voice(JsonElement line)
    {
        var (state, severity, hint) = WorkspaceVoiceFile.State(line);
        var section = new PanelSection("Voice file", _voice.Items(line)) { Hint = hint };
        section.ShowBadge(state, severity);
        return section;
    }

    private StackPanel Export()
    {
        var folder = new TextBox { PlaceholderText = "Choose or enter an output folder", MinWidth = 0 };
        var files = new PanelSection("Export scripts",
            PanelRow.Entry("Table file format", WorkspaceTool.Choice("Decoded text (.txt)", "JSON (.json)")),
            PanelRow.Entry("Output folder", PathRow(folder)),
            Commands(("Export this file…", () => 1), ("Export everything…", () => _files.Count)))
        {
            Hint = "Levels are written as JSON. Folders are kept, and existing files are replaced."
        };
        var tables = new PanelSection("Tab-separated tables",
            Commands(("Export selected table as TSV…", () => 1), ("Export all tables as TSV…", () => Tables("script-table", "dialogue-table")), ("Export dialogue tables as TSV…", () => Tables("dialogue-table"))), _state)
        {
            Hint = "One file with every table's path, kind and line numbers."
        };
        return new StackPanel { Children = { files, tables } };

        int Tables(params string[] kinds) => _files.Values.Count(file => kinds.Contains(Text(file, "kind")));
        ResponsiveCommandPanel Commands(params (string Name, Func<int> Count)[] commands)
        {
            var panel = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap };
            foreach (var (name, count) in commands)
            {
                var button = new Button { Content = name };
                button.Click += (_, _) =>
                {
                    if (folder.Text.Length == 0) folder.Text = "Exports/AMT records";
                    _state.Text = string.Create(CultureInfo.CurrentCulture, $"{count():N0} files exported to {folder.Text}.");
                };
                panel.Children.Add(button);
            }
            return panel;
        }
    }

    private static Grid PathRow(TextBox path)
    {
        var browse = new Button { Content = "Browse…" };
        Grid.SetColumn(browse, 1);
        return new Grid
        {
            ColumnSpacing = WorkspaceMetrics.Gap, Children = { path, browse },
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }
        };
    }

    private void Count() => _page.FileCount = string.Create(CultureInfo.CurrentCulture, $"{_list.Shown.Count:N0} of {_list.Total:N0} files");

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString()!;

    private sealed record Item(int Index, string[] Cells, JsonElement Detail);

    private sealed class Rows(IReadOnlyList<Item> items) : ITableRows<Item>
    {
        public IReadOnlyList<Item> Roots { get; } = items;
        public bool CanExpand(Item row) => false;
        public ValueTask<IReadOnlyList<Item>> ChildrenAsync(Item row, CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<Item>>([]);
        public bool CanCheck(Item row) => false;
        public string? CheckBlockedReason(Item row) => null;
        public TableStatus? Status(Item row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }
}
