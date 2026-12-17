// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record MenuDefinition(string Script, string File, string Name, MenuDeclaration[] Headers, MenuDeclaration[] Items);
    private sealed record MenuDeclaration(string Command, int Line, int End, string[] Conditions, string? Caption,
        string? Id, string? Choose, string? Back, string? Callback, string? Pos, string? Size, string? ChooseArgs, string? BackArgs,
        int? Offset)
    {
        public string Label => Caption ?? Id ?? Command;
    }

    private static readonly (string Name, string Code)[] MenuModes =
    [
        ("Single session", "is_singlesession"), ("Career", "is_career"), ("Classic", "is_classic"),
        ("Create goals", "is_creategoals"), ("Goal attack", "is_goal_attack"), ("Lobby", "is_lobby")
    ];

    // These are projections of the PC declarations, not an interpreter for the game's scripts.
    private readonly record struct MenuConditions(string Platform, string Mode, bool Network, bool SplitScreen, bool Demo)
    {
        public bool? Test(string condition)
        {
            var parts = condition.ToLowerInvariant().Split(" / ", StringSplitOptions.None);
            if (parts.Length > 2 || (parts.Length == 2 && parts[1] != "else")
                || !parts[0].StartsWith("if ", StringComparison.Ordinal)) return null;
            var expr = parts[0][3..];
            var negative = expr.StartsWith("not ", StringComparison.Ordinal);
            if (negative) expr = expr[4..];
            const string modePrefix = "gamemodeequals ";
            bool? result = expr switch
            {
                "onxbox" or "isxbox" => Platform == "Xbox",
                "isps2" => Platform == "PS2",
                "isngc" => Platform == "GameCube",
                "innetgame" => Network,
                "insplitscreengame" => SplitScreen,
                "inmultiplayergame" => Network || SplitScreen,
                "(demo_build)" => Demo,
                _ when expr.StartsWith(modePrefix, StringComparison.Ordinal) => expr[modePrefix.Length..] == Mode,
                _ => null
            };
            return result ^ negative ^ (parts.Length == 2);
        }

        public bool? Matches(MenuDeclaration row)
        {
            bool? visible = true;
            foreach (var condition in row.Conditions)
                visible &= Test(condition); // A false branch excludes the row even if other tests are unknown.
            return visible;
        }
    }

    private BrowserWorkspace MenuLayoutsSample(out Action<string?> open)
    {
        var catalog = Read<MenuDefinition[]>("Thug2Layouts");
        var scope = Array.Empty<MenuDefinition>();
        var view = Workspace("Thug2Layouts", "Menus", "Declaration", browserShare: .22, inspectorShare: .32);
        var filter = new TextBox { PlaceholderText = "Find in menus" };
        AutomationProperties.SetAutomationId(filter, "Layouts.Thug2.Filter");
        AutomationProperties.SetName(filter, filter.PlaceholderText);
        var menus = new ListView();
        AutomationProperties.SetAutomationId(menus, "Layouts.Thug2.Menu");
        AutomationProperties.SetName(menus, "Menus");
        var count = Label("", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(count, "Layouts.Thug2.Count");
        view.BrowserContent = JobLayout(filter, menus, count);
        var items = new ListView { DisplayMemberPath = nameof(MenuDeclaration.Label) };
        AutomationProperties.SetAutomationId(items, "Layouts.Thug2.Items");
        AutomationProperties.SetName(items, "Authored items");
        var heading = Label("Menu", "ExploreSectionHeadingStyle");
        var mode = Options("Layouts.Thug2.View", "Menu view", ["Preview", "Authored list"]);
        var platform = Options("Layouts.Thug2.Platform", "Show as", ["PC", "PS2", "Xbox", "GameCube"]);
        platform.Header = "Show as";
        var game = Options("Layouts.Thug2.Mode", "Game mode", MenuModes.Select(m => m.Name).ToArray());
        game.Header = "Game mode";
        static CheckBox Flag(string key, string name)
        {
            var flag = new CheckBox { Content = name, MinWidth = 0 };
            AutomationProperties.SetAutomationId(flag, "Layouts.Thug2." + key);
            return flag;
        }
        var net = Flag("Net", "Net game");
        var split = Flag("Split", "Split screen");
        var demo = Flag("Demo", "Demo build");
        var hidden = Flag("Hidden", "Show hidden items");
        var outlines = Flag("Outlines", "Item outlines");
        MenuConditions Conditions() => new(platform.SelectedItem as string ?? "PC", MenuModes[Math.Max(0, game.SelectedIndex)].Code,
            net.IsChecked == true, split.IsChecked == true, demo.IsChecked == true);
        var controls = new Expander
        {
            Header = "Preview conditions", IsExpanded = true, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = Column(ToolBar(platform, game), ToolBar(net, split, demo), ToolBar(hidden, outlines))
        };
        var details = new StackPanel { Spacing = 6 };
        var roundItems = new StackPanel { Spacing = 6, MaxWidth = 360, VerticalAlignment = VerticalAlignment.Top };
        var canvas = new Border
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 42, 50)),
            Padding = new Thickness(16),
            Child = roundItems
        };
        var why = new StackPanel { Spacing = 6 };
        var explanation = new Expander { Header = "Why these items show", Content = why, HorizontalAlignment = HorizontalAlignment.Stretch };
        var drawing = Scroll(Column(controls, canvas, explanation));
        var stage = new Grid();
        stage.Children.Add(items);
        stage.Children.Add(drawing);
        var header = Command("Menu header", () => items.SelectedIndex = -1);
        AutomationProperties.SetAutomationId(header, "Layouts.Thug2.Header");
        var status = Label("", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(status, "Layouts.Thug2.Status");
        view.PreviewHeader = heading;
        view.PreviewContent = JobLayout(ToolBar(mode, header), stage, status);
        view.InspectorContent = Scroll(details);
        MenuDefinition? current = null;

        void InspectCall()
        {
            details.Children.Clear();
            foreach (var button in roundItems.Children.OfType<ToggleButton>())
                button.IsChecked = ReferenceEquals(button.Tag, items.SelectedItem);
            var menu = (menus.SelectedItem as ListViewItem)?.Tag as MenuDefinition;
            if (menu is null)
            {
                view.InspectorHeader = Label("Declaration", "ExploreSectionHeadingStyle");
                return;
            }
            var item = items.SelectedItem as MenuDeclaration;
            var title = Label(item?.Label ?? menu.Name, "ExploreSectionHeadingStyle");
            AutomationProperties.SetAutomationId(title, "Layouts.Thug2.Selection");
            view.InspectorHeader = title;
            void Add(string label, string? value)
            {
                if (!string.IsNullOrEmpty(value))
                    details.Children.Add(ExplorePropertyRow.Text(label, value));
            }
            void Target(string label, string? value)
            {
                var matches = scope.Where(m => string.Equals(m.Script, value, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length == 1) details.Children.Add(Command(label + " · " + value, () =>
                {
                    if (filter.Text.Length != 0)
                    {
                        filter.Text = string.Empty;
                        // Resolve the target immediately even if TextChanged arrives later.
                        Filter();
                    }
                    var target = menus.Items.OfType<ListViewItem>().FirstOrDefault(entry => ReferenceEquals(entry.Tag, matches[0]));
                    if (target is null) return;
                    menus.SelectedItem = target;
                    menus.ScrollIntoView(target);
                    items.SelectedIndex = -1;
                }));
                else Add(label, value);
            }
            Add("File", $"scripts/game/menu/{menu.File}.qb");
            Add("Builder", menu.Script);
            var conditions = Conditions();
            var bytes = Command("View bytes", () => OpenScriptFile(menu.File, true));
            var scripts = Command("Open in Script Decompiler", () => OpenScriptFile(menu.File, false));
            AutomationProperties.SetAutomationId(bytes, "Layouts.Thug2.Bytes");
            AutomationProperties.SetAutomationId(scripts, "Layouts.Thug2.Script");
            details.Children.Add(ToolBar(bytes, scripts));
            if (item is not null)
            {
                var shown = menu.Items.Where(row => conditions.Matches(row) == true).ToArray();
                var index = Array.IndexOf(shown, item);
                Add("In preview", index >= 0 ? $"Item {index + 1} of {shown.Length}"
                    : conditions.Matches(item) == false ? "Condition false" : "Runtime state unknown");
                foreach (var head in menu.Headers.Where(row => conditions.Matches(row) == true))
                {
                    Target("Menu back", head.Back);
                    Target("Back callback", head.Callback);
                }
            }
            foreach (var row in item is null ? menu.Headers : new[] { item })
            {
                Add("Command", row.Command);
                Add("Caption", row.Caption);
                Add("Item ID", row.Id);
                Add("Position", row.Pos);
                Add("Size", row.Size);
                Target("Choose script", row.Choose);
                Add("Choose parameters", row.ChooseArgs);
                Target("Back script", row.Back);
                Add("Back parameters", row.BackArgs);
                Target("Callback", row.Callback);
                if (row.Offset is int offset) Add("QB byte offset", $"0x{offset:X}");
                if (row.Conditions.Length == 0) Add("Conditions", "Unconditional");
                foreach (var condition in row.Conditions)
                    Add(conditions.Test(condition) switch { true => "True", false => "False", null => "Unknown" }, condition);
                Add("Decompiled lines", row.Line == row.End ? $"{row.Line}" : $"{row.Line}–{row.End}");
                if (_artwork is null) continue;
                var path = Path.Combine(_artwork, "demo", "models", "neversoft-scripts", menu.File, menu.File + ".q");
                if (File.Exists(path))
                {
                    var snippet = string.Join(Environment.NewLine, File.ReadLines(path).Skip(row.Line - 1).Take(row.End - row.Line + 1));
                    var text = Label(snippet);
                    text.IsTextSelectionEnabled = true;
                    details.Children.Add(new Expander { Header = "Decompiled source", Content = text });
                }
            }
        }

        void ShowMenu()
        {
            var menu = (menus.SelectedItem as ListViewItem)?.Tag as MenuDefinition;
            var all = menu?.Items ?? [];
            if (!ReferenceEquals(current, menu))
            {
                current = menu;
                items.ItemsSource = all;
                items.SelectedItem = all.FirstOrDefault(row => row.Id == "menu_sound_options");
                drawing.ChangeView(null, 0, null, true);
            }
            var preview = mode.SelectedIndex == 0;
            heading.Text = menu?.Name ?? "Menu";
            roundItems.Children.Clear();
            why.Children.Clear();
            items.Visibility = preview ? Visibility.Collapsed : Visibility.Visible;
            drawing.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
            header.IsEnabled = menu is not null;
            controls.Visibility = menu is null ? Visibility.Collapsed : Visibility.Visible;
            if (menu is null)
            {
                status.Text = scope.Length == 0 ? "Open a THUG2 menu file or folder." : "No matching menus.";
                roundItems.Children.Add(Label(status.Text));
                explanation.Visibility = Visibility.Collapsed;
            }
            else if (preview)
            {
                var conditions = Conditions();
                var title = menu.Headers.FirstOrDefault(row => conditions.Matches(row) == true)?.Caption;
                roundItems.Children.Add(Label(string.IsNullOrEmpty(title) || title.StartsWith('<') ? menu.Name : title, "ExploreSectionHeadingStyle"));
                int shown = 0, unknown = 0;
                foreach (var row in all)
                {
                    var result = conditions.Matches(row);
                    if (result == true)
                    {
                        shown++;
                        why.Children.Add(ExplorePropertyRow.Text(row.Label,
                            row.Conditions.Length == 0 ? "Unconditional" : string.Join(Environment.NewLine, row.Conditions)));
                    }
                    else
                    {
                        if (result is null) unknown++;
                        if (hidden.IsChecked != true) continue;
                    }
                    var label = Label(row.Label);
                    var button = new ToggleButton
                    {
                        Tag = row, CornerRadius = new CornerRadius(18),
                        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left
                    };
                    AutomationProperties.SetAutomationId(button, "Layouts.Thug2.Item." + row.Line);
                    if (result != true)
                    {
                        var reason = result == false ? "Condition false" : "Runtime state unknown";
                        button.Content = new StackPanel { Children = { label, Label(reason, "ExploreMetadataStyle") } };
                        AutomationProperties.SetName(button, row.Label + ", " + reason);
                    }
                    else
                    {
                        button.Content = label;
                        AutomationProperties.SetName(button, row.Label);
                    }
                    if (outlines.IsChecked == true)
                    {
                        button.BorderThickness = new Thickness(1);
                        button.BorderBrush = label.Foreground;
                    }
                    button.Click += (_, _) => { items.SelectedItem = row; button.IsChecked = true; };
                    roundItems.Children.Add(button);
                }
                if (shown == 0 && hidden.IsChecked != true)
                    roundItems.Children.Add(Label("No items resolve. Turn on Show hidden items to inspect the declarations."));
                explanation.Visibility = shown == 0 ? Visibility.Collapsed : Visibility.Visible;
                status.Text = $"Schematic · {shown} of {all.Length} items shown" + (unknown == 0 ? "" : $" · {unknown} unknown");
            }
            else
            {
                status.Text = $"{all.Length} authored item declarations";
                if (items.SelectedItem is { } selected) items.ScrollIntoView(selected);
            }
            InspectCall();
        }

        bool filtering = false;
        void Filter()
        {
            var last = (menus.SelectedItem as ListViewItem)?.Tag as MenuDefinition;
            var query = filter.Text.Trim();
            var subset = scope.Where(m => m.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (m.File + ".qb").Contains(query, StringComparison.OrdinalIgnoreCase)
                || m.Script.Contains(query, StringComparison.OrdinalIgnoreCase)
                || m.Headers.Any(h => h.Caption?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)).ToArray();
            var next = last is not null && subset.Contains(last) ? last : subset.FirstOrDefault(m => m.Script == "create_options_menu") ?? subset.FirstOrDefault();
            // Rebuilding the grouped list briefly clears Selection. Keep the inspected call for a retained menu.
            filtering = true;
            menus.Items.Clear();
            ListViewItem? selected = null;
            foreach (var file in subset.GroupBy(menu => menu.File))
            {
                menus.Items.Add(new ListViewItem
                {
                    Content = Label(file.Key + ".qb", "ExploreMetadataStyle"), IsEnabled = false, IsTabStop = false,
                    MinHeight = 24, Padding = new Thickness(6, 8, 4, 0)
                });
                foreach (var menu in file)
                {
                    var entry = new ListViewItem
                    {
                        Tag = menu, Padding = new Thickness(8, 5, 6, 5),
                        Content = new StackPanel { Children = { Label(menu.Name), Label(menu.Script, "ExploreMetadataStyle") } }
                    };
                    AutomationProperties.SetName(entry, menu.Name + ", " + menu.Script);
                    AutomationProperties.SetAutomationId(entry, "Layouts.Thug2.Builder." + menu.Script);
                    menus.Items.Add(entry);
                    if (ReferenceEquals(menu, next)) selected = entry;
                }
            }
            menus.SelectedItem = selected;
            filtering = false;
            count.Text = scope.Length == 0 ? "No THUG2 menu layouts in this source." : subset.Length == 1 ? "1 menu" : $"{subset.Length} menus";
            ShowMenu();
        }

        foreach (var flag in new[] { net, split, demo, hidden, outlines })
        {
            flag.Checked += (_, _) => ShowMenu();
            flag.Unchecked += (_, _) => ShowMenu();
        }
        filter.TextChanged += (_, _) => Filter();
        menus.SelectionChanged += (_, _) =>
        {
            if (!filtering)
            {
                ShowMenu();
            }
        };
        mode.SelectionChanged += (_, _) => ShowMenu();
        platform.SelectionChanged += (_, _) => ShowMenu();
        game.SelectionChanged += (_, _) => ShowMenu();
        items.SelectionChanged += (_, _) => InspectCall();
        open = source =>
        {
            scope = source == "folder" ? catalog : catalog.Where(m => m.File == source).ToArray();
            filter.Text = string.Empty;
            Filter();
        };
        return view;
    }
}
