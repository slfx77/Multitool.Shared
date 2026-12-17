// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The top of a record's details: its name, its type and IDs, an optional picture and the record's commands.</summary>
public sealed partial class RecordHead : UserControl
{
    private readonly TextBlock _title = new();
    private readonly TextBlock _caption = new() { IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap };
    private readonly Border _picture = new() { MaxWidth = 64, MaxHeight = 64, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top };
    private readonly ResponsiveCommandPanel _commands = new() { Gap = WorkspaceMetrics.Gap, Margin = new Thickness(0, WorkspaceMetrics.Inset, 0, 0) };

    /// <summary>Creates an empty head; <see cref="Show" /> fills it.</summary>
    public RecordHead()
    {
        var resources = Application.Current.Resources;
        _title.Style = (Style)resources["ExploreSectionHeadingStyle"];
        _title.FontSize = 18;
        _title.LineHeight = 24;
        _title.IsTextSelectionEnabled = true;
        AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level2);
        _caption.Style = (Style)resources["ExploreMetadataStyle"];
        _picture.Style = (Style)resources["WorkspaceStageStyle"];
        var text = new StackPanel { Spacing = 4 };
        text.Children.Add(_title);
        text.Children.Add(_caption);
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(_picture, 1);
        Grid.SetRow(_commands, 1);
        Grid.SetColumnSpan(_commands, 2);
        grid.Children.Add(text);
        grid.Children.Add(_picture);
        grid.Children.Add(_commands);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = grid;
        Show(string.Empty, null);
    }

    /// <summary>Names another record.</summary>
    /// <param name="title">The record's name.</param>
    /// <param name="caption">Its type and IDs, or null.</param>
    /// <param name="picture">A picture of at most 62 × 62, whose frame follows its shape, or null for none.</param>
    /// <param name="commands">The record's commands in order, usually buttons.</param>
    public void Show(string title, string? caption, UIElement? picture = null, params UIElement[] commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _title.Text = title;
        _caption.Text = caption ?? string.Empty;
        _caption.Visibility = string.IsNullOrEmpty(caption) ? Visibility.Collapsed : Visibility.Visible;
        _picture.Child = picture;
        _picture.Visibility = picture is null ? Visibility.Collapsed : Visibility.Visible;
        _commands.Children.Clear();
        foreach (var command in commands)
        {
            _commands.Children.Add(command);
        }
        _commands.Visibility = commands.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
