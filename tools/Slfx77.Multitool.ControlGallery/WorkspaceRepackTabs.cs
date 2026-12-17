// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Game Repacker's two further tabs: the menu files it writes and the INI values it changes.</summary>
internal static class WorkspaceRepackTabs
{
    private static readonly (string Key, string Before, string After)[] Changes =
    [
        ("bUseMyGamesDirectory", "0", "1"), ("sIntroMovie", "Fallout INTRO Vsk.bik", "FNV_FE_Intro.bik"),
        ("SArchiveList", "Fallout - Textures.bsa,Fallout - Meshes.bsa, Fallout - Voices1.bsa, Fallout - Sound.bsa, Fallout - Misc.bsa",
            "Fallout - Meshes.bsa, Fallout - Misc.bsa, Fallout - Sound.bsa, Fallout - Textures.bsa, Fallout - Voices1.bsa, Fallout - Voices2.bsa, Fallout - Voices3.bsa, Fallout - Voices4.bsa")
    ];

    internal static async Task<UIElement> MenusAsync(WorkspaceTool tool, string site, LocalizationController localization, JsonElement index, JsonElement build)
    {
        var fallbacks = index.GetProperty("overrides").EnumerateArray().Select(path => path.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sizes = build.GetProperty("menus").EnumerateArray()
            .ToDictionary(menu => menu.GetProperty("path").GetString()!, menu => (long?)menu.GetProperty("length").GetInt64(), StringComparer.OrdinalIgnoreCase);
        foreach (var path in index.GetProperty("absent").EnumerateArray()) sizes.TryAdd(path.GetString()!, null);
        ToolRow[] rows =
        [
            .. sizes.OrderBy(menu => menu.Key, StringComparer.OrdinalIgnoreCase).Select(menu => new ToolRow("Data/" + menu.Key, "Data/" + menu.Key, Source(menu.Key, menu.Value), menu.Value))
        ];
        var table = await WorkspaceToolTable.CreateAsync(site, localization,
            [new("PC path"), new("Source", 150, TableColumnKind.Status), new("Size", 84, TableColumnKind.Bytes)], rows);
        tool.Others.Add(table);

        string[] kinds = [.. rows.Select(Kind).Distinct().OrderByDescending(kind => kind.StartsWith("Xbox", StringComparison.Ordinal)).ThenBy(kind => kind.Length)];
        var search = new TextBox { PlaceholderText = "Find a menu", MinWidth = 0 };
        var choice = WorkspaceTool.Choice([$"All menu files ({rows.Length})", .. kinds.Select(kind => $"{kind} ({rows.Count(row => Kind(row) == kind)})")]).Named("Type");
        choice.Width = 170;
        var save = WorkspaceTool.Command("Save…");
        save.IsEnabled = false;
        var bar = new ToolBar();
        bar.Add(search, stretches: true);
        bar.Add(choice);
        bar.Add(save);
        var shown = table.Binding.Projection;
        search.TextChanged += (_, _) =>
        {
            shown.SetSearch(search.Text);
            Count();
        };
        choice.SelectionChanged += (_, _) =>
        {
            string? kind = choice.SelectedIndex > 0 ? kinds[choice.SelectedIndex - 1] : null;
            shown.SetPredicate(row => kind is null || Kind(row) == kind);
            Count();
        };
        table.Binding.SelectionChanged += (_, row) => save.IsEnabled = row?.Cells[2] is not null;
        save.Click += (_, _) => tool.Page.Status.Text = $"{table.Binding.SelectedItem?.Id} saved";
        Count();
        return Stack(bar, table.View);

        void Count() => bar.Count.Text = $"{shown.Count:N0} of {rows.Length:N0} menu files";

        TableStatus Source(string path, long? size) => size is null ? new TableStatus("Missing", TableStatusSeverity.Warning)
            : fallbacks.Contains(path) ? new TableStatus("Xbox fallback", TableStatusSeverity.Warning) : new TableStatus("Xbox", TableStatusSeverity.None);

        static string Kind(ToolRow row) => ((TableStatus)row.Cells[1]!).Text;
    }

    internal static UIElement Settings(WorkspaceTool tool)
    {
        var bar = new ToolBar();
        var save = WorkspaceTool.Command("Save…");
        save.Click += (_, _) => tool.Page.Status.Text = "Fallout_default.ini saved";
        var name = WorkspacePane.Title("Fallout_default.ini");
        name.Margin = default;
        bar.Add(name, stretches: true);
        bar.Add(save);
        var changes = new StackPanel();
        foreach (var (key, before, after) in Changes)
            changes.Children.Add(new PanelSection(key, new StackPanel { Children = { Value("Original", before, "TextFillColorPrimaryBrush"), Value("Updated", after, "ExploreAccentBrush") } }));
        return Stack(bar, new ScrollViewer { Content = changes });

        static ExplorePropertyRow Value(string label, string value, string brush)
        {
            var text = WorkspaceTool.Text(value);
            (text.FontFamily, text.FontSize, text.LineHeight) = (new FontFamily("Cascadia Mono, Consolas"), 13, 20);
            text.Paint(TextBlock.ForegroundProperty, brush);
            return new ExplorePropertyRow(label, text) { LabelWidth = 112 };
        }
    }

    private static Grid Stack(FrameworkElement bar, FrameworkElement content)
    {
        Grid.SetRow(content, 1);
        return new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() }, Children = { bar, content } };
    }
}
