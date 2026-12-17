// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Entry = Slfx77.Multitool.ControlGallery.ActorInventorySample.Entry;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ActorBrowserPreview
{
    internal Action<string, string>? OpenInventoryItem { get; set; }
    internal void OpenInventory(string actor)
    {
        if (SelectedActor?.Reference != actor) { OpenActor(actor); }
        _sections.SelectedItem = _sections.Items[2];
    }

    private string? _inventoryActor;
    private string _level = "";
    private string _seed = "1";
    private uint? _appliedSeed;
    private bool _optionsOpen = true;

    private static TextBox InventoryInput(string name, string value, string id)
    {
        var input = new TextBox { Header = name, Text = value, MinWidth = 0 };
        AutomationProperties.SetName(input, name);
        AutomationProperties.SetAutomationId(input, "Actors.Inventory." + id);
        return input;
    }

    private void ShowInventory(ActorRow row)
    {
        string actor = row.Reference;
        var data = ActorInventorySample.Current.Value;
        _fields.Spacing = 8;
        if (!data.Owners.TryGetValue(actor, out var owner))
        {
            _fields.Children.Add(Description(data.Unresolved.TryGetValue(actor, out var template)
                ? $"Leveled actor template {template} has no single inventory source."
                : "Creature inventory is unavailable in this sample."));
            return;
        }
        var source = data.Sources[owner];
        if (actor != owner)
        {
            _fields.Children.Add(Description($"Inherited from {data.Forms[owner].Title} · {owner}"));
        }
        if (source.Length == 0)
        {
            _fields.Children.Add(Description("No items declared for this actor."));
            return;
        }
        var level = InventoryInput("Player level", _level, "Level");
        var seed = InventoryInput("Seed", _seed, "Seed");
        var inputs = new Grid { ColumnSpacing = 6 };
        inputs.ColumnDefinitions.Add(new ColumnDefinition());
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        inputs.Children.Add(level);
        Grid.SetColumn(seed, 1);
        inputs.Children.Add(seed);

        var generate = new Button { Content = "Generate preview", HorizontalAlignment = HorizontalAlignment.Stretch };
        var authored = new Button { Content = "Show authored", HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetAutomationId(generate, "Actors.Inventory.Generate");
        AutomationProperties.SetAutomationId(authored, "Actors.Inventory.Authored");
        var warning = Description();
        AutomationProperties.SetAutomationId(warning, "Actors.Inventory.Warning");
        AutomationProperties.SetLiveSetting(warning, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var tools = new StackPanel { Spacing = 6 };
        tools.Children.Add(inputs);
        tools.Children.Add(generate);
        tools.Children.Add(authored);
        tools.Children.Add(InventoryExpander("Inventory rules", Description(
            "The level selects eligible tiers. Use All ignores level. The seed and entry order repeat the draw. " +
            "Scripts and live equipment changes are excluded. Saved images and batch output keep the authored appearance.")));
        var options = InventoryExpander("Preview options", tools);
        options.IsExpanded = _optionsOpen;
        options.Expanding += (_, _) => _optionsOpen = true;
        options.Collapsed += (_, _) => _optionsOpen = false;
        AutomationProperties.SetAutomationId(options, "Actors.Inventory.Options");
        var status = Description();
        AutomationProperties.SetAutomationId(status, "Actors.Inventory.Status");
        AutomationProperties.SetLiveSetting(status, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var items = new StackPanel();
        _fields.Children.Add(options);
        _fields.Children.Add(warning);
        _fields.Children.Add(status);
        _fields.Children.Add(items);

        void Refresh(bool validate = false)
        {
            bool validLevel = ushort.TryParse(_level, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var number) && number > 0;
            bool validSeed = uint.TryParse(_seed, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var key);
            if (!validLevel) { _appliedSeed = null; }
            warning.Text = validate && !validLevel ? "Enter a whole level from 1 to 65535."
                : validate && !validSeed ? "Enter a whole seed from 0 to 4294967295."
                : _appliedSeed.HasValue && (!validSeed || _appliedSeed.Value != key)
                    ? "Generate again to apply the edited seed." : "";
            warning.Visibility = warning.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (validate && validLevel && validSeed) { _appliedSeed = key; warning.Visibility = Visibility.Collapsed; }
            authored.IsEnabled = _appliedSeed.HasValue;
            bool preview = _appliedSeed.HasValue;
            IReadOnlyList<Entry> result = preview ? data.Generate(actor, number, _appliedSeed.GetValueOrDefault()) : source;
            var stacks = result.Count == 1 ? "1 stack" : $"{result.Count} stacks";
            status.Text = preview ? $"Preview · Level {number} · Seed {_appliedSeed} · {stacks}"
                : $"Authored · {stacks}";
            items.Children.Clear();
            if (result.Count == 0) { items.Children.Add(Description("No items drawn at these settings.")); }
            foreach (var entry in result) { items.Children.Add(Item(entry, number)); }
        }

        FrameworkElement Item(Entry entry, int atLevel)
        {
            var form = data.Forms[entry.Id];
            var block = new StackPanel { Spacing = 2 };
            var line = new Grid { ColumnSpacing = 5 };
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var link = new HyperlinkButton
            {
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                MinWidth = 0,
                Content = new TextBlock { Text = form.Title, TextWrapping = TextWrapping.Wrap }
            };
            link.Click += (_, _) => OpenInventoryItem?.Invoke(actor, entry.Id);
            AutomationProperties.SetName(link, $"Open {form.Title} in Records");
            AutomationProperties.SetAutomationId(link, "Actors.Inventory.Item." + entry.Id);
            line.Children.Add(link);
            var count = new TextBlock { Text = $"×{entry.Count}", VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(count, 1);
            line.Children.Add(count);
            block.Children.Add(line);
            block.Children.Add(Description($"{data.Plugin} · {entry.Id}"));
            if (data.Lists.TryGetValue(entry.Id, out var list))
            {
                if (atLevel == 0)
                {
                    block.Children.Add(Description("Enter a level to see eligible entries."));
                }
                else
                {
                    var eligible = ActorInventorySample.Eligible(list, atLevel);
                    var candidates = new StackPanel();
                    var detail = InventoryExpander($"{eligible.Length} eligible · {list.Chance}% empty", candidates);
                    detail.Expanding += (_, _) =>
                    {
                        if (candidates.Children.Count != 0) { return; }
                        foreach (var child in eligible)
                        {
                            candidates.Children.Add(Description($"Level {child.Level}"));
                            candidates.Children.Add(Item(child, atLevel));
                        }
                    };
                    block.Children.Add(detail);
                }
            }
            return new Border
            {
                Child = block,
                Padding = new Thickness(0, 4, 0, 6),
                BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ExploreDividerBrush"],
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
        }

        level.TextChanged += (_, _) => { _level = level.Text.Trim(); Refresh(); };
        seed.TextChanged += (_, _) => { _seed = seed.Text.Trim(); Refresh(); };
        generate.Click += (_, _) => Refresh(true);
        authored.Click += (_, _) => { _appliedSeed = null; Refresh(); };
        Refresh();
    }

    private static Expander InventoryExpander(string heading, FrameworkElement content) => new()
    {
        Header = new TextBlock { Text = heading, TextWrapping = TextWrapping.Wrap },
        Content = content,
        Padding = new Thickness(6),
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };
}
