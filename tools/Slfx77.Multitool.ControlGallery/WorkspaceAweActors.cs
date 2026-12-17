// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>AMT's actors: the engine's classes in a game folder with the artwork each one draws.</summary>
internal sealed class WorkspaceAweActors(string site) : WorkspaceActorSource(site)
{
    private const int Tile = 128, TilesInRow = 16;
    private readonly Dictionary<string, StackPanel> _pages = new() { ["Details"] = new(), ["Render"] = new(), ["Model"] = new() };
    private readonly Button _export = new() { Content = "Export checked artwork…", Style = (Style)Application.Current.Resources["AccentButtonStyle"], IsEnabled = false };
    private DecodedImage? _sheet;

    internal override string Sheet => Path.Combine(Site, "amt-actors", "boy-genius.webp");
    internal override string Still => "awe-actor";
    internal override string SearchHint => "Search actors";
    internal override IReadOnlyList<string> Cameras => ["Artwork", "Isometric", "Front", "Side", "Back", "Top"];
    internal override IReadOnlyList<UIElement> Commands => [_export];
    internal override bool ShowsGrid => false;
    internal override bool Loops => false;
    internal override bool StartsWithCards => true;
    internal override IReadOnlyList<WorkspacePage> Pages => [.. _pages.Select(page => new WorkspacePage(page.Key, "Workspace.Artwork." + page.Key, page.Value))];
    internal override string StageStatus(WorkspaceActor actor) => $"Original artwork: {actor.Words[1]} · Drag to orbit · Scroll to zoom";
    internal override void CheckedChanged(int count) => _export.IsEnabled = count > 0;

    internal override async Task LoadAsync()
    {
        await base.LoadAsync();
        var source = (await WorkspaceTool.ReadAsync(Site, "amt-actors", "actors.json")).GetProperty("sources").GetProperty("boy-genius");
        var artwork = source.GetProperty("art");
        _sheet = await Task.Run(() => WorkspaceActors.Decode(Sheet));
        Rows =
        [
            .. source.GetProperty("actors").EnumerateArray().Select(row =>
            {
                int index = row.GetProperty("art").GetInt32();
                string path = Text(artwork[index], "path"), code = Text(row, "classCode");
                return new WorkspaceActor
                {
                    Reference = Text(row, "id"), DisplayName = Text(row, "engineClass"), Kind = "artwork", Data = artwork[index], Art = Cell(index, TilesInRow, Tile, Tile),
                    Captions = (code.Length > 0 ? code : Path.GetFileName(path), path), Origin = code.Length > 0 ? $"{code} · {path}" : path,
                    Words = [code, path], Type = Path.GetExtension(path).TrimStart('.').ToUpperInvariant()
                };
            })
        ];
    }

    internal override void Show(WorkspaceActor actor)
    {
        var artwork = actor.Data;
        string path = actor.Words[1];
        var details = new List<UIElement>
        {
            PanelSection.Untitled(PanelRow.Facts(("Engine class", actor.DisplayName), ("Class code", actor.Words[0].Length > 0 ? actor.Words[0] : "None"), ("Artwork", path),
                ("Type", actor.Type == "GRN" ? "Granny model" : "ASE model"), ("Size", string.Create(CultureInfo.CurrentCulture, $"{artwork.GetProperty("size").GetInt64():N0} bytes"))))
        };
        var link = WorkspaceTool.Link($"Open {Path.GetFileName(path)} in Assets");
        WorkspaceActor[] others = [.. Rows.Where(row => row.DisplayName == actor.DisplayName && row != actor)];
        details.Add(others.Length == 0 ? PanelSection.Untitled(link) : new PanelSection("Other artwork", Artwork(others), link));
        Fill(_pages["Details"], [.. details]);
        Fill(_pages["Render"],
            new PanelSection("Camera", PanelRow.Entry("Navigation", WorkspaceTool.Choice("Orbit", "Fly")), PanelRow.Entry("Projection", WorkspaceTool.Choice("Perspective", "Orthographic"))),
            new PanelSection("Rendering", PanelRow.Entry("Lighting", WorkspaceTool.Choice("Studio", "Soft")), PanelRow.Entry("Background", WorkspaceTool.Choice("Studio", "Light", "Transparent")),
                WorkspaceTool.Check("Floor grid"), WorkspaceTool.Check("Wireframe")),
            new PanelSection("Render PNG", Command("Save render", main: true)));
        Fill(_pages["Model"], Model(actor, [new("Mesh"), new("Triangles", 72, AlignsRight: true)]));
    }

    private Grid Artwork(WorkspaceActor[] others)
    {
        const int columns = 4;
        var page = new Grid { ColumnSpacing = WorkspaceMetrics.Gap, RowSpacing = WorkspaceMetrics.Gap, HorizontalAlignment = HorizontalAlignment.Left };
        for (int i = 0; i < columns; i++) page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(65) });
        for (int i = 0; i < others.Length; i++)
        {
            string name = Path.GetFileNameWithoutExtension(others[i].Words[1]);
            var button = new Button
            {
                Padding = new Thickness(4), Width = 65, Content = new StackPanel
                {
                    Spacing = 4, Children =
                    {
                        new Border
                        {
                            Width = 44, Height = 44, CornerRadius = new CornerRadius(4), Child = new Image { Source = WorkspaceActors.Bitmap(Cut(_sheet!, others[i].Art!.Value)) }
                        }.Paint(Border.BackgroundProperty, "ExploreSceneBrush"),
                        new TextBlock { Text = name, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis }
                    }
                }
            };
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, others[i].Words[1]);
            if (i % columns == 0) page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(button, i % columns);
            Grid.SetRow(button, i / columns);
            page.Children.Add(button);
        }
        return page;
    }
}
