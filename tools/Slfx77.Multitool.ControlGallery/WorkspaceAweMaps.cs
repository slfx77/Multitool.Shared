// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The AWE Maps page: levels, scenes and walk grids in the frame of the Neversoft levels.</summary>
internal static class WorkspaceAweMaps
{
    private static readonly Color Blue = Color.FromArgb(255, 113, 210, 255);
    private static readonly Color Green = Color.FromArgb(255, 91, 196, 112);

    /// <summary>Composes the page of one source folder of the concept.</summary>
    internal static async Task<UIElement> CreateAsync(string site, LocalizationController localization, string folder, string? page = null)
    {
        var sources = (await WorkspaceTool.ReadAsync(site, "amt-maps", "maps.json")).GetProperty("sources");
        var source = sources.GetProperty(sources.TryGetProperty(folder, out _) ? folder : "genius");
        JsonElement[] worlds = [.. source.GetProperty("entries").EnumerateArray()];
        string first = source.GetProperty("first").GetString()!;
        var open = worlds.First(world => Text(world, "id") == first);
        string kind = Text(open, "kind");

        var list = new EntryList(localization, kind switch
        {
            "level" => [new("level", "Workspace.Levels", "Workspace.SearchLevels")],
            "scene" => [new("scene", "Workspace.Scenes", "Workspace.SearchScenes")],
            _ => (WorkspaceEntryKind[])
            [
                new("grid", "Workspace.AllGrids", "Workspace.SearchGrids") { HoldsAll = true },
                new("marked", "Workspace.MarkedGrids", "Workspace.SearchGrids"), new("empty", "Workspace.EmptyGrids", "Workspace.SearchGrids")
            ]
        }, "AweMaps");
        WorkspaceEntry[] entries =
        [
            .. worlds.Select(world => new WorkspaceEntry(Text(world, "id"), Text(world, "name"), Caption(world),
                kind != "grid" ? kind : world.GetProperty("marked").GetInt32() > 0 ? "marked" : "empty"))
        ];
        list.SetEntries(entries);
        list.Selected = entries.First(entry => entry.Id == first);

        var picture = new WorkspaceZoom(WorkspaceTool.Still(site, "awe-" + kind) ?? (UIElement)new Grid());
        Button[] zoom = [picture.Command(Icon("\uE71F", "Zoom out"), MapZoom.Out), picture.Command(Icon("\uE8A3", "Zoom in"), MapZoom.In), picture.Command(Icon("\uE740", "Fit"), MapZoom.Fit)];
        UIElement[] commands = kind switch
        {
            "level" => [Button("Start"), Button("Frame"), Button("Top")],
            "scene" => zoom,
            _ => [.. zoom, Button("Frame cells")]
        };
        var stage = new MapStage(picture, commands)
        {
            Hint = kind == "level" ? "Drag to orbit · Scroll to zoom" : "Drag to pan · Scroll to zoom"
        };
        var scene = kind == "scene" ? await WorkspaceTool.ReadAsync(site, "amt-maps", first, "scene.json") : default;
        var chapters = source.TryGetProperty("chapters", out var indexes) ? new WorkspaceAweChapters(localization, indexes, first) : null;
        var inspection = Inspection(localization, kind, await EntriesAsync(site, kind, first));
        var map = new MapWorkspace(localization, new MapWorkspaceParts
        {
            List = list,
            ListTitle = Text(source, "list"),
            ListFooter = PanelRow.Note(Counts(source, worlds)),
            Commands = Head(Text(open, "name"), chapters?.Command),
            Map = stage,
            Status = PanelRow.Note(Text(open, "path") + " · " + Text(open, "detail")),
            Pages = new Dictionary<MapPanelPage, UIElement>
            {
                [MapPanelPage.Settings] = kind switch { "level" => Level(), "scene" => Scene(scene), _ => WalkGrid(open) },
                [MapPanelPage.Inspection] = inspection,
                [MapPanelPage.Export] = Export(open, kind)
            },
            Sizes = new WorkspaceColumnSizes(List: 234, Main: 573, Panel: 255, ListMinimum: 190, PanelMinimum: 255, ListMaximum: 310, PanelMaximum: 310)
        }, "AweMaps");
        if (page == "inspection") map.Show(MapPanelPage.Inspection);
        // A flyout is not part of the window's picture, so one route shows its content over the page.
        return page == "chapters" && chapters is not null ? chapters.Over(map) : map;
    }

    private static string Caption(JsonElement world) => Text(world, "kind") switch
    {
        "grid" => (world.GetProperty("marked").GetInt32() > 0 ? "Marked" : "Empty") + $" · {world.GetProperty("objects").GetInt32():N0} objects",
        "scene" => Text(world, "path").Replace("scenes/", string.Empty, StringComparison.OrdinalIgnoreCase),
        _ => Text(world, "path")
    };

