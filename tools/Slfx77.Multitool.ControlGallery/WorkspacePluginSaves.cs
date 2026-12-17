// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Records;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The saved games of the plugin games: invented New Vegas, Skyrim and Morrowind saves with the person, items, quests, place and every value.</summary>
internal sealed class WorkspacePluginSaves : IAsyncDisposable
{
    private static readonly string[] Tabs = ["Overview", "Character", "Inventory", "Quests", "World", "Values", "Files"];
    private readonly Dictionary<string, Grid> _hosts = [];
    private readonly LocalizationController _localization;
    private readonly JsonElement _pages;
    private readonly List<ItemTable> _tables = [];
    private readonly string _folder;
    private readonly SaveWorkspace _view;
    private int _shown;

    private WorkspacePluginSaves(string site, LocalizationController localization, JsonElement source)
    {
        _folder = Path.Combine(site, "saves");
        _localization = localization;
        _pages = source.GetProperty("pages");
        _view = new SaveWorkspace(localization,
        [
            new("all", "Workspace.AllSaves", "Workspace.SearchSaves", "Workspace.CountSaves") { HoldsAll = true },
            new("read", "Workspace.ReadableSaves", "Workspace.SearchSaves", "Workspace.CountSaves"),
            new("other", "Workspace.OtherSaves", "Workspace.SearchSaves", "Workspace.CountSaves")
        ]);
        foreach (string tab in Tabs)
        {
            _hosts[tab] = new Grid();
            string key = tab == "Files" ? "Workspace.SaveFiles" : "Workspace." + tab;
            _view.Pages.Add(tab, catalog => catalog.GetString(key), _hosts[tab], scrolls: tab is not ("Values" or "Files"));
        }
        _view.List.SelectionChanged += async (_, _) => await ShowAsync();
    }

    /// <summary>Whether a concept address names one of these sources.</summary>
    internal static bool Holds(string[] route) => route is ["3" or "5" or "6", ..];

