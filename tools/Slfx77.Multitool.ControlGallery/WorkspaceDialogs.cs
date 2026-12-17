// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Dialogs;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The windows inside the application: keyboard shortcuts and the load order.</summary>
internal static class WorkspaceDialogs
{
    private sealed record Plugin(string File, string[] Masters);
    private sealed record Overlap(string Owner, string[] Files, int Count, string Local, string Type);

    /// <summary>Creates the window the address names, or null for other addresses.</summary>
    internal static async Task<DialogFrame?> CreateAsync(string site, LocalizationController localization, WorkspaceApp app, string route) => route.Split('/') switch
    {
        ["#window", var key, "shortcuts"] => await ShortcutsAsync(site, localization, app, key),
        ["#window", "nv", "order", ..] => await LoadOrderAsync(site, localization, app, route.EndsWith("/filled", StringComparison.Ordinal)),
        _ => await WorkspaceWindows.CreateAsync(site, localization, route)
    };

    private static async Task<JsonElement> ReadAsync(string site, string file)
    {
        await using var stream = File.OpenRead(Path.Combine(site, "models", file));
        using var document = await JsonDocument.ParseAsync(stream);
        return document.RootElement.Clone();
    }

    private static async Task<DialogFrame> ShortcutsAsync(string site, LocalizationController localization, WorkspaceApp app, string key)
    {
        var lists = await ReadAsync(site, "keyboard-shortcuts.json");
        string list = key switch { "nv" => "bethesda", "jimmy" => "awe", "ot" => "oregon", _ => "neversoft" };
        return KeyboardShortcutDialog.Create(localization, app.Title,
            [.. lists.GetProperty(list).EnumerateArray().Select(row => new ShortcutEntry(row[0].GetString()!, row[1].GetString()!, row[2].GetString()!))]);
    }

    private static async Task<DialogFrame> LoadOrderAsync(string site, LocalizationController localization, WorkspaceApp app, bool filled)
    {
        var data = await ReadAsync(site, "bethesda-files/load-order.json");
        Plugin[] plugins = [.. data.GetProperty("plugins").EnumerateArray().Select(row => new Plugin(row.GetProperty("file").GetString()!, Names(row.GetProperty("masters"))))];
        Overlap[] overlaps = [.. data.GetProperty("overlaps").EnumerateArray().Select(row => Shared(row))];
        var frame = new DialogFrame(888, 678) { Caption = app.Game, Title = "Load order" };

        var primary = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = plugins.Select(plugin => plugin.File).ToArray(), SelectedIndex = 0 };
        var found = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        var add = WorkspaceTool.Command("Add selected");
        var files = new OrderedList(localization, _ => "Supplementary files", _ => "No supplementary files", "LoadOrder.Files");
        var count = WorkspacePane.Title("");
        var resolved = WorkspacePane.Title("Resolved order");
        (count.Margin, resolved.Margin) = (default, default);
        var left = new Grid { Padding = new Thickness(22, 17, 22, 17), RowSpacing = 10 };
        (FrameworkElement Part, bool Fills)[] parts =
        [
            (Field("Primary plugin", primary), false), (Field("Discovered supplementary plugins", Pair(found, add)), false),
            (Pair(count, WorkspaceTool.Command("Add files…")), false), (files, true),
            (Field("Subtitles CSV · Optional", Pair(new TextBox { PlaceholderText = "Path to transcriber CSV export", MinWidth = 0 }, WorkspaceTool.Command("Browse…"))), false)
        ];
        foreach (var (part, fills) in parts)
        {
            Grid.SetRow(part, left.RowDefinitions.Count);
            left.RowDefinitions.Add(new RowDefinition { Height = fills ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            left.Children.Add(part);
        }

        var slots = new StackPanel();
        var overlap = new TextBlock { Style = Resource<Style>("BodyStrongTextBlockStyle"), Margin = new Thickness(0, 10, 0, 0) };
        var examples = new StackPanel();
        var review = WorkspaceTool.Command("Review overlaps");
        review.HorizontalAlignment = HorizontalAlignment.Left;
        var hint = new TextBlock { Text = "Add another plugin to compare shared records.", Style = Resource<Style>("CaptionTextBlockStyle"), TextWrapping = TextWrapping.Wrap }.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var right = new Border
        {
            Child = new ScrollViewer
            {
                Content = new StackPanel { Spacing = 8, Padding = new Thickness(22, 17, 22, 17), Children = { resolved, slots, overlap, review, hint, examples } }
            },
            BorderThickness = new Thickness(1, 0, 0, 0)
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        Grid.SetColumn(right, 1);
        frame.Body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.16, GridUnitType.Star) });
        frame.Body.ColumnDefinitions.Add(new ColumnDefinition());
        frame.Body.Children.Add(left);
        frame.Body.Children.Add(right);
        frame.AddCommand("Apply", primary: true).Click += (_, _) => frame.Close();
        frame.AddCommand("Cancel").Click += (_, _) => frame.Close();

        add.Click += (_, _) =>
        {
            files.SetNames([.. files.Names, (string)found.SelectedItem]);
            Refresh();
        };
        found.SelectionChanged += (_, _) => add.IsEnabled = found.SelectedIndex > 0;
        primary.SelectionChanged += (_, _) =>
        {
            files.SetNames(files.Names.Where(name => name != (string)primary.SelectedItem));
            Refresh();
        };
        files.Changed += (_, _) => Refresh();
        files.SetNames(filled ? ["DeadMoney.esm", "HonestHearts.esm", "OldWorldBlues.esm"] : []);
        Refresh();
        return frame;

