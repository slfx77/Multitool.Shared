// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One titled group of a side panel: checks, fields and commands on the panel's inset, under a divider unless it stands first.</summary>
[ContentProperty(Name = nameof(Items))]
public sealed partial class PanelSection : UserControl
{
    private readonly StackPanel _items = new()
    {
        Spacing = WorkspaceMetrics.Gap,
        Margin = new Thickness(0, 0, 0, WorkspaceMetrics.Inset)
    };
    private readonly FontIcon _arrow = new() { FontSize = 10 };
    private readonly TextBlock _detail = new() { VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly Grid _heading;
    private Border? _badge;
    private bool _open = true;

    /// <summary>Further explanation as hover text over the heading, or null.</summary>
    public string? Hint
    {
        get => ToolTipService.GetToolTip(_heading) as string;
        set => ToolTipService.SetToolTip(_heading, value);
    }

    /// <summary>Creates a group that is always open.</summary>
    /// <param name="title">The localized heading.</param>
    /// <param name="items">The group's controls in order.</param>
    public PanelSection(string title, params UIElement[] items) : this(title, false, true, items)
    {
    }

    /// <summary>Creates a group the user can fold.</summary>
    /// <param name="title">The localized heading.</param>
    /// <param name="folds">Whether the heading opens and folds the group.</param>
    /// <param name="open">Whether the group starts open.</param>
    /// <param name="items">The group's controls in order.</param>
    public PanelSection(string title, bool folds, bool open, params UIElement[] items)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(items);
        var resources = Application.Current.Resources;
        var caption = new TextBlock
        {
            Text = title,
            Style = (Style)resources["BodyStrongTextBlockStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        // A group's title is a heading for assistive technology, below the panel's own title.
        AutomationProperties.SetHeadingLevel(caption, AutomationHeadingLevel.Level3);
        _detail.Style = (Style)resources["ExploreMetadataStyle"];
        (_detail.TextWrapping, _detail.TextTrimming, _detail.HorizontalAlignment) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, HorizontalAlignment.Right);
        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(), new ColumnDefinition { Width = new GridLength(0) }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto }
            },
            Children = { caption, _detail }
        };
        _heading = row;
        Grid.SetColumn(_detail, 1);
        _detail.Margin = new Thickness(8, 0, 0, 0);
        FrameworkElement heading = row;
        if (folds)
        {
            Grid.SetColumn(_arrow, 3);
            _arrow.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(_arrow);
            var button = new Button { Content = row, Style = (Style)resources["WorkspaceSectionButtonStyle"] };
            AutomationProperties.SetName(button, title);
            AutomationProperties.SetHeadingLevel(button, AutomationHeadingLevel.Level3);
            button.Click += (_, _) => IsOpen = !IsOpen;
            heading = button;
        }
        if (folds)
        {
            heading.MinHeight = WorkspaceMetrics.SectionHeight;
        }
        foreach (var item in items)
        {
            _items.Children.Add(item);
        }
        var stack = new StackPanel();
        stack.Children.Add(folds ? heading : new Border { Child = heading, MinHeight = WorkspaceMetrics.SectionHeight });
        stack.Children.Add(_items);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = Frame(stack);
        _open = !open;
        IsOpen = open;
    }

    private PanelSection(UIElement[] items)
    {
        _heading = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() } };
        foreach (var item in items)
        {
            _items.Children.Add(item);
        }
        _items.Margin = new Thickness(0, WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = Frame(_items);
    }

    // The panel's head already draws a line above its first group.
    private Border Frame(UIElement content)
    {
        var frame = new Border { Child = content, Style = (Style)Application.Current.Resources["WorkspaceSectionStyle"] };
        Loaded += (_, _) =>
        {
            if (Parent is Panel panel && panel.Children.IndexOf(this) == 0)
            {
                frame.BorderThickness = default;
            }
            else
            {
                frame.ClearValue(Border.BorderThicknessProperty);
            }
        };
        return frame;
    }

    /// <summary>Creates the group right under a panel's title, which needs no heading of its own.</summary>
    /// <param name="items">The group's controls in order.</param>
    public static PanelSection Untitled(params UIElement[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new PanelSection(items);
    }

    /// <summary>A short fact at the end of the heading, such as a count. Empty, it takes no space.</summary>
    public string Detail
    {
        get => _detail.Text;
        set
        {
            bool shown = !string.IsNullOrEmpty(value);
            _detail.Text = value;
            _detail.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            ToolTipService.SetToolTip(_detail, shown ? value : null);
            // The title keeps its line; a long fact is cut off and shown on hover.
            _heading.ColumnDefinitions[0].Width = shown ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
            _heading.ColumnDefinitions[1].Width = shown ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        }
    }

    /// <summary>Shows the state of what the group holds at the end of its heading, such as "Ready".</summary>
    /// <param name="text">The localized state, or null for no badge.</param>
    /// <param name="severity">Colors the badge: success in green, a warning or failure in amber, anything else plain.</param>
    public void ShowBadge(string? text, TableStatusSeverity severity = TableStatusSeverity.None)
    {
        if (_badge is not null)
        {
            _heading.Children.Remove(_badge);
        }
        _badge = null;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        _badge = StatusBadge.Create(text, severity);
        Grid.SetColumn(_badge, 2);
        _heading.Children.Add(_badge);
    }

    /// <summary>The group's controls in order.</summary>
    public UIElementCollection Items => _items.Children;

    /// <summary>Whether the controls are shown. Folding keeps their values.</summary>
    public bool IsOpen
    {
        get => _open;
        set
        {
            if (_open == value)
            {
                return;
            }
            _open = value;
            _items.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            _arrow.Glyph = value ? "\uE70E" : "\uE70D";
        }
    }
}
