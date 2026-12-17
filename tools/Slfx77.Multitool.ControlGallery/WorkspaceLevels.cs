// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Neversoft Levels page: the ten parks in the shared table, the stage with its bars, Settings and Export.</summary>
internal sealed class WorkspaceLevels : IAsyncDisposable
{
    private readonly LocalizationController _localization;
    private readonly TextBlock _title = WorkspacePane.Title(string.Empty);
    private readonly StackPanel _source = new();
    private readonly string _site;
    private WorkspaceLevelList? _levels;

    private WorkspaceLevels(string site, LocalizationController localization) => (_site, _localization) = (site, localization);

    /// <summary>Reads the concept's park table and composes the page.</summary>
    internal static async Task<(WorkspaceLevels Owner, MapWorkspace View)> CreateAsync(string site, LocalizationController localization, bool showsPictures = false)
    {
        var owner = new WorkspaceLevels(site, localization);
        var parks = (await WorkspaceTool.ReadAsync(site, "nmt-assets", "nmt-assets.json")).GetProperty("parks");
        WorkspaceLevelList.Level[] levels =
        [
            .. parks.EnumerateArray().Select(park =>
            {
                var files = park.GetProperty("files");
                return new WorkspaceLevelList.Level(park.GetProperty("name").GetString()!, park.GetProperty("stem").GetString()!, "PSX",
                    [.. new[] { ("Level", "Geometry"), ("Objects", "Objects"), ("Triggers", "Triggers") }.Select(part => (part.Item1, files.GetProperty(part.Item2).GetString()!))]);
            })
        ];
        owner._levels = await WorkspaceLevelList.CreateAsync(site, localization, "t2", levels, owner.Open, showsPictures: showsPictures);
        return (owner, owner.Build(owner._levels));
    }

    public async ValueTask DisposeAsync()
    {
        if (_levels is not null) await _levels.DisposeAsync();
    }

    private MapWorkspace Build(WorkspaceLevelList levels) => new(_localization, new MapWorkspaceParts
    {
        List = levels.View,
        ListTitle = "Levels",
        ListCommands = levels.Commands,
        ListFooter = levels.Count,
        Commands = Header(),
        Map = Stage(_site),
        Status = Text("PSX · 6,833 triangles", "ExploreMetadataStyle"),
        Pages = new Dictionary<MapPanelPage, UIElement> { [MapPanelPage.Settings] = Settings(), [MapPanelPage.Export] = Export() },
        Sizes = new WorkspaceColumnSizes(List: 234, Main: 573, Panel: 255, ListMinimum: 190, PanelMinimum: 255, ListMaximum: 310, PanelMaximum: 310)
    }, "Workspace.Levels");

    private void Open(WorkspaceLevelList.Level level)
    {
        _title.Text = level.Name;
        _source.Children.Clear();
        foreach (var (label, value) in level.Files)
            _source.Children.Add(new ExplorePropertyRow(label, Text(value, "ExplorePropertyValueStyle")));
        _source.Children.Add(Fill(new StackPanel { Spacing = 2, Margin = new Thickness(0, 5, 0, 0) }, [Link("Open level record"), Link("Open triggers in Script Decompiler")]));
    }

    private Grid Header()
    {
        var row = new Grid { ColumnSpacing = 5, Padding = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0) };
        _title.Margin = new Thickness(0);
        UIElement[] items = [_title, Link("Open in Assets")];
        for (int i = 0; i < items.Length; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn((FrameworkElement)items[i], i);
            row.Children.Add(items[i]);
        }
        return row;
    }

    private static MapStage Stage(string site)
    {
        var views = Tabs("WorkspacePanelTabStyle", "2D", "3D");
        views.SelectedItem = views.Items[1];
        views.Items[0].IsEnabled = false;
        var navigation = Choice("Orbit", "Fly", "Walk").Named("Navigation");
        var stage = new MapStage(WorkspaceTool.Still(site, "level") ?? (UIElement)new Grid(),
        [
            Choice("Isometric", "Front", "Side", "Back", "Top").Named("View"), Choice("Perspective", "Orthographic").Named("Projection"), navigation,
            new Button { Content = "Frame" }, new Button { Content = "Back", IsEnabled = false }, new Button { Content = "Forward", IsEnabled = false }
        ], views);
        Hints(navigation, stage);
        return stage;
    }

    /// <summary>Keeps the line under a scene on the chosen way to move.</summary>
    internal static void Hints(ComboBox navigation, MapStage stage)
    {
        navigation.SelectionChanged += (_, _) => Show();
        Show();

        void Show() => stage.Hint = navigation.SelectedIndex switch { 1 => "Drag to look · WASD to fly · Q/E down/up", 2 => "Drag to look · WASD to walk", _ => "Drag to orbit · Scroll to zoom" };
    }

    private StackPanel Settings()
    {
        var page = new StackPanel();
        page.Children.Add(new PanelSection("Scene", Check("Include level objects", true), Check("Show collision overlay", false)));
        page.Children.Add(new PanelSection("Textures", Check("Faithful texture filtering", true), Check("Filter distant textures", false)));
        page.Children.Add(new PanelSection("Original hardware", Check("Warped textures", false), Check("Reduced colors", false)));
        page.Children.Add(new PanelSection("Surface animations", Check("Color pulses", true, false), Check("Texture wibbles", true, false)));
        page.Children.Add(new PanelSection("Source", _source));
        return page;
    }

    private static StackPanel Export()
    {
        var page = new StackPanel();
        page.Children.Add(new PanelSection("Convert", Check("Include level objects", true), Check("Include collision overlay", false),
            Check("glTF (.glb)", true), Check("Blender (.blend)", false), new Button { Content = "Convert selected" }));
        var edge = new TextBox { Text = "1536", Width = 144 };
        ToolTipService.SetToolTip(edge, "In pixels");
        var projection = Choice("Top-down", "Isometric", "Trimetric");
        projection.SelectedIndex = 1;
        page.Children.Add(new PanelSection("Render", PanelRow.Field("Projection", projection), PanelRow.Field("Direction", Choice("From the NE", "From the NW", "From the SW", "From the SE")),
            PanelRow.Field("Long edge", edge), PanelRow.Note("45° azimuth · 30° elevation"), new Button { Content = "Export render as PNG" }));
        return page;
    }

    private static HyperlinkButton Link(string text) => WorkspaceTool.Link(text);

    internal static SelectorBar Tabs(string style, params string[] names)
    {
        var tabs = new SelectorBar { Style = (Style)Application.Current.Resources["WorkspacePanelTabsStyle"], Padding = new Thickness(0) };
        foreach (string name in names)
            tabs.Items.Add(new SelectorBarItem { Text = name, Style = (Style)Application.Current.Resources[style] });
        tabs.SelectedItem = tabs.Items[0];
        return tabs;
    }

    private static CheckBox Check(string label, bool on, bool enabled = true) =>
        new() { Content = label, IsChecked = on, IsEnabled = enabled, MinWidth = 0 };

    private static ComboBox Choice(params string[] items) => new() { ItemsSource = items, SelectedIndex = 0 };

    private static StackPanel Row(params UIElement[] items) => Fill(new StackPanel
        { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap }, items);

    private static StackPanel Fill(StackPanel panel, UIElement[] items)
    {
        foreach (var item in items) panel.Children.Add(item);
        return panel;
    }

    private static TextBlock Text(string text, string style = "BodyTextBlockStyle") =>
        new() { Text = text, Style = (Style)Application.Current.Resources[style] };
}