    private static string Counts(JsonElement source, JsonElement[] worlds) => Text(worlds[0], "kind") switch
    {
        "level" => "1 level",
        "grid" => $"{worlds.Length} of {worlds.Length} files · {worlds.Sum(world => world.GetProperty("objects").GetInt32()):N0} objects",
        _ => $"{worlds.Length} scenes" + (source.TryGetProperty("chapters", out var chapters) ? $" · {chapters.GetArrayLength()} chapter indexes" : string.Empty)
    };

    private static StackPanel Level()
    {
        FilterButton[] layers = [new("Entities", Green), new("Editor icons", Blue, false), new("Collision volumes", Blue, false), new("Sky", Blue)];
        var count = PanelRow.Note(string.Empty);
        (count.HorizontalAlignment, count.VerticalAlignment) = (HorizontalAlignment.Right, VerticalAlignment.Center);
        Button all = Button("All"), none = Button("None");
        all.Click += (_, _) => Set(true);
        none.Click += (_, _) => Set(false);
        foreach (var layer in layers) layer.Toggled += (_, _) => Count();
        Count();
        var line = new Grid { Children = { WorkspaceTool.Line(all, none), count } };
        var story = PanelRow.Above("Story progress", WorkspaceTool.Choice("Whole story", SampleNames.Get("story.name")));
        return Page(new PanelSection("Scenario layers", [line, .. layers]),
            PanelSection.Untitled(story, PanelRow.Note(SampleNames.Get("story.count")), new Button { Content = "Reset scenario", IsEnabled = false }),
            new PanelSection("Scenario entities", true, false, new TextBox { PlaceholderText = "Find an entity" }, PanelRow.Check("In this story only")));

        void Set(bool on)
        {
            foreach (var layer in layers) layer.IsOn = on;
        }

        void Count()
        {
            int on = layers.Count(layer => layer.IsOn);
            count.Text = $"{on} of {layers.Length} selected";
            (all.IsEnabled, none.IsEnabled) = (on < layers.Length, on > 0);
        }
    }

    private static StackPanel Scene(JsonElement scene)
    {
        JsonElement[] layers = [.. scene.GetProperty("layers").EnumerateArray().Where(layer => layer.TryGetProperty("image", out var image) && image.ValueKind == JsonValueKind.String)];
        CheckBox[] checks =
        [
            .. layers.Select(layer =>
            {
                string[] names = Text(layer, "name").Split('/', '\\');
                return PanelRow.CheckWithNote(names[^1], string.Join(" · ", names.SkipLast(1).TakeLast(1).Append(string.Create(CultureInfo.InvariantCulture, $"Depth {layer.GetProperty("depth").GetDouble():0.##}"))), true);
            })
        ];
        var bodies = new FilterButton("Bodies", Blue);
        var actions = new Grid { ColumnSpacing = WorkspaceMetrics.Gap };
        foreach (var (name, change) in new (string, Func<int, bool, bool>)[] { ("All", (_, _) => true), ("None", (_, _) => false), ("Invert", (_, on) => !on) })
        {
            var button = Button(name);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Click += (_, _) => Set(change);
            Grid.SetColumn(button, actions.ColumnDefinitions.Count);
            actions.ColumnDefinitions.Add(new ColumnDefinition());
            actions.Children.Add(button);
        }
        var rows = new StackPanel();
        for (int i = 0; i < checks.Length; i++)
        {
            int at = i;
            var only = new HyperlinkButton { Content = "Only", Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"], VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(only, "Only " + Text(layers[i], "name"));
            only.Click += (_, _) => Set((index, _) => index == at);
            Grid.SetColumn(only, 1);
            rows.Children.Add(new Border
            {
                Style = (Style)Application.Current.Resources["WorkspaceRuleAboveStyle"], Padding = new Thickness(0, 10, 0, 10),
                Child = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { checks[i], only } }
            });
        }
        return Page(new PanelSection("Room layers", PanelRow.Above("Depth order", WorkspaceTool.Choice("Larger depth values in front", "Smaller depth values in front")), bodies, actions, rows)
            {
                Detail = $"{scene.GetProperty("width")} × {scene.GetProperty("height")} · {checks.Length} of {checks.Length} visible"
            },
            PanelSection.Untitled(PanelRow.Check("Filter pixels")));

        void Set(Func<int, bool, bool> change)
        {
            bodies.IsOn = true;
            for (int i = 0; i < checks.Length; i++) checks[i].IsChecked = change(i, checks[i].IsChecked == true);
        }
    }

