// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Bethesda world map page: modes above, the map with its bar, and all five side panel pages.</summary>
internal static class WorkspaceWorld
{
    private static readonly (string Name, uint Color)[] Categories =
    [
        ("Static", 0x009C89), ("Architecture", 0xDA5800), ("Landscape", 0x66C1FF), ("Plants", 0x46C320), ("Clutter", 0x00D98F),
        ("Dungeon", 0xE9AC00), ("Effects", 0xEA8A00), ("Vehicles", 0x96B300), ("Traps", 0xFF90AD), ("Door", 0xC149D0),
        ("Activator", 0x9797FF), ("Light", 0xFD5EC6), ("Furniture", 0x978800), ("NPC", 0x00B7DD), ("Creature", 0xFF716B),
        ("Container", 0xC8A1FF), ("Item", 0x387EFF), ("Map Marker", 0xFFFFFF), ("Sound", 0x00BBC3), ("Sky", 0x87CEEB),
        ("Trees", 0x008A23), ("Unknown", 0x505050)
    ];

    /// <summary>Composes the page and opens the side panel page its address names.</summary>
    internal static async Task<WorkspacePlaces> CreateAsync(string site, LocalizationController localization, string page)
    {
        var places = new WorkspacePlaces(site, localization);
        var zoom = new ZoomBar(localization, "Workspace.World.Zoom");
        var status = PanelRow.Note(Here);
        var inspection = new ContentPresenter { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var map = WorkspaceTool.Still(site, "worldspace");
        var modes = Labeled("View", 104, "2D Map", "3D View");
        var flat = Row(18, Labeled("Layer", 136, "Heightmap", "Vertex colors", "Terrain regions", "Terrain textures", "Slope / hillshade"),
            Labeled("Palette", 110, "Amber", "Green", "White", "Blue", "HUD alt", "Colorful"));
        var lines = new Border
        {
            Child = new TextBlock { Text = SampleNames.Get("world.editor") + " · Perspective\nDrag to orbit · Wheel to zoom", Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] }, RequestedTheme = ElementTheme.Dark,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Color.FromArgb(0xCC, 0x10, 0x18, 0x20)), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(8),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
        };
        var scene = new Grid { Visibility = Visibility.Collapsed };
        if (WorkspaceTool.Still(site, "worldspace-3d") is { } picture) scene.Children.Add(picture);
        scene.Children.Add(lines);
        var hud = Turn("\uE9D9", "Toggle HUD");
        hud.Click += (_, _) => lines.Visibility = lines.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        var turns = Row(WorkspaceMetrics.Gap, hud, Turn("\uE7AD", "Rotate left", mirrored: true), Turn("\uE7AD", "Rotate right"));
        turns.Visibility = Visibility.Collapsed;
        var plan = new Grid { Children = { map is null ? new Grid() : new WorkspaceZoom(map, zoom) } };
        var (settings, performance, export) = (Host(Settings(places)), Host(Performance(false)), Host(Export(false)));
        var mode = (ComboBox)modes.Children[1];
        mode.SelectionChanged += (_, _) =>
        {
            bool is3d = mode.SelectedIndex == 1;
            flat.Visibility = zoom.Visibility = plan.Visibility = is3d ? Visibility.Collapsed : Visibility.Visible;
            turns.Visibility = scene.Visibility = is3d ? Visibility.Visible : Visibility.Collapsed;
            (settings.Content, performance.Content, export.Content) = (is3d ? Settings3d(places) : Settings(places), Performance(is3d), Export(is3d));
        };
        Inspect(null, null);
        var view = new MapWorkspace(localization, new MapWorkspaceParts
        {
            Modes = Row(18, modes, flat),
            Commands = Commands(places, zoom, turns),
            Map = new Border
            {
                Style = (Style)Application.Current.Resources["WorkspaceStageStyle"], BorderThickness = new Thickness(0), Child = new Grid { Children = { plan, scene } }
            },
            Status = status,
            Pages = new Dictionary<MapPanelPage, UIElement>
            {
                [MapPanelPage.Settings] = settings, [MapPanelPage.Filters] = Filters(), [MapPanelPage.Performance] = performance,
                [MapPanelPage.Inspection] = inspection, [MapPanelPage.Export] = export
            },
            Sizes = new WorkspaceColumnSizes(Panel: 360)
        }, "Workspace.World");
        (places.View, places.Chosen) = (view, Choose);
        if (Enum.TryParse<MapPanelPage>(page, ignoreCase: true, out var open)) view.Show(open);
        if (page == "3d") mode.SelectedIndex = 1;
        if (page is "worldspaces" or "interiors" or "cells" or "locations") await places.ShowAsync(page == "cells" ? "All Cells" : char.ToUpperInvariant(page[0]) + page[1..]);
        return places;

