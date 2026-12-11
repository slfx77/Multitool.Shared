// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Presents child folders and containers as a single-click, horizontally virtualized list.</summary>
internal sealed class BrowserLocationChips
{
    private const string PanelMarkup = """
        <ItemsPanelTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <ItemsStackPanel Orientation="Horizontal" />
        </ItemsPanelTemplate>
        """;

    private const string ItemMarkup = """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <Border Background="{ThemeResource ControlFillColorDefaultBrush}"
                    CornerRadius="4" MaxWidth="240" Padding="8,2"
                    ToolTipService.ToolTip="{Binding Content}">
                <TextBlock Text="{Binding Content}" TextTrimming="CharacterEllipsis" />
            </Border>
        </DataTemplate>
        """;

    private readonly Dictionary<TreeViewNode, Action> _open = new(ReferenceEqualityComparer.Instance);

    internal BrowserLocationChips()
    {
        View.ItemsPanel = (ItemsPanelTemplate)XamlReader.Load(PanelMarkup);
        View.ItemTemplate = (DataTemplate)XamlReader.Load(ItemMarkup);
        ScrollViewer.SetHorizontalScrollMode(View, ScrollMode.Enabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(View, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollMode(View, ScrollMode.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(View, ScrollBarVisibility.Hidden);
        AutomationProperties.SetAutomationId(View, "Browser.ChildLocations");
        View.ItemClick += OnItemClick;
    }

    internal ListView View { get; } = new()
    {
        IsItemClickEnabled = true, SelectionMode = ListViewSelectionMode.None,
        MinWidth = 0, Visibility = Visibility.Collapsed
    };

    internal void Show<TNode>(IReadOnlyList<TNode> locations, Func<TNode, string> label, Action<TNode> open)
        where TNode : class
    {
        var items = new TreeViewNode[locations.Count];
        _open.Clear();
        for (var index = 0; index < locations.Count; index++)
        {
            var location = locations[index];
            var item = new TreeViewNode { Content = label(location) };
            items[index] = item;
            _open.Add(item, () => open(location));
        }

        View.ItemsSource = items;
        View.Visibility = items.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnItemClick(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is TreeViewNode item && _open.TryGetValue(item, out var open))
        {
            open();
        }
    }
}