        void Refresh()
        {
            string first = (string)primary.SelectedItem;
            string[] rest = [.. plugins.Select(plugin => plugin.File).Where(name => name != first && !files.Names.Contains(name))];
            found.ItemsSource = (string[])[rest.Length > 0 ? "Choose a plugin" : "All plugins added", .. rest];
            found.SelectedIndex = 0;
            count.Text = $"Supplementary files · {files.Names.Count}";
            string[] order = [first, .. files.Names];
            string[] missing = [.. order.SelectMany(name => plugins.First(plugin => plugin.File == name).Masters).Distinct().Where(master => !order.Contains(master))];
            slots.Children.Clear();
            for (int i = 0; i < order.Length; i++) slots.Children.Add(Slot(i, order[i], i == 0 ? "Primary" : null));
            for (int i = 0; i < missing.Length; i++) slots.Children.Add(Slot(order.Length + i, missing[i], "Missing"));
            Overlap[] shown = [.. overlaps.Where(group => group.Files.Count(order.Contains) > 1)];
            int shared = shown.Sum(group => group.Count);
            string[] all = [.. order, .. missing];
            examples.Children.Clear();
            foreach (var group in shown)
            {
                bool isBuiltIn = int.Parse(group.Local, NumberStyles.HexNumber, CultureInfo.InvariantCulture) < 0x800;
                string id = (isBuiltIn ? 0 : Array.IndexOf(all, group.Owner)).ToString("X2", CultureInfo.InvariantCulture) + group.Local;
                examples.Children.Add(Example(id, group.Type, [.. order.Where(group.Files.Contains)]));
            }
            review.Visibility = shared > 0 ? Visibility.Visible : Visibility.Collapsed;
            overlap.Text = string.Create(CultureInfo.CurrentCulture, $"{shared:N0} overlapping Form IDs");
            hint.Visibility = shared == 0 ? Visibility.Visible : Visibility.Collapsed;
            frame.Status.Text = string.Create(CultureInfo.CurrentCulture, $"{order.Length} {(order.Length == 1 ? "plugin" : "plugins")} · {shared:N0} overlaps");
        }

        static Overlap Shared(JsonElement row)
        {
            var example = row.GetProperty("examples")[0];
            return new Overlap(row.GetProperty("owner").GetString()!, Names(row.GetProperty("files")), row.GetProperty("count").GetInt32(),
                example.GetProperty("local").GetString()!, example.GetProperty("type").GetString()!);
        }

        static string[] Names(JsonElement names) => [.. names.EnumerateArray().Select(name => name.GetString()!)];
    }

    private static Border Slot(int index, string name, string? tag)
    {
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(25) }, new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, ColumnSpacing = 9 };
        row.Children.Add(new TextBlock { Text = index.ToString("X2", CultureInfo.InvariantCulture), FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center }.Paint(TextBlock.ForegroundProperty, "ExploreAccentBrush"));
        var text = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        if (tag is not null)
        {
            string color = tag == "Missing" ? "ExploreMarkBrush" : "ExploreAccentBrush";
            var mark = new Border
            {
                Child = new TextBlock { Text = tag, FontSize = 11 }.Paint(TextBlock.ForegroundProperty, color), Padding = new Thickness(6, 1, 6, 1), CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center
            };
            var line = ThemeBrush.Create(mark, color);
            line.Opacity = 0.45;
            mark.BorderBrush = line;
            Grid.SetColumn(mark, 2);
            row.Children.Add(mark);
        }
        return new Border { Child = row, Padding = new Thickness(0, 8, 0, 8), BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }

    /// <summary>One shared record: its Form ID, type and last writer, with every writer in order below when opened.</summary>
    private static StackPanel Example(string id, string type, string[] writers)
    {
        var chevron = new FontIcon { Glyph = "", FontSize = 10 };
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(10) }, new ColumnDefinition { Width = new GridLength(74) }, new ColumnDefinition { Width = new GridLength(40) }, new ColumnDefinition() }, ColumnSpacing = 6 };
        FrameworkElement[] cells =
        [
            chevron, new TextBlock { Text = id, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13 }, new TextBlock { Text = type, FontSize = 13 },
            new TextBlock { Text = writers[^1], FontSize = 13, TextAlignment = TextAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis }
        ];
        for (int i = 0; i < cells.Length; i++)
        {
            Grid.SetColumn(cells[i], i);
            row.Children.Add(cells[i]);
        }
        var order = new TextBlock
        {
            Text = string.Join(" → ", writers), Style = Resource<Style>("CaptionTextBlockStyle"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 0, 8), Visibility = Visibility.Collapsed
        }.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var head = new Button
        {
            Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0, 8, 0, 8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(0)
        };
        head.Click += (_, _) =>
        {
            order.Visibility = order.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            chevron.Glyph = order.Visibility == Visibility.Visible ? "" : "";
        };
        return new StackPanel { Children = { new Border { Height = 1 }.Paint(Border.BackgroundProperty, "ExploreDividerBrush"), head, order } };
    }

    private static StackPanel Field(string label, FrameworkElement control)
    {
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control, label);
        return new StackPanel { Spacing = 5, Children = { new TextBlock { Text = label, FontSize = 13 }, control } };
    }

    private static Grid Pair(FrameworkElement main, FrameworkElement command)
    {
        Grid.SetColumn(command, 1);
        main.VerticalAlignment = VerticalAlignment.Center;
        return new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, ColumnSpacing = 8, Children = { main, command } };
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
