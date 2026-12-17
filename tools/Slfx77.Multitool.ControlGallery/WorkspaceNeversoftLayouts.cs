// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Neversoft's Layouts page: the menus that two scripts build, drawn under chosen conditions or listed as written.</summary>
internal sealed class WorkspaceNeversoftLayouts : IAsyncDisposable
{
    private static readonly (string Name, string Test)[] Modes =
    [
        ("Single session", "is_singlesession"), ("Career", "is_career"), ("Classic", "is_classic"), ("Create goals", "is_creategoals"),
        ("Goal attack", "is_goal_attack"), ("Lobby", "is_lobby")
    ];
    private static readonly (string Key, string Label)[] Fields =
    [
        ("id", "Item ID"), ("pos", "Position"), ("size", "Size"), ("choose", "Choose"), ("chooseArgs", "Choose parameters"), ("back", "Back"),
        ("backArgs", "Back parameters"), ("callback", "Callback")
    ];
    private readonly Dictionary<string, JsonElement> _menus = [];
    private readonly Dictionary<string, string[]> _scripts = [];
    private readonly StackPanel _details = new();
    private readonly StackPanel _conditions = new();
    private readonly Grid _stage = new();
    private readonly ComboBox _platform = WorkspaceTool.Choice("PC", "PS2", "Xbox", "GameCube");
    private readonly ComboBox _mode = WorkspaceTool.Choice([.. Modes.Select(static mode => mode.Name)]);
    private readonly CheckBox _net = WorkspaceTool.Check("Net game");
    private readonly CheckBox _split = WorkspaceTool.Check("Split screen");
    private readonly CheckBox _demo = WorkspaceTool.Check("Demo build");
    private readonly CheckBox _hidden = WorkspaceTool.Check("Show hidden items");
    private readonly CheckBox _outlines = WorkspaceTool.Check("Item outlines");
    private readonly PanelSection _why = new("Why these items show", folds: true, open: false);
    private readonly LocalizationController _localization;
    private readonly string _site;
    private WorkspaceToolTable? _table;
    private DocumentWorkspace? _view;
    private JsonElement _menu;
    private int _item;

    private WorkspaceNeversoftLayouts(string site, LocalizationController localization) => (_site, _localization) = (site, localization);

    /// <summary>Reads the concept's menus and opens the options menu.</summary>
    internal static async Task<(WorkspaceNeversoftLayouts Owner, DocumentWorkspace View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        var owner = new WorkspaceNeversoftLayouts(site, localization);
        var data = await WorkspaceTool.ReadAsync(site, "nmt-tools", "menus.json");
        List<WorkspaceEntry> entries = [];
        foreach (string file in data.GetProperty("files").EnumerateArray().Select(static file => file.GetString()!))
        {
            owner._scripts[file] = await File.ReadAllLinesAsync(Path.Combine(site, "nmt-tools", "menus", file + ".txt"));
            foreach (var menu in data.GetProperty("menus").EnumerateArray().Where(menu => Text(menu, "file") == file))
            {
                string script = Text(menu, "script");
                owner._menus[script] = menu;
                entries.Add(new WorkspaceEntry(script, Text(menu, "name"), script, "menus") { Group = file + ".qb" });
            }
        }
        var view = new DocumentWorkspace(localization, new DocumentWorkspaceParts
        {
            ListTitleKey = "Workspace.Menus", Kinds = [new WorkspaceEntryKind("menus", "Workspace.Menus", "Workspace.FindInMenus", "Workspace.CountMenus")], Stage = owner._stage,
            Views = [new WorkspaceChoice("preview", "Workspace.Menu.Preview"), new WorkspaceChoice("items", "Workspace.Menu.Items")],
            Pages = [new WorkspacePage("details", "Workspace.Menu.Details", owner._details), new WorkspacePage("conditions", "Workspace.Menu.Conditions", owner._conditions)]
        });
        owner._view = view;
        owner.FillConditions();
        view.List.SetEntries(entries);
        view.List.Selected = entries.First(static entry => entry.Id == SampleNames.Get("menu.id"));
        if (route.Contains("view=items", StringComparison.Ordinal)) view.SelectedView = "items";
        if (route.Contains("tab=conditions", StringComparison.Ordinal)) view.ShowPage("conditions");
        await owner.OpenAsync(view.List.Selected);
        view.List.SelectionChanged += async (_, _) => await owner.OpenAsync(view.List.Selected!);
        view.ViewChanged += async (_, _) => await owner.DrawAsync();
        return (owner, view);
    }

