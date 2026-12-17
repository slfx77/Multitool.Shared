// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The chapter indexes of a SpongeBob game: each lists its scenes in order and where it starts.</summary>
internal sealed class WorkspaceAweChapters
{
    private const double Below = 42, PanelWidth = 255;
    private readonly ListFlyout _flyout;

    internal WorkspaceAweChapters(LocalizationController localization, JsonElement chapters, string scene)
    {
        JsonElement[] indexes = [.. chapters.EnumerateArray()];
        var list = new EntryList(localization, [.. indexes.Select(static chapter => new WorkspaceEntryKind(Text(chapter, "id"), Text(chapter, "path"), "Workspace.SearchScenes", "Workspace.SceneCount"))],
            "AweChapters") { HasSearch = false };
        WorkspaceEntry[] entries = [.. indexes.SelectMany(static chapter => chapter.GetProperty("rows").EnumerateArray().Select(row => Entry(Text(chapter, "id"), row)))];
        list.SetEntries(entries);
        list.Selected = entries.FirstOrDefault(entry => entry.Id.EndsWith("/" + scene, StringComparison.Ordinal));
        _flyout = new ListFlyout(localization, catalog => catalog.GetString("Workspace.ChapterIndexes"), list, "AweChapters",
            new PanelSection("Export", true, true, WorkspaceTool.Line(WorkspaceTool.Command("Export chapter"), WorkspaceTool.Command("Export all scenes and chapters"))));
        Command = WorkspaceTool.Command("Chapter indexes");
        Command.Click += (_, _) => _flyout.ShowAt(Command);
    }

    /// <summary>The command in the map's head.</summary>
    internal Button Command { get; }

    /// <summary>The page with the list over it, where the flyout opens.</summary>
    internal Grid Over(MapWorkspace page)
    {
        _flyout.FitHeight(861);
        var frame = new Border
        {
            Child = _flyout.Content, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, Below, PanelWidth + WorkspaceMetrics.Inset, 0)
        }.Paint(Border.BorderBrushProperty, "CardBorderBrush").Paint(Border.BackgroundProperty, "SolidBackgroundFillColorTertiaryBrush");
        return new Grid { Children = { page, frame } };
    }

    // The position is part of the index; figure spaces keep the paths in line.
    private static WorkspaceEntry Entry(string chapter, JsonElement row)
    {
        string at = row.GetProperty("index").GetInt32().ToString(CultureInfo.InvariantCulture).PadLeft(2, '\u2007');
        string scene = Text(row, "world");
        return new WorkspaceEntry($"{chapter}/{at}/{scene}", $"{at}  {Text(row, "path")}", Kind: chapter)
        {
            Amount = scene.Length == 0 ? Text(row, "state") : row.GetProperty("start").GetBoolean() ? "Start" : null
        };
    }

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString() ?? string.Empty;
}