    internal static async Task<(WorkspacePluginSaves Owner, SaveWorkspace View)> CreateAsync(string site, LocalizationController localization, string[] route)
    {
        using var json = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(site, "..", "native-pictures", "saves-plugin.json")));
        var source = json.RootElement.GetProperty(route[0]).Clone();
        var owner = new WorkspacePluginSaves(site, localization, source);
        List<WorkspaceEntry> rows = [.. source.GetProperty("source").GetProperty("saves").EnumerateArray().Select((save, index) =>
        {
            bool damaged = save.TryGetProperty("cutShort", out _);
            var reader = save.GetProperty("reader");
            return new WorkspaceEntry(index.ToString(System.Globalization.CultureInfo.InvariantCulture), save.GetProperty("title")[0].GetString()!,
                string.Join(" · ", new[] { Text(reader, "game"), Text(reader, "kind"), Bytes(save.GetProperty("bytes").GetInt64()) }.Where(static part => part.Length > 0)), damaged ? "other" : "read")
            {
                Caption = Text(save, "folder"), Mark = damaged ? "Damaged" : null, ShowsFrame = false
            };
        })];
        long total = source.GetProperty("source").GetProperty("saves").EnumerateArray().Sum(static save => save.GetProperty("bytes").GetInt64());
        owner._view.SetSaves(rows, _ => Bytes(total));
        owner._view.List.Selected = rows[route.Length > 1 && int.TryParse(route[1], out int open) ? Math.Clamp(open, 0, rows.Count - 1) : 0];
        await owner.ShowAsync();
        if (route.Length > 2) owner._view.Pages.Select(Tabs.First(tab => tab.Equals(route[2], StringComparison.OrdinalIgnoreCase)));
        return (owner, owner._view);
    }

    public ValueTask DisposeAsync()
    {
        CloseTables();
        _view.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task ShowAsync()
    {
        if (_view.List.Selected is not { } row) return;
        int turn = ++_shown;
        _view.ShowName(row.Title);
        CloseTables();
        var save = _pages[int.Parse(row.Id, System.Globalization.CultureInfo.InvariantCulture)];
        foreach (string tab in Tabs)
        {
            var parts = save.GetProperty(tab.ToLowerInvariant()).EnumerateArray().ToArray();
            var page = tab is "Values" or "Files" ? await TableAsync(parts) : await PageAsync(parts);
            if (turn != _shown) return;
            _hosts[tab].Children.Clear();
            _hosts[tab].Children.Add(page);
        }
    }

    private void CloseTables()
    {
        foreach (var table in _tables) table.Dispose();
        _tables.Clear();
    }

    /// <summary>A page of sections: each title starts one, what follows belongs to it.</summary>
    private async Task<UIElement> PageAsync(JsonElement[] parts)
    {
        var page = new StackPanel();
        PanelSection? section = null;
        foreach (var part in parts)
        {
            string kind = Text(part, "kind");
            if (kind == "title")
            {
                page.Children.Add(section = new PanelSection(Text(part, "text")));
                continue;
            }
            if (kind == "state")
            {
                page.Children.Add(new Border { Padding = new Thickness(WorkspaceMetrics.Inset), Child = PanelRow.Warning(Text(part, "text")) });
                continue;
            }
            FrameworkElement block = kind switch
            {
                "facts" => Facts(part, 150),
                "load" => Load(part, await PictureAsync(part)),
                "commands" => WorkspaceTool.Row([.. part.GetProperty("names").EnumerateArray().Select(name => WorkspaceTool.Command(name.GetString()!))]),
                "record" => Record(part),
                "table" => Table(part),
                "picture" => Picture(part, (await PictureAsync(part))!),
                _ => PanelRow.Note(Text(part, "text"))
            };
            // Blocks under one title stand as far apart as the page's edge; the first one right below it.
            if (section!.Items.Count > 0) block.Margin = new Thickness(0, WorkspaceMetrics.Inset - WorkspaceMetrics.Gap, 0, 0);
            section.Items.Add(block);
        }
        return page;
    }

    private async Task<DecodedImage?> PictureAsync(JsonElement part) =>
        Text(part, "file") is { Length: > 0 } file ? await WorkspaceAssetData.DecodeAsync(Path.Combine(_folder, file)) : null;

    private static PictureFacts Load(JsonElement part, DecodedImage? picture)
    {
        FrameworkElement shown = picture is null
            ? new TextBlock { Text = "No picture", Style = (Style)Application.Current.Resources["ExploreMetadataStyle"], HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            : new Image { Source = WorkspaceActors.Bitmap(picture), Stretch = Stretch.Fill };
        return new PictureFacts(shown, part.GetProperty("width").GetDouble(), part.GetProperty("height").GetDouble(), Facts(part, 100));
    }

    private static StackPanel Facts(JsonElement part, double label)
    {
        var rows = new StackPanel();
        foreach (var row in part.GetProperty("rows").EnumerateArray())
        {
            bool link = row.GetArrayLength() > 2 && row[2].ValueKind == JsonValueKind.True;
            rows.Children.Add(PanelRow.Fact(row[0].GetString()!, row[1].GetString()!, label, link ? static () => { } : null));
        }
        return rows;
    }

    private ImagePreviewControl Picture(JsonElement part, DecodedImage picture)
    {
        List<string> facts = [];
        if (part.TryGetProperty("bytes", out var bytes)) facts.Add(Bytes(bytes.GetInt64()));
        if (part.TryGetProperty("read", out var share))
        {
            // Only the rows that were read are drawn.
            int read = (int)(picture.Height * share.GetDouble());
            byte[] pixels = new byte[picture.Pixels.Length];
            picture.Pixels.Span[..(read * picture.Width * 4)].CopyTo(pixels);
            picture = new DecodedImage(picture.Width, picture.Height, pixels);
            facts.Add($"{read:N0} of {picture.Height:N0} rows");
        }
        var view = new ImagePreviewControl { CommandsBelow = true, SizeDetail = string.Join(" · ", facts) };
        foreach (var name in part.GetProperty("commands").EnumerateArray()) view.AddCommand(WorkspaceTool.Command(name.GetString()!));
        view.SetLocalization(_localization);
        view.SetSource(picture);
        return view;
    }

    private RecordView Record(JsonElement part)
    {
        var view = new RecordView { ShowsHeading = false, Inset = default };
        view.Initialize(_localization);
        view.Show(new RecordDocument(string.Empty, null, [.. part.GetProperty("sections").EnumerateArray().Select(static section =>
            new RecordSection(Text(section, "title"), [.. section.GetProperty("rows").EnumerateArray().Select(Field)]))]));
        return view;
    }

    private static RecordField Field(JsonElement row)
    {
        string value = Text(row, "value");
        return new RecordField(Text(row, "name"), value)
        {
            LinkTarget = row.TryGetProperty("link", out _) ? value : null, Note = row.TryGetProperty("after", out var note) ? note.GetString() : null,
            Children = row.TryGetProperty("kids", out var kids) ? [.. kids.EnumerateArray().Select(Field)] : [],
            IsExpandedByDefault = row.TryGetProperty("open", out var open) && open.GetBoolean(),
            Meter = row.TryGetProperty("meter", out var most) ? (double.Parse(value, System.Globalization.CultureInfo.InvariantCulture), most.GetDouble()) : null,
            Color = row.TryGetProperty("color", out var color) ? (color[0].GetInt32() << 16) | (color[1].GetInt32() << 8) | color[2].GetInt32() : null
        };
    }

    private static PageTable Table(JsonElement part)
    {
        var links = part.GetProperty("links").EnumerateArray().Select(static link => link.GetBoolean()).ToArray();
        var numbers = part.GetProperty("numbers").EnumerateArray().Select(static number => number.GetBoolean()).ToArray();
        var table = new PageTable([.. part.GetProperty("names").EnumerateArray().Select((name, at) => new PageTableColumn(name.GetString()!, numbers[at], at < links.Length && links[at]))]);
        table.Show([.. part.GetProperty("rows").EnumerateArray().Select(static row => row.EnumerateArray().Select(static cell => cell.GetString()!).ToArray())]);
        return table;
    }

    /// <summary>The page that is one table: every saved value as a tree, or the save's files.</summary>
    private async Task<UIElement> TableAsync(JsonElement[] parts)
    {
        JsonElement commands = parts[0], held = parts[1];
        string[] names = [.. held.GetProperty("names").EnumerateArray().Select(static name => name.GetString()!)];
        bool tree = Text(held, "kind") == "tree";
        var rows = tree ? Tree(held) : [.. held.GetProperty("rows").EnumerateArray().Select(static row => new Row([.. row.EnumerateArray().Select(static cell => cell.GetString()!)]))];
        var table = new ItemTable();
        _tables.Add(table);
        var binding = table.Bind<Row>([.. names.Select((name, at) => new TableColumn<Row>(name, name, TableColumnKind.Text, row => row.Cells[at])
        {
            Wrap = at == names.Length - 1, Sortable = !tree, IsLink = at == 3 ? static row => row.IsLink : null
        })], new Source([.. rows]), new TableOptions
        {
            Expansion = tree ? TableExpansion.Rows : TableExpansion.None, Selection = TableSelection.One, SharesWidth = true
        }, _localization, searchFields: static row => row.Cells);
        var buttons = commands.GetProperty("names").EnumerateArray().Select(static name => WorkspaceTool.Command(name.GetString()!)).ToArray();
        var page = new TablePane(_localization, table, tree ? catalog => Text(commands, "search") : null, "Saves." + (tree ? "Values" : "Files"), buttons);
        string count = Text(parts[2], "text");
        page.SetCount(_ => count);
        if (!tree) return page;
        buttons[0].Click += async (_, _) => await binding.ExpandAllAsync();
        buttons[1].Click += (_, _) => binding.CollapseAll();
        page.Search.TextChanged += (_, _) => binding.Projection.SetSearch(page.Search.Text);
        await OpenAsync(rows);
        return page;

        async Task OpenAsync(IReadOnlyList<Row> level)
        {
            foreach (var row in level.Where(static row => row.IsOpen && row.Children.Count > 0))
            {
                await binding.Projection.ExpandAsync(row);
                await OpenAsync(row.Children);
            }
        }
    }

    private static List<Row> Tree(JsonElement held)
    {
        List<Row> roots = [], path = [];
        foreach (var item in held.GetProperty("rows").EnumerateArray())
        {
            int depth = (int)Math.Round(item.GetProperty("depth").GetDouble());
            var row = new Row([Text(item, "name"), Text(item, "key"), Text(item, "type"), Text(item, "value")])
            {
                IsLink = item.TryGetProperty("link", out _), IsOpen = item.TryGetProperty("open", out var open) && open.GetBoolean()
            };
            path.RemoveRange(depth, path.Count - depth);
            (depth == 0 ? roots : path[^1].Children).Add(row);
            path.Add(row);
        }
        return roots;
    }

    private static string Text(JsonElement item, string name) => WorkspaceAssetData.Text(item, name);

    private static string Bytes(long bytes) => bytes.ToString("N0", System.Globalization.CultureInfo.CurrentCulture) + " bytes";

    private sealed class Row(string[] cells)
    {
        internal string[] Cells { get; } = cells;
        internal List<Row> Children { get; } = [];
        internal bool IsLink { get; init; }
        internal bool IsOpen { get; init; }
    }

    private sealed class Source(IReadOnlyList<Row> rows) : ITableRows<Row>
    {
        public IReadOnlyList<Row> Roots { get; } = rows;
        public bool CanExpand(Row row) => row.Children.Count > 0;
        public ValueTask<IReadOnlyList<Row>> ChildrenAsync(Row row, CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<Row>>(row.Children);
        public bool CanCheck(Row row) => false;
        public string? CheckBlockedReason(Row row) => null;
        public TableStatus? Status(Row row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }
}