    public async ValueTask DisposeAsync()
    {
        _view?.Dispose();
        if (_table is not null) await _table.DisposeAsync();
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    private static string Caption(JsonElement row) => new[] { "caption", "id", "command" }.Select(name => Text(row, name)).First(static text => text.Length > 0);

    private static IEnumerable<string> Conditions(JsonElement row) => row.GetProperty("conditions").EnumerateArray().Select(static condition => condition.GetString()!);

    private void FillConditions()
    {
        foreach (var choice in new[] { _platform, _mode }) choice.SelectionChanged += async (_, _) => await DrawAsync();
        foreach (var check in new[] { _net, _split, _demo, _hidden, _outlines }) check.Click += async (_, _) => await DrawAsync();
        _conditions.Children.Add(PanelSection.Untitled(PanelRow.Entry("Show as", _platform), PanelRow.Entry("Game mode", _mode), _net, _split, _demo));
        _conditions.Children.Add(new PanelSection("View", _hidden, _outlines));
        _conditions.Children.Add(_why);
    }

    private Task OpenAsync(WorkspaceEntry entry)
    {
        _menu = _menus[entry.Id];
        _item = Items().FindIndex(static row => Text(row, "id") == SampleNames.Get("menu.item"));
        _view!.ShowName(entry.Title, entry.Detail);
        return DrawAsync();
    }

    private List<JsonElement> Items() => [.. _menu.GetProperty("items").EnumerateArray()];

    // True, false, or null when the branch depends on the running game.
    private bool? Test(string condition)
    {
        string[] parts = condition.ToLowerInvariant().Split(" / ");
        if (!parts[0].StartsWith("if ", StringComparison.Ordinal) || parts.Length > 2 || (parts.Length == 2 && parts[1] != "else")) return null;
        string test = parts[0][3..];
        bool turned = test.StartsWith("not ", StringComparison.Ordinal);
        if (turned) test = test[4..];
        bool net = _net.IsChecked == true, split = _split.IsChecked == true;
        bool? value = test switch
        {
            "isxbox" or "onxbox" => _platform.SelectedIndex == 2,
            "isps2" => _platform.SelectedIndex == 1,
            "isngc" => _platform.SelectedIndex == 3,
            "innetgame" => net,
            "insplitscreengame" => split,
            "inmultiplayergame" => split || net,
            "(demo_build)" => _demo.IsChecked == true,
            _ when test.StartsWith("gamemodeequals ", StringComparison.Ordinal) => test[15..] == Modes[_mode.SelectedIndex].Test,
            _ => null
        };
        return value is { } known ? known ^ turned ^ (parts.Length == 2) : null;
    }

    private bool? Shows(JsonElement row)
    {
        var tests = Conditions(row).Select(Test).ToList();
        return tests.Contains(false) ? false : tests.Contains(null) ? null : true;
    }

    private async Task DrawAsync()
    {
        var items = Items();
        var shown = items.Where(row => Shows(row) == true).ToList();
        int unknown = items.Count(row => Shows(row) is null);
        _stage.Children.Clear();
        if (_view!.SelectedView == "items")
        {
            await ListAsync(items);
            _view.Status = $"{items.Count} menu items";
        }
        else
        {
            _stage.Children.Add(Preview(items));
            _view.Status = $"Schematic · {shown.Count} of {items.Count} items shown" + (unknown > 0 ? $" · {unknown} unknown" : string.Empty);
        }
        _why.Items.Clear();
        _why.Items.Add(PanelRow.Facts([.. shown.Select(static row => (Caption(row), string.Join(" · ", Conditions(row)) is { Length: > 0 } tests ? tests : "Always"))]));
        ShowDetails();
    }

    // The menu's header and its items as the script declares them.
    private async Task ListAsync(List<JsonElement> items)
    {
        if (_table is not null) await _table.DisposeAsync();
        ToolRow[] rows =
        [
            new("-1", Text(_menu, "name"), "Menu header"), .. items.Select(static (row, index) => new ToolRow(index.ToString(CultureInfo.InvariantCulture), Caption(row), null))
        ];
        var table = _table = await WorkspaceToolTable.CreateAsync(_site, _localization, [new("Item"), new("Kind", 104) { Minor = true }], rows);
        table.Binding.ShowsHeader = false;
        table.Binding.SelectedItem = rows[_item + 1];
        table.Binding.SelectionChanged += (_, _) =>
        {
            if (table.Binding.SelectedItem is not { } row) return;
            _item = int.Parse(row.Id, CultureInfo.InvariantCulture);
            ShowDetails();
        };
        _stage.Children.Add(new Border { BorderThickness = new Thickness(1), Child = table.View }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush"));
    }

    // A plain drawing of the menu: its title and one rounded bar per item, in the script's order.
    private Border Preview(List<JsonElement> items)
    {
        var list = new StackPanel { Spacing = 7, MaxWidth = 360, Padding = new Thickness(0, 24, 0, 24) };
        list.Children.Add(Entry(Text(_menu, "name"), -1, new Button
        {
            FontSize = 22, Height = 31, Padding = new Thickness(0), BorderThickness = new Thickness(0), Margin = new Thickness(0, 1, 0, 9), Background = Solid(0, 0, 0, 0)
        }));
        for (int i = 0; i < items.Count; i++)
        {
            bool? shows = Shows(items[i]);
            if (shows != true && _hidden.IsChecked != true) continue;
            bool open = i == _item;
            list.Children.Add(Entry(Caption(items[i]) + shows switch { true => string.Empty, false => " · Condition false", null => " · Unknown" }, i, new Button
            {
                Height = 38, CornerRadius = new CornerRadius(19), Padding = new Thickness(16, 0, 16, 0), HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left, BorderThickness = new Thickness(_outlines.IsChecked == true ? 1 : 0), BorderBrush = Solid(255, 220, 220, 220),
                Background = open ? Solid(255, 232, 232, 232) : shows == true ? Solid(255, 58, 58, 58) : Solid(255, 36, 39, 42),
                Foreground = open ? Solid(255, 22, 22, 22) : Solid(255, 245, 245, 245)
            }));
        }
        return new Border
        {
            Background = Solid(255, 32, 42, 50), BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = new Grid { Padding = new Thickness(14, 0, 14, 0), Children = { list } } }
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");

        static SolidColorBrush Solid(byte alpha, byte red, byte green, byte blue) => new(Color.FromArgb(alpha, red, green, blue));
    }

    private Button Entry(string name, int index, Button button)
    {
        (button.Content, button.FontWeight) = (name, FontWeights.SemiBold);
        button.Click += async (_, _) =>
        {
            _item = index;
            await DrawAsync();
        };
        return button;
    }

    private void ShowDetails()
    {
        var items = Items();
        string file = Text(_menu, "file");
        List<(string, string)> facts = [("File", Breakable($"scripts/game/menu/{file}.qb")), ("Script", Breakable(Text(_menu, "script")))];
        if (_item >= 0)
        {
            var shown = Enumerable.Range(0, items.Count).Where(i => Shows(items[i]) == true).ToList();
            facts.Add(("In preview", Shows(items[_item]) switch { true => $"Item {shown.IndexOf(_item) + 1} of {shown.Count}", false => "Condition false", null => "Unknown" }));
        }
        _details.Children.Clear();
        _details.Children.Add(PanelSection.Untitled(WorkspaceTool.Row(WorkspaceTool.Command("Open script"), WorkspaceTool.Command("View bytes")), PanelRow.Facts([.. facts])));
        List<JsonElement> open = _item >= 0 ? [items[_item]] : [.. _menu.GetProperty("headers").EnumerateArray()];
        foreach (var row in open)
        {
            int line = row.GetProperty("line").GetInt32(), end = row.GetProperty("end").GetInt32();
            _details.Children.Add(new PanelSection(Caption(row), PanelRow.Facts(
            [
                ("Command", Breakable(Text(row, "command"))),
                .. Fields.Where(field => Text(row, field.Key).Length > 0).Select(field => (field.Label, Breakable(Text(row, field.Key)))),
                .. Conditions(row).Select(test => ("Condition", test + (Test(test) switch { true => " · True", false => " · False", null => " · Unknown" }))),
                ("Decompiled lines", line == end ? $"{line}" : $"{line}–{end}")
            ])));
            var code = new CodeView();
            code.Show(string.Join('\n', _scripts[file][(line - 1)..end]));
            _details.Children.Add(new PanelSection("Decompiled source", folds: true, open: false, code));
        }
    }

    // A long identifier may break after a path mark or an underscore.
    private static string Breakable(string text) => text.Replace("/", "/​", StringComparison.Ordinal).Replace("_", "_​", StringComparison.Ordinal);
}
