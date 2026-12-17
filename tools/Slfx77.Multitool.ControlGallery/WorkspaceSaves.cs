// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.MemoryCards;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The saved games of an invented memory card: the list with icons, one save's entry and its icon to turn and play.</summary>
internal sealed class WorkspaceSaves : IAsyncDisposable
{
    private readonly Dictionary<string, JsonElement> _saves = [];
    private readonly WorkspaceSaveIcons _icons;
    private readonly SaveWorkspace _view;
    private readonly SaveIconView _icon;
    private readonly PanelSection _iconSection;
    private readonly StackPanel _entry = new(), _reader = new(), _values = new(), _files = new();
    private readonly PageTable _contents = new(new PageTableColumn("Content"), new PageTableColumn("Opens in", IsLink: true));
    private readonly PanelSection _contentsSection;
    private readonly bool _isPlayStation;

    private WorkspaceSaves(WorkspaceSaveIcons icons, LocalizationController localization, bool isPlayStation)
    {
        _icons = icons;
        _isPlayStation = isPlayStation;
        _icon = new SaveIconView(localization);
        _icon.AddCommand(new Button { Content = isPlayStation ? "Save icon pictures (PNG)" : "Save icon picture (PNG)" });
        if (!isPlayStation) _icon.AddCommand(new Button { Content = "Open in Assets" });
        _iconSection = new PanelSection("Save icon", _icon);
        _contentsSection = new PanelSection("Contents", _contents);
        _view = new SaveWorkspace(localization,
        [
            new("all", "Workspace.AllSaves", "Workspace.SearchSaves", "Workspace.CountSaves") { HoldsAll = true },
            new("read", "Workspace.ReadableSaves", "Workspace.SearchSaves", "Workspace.CountSaves"),
            new("other", "Workspace.OtherSaves", "Workspace.SearchSaves", "Workspace.CountSaves")
        ]);
        _view.Pages.Add("Overview", Text("Workspace.Overview"), Stack(new PanelSection("Card entry", _entry), _iconSection, new PanelSection("From the game's save reader", _reader), _contentsSection));
        _view.Pages.Add("Creations", Text("Workspace.Creations"), new StackPanel());
        _view.Pages.Add("Values", Text("Workspace.Values"), Stack(new PanelSection("Card entry", _values)));
        _view.Pages.Add("Files", Text("Workspace.SaveFiles"), Stack(new PanelSection("Files", _files)));
        _view.List.SelectionChanged += (_, _) => Show();
    }