    private static StackPanel WalkGrid(JsonElement world) => Page(
        new PanelSection("Walk grid", PanelRow.Facts(("Dimensions", "512 × 512"), ("Marked cells", world.GetProperty("marked").GetInt32().ToString("N0")),
            ("Objects", world.GetProperty("objects").GetInt32().ToString("N0")), ("On map", "8")), new FilterButton("Initial 3D object positions", Blue), PanelRow.Check("Filter pixels")),
        new PanelSection("Collision groups", new StackPanel
        {
            Children =
            {
                PanelRow.Key(Color.FromArgb(255, 22, 23, 24), "Value 0", $"{512 * 512 - world.GetProperty("marked").GetInt32():N0} cells"),
                PanelRow.Key(Color.FromArgb(255, 76, 175, 80), "Value 1", $"{world.GetProperty("marked").GetInt32():N0} cells")
            }
        }, Button("Browse objects")));

    private static MarkerInspection Inspection(LocalizationController localization, string kind, IReadOnlyList<WorkspaceEntry> entries)
    {
        (string name, string one, string find) = kind switch { "grid" => ("Object", "Object", "FindObject"), "scene" => ("Record", "Record", "FindRecordHere"), _ => ("Entity", "Entity", "FindEntity") };
        var page = new MarkerInspection(localization, new("entry", "Workspace.Markers", "Workspace." + find, "Workspace." + name + "Count"), "AweMaps.Inspection");
        page.About.Children.Add(new PanelSection(one, PanelRow.Note("Nothing is selected.")));
        page.Markers.SetEntries(entries);
        return page;
    }

    private static async Task<IReadOnlyList<WorkspaceEntry>> EntriesAsync(string site, string kind, string id)
    {
        var rows = kind switch
        {
            "level" => (await WorkspaceTool.ReadAsync(site, "amt-maps", id, "story.json")).GetProperty("entities"),
            "scene" => (await WorkspaceTool.ReadAsync(site, "amt-maps", id, "records.json")).GetProperty("records"),
            _ => (await WorkspaceTool.ReadAsync(site, "amt-maps", "grids.json")).GetProperty(id).TryGetProperty("objects", out var grid) ? grid.GetProperty("objects") : default
        };
        if (rows.ValueKind != JsonValueKind.Array) return [];
        return [.. rows.EnumerateArray().Select((row, at) =>
        {
            string name = string.Concat(Text(row, "name").Where(static letter => letter >= ' ')).Trim(), code = kind == "level" ? string.Empty : Text(row, "code");
            string title = name.Length > 0 ? name : kind == "grid" ? Text(row, "class").Split('_')[^1] : code;
            string place = kind == "level" ? $"Entity {at}" : $"0x{row.GetProperty("offset").GetInt32():X}";
            return new WorkspaceEntry(at.ToString(System.Globalization.CultureInfo.InvariantCulture), title, code.Length > 0 && code != title ? code + " · " + place : place, "entry");
        })];
    }

    private static StackPanel Export(JsonElement world, string kind)
    {
        string name = Text(world, "id");
        (string Label, string Value)[] facts = kind == "level"
            ? [("Level", Text(world, "name")), ("Story", "Whole story"), ("Layers", "Entities, Sky")]
            : [(kind == "grid" ? "Grid" : "Scene", Text(world, "name")), ("Source", Text(world, "path"))];
        ComboBox output = kind == "level" ? WorkspaceTool.Choice("Current settings (JSON)", "Prepared GLB", "Viewport PNG") : WorkspaceTool.Choice("PNG", "JSON", "TXT");
        return Page(new PanelSection("Current preview", PanelRow.Facts(facts)),
            PanelSection.Untitled(PanelRow.Above("Output", output), PanelRow.Check("Preserve scene and actor animations", true),
                PanelRow.Note(name + (kind == "level" ? "-settings.json" : ".png")), WorkspaceTool.Command(kind == "level" ? "Save settings" : "Export", true)));
    }

    private static Grid Head(string name, FrameworkElement? command)
    {
        var head = new Grid
        {
            Padding = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0),
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }
        };
        var title = WorkspacePane.Title(name);
        title.Margin = new Thickness(0);
        head.Children.Add(title);
        if (command is null) return head;
        Grid.SetColumn(command, 1);
        head.Children.Add(command);
        return head;
    }

    private static Button Button(string text) => WorkspaceTool.Command(text);

    private static Button Icon(string glyph, string name)
    {
        var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 14 }, Width = WorkspaceMetrics.ControlHeight, Height = WorkspaceMetrics.ControlHeight, Padding = new Thickness(0) };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    private static StackPanel Page(params UIElement[] sections)
    {
        var page = new StackPanel();
        foreach (var section in sections) page.Children.Add(section);
        return page;
    }

    private static string Text(JsonElement item, string name) => item.GetProperty(name).GetString()!;
}
