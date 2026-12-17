// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Oregon Trail's Layouts page: the Guide Book's pages as the game draws them.</summary>
internal sealed class WorkspaceOregonLayouts : IAsyncDisposable
{
    private const int FirstPage = 0x5654;
    private readonly Image _picture = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _details = new();
    private readonly StackPanel _buttons = new();
    private IReadOnlyList<(string Title, JsonElement Row)> _book = [];
    private List<WorkspaceEntry> _entries = [];
    private JsonElement _info;
    private DecodedImage? _sheet;
    private DocumentWorkspace? _view;
    private PanelSection? _text;
    private PanelSection? _art;

    /// <summary>Reads the concept's book and opens its first page.</summary>
    internal static async Task<(WorkspaceOregonLayouts Owner, DocumentWorkspace View)> CreateAsync(string site, LocalizationController localization)
    {
        var owner = new WorkspaceOregonLayouts
        {
            _info = await WorkspaceTool.ReadAsync(site, "otv-tools", "guidebook.json"), _book = await WorkspaceOregonRecords.ReadBookAsync(site),
            _sheet = await Task.Run(() => WorkspaceActors.Decode(Path.Combine(site, "otv-tools", "guidebook.webp")))
        };
        owner._entries = [.. owner._book.Select(static (page, index) => new WorkspaceEntry((FirstPage + index).ToString("X4", CultureInfo.InvariantCulture),
            $"{index + 1}. {page.Title}", string.Join(' ', Body(page.Row).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), "pages"))];
        var view = new DocumentWorkspace(localization, new DocumentWorkspaceParts
        {
            ListTitleKey = "Workspace.GuideBook", Kinds = [new WorkspaceEntryKind("pages", "Workspace.GuideBook", "Workspace.FindPage", "Workspace.CountPages")],
            StageCommands =
            [
                WorkspaceTool.Choice("Zoom to fit", "Fit width", "100%", "200%", "400%").Named("Zoom"), WorkspaceTool.Choice("RGBA", "RGB", "Red", "Green", "Blue", "Alpha").Named("Channels"),
                WorkspaceTool.Check("Filtering"), WorkspaceTool.Command("Export PNG")
            ],
            Stage = new Border { Child = owner._picture, Style = (Style)Application.Current.Resources["WorkspaceStageStyle"] }, Details = owner._details
        });
        owner._view = view;
        view.List.SelectionChanged += (_, _) => owner.Open(owner._entries.IndexOf(view.List.Selected!));
        view.PageRequested += (_, step) => owner.Open(owner._entries.IndexOf(view.List.Selected!) + step);
        view.List.SetEntries(owner._entries);
        owner.Open(0);
        return (owner, view);
    }

    public ValueTask DisposeAsync()
    {
        _view?.Dispose();
        return ValueTask.CompletedTask;
    }

    private static string Body(JsonElement row) => row.GetProperty("text")[1].GetString()!.Split('\0')[0];

    private void Open(int index)
    {
        if (index < 0 || index >= _book.Count) return;
        var (title, row) = _book[index];
        var view = _view!;
        if (view.List.Selected != _entries[index]) view.List.Selected = _entries[index];
        view.ShowName(title);
        view.SetPage(index + 1, _book.Count);
        int width = _info.GetProperty("width").GetInt32(), height = _info.GetProperty("height").GetInt32(), columns = _info.GetProperty("columns").GetInt32();
        _picture.Source = Cut(index % columns * width, index / columns * height, width, height);
        view.Status = $"{width} × {height} · 100%";

        bool text = _text?.IsOpen == true, art = _art?.IsOpen != false;
        var state = WorkspaceTool.Choice("Released", "Pressed");
        state.SelectionChanged += (_, _) => ShowButtons(state.SelectedIndex == 1);
        _art?.Items.Clear();
        _text = new PanelSection("Page text", folds: true, open: text, WorkspaceTool.Text(Body(row)));
        _art = new PanelSection("Button artwork", folds: true, open: art, state, _buttons);
        ShowButtons(pressed: false);
        _details.Children.Clear();
        _details.Children.Add(PanelSection.Untitled(WorkspaceTool.Row(WorkspaceTool.Command("Open record"), WorkspaceTool.Command("Open trail map")),
            PanelRow.Facts(("Page", $"{index + 1}"), ("Body resource", $"RCDATA 0x{FirstPage + index:X4}"), ("Title string", $"{2000 + index}"), ("Module", "OREGON32.DLL"),
                ("Dialog", "RT_DIALOG 250"), ("Button artwork", "Oregon32.exe"), ("Language", $"0x{row.GetProperty("lang").GetInt32():X4}"))));
        _details.Children.Add(_text);
        _details.Children.Add(_art);
    }

    // The game's own button pictures: the picture, the button's name and its resource.
    private void ShowButtons(bool pressed)
    {
        _buttons.Children.Clear();
        foreach (var button in _info.GetProperty("buttons").EnumerateArray().Where(button => button.GetProperty("pressed").GetBoolean() == pressed))
        {
            var at = button.GetProperty("at");
            var line = new Grid
            {
                ColumnSpacing = 8,
                ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(76) }, new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }
            };
            FrameworkElement[] cells =
            [
                new Image
                {
                    Source = Cut(at[0].GetInt32(), at[1].GetInt32(), button.GetProperty("width").GetInt32(), button.GetProperty("height").GetInt32()),
                    Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left
                },
                WorkspaceTool.Text(button.GetProperty("name").GetString()!), PanelRow.Note($"0x{button.GetProperty("id").GetInt32():X4}")
            ];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(cells[i], i);
                line.Children.Add(cells[i]);
            }
            _buttons.Children.Add(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 3, 0, 3), Child = line }
                .Paint(Border.BorderBrushProperty, "ExploreDividerBrush"));
        }
    }

    private ImageSource Cut(int x, int y, int width, int height) => WorkspaceActors.Bitmap(WorkspaceActorSource.Cut(_sheet!, new Rect(x, y, width, height)));
}