    internal static async Task<(WorkspaceSaves Owner, SaveWorkspace View)> CreateAsync(string site, LocalizationController localization,
        double scale, string[] route)
    {
        int source = route.Length > 0 && int.TryParse(route[0], out int card) ? card : 0, open = route.Length > 1 && int.TryParse(route[1], out int save) ? save : 0;
        using var json = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(site, "saves", "list.json")));
        var held = json.RootElement.GetProperty("sources")[source].Clone();
        var owner = new WorkspaceSaves(await WorkspaceSaveIcons.ReadAsync(site), localization, held.GetProperty("platform").GetString() == "PS1");
        int side = (int)Math.Round(32 * scale);
        List<WorkspaceEntry> rows = [.. held.GetProperty("saves").EnumerateArray().Select(entry => owner.Row(entry, side))];
        long total = owner._saves.Values.Sum(entry => entry.GetProperty("bytes").GetInt64());
        owner._view.SetSaves(rows, _ => Bytes(total));
        owner._view.List.Selected = rows[Math.Clamp(open, 0, rows.Count - 1)];
        owner.Show();
        return (owner, owner._view);
    }

    public ValueTask DisposeAsync()
    {
        _icon.Dispose();
        _view.Dispose();
        return ValueTask.CompletedTask;
    }

    private WorkspaceEntry Row(JsonElement save, int side)
    {
        string folder = save.GetProperty("folder").GetString()!;
        _saves[folder] = save;
        var reader = save.GetProperty("reader");
        string? tool = Value(reader, "tool"), mark = save.GetProperty("damaged").GetBoolean() ? "Damaged" : Title(save) is null ? "Not identified" : tool is null ? "Unsupported game" : null;
        return new WorkspaceEntry(folder, Title(save) ?? "(no title)",
            string.Join(" · ", new[] { Value(reader, "game"), Value(reader, "kind"), Bytes(save.GetProperty("bytes").GetInt64()) }.Where(static part => !string.IsNullOrEmpty(part))),
            mark is null ? "read" : "other")
        {
            Caption = folder, Mark = mark,
            Picture = _icons.Icon(save) is { } icon ? SaveIconThumbnail.Create(icon, side) : null
        };
    }

    private void Show()
    {
        if (_view.List.Selected is not { } row) return;
        var save = _saves[row.Id];
        var files = save.GetProperty("files").EnumerateArray().ToArray();
        var icon = _icons.Icon(save);
        _view.ShowName(row.Title);
        (string, string)[] entry =
        [
            ("Title", row.Title), ("Folder", row.Id), ("Created", Date(save, "created")), ("Modified", Date(save, "modified")),
            ("Size", Bytes(save.GetProperty("bytes").GetInt64())), ("Files", files.Length.ToString("N0", CultureInfo.CurrentCulture)),
            ("Icons", icon switch
            {
                null => "None", { Models.Count: > 0 } => string.Join(", ", icon.Models.Select(static file => file.Name)),
                { Pictures.Count: 1 } => "1 picture", _ => icon.Pictures.Count + " pictures"
            })
        ];
        Fill(_entry, entry);
        Fill(_values, entry);
        var reader = save.GetProperty("reader");
        Fill(_reader,
        [
            ("Game", Value(reader, "game") ?? "Unknown"), ("Supported by", Value(reader, "tool") ?? "No tool"), ("Kind of save", Value(reader, "kind") ?? "Unknown")
        ]);
        string[][] contents = [.. reader.GetProperty("holds").EnumerateArray().Select(static part => part.GetString() switch
        {
            "character" => ["Saved skater", "Data › Actors"], "park" => ["Saved park", "Maps"], "graphic" => ["Saved graphic", "Assets"],
            _ => new[] { "Saved values", "Values" }
        })];
        _contents.Show(contents);
        _contentsSection.Visibility = contents.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Fill(_files, [.. files.Select(file => (file.GetProperty("name").GetString()!, Bytes(file.GetProperty("bytes").GetInt64())))]);
        _icon.Show(row.Title, icon);
        _iconSection.Visibility = _icon.Visibility;
    }

    private static void Fill(StackPanel panel, IReadOnlyList<(string Name, string Value)> rows)
    {
        panel.Children.Clear();
        foreach (var (name, value) in rows)
            panel.Children.Add(new ExplorePropertyRow(name, new TextBlock { Text = value, Style = (Style)Application.Current.Resources["ExplorePropertyValueStyle"] }) { LabelWidth = 150 });
    }

    private static StackPanel Stack(params UIElement[] sections)
    {
        var page = new StackPanel();
        foreach (var section in sections) page.Children.Add(section);
        return page;
    }

    private string Date(JsonElement save, string name) => save.GetProperty(name) is { ValueKind: JsonValueKind.String } date
        ? date.GetDateTimeOffset().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)
        : _isPlayStation ? "Not stored on PlayStation cards" : "Not stored";

    private static string? Title(JsonElement save) => string.Join(" · ", save.GetProperty("title").EnumerateArray().Select(static line => line.GetString())) is { Length: > 0 } title ? title : null;

    private static string? Value(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Bytes(long bytes) => bytes.ToString("N0", CultureInfo.CurrentCulture) + " bytes";

    private static Func<IStringCatalog, string> Text(string key) => catalog => catalog.GetString(key);
}
