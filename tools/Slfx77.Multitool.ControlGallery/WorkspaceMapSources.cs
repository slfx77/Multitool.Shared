// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The maps of the mobile games and of the other Neversoft sources, all in the frame of the levels or of the worldspaces.</summary>
internal sealed class WorkspaceMapSources : IAsyncDisposable
{
    private readonly string _site;
    private readonly LocalizationController _localization;
    private WorkspaceLevelList? _levels;
    private ZoomBar? _zoom;

    private WorkspaceMapSources(string site, LocalizationController localization) => (_site, _localization) = (site, localization);

    /// <summary>Whether an address names one of these maps.</summary>
    internal static bool Holds(string game, string[] address) => address is [var kind, ..] &&
        (game == "nv" ? kind is "travels" or "zones" or "mobile" : kind is "gbc1" or "gba2" or "thaw");

    /// <summary>Composes the page of one address, for example zones/shadowkey/azra/split/filters.</summary>
    internal static async Task<(WorkspaceMapSources Owner, MapWorkspace View)> CreateAsync(string site, LocalizationController localization, string[] address)
    {
        var owner = new WorkspaceMapSources(site, localization);
        var pages = await WorkspaceTool.ReadAsync(site, "..", "native-pictures", "maps.json");
        bool hasPanel = Enum.TryParse<MapPanelPage>(address[^1], ignoreCase: true, out var panel);
        string key = address[0] switch
        {
            "gbc1" => "gbc1",
            "gba2" => address.Contains("3d") ? "gba2/3d" : "gba2",
            "thaw" => address.Contains("compare") ? "thaw/compare" : "thaw",
            _ => string.Join('/', hasPanel ? address[..^1] : address)
        };
        if (!pages.TryGetProperty(key, out var page)) page = pages.EnumerateObject().First(held => held.Name.StartsWith(address[0], StringComparison.Ordinal)).Value;
        var view = await owner.BuildAsync(page, address[0]);
        if (hasPanel) view.Show(panel);
        return (owner, view);
    }

    public async ValueTask DisposeAsync()
    {
        if (_levels is not null) await _levels.DisposeAsync();
    }

    private async Task<MapWorkspace> BuildAsync(JsonElement page, string kind)
    {
        var title = WorkspacePane.Title(Text(page, "title"));
        FrameworkElement? list = null, commands = null;
        TextBlock? count = null;
        if (page.TryGetProperty("list", out var held) && kind is "zones" or "travels")
        {
            list = Places(held, kind);
            count = PanelRow.Note(Text(held, "foot"));
        }
        else if (page.TryGetProperty("list", out held))
        {
            WorkspaceLevelList.Level[] levels = [.. held.GetProperty("rows").EnumerateArray().Select(row => new WorkspaceLevelList.Level(row[0].GetString()!, row[0].GetString()!, row[1].GetString()!, []))];
            _levels = await WorkspaceLevelList.CreateAsync(_site, _localization, kind, levels, level => title.Text = level.Name, held.GetProperty("rows")[0][2].GetBoolean(), Is(held, "tiles"));
            (list, commands, count) = (_levels.View, _levels.Commands, _levels.Count);
        }

        bool isLevel = kind == "mobile";
        MapWorkspace? view = null;
        return view = new MapWorkspace(_localization, new MapWorkspaceParts
        {
            List = list,
            ListTitle = list is null ? string.Empty : Text(held, "title"),
            ListCommands = commands,
            ListFooter = count,
            Modes = isLevel ? Level(page.GetProperty("mode")) : null,
            Commands = isLevel ? LevelCommands(page, () => view?.Show(MapPanelPage.Inspection)) : Head(title, page),
            Map = isLevel ? new Border { Style = Style("WorkspaceStageStyle"), BorderThickness = new Thickness(0), Child = Stages(page) } : Stage(page),
            Status = PanelRow.Note(Text(page, "status")),
            Pages = page.GetProperty("panels").EnumerateObject().ToDictionary(panel => Enum.Parse<MapPanelPage>(panel.Name, ignoreCase: true), panel => Panel(panel.Value, kind)),
            Sizes = isLevel ? new WorkspaceColumnSizes(Panel: 360) :
                new WorkspaceColumnSizes(List: 234, Main: 573, Panel: 255, ListMinimum: 190, PanelMinimum: 255, ListMaximum: 310, PanelMaximum: kind is "zones" or "travels" ? 340 : 310)
        }, "Workspace.MapSource");
    }

