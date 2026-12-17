// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The middle pane of every page with a 3D view: the name, the view commands, the picture, its state and the animation.</summary>
public sealed partial class ModelStage : UserControl
{
    private readonly PaneHeading _heading = new();
    private readonly Border _picture;
    private readonly UIElement _stage;
    private readonly Grid _state = new() { ColumnSpacing = WorkspaceMetrics.Inset, Visibility = Visibility.Collapsed };
    private readonly TextBlock _status = new() { TextTrimming = TextTrimming.CharacterEllipsis };

    /// <summary>Composes the pane. Parts left out take no space.</summary>
    /// <param name="stage">The 3D view or picture; it takes the remaining height.</param>
    /// <param name="commands">The lines of commands over it, each from the left.</param>
    /// <param name="animation">The animation controls below it, or null.</param>
    /// <param name="headCommand">A command at the end of the head, such as Open in Assets, or null.</param>
    /// <param name="stateEnd">A short fact at the end of the state line, such as the renderer, or null.</param>
    public ModelStage(UIElement stage, IReadOnlyList<IReadOnlyList<UIElement>> commands, UIElement? animation = null,
        FrameworkElement? headCommand = null, FrameworkElement? stateEnd = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(commands);
        var resources = Application.Current.Resources;
        _status.Style = (Style)resources["ExploreMetadataStyle"];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        _state.ColumnDefinitions.Add(new ColumnDefinition());
        _state.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _state.Children.Add(_status);
        _state.Visibility = stateEnd is null ? Visibility.Collapsed : Visibility.Visible;
        if (stateEnd is not null)
        {
            Grid.SetColumn(stateEnd, 1);
            _state.Children.Add(stateEnd);
        }

        var lines = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap };
        foreach (var group in commands)
        {
            if (group.Count > 0)
            {
                lines.Children.Add(Commands(group));
            }
        }
        _stage = stage;
        _picture = new Border { Child = stage, Style = (Style)resources["WorkspaceStageStyle"] };
        var page = new Grid { Padding = new Thickness(WorkspaceMetrics.Inset) };
        FrameworkElement?[] rows =
        [
            lines.Children.Count > 0 ? lines : null, _picture, _state,
            animation is null ? null : new Border { Child = animation, Padding = new Thickness(0, 10, 0, 0), Style = (Style)resources["WorkspaceRuleAboveStyle"] }
        ];
        foreach (var row in rows.OfType<FrameworkElement>())
        {
            bool fills = row == _picture;
            // Each row keeps its own distance, so a state line without text leaves no gap.
            if (page.Children.Count > 0)
            {
                row.Margin = new Thickness(0, WorkspaceMetrics.Inset, 0, 0);
            }
            Grid.SetRow(row, page.RowDefinitions.Count);
            page.RowDefinitions.Add(new RowDefinition { Height = fills ? new GridLength(1, GridUnitType.Star) : GridLength.Auto, MinHeight = fills ? 120 : 0 });
            page.Children.Add(row);
        }

        var pane = new WorkspacePane { Header = headCommand is null ? _heading : Head(_heading, headCommand), Body = page };
        pane.UseCanvas();
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = pane;
    }

    /// <summary>What stands in the stage's place, such as a <see cref="ModelComparison" />, or null for the stage itself.</summary>
    public UIElement? Comparison
    {
        get => _picture.Child == _stage ? null : _picture.Child;
        set
        {
            _picture.Child = value ?? _stage;
            _picture.Style = value is null ? (Style)Application.Current.Resources["WorkspaceStageStyle"] : null;
        }
    }

    /// <summary>The line under the picture, for example how to move the camera. Empty, it takes no space.</summary>
    public string Status
    {
        get => _status.Text;
        set
        {
            _status.Text = value;
            _state.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Names what is shown.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="caption">Where it comes from, for example its file, type and ID.</param>
    public void ShowName(string name, string? caption) => _heading.Show(name, caption);

    /// <summary>A pane's head with a command at its end.</summary>
    internal static Grid Head(FrameworkElement heading, FrameworkElement command)
    {
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } } };
        command.VerticalAlignment = VerticalAlignment.Center;
        command.Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0);
        Grid.SetColumn(command, 1);
        head.Children.Add(heading);
        head.Children.Add(command);
        return head;
    }

    /// <summary>One line of commands that wraps when the pane gets narrow.</summary>
    internal static ResponsiveCommandPanel Commands(IReadOnlyList<UIElement> items)
    {
        var panel = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap };
        foreach (var item in items)
        {
            panel.Children.Add(item);
        }
        return panel;
    }
}
