// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A level, scene or grid in its frame: an optional row of views, the view commands, the picture and a hint under it.</summary>
/// <remarks>For <see cref="MapWorkspaceParts.Map" />. A map that fills its pane to the edges goes there without this frame.</remarks>
public sealed partial class MapStage : UserControl
{
    private const double HintGap = 8;
    private readonly Grid _stage;
    private readonly ContentPresenter _below = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, WorkspaceMetrics.Inset, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _hint = new()
    {
        MinHeight = 22,
        Margin = new Thickness(0, HintGap, 0, 0),
        Padding = new Thickness(0, 2, 0, 0),
        TextTrimming = TextTrimming.CharacterEllipsis,
        Visibility = Visibility.Collapsed
    };

    /// <summary>Composes the pane. Parts left out take no space.</summary>
    /// <param name="map">The view or picture; it takes the remaining height.</param>
    /// <param name="commands">The commands over it, from the left.</param>
    /// <param name="views">The tabs that switch between views, for example 2D and 3D, or null.</param>
    /// <param name="viewCommands">The few commands at the right end of the tabs, for example a <see cref="ZoomBar" />, or null.</param>
    /// <param name="endCommands">
    ///     The commands at the right end of the first line over the picture, for example a view's wireframe and
    ///     overlay toggles, or null. The other commands wrap in the space to their left.
    /// </param>
    public MapStage(UIElement map, IReadOnlyList<UIElement> commands, SelectorBar? views = null, FrameworkElement? viewCommands = null,
        IReadOnlyList<UIElement>? endCommands = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(commands);
        var resources = Application.Current.Resources;
        _hint.Style = (Style)resources["ExploreMetadataStyle"];
        AutomationProperties.SetLiveSetting(_hint, AutomationLiveSetting.Polite);
        _stage = new Grid();
        var tools = CommandLine(commands, endCommands);
        if (tools is not null)
        {
            tools.Margin = new Thickness(0, 0, 0, WorkspaceMetrics.Inset);
        }
        FrameworkElement?[] rows =
        [
            tools, new Border { Child = map, Style = (Style)resources["WorkspaceStageStyle"] }, _below, _hint
        ];
        foreach (var row in rows.OfType<FrameworkElement>())
        {
            bool fills = row is Border;
            Grid.SetRow(row, _stage.RowDefinitions.Count);
            _stage.RowDefinitions.Add(new RowDefinition { Height = fills ? new GridLength(1, GridUnitType.Star) : GridLength.Auto, MinHeight = fills ? 120 : 0 });
            _stage.Children.Add(row);
        }
        Arrange();

        var page = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        if (views is not null || viewCommands is not null)
        {
            var bar = new Grid
            {
                Style = (Style)resources["WorkspaceBarStyle"],
                ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }
            };
            if (views is not null)
            {
                views.Margin = new Thickness(4, 0, 0, 0);
                bar.Children.Add(views);
            }
            if (viewCommands is not null)
            {
                (viewCommands.Margin, viewCommands.VerticalAlignment) = (new Thickness(WorkspaceMetrics.Gap, 0, WorkspaceMetrics.Inset, 0), VerticalAlignment.Center);
                Grid.SetColumn(viewCommands, 1);
                bar.Children.Add(viewCommands);
            }
            page.Children.Add(bar);
        }
        Grid.SetRow(_stage, 1);
        page.Children.Add(_stage);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = page;
    }

    /// <summary>The line under the picture, for example how to move the camera. Empty, it takes no space.</summary>
    public string Hint
    {
        get => _hint.Text;
        set
        {
            _hint.Text = value;
            _hint.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
            Arrange();
        }
    }

    /// <summary>Commands under the picture, for example the steps and turns of a first-person view, or null.</summary>
    public UIElement? Below
    {
        get => _below.Content as UIElement;
        set
        {
            _below.Content = value;
            _below.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>The commands over the picture from the left, with the end commands at the right of the first line.</summary>
    /// <param name="commands">The commands from the left.</param>
    /// <param name="endCommands">The commands at the right end, or null.</param>
    /// <returns>The line, or null when there is no command at all.</returns>
    private static FrameworkElement? CommandLine(IReadOnlyList<UIElement> commands, IReadOnlyList<UIElement>? endCommands)
    {
        var start = commands.Count > 0 ? ModelStage.Commands(commands) : null;
        if (endCommands is not { Count: > 0 })
        {
            return start;
        }

        var end = ModelStage.Commands(endCommands);
        (end.HorizontalAlignment, end.VerticalAlignment) = (HorizontalAlignment.Right, VerticalAlignment.Top);
        Grid.SetColumn(end, 1);
        var line = new Grid
        {
            ColumnSpacing = WorkspaceMetrics.Gap,
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }
        };
        if (start is not null)
        {
            line.Children.Add(start);
        }
        line.Children.Add(end);
        return line;
    }

    // The picture keeps the pane's inset; the hint under it stands closer to the edge.
    private void Arrange()
    {
        bool hasHint = _hint.Visibility == Visibility.Visible;
        _stage.Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Inset, WorkspaceMetrics.Inset, hasHint ? HintGap : WorkspaceMetrics.Inset);
    }
}