        void Choose(string kind, WorkspacePlace place)
        {
            bool isWorld = kind == "Worldspaces";
            // The sample has one world's picture; anywhere else there is nothing to draw.
            if (map is not null) map.Opacity = isWorld ? place.Editor == SampleNames.Get("world.editor") ? 1 : 0 : kind == "Locations" || place.World == SampleNames.Get("world.editor") ? 1 : 0;
            status.Text = isWorld ? $"{place.Name} · {place.Editor}" : place.Name;
            Inspect(kind, place);
            if (!isWorld) view.Show(MapPanelPage.Inspection);
        }

        void Inspect(string? kind, WorkspacePlace? place)
        {
            List<UIElement> parts = kind switch
            {
                null => [Heading(SampleNames.Get("world.name")), World(SampleNames.Get("world.editor"), SampleNames.Get("world.id"), SampleNames.Get("world.cells"), Value("Named map markers", SampleNames.Get("world.markers")))],
                "Worldspaces" => [Heading(place!.Name), World(place.Editor, place.Id, $"{place.Count:N0}")],
                "Locations" => [Heading(place!.Name), new PanelSection("Identity", true, true, Value("Form ID", place.Id), Value("Category", "Map Marker")), new PanelSection("Position", true, true, Value("X, Y", place.Where))],
                _ => [Heading(place!.Name), new PanelSection("Cell", true, true, Value("Form ID", place.Id), Value("Editor ID", place.Editor.Length > 0 ? place.Editor : "\u2014"), Value("Type", place.IsInterior ? "Interior" : "Exterior"), Value("Placed objects", $"{place.Count:N0}"))]
            };
            parts.Add(new PanelSection("Source", true, true, Value("Plugin", "FalloutNV.esm"), Value("Platform", "PC")));
            if (kind is not null and not "Worldspaces") parts.Add(Inset(Press(new Button { Content = "Return to world" }, Return)));
            parts.Add(Inset(new Button { Content = "Open Records" }));
            parts.Add(Inset(Press(new Button { Content = "Find a map location" }, () => _ = places.ShowAsync("Locations"))));
            inspection.Content = Page([.. parts]);
        }

