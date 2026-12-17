// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A 3D view in a side panel: the picture at the height of every file preview, its state, and its commands on one grid.</summary>
/// <remarks>The page with a whole pane for the model is <see cref="ModelStage" />.</remarks>
public sealed partial class ModelPreview : UserControl
{
    private const int Columns = 3;
    private readonly Border _frame;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private XamlRoot? _root;

    /// <summary>Composes the preview.</summary>
    /// <param name="stage">The 3D view or a picture of the model.</param>
    /// <param name="rows">
    ///     The rows of commands. The first control of a row takes the room, up to two more end it in columns that every row
    ///     shares, so the gaps line up.
    /// </param>
    public ModelPreview(UIElement stage, params IReadOnlyList<FrameworkElement>[] rows)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(rows);
        var resources = Application.Current.Resources;
        _frame = new Border { Child = stage, Style = (Style)resources["ExploreAssetStageStyle"], Padding = new Thickness(0) };
        _status.Style = (Style)resources["ExploreMetadataStyle"];
        (_status.LineHeight, _status.Margin) = (18, new Thickness(0, 8, 0, 0));
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        var commands = new Grid { ColumnSpacing = WorkspaceMetrics.Gap, RowSpacing = WorkspaceMetrics.Gap, Margin = new Thickness(0, WorkspaceMetrics.Gap, 0, 0) };
        for (int column = 0; column < Columns; column++)
        {
            commands.ColumnDefinitions.Add(new ColumnDefinition { Width = column == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }
        foreach (var row in rows)
        {
            Add(commands, row);
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new StackPanel { Children = { _frame, _status, commands } };
        Loaded += (_, _) =>
        {
            _root = XamlRoot;
            _root.Changed += OnRootChanged;
            Fit();
        };
        Unloaded += (_, _) =>
        {
            if (_root is not null)
            {
                _root.Changed -= OnRootChanged;
            }
            _root = null;
        };
    }

    /// <summary>The line under the picture, for example how to move the camera. Empty, it takes no space.</summary>
    public string Status
    {
        get => _status.Text;
        set
        {
            _status.Text = value;
            _status.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Puts controls side by side in equal widths, such as Orbit, Fly and Walk.</summary>
    /// <param name="items">The controls from left to right.</param>
    public static Grid Equal(params FrameworkElement[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var row = new Grid { ColumnSpacing = WorkspaceMetrics.Gap };
        foreach (var item in items)
        {
            (item.MinWidth, item.HorizontalAlignment) = (0, HorizontalAlignment.Stretch);
            if (item is Control control)
            {
                (control.Padding, control.MinHeight) = (new Thickness(6, 0, 6, 0), WorkspaceMetrics.ControlHeight);
            }
            Grid.SetColumn(item, row.ColumnDefinitions.Count);
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(item);
        }
        return row;
    }

    private static void Add(Grid commands, IReadOnlyList<FrameworkElement> row)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(row.Count, Columns, nameof(row));
        for (int i = 0; i < row.Count; i++)
        {
            var item = row[i];
            Grid.SetRow(item, commands.RowDefinitions.Count);
            Grid.SetColumn(item, i == 0 ? 0 : Columns - row.Count + i);
            Grid.SetColumnSpan(item, i == 0 ? Columns - row.Count + 1 : 1);
            item.VerticalAlignment = VerticalAlignment.Center;
            if (item is not CheckBox)
            {
                (item.MinWidth, item.HorizontalAlignment) = (0, HorizontalAlignment.Stretch);
            }
            commands.Children.Add(item);
        }
        commands.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
    }

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Fit();

    private void Fit() => _frame.Height = ImagePreviewControl.StageHeight(XamlRoot);
}
