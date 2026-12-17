// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The bar over a tool's content: optional tabs, its filters and commands, and a count at the right end.</summary>
public sealed partial class ToolBar : UserControl
{
    private readonly Grid _bar = new();
    private readonly Grid _items = new()
    {
        Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap - 1)
    };
    private readonly ColumnDefinition _rest = new();
    private readonly ColumnDefinition _countColumn = new() { Width = GridLength.Auto };

    /// <summary>Composes an empty bar, which takes no space until something is added.</summary>
    public ToolBar()
    {
        var resources = Application.Current.Resources;
        _bar.Style = (Style)resources["WorkspaceBarStyle"];
        _bar.Paint(Panel.BackgroundProperty, "ExplorePaneBrush");
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _bar.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_items, 1);
        _bar.Children.Add(_items);
        _items.ColumnDefinitions.Add(_rest);
        _items.ColumnDefinitions.Add(_countColumn);
        Grid.SetColumn(Count, 1);
        Count.Margin = new Thickness(WorkspaceMetrics.Gap, 0, 0, 0);
        Count.Visibility = Visibility.Collapsed;
        Count.RegisterPropertyChangedCallback(TextBlock.TextProperty,
            (_, _) => Count.Visibility = Count.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed);
        _items.Children.Add(Count);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _bar;
        Visibility = Visibility.Collapsed;
    }

    /// <summary>The count or state at the right end.</summary>
    public TextBlock Count { get; } = PanelRow.Note(string.Empty);

    /// <summary>Appends a filter or command, already named.</summary>
    /// <param name="item">A list, search box, button or title.</param>
    /// <param name="stretches">Whether it takes the remaining width, as a search box does.</param>
    public void Add(FrameworkElement item, bool stretches = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        var at = _items.ColumnDefinitions.IndexOf(_rest);
        _items.ColumnDefinitions.Insert(at, new ColumnDefinition { Width = stretches ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        if (stretches)
        {
            _rest.Width = GridLength.Auto;
        }
        item.VerticalAlignment = VerticalAlignment.Center;
        // The gap belongs to the item, so a bar without a count ends at the inset.
        item.Margin = new Thickness(at > 0 ? WorkspaceMetrics.Gap : 0, 0, 0, 0);
        Grid.SetColumn(item, at);
        Grid.SetColumn(Count, at + 2);
        _items.Children.Insert(_items.Children.Count - 1, item);
        Visibility = Visibility.Visible;
    }

    /// <summary>Puts a page's tabs at the left end.</summary>
    /// <param name="tabs">The tabs; their pages are the tool's content.</param>
    public void Show(PanelTabs tabs)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        _bar.Children.Add(tabs.Strip);
        Visibility = Visibility.Visible;
    }
}