    private EntryList Places(JsonElement held, string kind)
    {
        var list = new EntryList(_localization, [kind == "zones" ? new("place", "Workspace.Zones", "Workspace.FindZone") : new("place", "Workspace.Locations", "Workspace.FindLocation")], "Workspace.Places");
        WorkspaceEntry[] entries =
        [
            .. held.GetProperty("rows").EnumerateArray().Select((row, at) => new WorkspaceEntry(at.ToString(_localization.Language.Culture), row[0].GetString()!, Kind: "place") { Amount = row[1].GetString() is { Length: > 0 } amount ? amount : null })
        ];
        list.SetEntries(entries);
        int open = held.GetProperty("open").GetInt32();
        if (open >= 0) list.Selected = entries[open];
        return list;
    }

    private static Grid Head(TextBlock title, JsonElement page)
    {
        var row = new Grid { Padding = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0), ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } } };
        title.Margin = new Thickness(0);
        row.Children.Add(title);
        if (!page.TryGetProperty("view", out var view) || view.ValueKind != JsonValueKind.Object) return row;
        var choice = Choice(view);
        choice.Width = 146;
        AutomationProperties.SetName(choice, "View");
        var views = WorkspaceTool.Line(WorkspaceTool.Text("View"), choice);
        views.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(views, 1);
        row.Children.Add(views);
        return row;
    }

    private static StackPanel Level(JsonElement mode)
    {
        var choice = Choice(mode);
        choice.MinWidth = 108;
        AutomationProperties.SetName(choice, "Level");
        Button previous = Icon("\uE76B", "Previous level"), next = Icon("\uE76C", "Next level");
        (previous.IsEnabled, next.IsEnabled) = (choice.SelectedIndex > 0, choice.SelectedIndex < choice.Items.Count - 1);
        choice.SelectionChanged += (_, _) => (previous.IsEnabled, next.IsEnabled) = (choice.SelectedIndex > 0, choice.SelectedIndex < choice.Items.Count - 1);
        previous.Click += (_, _) => choice.SelectedIndex--;
        next.Click += (_, _) => choice.SelectedIndex++;
        return WorkspaceTool.Line(WorkspaceTool.Text("Level"), choice, previous, next);
    }

    private CommandEnds LevelCommands(JsonElement page, Action find)
    {
        var bar = new CommandEnds { Gap = WorkspaceMetrics.Gap, Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap - 1) };
        Button[] commands = [.. page.GetProperty("mode").GetProperty("commands").EnumerateArray().Select(name => new Button { Content = name.GetString() })];
        foreach (var command in commands.Where(command => (string)command.Content == "Find marker")) command.Click += (_, _) => find();
        bar.Children.Add(WorkspaceTool.Line(commands));
        bar.Children.Add(Zoom(page));
        return bar;
    }

    private ZoomBar Zoom(JsonElement page) => _zoom = new(_localization, "Workspace.MapSource.Zoom", showsActual: true)
    {
        Zoom = double.Parse(Text(page, "zoom").TrimEnd('%'), System.Globalization.CultureInfo.InvariantCulture) / 100
    };

    private MapStage Stage(JsonElement page)
    {
        SelectorBar? views = null;
        if (page.TryGetProperty("views", out var tabs))
        {
            views = WorkspaceLevels.Tabs("WorkspacePanelTabStyle", [.. tabs.EnumerateArray().Select(tab => Text(tab, "text"))]);
            foreach (var (tab, at) in tabs.EnumerateArray().Select((tab, at) => (tab, at)))
            {
                views.Items[at].IsEnabled = !Is(tab, "off");
                if (Is(tab, "open")) views.SelectedItem = views.Items[at];
            }
        }

        UIElement[] tools = page.TryGetProperty("tools", out var held)
            ? [.. held.EnumerateArray().Select(tool => tool.TryGetProperty("options", out _) ? (UIElement)Choice(tool) : new Button { Content = Text(tool, "text"), IsEnabled = !Is(tool, "off") })]
            : [];
        FrameworkElement? end = page.TryGetProperty("zoom", out _) ? Zoom(page) :
            page.TryGetProperty("viewCommands", out var commands) ? WorkspaceTool.Line([.. commands.EnumerateArray().Select(name => new Button { Content = name.GetString() })]) : null;
        StackPanel? below = null;
        if (page.TryGetProperty("moves", out var moves))
        {
            below = new StackPanel { Spacing = WorkspaceMetrics.Gap };
            foreach (var row in moves.EnumerateArray().Select(name => new Button { Content = name.GetString() }).Chunk(3)) below.Children.Add(ModelPreview.Equal(row));
        }
        var stage = new MapStage(Stages(page), tools, views, end) { Hint = Text(page, "hint"), Below = below };
        if (tools.OfType<ComboBox>().FirstOrDefault(choice => choice.Items.Contains("Fly")) is { } navigation) WorkspaceLevels.Hints(navigation, stage);
        return stage;
    }

    // One picture, or the plan over the scene with a line between them.
    private Grid Stages(JsonElement page)
    {
        var grid = new Grid { RowSpacing = 1 };
        foreach (var picture in page.GetProperty("stages").EnumerateArray())
        {
            var image = WorkspaceTool.Still(_site, Path.GetFileNameWithoutExtension(picture[0].GetString()!));
            if (image is null) continue;
            image.Stretch = Text(page, "status").StartsWith("PS2", StringComparison.Ordinal) ? Stretch.UniformToFill : Stretch.Uniform;
            // The scale belongs to the first picture: the plan, or the only one.
            var frame = new Border { Child = _zoom is not null && grid.Children.Count == 0 ? new WorkspaceZoom(image, _zoom) : image }.Paint(Border.BackgroundProperty, "ExploreSceneBrush");
            Grid.SetRow(frame, grid.RowDefinitions.Count);
            grid.RowDefinitions.Add(new RowDefinition());
            grid.Children.Add(frame);
        }
        if (grid.RowDefinitions.Count > 1) grid.Paint(Microsoft.UI.Xaml.Controls.Panel.BackgroundProperty, "ButtonBorderBrush");
        return grid;
    }

    private UIElement Panel(JsonElement sections, string kind)
    {
        MarkerInspection? inspection = null;
        var page = new StackPanel();
        foreach (var section in sections.EnumerateArray())
        {
            List<UIElement> rows = [];
            StackPanel? facts = null;
            foreach (var item in section.GetProperty("items").EnumerateArray())
            {
                if (Text(item, "kind") == "markers")
                {
                    inspection = Markers(item, kind);
                    continue;
                }
                if (Text(item, "kind") == "fact")
                {
                    // Facts stand without a gap, each with its divider.
                    if (facts is null) rows.Add(facts = new StackPanel());
                    facts.Children.Add(PanelRow.Fact(Text(item, "text"), Text(item, "value"), open: Is(item, "link") ? () => { } : null));
                    continue;
                }
                facts = null;
                rows.Add(Row(item));
            }
            if (rows.Count == 0 && inspection is not null) continue;
            string title = Text(section, "title");
            page.Children.Add(title.Length == 0 ? PanelSection.Untitled([.. rows]) :
                Is(section, "folds") ? new PanelSection(title, true, Is(section, "open"), [.. rows]) : new PanelSection(title, [.. rows]));
        }

        if (inspection is null) return page;
        while (page.Children.Count > 0)
        {
            var section = page.Children[0];
            page.Children.RemoveAt(0);
            inspection.About.Children.Add(section);
        }
        return inspection;
    }

    private MarkerInspection Markers(JsonElement item, string kind)
    {
        var page = new MarkerInspection(_localization, new("marker", "Workspace.Markers", kind == "mobile" ? "Workspace.FindMarkerOrScript" : "Workspace.FindMarker", "Workspace.MarkerCount"), "Workspace.MapSource.Inspection");
        WorkspaceEntry[] entries = [.. item.GetProperty("rows").EnumerateArray().Select((row, at) => new WorkspaceEntry(at.ToString(_localization.Language.Culture), row[0].GetString()!, row[1].GetString(), "marker"))];
        page.Markers.SetEntries(entries);
        foreach (var (row, at) in item.GetProperty("rows").EnumerateArray().Select((row, at) => (row, at)))
            if (row[2].GetBoolean()) page.Markers.Selected = entries[at];
        return page;
    }

    private UIElement Row(JsonElement item)
    {
        string text = Text(item, "text");
        switch (Text(item, "kind"))
        {
            case "check":
                var check = PanelRow.Check(text, Is(item, "on"));
                check.IsEnabled = !Is(item, "off");
                return check;
            case "choice" when Text(item, "label") is { Length: > 0 } label:
                return PanelRow.Field(label, Choice(item));
            case "choice":
                var choice = Choice(item);
                choice.HorizontalAlignment = HorizontalAlignment.Stretch;
                return choice;
            case "slider":
                return PanelRow.Field(Text(item, "label"), new Slider { Minimum = Number(item, "minimum"), Maximum = Number(item, "maximum"), Value = Number(item, "value") });
            case "text":
                return PanelRow.Field(Text(item, "label"), new TextBox { Text = Text(item, "value"), Width = 144 });
            case "filter":
                return new FilterButton(text, Paint(item.GetProperty("color")), Is(item, "on"));
            case "link":
                var link = WorkspaceTool.Link(text);
                link.MinHeight = WorkspaceMetrics.ControlHeight;
                return link;
            case "command":
                var command = WorkspaceTool.Command(text, Is(item, "main"));
                command.IsEnabled = !Is(item, "off");
                return command;
            case "group":
                return WorkspaceTool.Row([.. item.GetProperty("names").EnumerateArray().Select(name => new Button { Content = name.GetString() })]);
            case "key":
                return Key(item);
            case "picture":
                return WorkspaceTool.Still(_site, Path.GetFileNameWithoutExtension(Text(item, "file"))) is { } image ? Framed(image, item.GetProperty("height").GetDouble()) : new Grid();
            default:
                return PanelRow.Note(text);
        }
    }

    // A preview of the render in a well as wide as the panel.
    private static Border Framed(Image image, double height)
    {
        image.Stretch = Stretch.Uniform;
        return new Border { Child = image, Height = height + 2, Style = Style("WorkspaceStageStyle") };
    }

    private static StackPanel Key(JsonElement item)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, MinHeight = WorkspaceMetrics.ControlHeight };
        foreach (var (name, color) in item.GetProperty("names").EnumerateArray().Zip(item.GetProperty("colors").EnumerateArray()))
        {
            line.Children.Add(new Border { Width = 12, Height = 12, VerticalAlignment = VerticalAlignment.Center, Background = new SolidColorBrush(Paint(color)) });
            line.Children.Add(WorkspaceTool.Text(name.GetString()!));
        }
        return line;
    }

    private static Button Icon(string glyph, string name)
    {
        var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 12 }, Style = Style("WorkspaceIconButtonStyle") };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    private static ComboBox Choice(JsonElement item) => new()
    {
        ItemsSource = item.GetProperty("options").EnumerateArray().Select(option => option.GetString()).ToArray(),
        SelectedIndex = item.TryGetProperty("index", out var index) ? index.GetInt32() : 0
    };

    private static Color Paint(JsonElement color) => Color.FromArgb(255, color[0].GetByte(), color[1].GetByte(), color[2].GetByte());

    private static Style Style(string key) => (Style)Application.Current.Resources[key];

    private static string Text(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    private static double Number(JsonElement item, string name) => item.GetProperty(name).GetDouble();

    private static bool Is(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