        void Return()
        {
            if (map is not null) map.Opacity = 1;
            status.Text = Here;
            Inspect(null, null);
        }
    }

    private static ContentPresenter Host(UIElement content) => new() { Content = content, HorizontalContentAlignment = HorizontalAlignment.Stretch };

    private static Button Turn(string glyph, string name, bool mirrored = false)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = 14 };
        if (mirrored) (icon.RenderTransformOrigin, icon.RenderTransform) = (new Windows.Foundation.Point(.5, .5), new Microsoft.UI.Xaml.Media.ScaleTransform { ScaleX = -1 });
        var button = new Button { Content = icon, Style = (Style)Application.Current.Resources["WorkspaceIconButtonStyle"], Width = WorkspaceMetrics.ControlHeight, Height = WorkspaceMetrics.ControlHeight, Padding = new Thickness(0) };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    /// <summary>What the 3D view can show. Settings the flat map has too keep their names.</summary>
    private static StackPanel Settings3d(WorkspacePlaces places)
    {
        var (wind, speed) = (Check("Override wind", false), Slide("Wind speed", 0, 1, 0));
        speed.IsEnabled = false;
        wind.Click += (_, _) => speed.IsEnabled = wind.IsChecked == true;
        var (heat, range) = (Check("FormID heatmap", false), Slide("Range", 1, 7.32, 7));
        range.IsEnabled = false;
        heat.Click += (_, _) => range.IsEnabled = heat.IsChecked == true;
        return Page(
            new PanelSection("Lighting", true, true, PanelRow.Field("Lighting", Switch(true)), PanelRow.Field("Time of day", new TimePicker { SelectedTime = TimeSpan.FromHours(12) }), Slide("Time of day", 0, 1439, 720),
                PanelRow.Amount("Day", PanelRow.Note("Day 0")), Slide("Day", 0, 24, 0), Check("Fog", true), Check("Skybox", true), Check("Sun shadows", true),
                PanelRow.Above("Weather", Choices("(Climate default)", SampleNames.Get("world.weather"))), wind, PanelRow.Amount("Wind speed", PanelRow.Note("0.00")), speed,
                Group("Post-processing"), PanelRow.Above("Imagespace", Choices("(Automatic)", "(None)"))),
            new PanelSection("Video", true, false, PanelRow.Field("Screen effects", Choices("HDR", "Bloom", "None")), Check("Water reflections", true), Check("Water ripples", true), Check("Window reflections", true),
                Check("Shadows on grass", true), Check("Tree canopy shadows", true)),
            new PanelSection("Overlays", true, false, Check("Cell grid", false), Check("Nav mesh", false), Check("Collision mesh", false), heat, PanelRow.Amount("Range", PanelRow.Note("Unlimited")), range, Check("Wireframe terrain", false)),
            new PanelSection("Visibility", true, false, Group("Terrain"), Check("Terrain", true), Check("Terrain textures", true), Check("Vertex colors", true), Check("Water", true), Check("Meshes", true),
                Group("Plants"), Check("Grass", true), Check("Trees", true), Group("Effects"), Check("Effect meshes", true), Check("Sky meshes", false), Check("Animations", true),
                Group("Others"), Check("Editor markers", false), Check("Activators", true), Check("Initially-disabled objects", false), Check("Map markers", true), Check("Marker labels", false),
                new Button { Content = "Reset per-object previews", IsEnabled = false }),
            new PanelSection("Camera", true, false, PanelRow.Field("Projection", Choices("Perspective", "Orthographic", "Isometric", "Trimetric")), PanelRow.Amount("Field of view", PanelRow.Note("60°")), Slide("Field of view", 30, 110, 60),
                PanelRow.Field("Camera mode", Choices("Fly", "Walk")), PanelRow.Amount("Full detail", PanelRow.Note("16 cells"))),
            new PanelSection("Memory dumps only", true, false, Check("Fill missing terrain from Load Order", false), new Button { Content = "Resolve Renames" }),
            PanelSection.Untitled(Find(places)));
    }

    private static TextBlock Group(string name)
    {
        var title = PanelRow.Note(name);
        title.Margin = new Thickness(0, WorkspaceMetrics.Gap, 0, 0);
        return title;
    }

    private static string Here => SampleNames.Get("world.name") + " · " + SampleNames.Get("world.editor");

    private static PanelSection World(string editor, string id, string cells, params UIElement[] more) =>
        new("Worldspace", true, true, [Value("Editor ID", editor), Value("Form ID", id), Value("Cells", cells), .. more]);

    private static Button Press(Button button, Action act)
    {
        button.Click += (_, _) => act();
        return button;
    }

    private static CommandEnds Commands(WorkspacePlaces places, ZoomBar zoom, UIElement turns)
    {
        var bar = new CommandEnds { Gap = WorkspaceMetrics.Gap, Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap - 1) };
        bar.Children.Add(Row(WorkspaceMetrics.Gap, Press(new Button { Content = $"Worldspaces ({SampleNames.Get("world.worldspaces")})" }, () => _ = places.ShowAsync("Worldspaces")),
            Press(new Button { Content = $"Interiors ({SampleNames.Get("world.interiors")})" }, () => _ = places.ShowAsync("Interiors")), Press(new Button { Content = $"All Cells ({SampleNames.Get("world.allCells")})" }, () => _ = places.ShowAsync("All Cells"))));
        bar.Children.Add(new Grid { Children = { zoom, turns } });
        return bar;
    }

    private static StackPanel Settings(WorkspacePlaces places) => Page(
        new PanelSection("Lighting", true, true, PanelRow.Field("Lighting", Switch(true)),
            PanelRow.Field("Time of day", new TimePicker { SelectedTime = TimeSpan.FromHours(12) }),
            Slide("Time of day", 0, 1439, 720), PanelRow.Above("Weather", Choices("(Climate default)", SampleNames.Get("world.weather")))),
        new PanelSection("Layers", true, false, Check("Cell grid", true), Check("Nav mesh", false)),
        new PanelSection("Visibility", true, false, Check("Water", true), Check("Map markers", true), Check("Marker labels", false),
            Check("Initially disabled", false), Check("Rendered models", true)),
        new PanelSection("Memory dumps only", true, false, Check("Fill missing terrain from Load Order", false),
            PanelRow.Field("Dangling REFRs", Choices("None", "High", "Medium", "Low"))),
        PanelSection.Untitled(Find(places)));

    private static HyperlinkButton Find(WorkspacePlaces places)
    {
        var link = Link("Find a map location");
        link.Click += (_, _) => _ = places.ShowAsync("Locations");
        return link;
    }

    private static StackPanel Filters()
    {
        var list = new StackPanel { Spacing = WorkspaceMetrics.Gap, Margin = new Thickness(WorkspaceMetrics.Inset, 10, WorkspaceMetrics.Inset, 12) };
        list.Children.Add(new FilterButton("Locations", Color.FromArgb(255, 113, 210, 255), false));
        list.Children.Add(PanelRow.Note(SampleNames.Get("world.namedCells") + " named cells"));
        list.Children.Add(new TextBlock { Text = "Object categories", Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            Margin = new Thickness(0, 12, 0, 0) });
        foreach (var (name, color) in Categories)
            list.Children.Add(new FilterButton(name, Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color)));
        return list;
    }

    private static StackPanel Performance(bool is3d) => Page(
        new PanelSection("Preset", true, true, PanelRow.Choice("preset", "Faithful", "Use the game’s best settings.", true),
            PanelRow.Choice("preset", "Performance", "Use the game’s low settings."),
            PanelRow.Choice("preset", "Quality", "Keep full models out to the best draw distance.")),
        new PanelSection("View distance", true, true, PanelRow.Field("Draw distance", Choices("Game best", "Game low", "Custom")),
            PanelRow.Range(Slide("Draw distance", 1, 195, 31), "1", "195"), PanelRow.Note("125,000 units (about 31 cells)"),
            PanelRow.Field("LOD distance", Choices("Game", "Custom", "Never")), PanelRow.Range(Slide("LOD distance", 1, 195, 16), "1", "195"),
            PanelRow.Note("16 cells · Our choice"), is3d ? Check("Limit sampled references", false) : Check("Show distance rings", true)),
        new PanelSection("Placed lighting", true, true, Check("Placed lights", true),
            PanelRow.Amount("Light draw distance", PanelRow.Note("16 cells")), PanelRow.Range(Slide("Light draw distance", 1, 256, 16), "1", "256"),
            PanelRow.Amount("Maximum placed lights", PanelRow.Note("All lights")),
            PanelRow.Range(Slide("Maximum placed lights", 0, 65536, 0), "0", "65,536")),
        new PanelSection("Other games", true, true, Check("Merged models · Fallout 4", true),
            PanelRow.Field("Ground detail · Fallout 76", Choices("As the game", "8 cells", "16 cells", "32 cells", "64 cells"))),
        Inset(new Button { Content = "Save render plan" }));

    private static StackPanel Export(bool is3d) => Page(
        is3d ? Inset(new Button { Content = "Render PNG" }) : MapImage(), is3d ? new StackPanel() : Inset(new Button { Content = "Current view PNG" }),
        Inset(new Button { Content = "Cell terrain GLB", IsEnabled = false }), Inset(PanelRow.Note("Select an exterior cell to export its terrain.")),
        Inset(new Button { Content = "Save visible markers" }), Inset(new Button { Content = "Save render plan" }));

    // The map image keeps every control the app's export has, with the lighting and trimming the owner asked for on 2026-12-18.
    private static StackPanel MapImage()
    {
        var edge = new NumberBox { Value = 4096, Minimum = 256, Maximum = 16384, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, MinWidth = 0 };
        AutomationProperties.SetName(edge, "Long edge in pixels");
        var scales = Row(4, Scale("0.25x"), Scale("0.5x"), Scale("1x", true), Scale("2x"), Scale("4x"));
        var folder = new TextBox { Text = @"C:\Exports", MinWidth = 0 };
        Grid.SetColumn(folder, 0);
        var browse = new Button { Content = "Browse…" };
        Grid.SetColumn(browse, 1);
        var where = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { folder, browse } };
        return Page(
            new PanelSection("Image", true, true, PanelRow.Above("Map data layer", Choices("Terrain textures", "Heightmap", "Vertex colors", "Terrain regions", "Slope")),
                PanelRow.Above("Resolution", scales), PanelRow.Field("Long edge", edge), PanelRow.Note("4,096 × 3,342 px · 104 × 85 cells")),
            new PanelSection("Bounds", true, true, PanelRow.Choice("bounds", "Whole worldspace", "Every cell inside the worldspace's bounds.", true),
                PanelRow.Choice("bounds", "Cells with landscape", "Leaves out the empty cells at the edges.")),
            new PanelSection("Include", true, true, Check("Map markers", true), Check("Nav mesh", false), Check("Water", true), Check("Cell grid", false), Check("Rendered models", true)),
            new PanelSection("Lighting", true, true, PanelRow.Field("Lighting", Switch(true)), PanelRow.Field("Time of day", new TimePicker { SelectedTime = TimeSpan.FromHours(12) }),
                PanelRow.Above("Weather", Choices("(Climate default)", SampleNames.Get("world.weather")))),
            new PanelSection("Output", true, true, Check("Tiled high-res (several PNGs and a manifest)", false), PanelRow.Above("Folder", where),
                PanelRow.Above("File name", new TextBox { Text = "worldmap", MinWidth = 0 })),
            Inset(new Button { Content = "Export…", Style = (Style)Application.Current.Resources["AccentButtonStyle"] }));
    }

    private static ToggleButton Scale(string text, bool on = false)
    {
        var button = new ToggleButton { Content = text, IsChecked = on, MinWidth = 0 };
        AutomationProperties.SetName(button, "Scale " + text);
        return button;
    }

    private static TextBlock Heading(string text) => new()
    {
        Text = text, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new Thickness(WorkspaceMetrics.Inset, 10, 12, 0)
    };

    private static ExplorePropertyRow Value(string label, string value) =>
        new(label, new TextBlock { Text = value, IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap });

    private static CheckBox Check(string label, bool on) => new() { Content = label, IsChecked = on, MinWidth = 0 };

    private static ToggleSwitch Switch(bool on) => new() { IsOn = on, OnContent = "On", OffContent = "Off", MinWidth = 0 };

    private static ComboBox Choices(params string[] items) => new() { ItemsSource = items, SelectedIndex = 0 };

    private static Slider Slide(string name, double minimum, double maximum, double value)
    {
        var slider = new Slider { Minimum = minimum, Maximum = maximum, Value = value, Margin = new Thickness(0, 3, 0, 3) };
        AutomationProperties.SetName(slider, name);
        return slider;
    }

    internal static StackPanel Labeled(string label, double width, params string[] items)
    {
        var choices = Choices(items);
        choices.Width = width;
        AutomationProperties.SetName(choices, label);
        return Row(8, new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }, choices);
    }

    private static HyperlinkButton Link(string text) => WorkspaceTool.Link(text);

    private static FrameworkElement Inset(FrameworkElement item)
    {
        item.HorizontalAlignment = HorizontalAlignment.Stretch;
        item.Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, 0);
        return item;
    }

    private static StackPanel Page(params UIElement[] items)
    {
        var page = new StackPanel();
        foreach (var item in items) page.Children.Add(item);
        return page;
    }

    private static StackPanel Row(double gap, params UIElement[] items)
    {
        var row = Page(items);
        row.Orientation = Orientation.Horizontal;
        row.Spacing = gap;
        row.VerticalAlignment = VerticalAlignment.Center;
        return row;
    }
}
