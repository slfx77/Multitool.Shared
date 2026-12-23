// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The bar over the records table: search, the two views and the application's commands.</summary>
/// <remarks>
///     Back and Forward belong to the window's title bar. They stand here only in a window without one that takes
///     them (see <see cref="ShowHistory" />). When one row is too narrow the views move to a second row, where the
///     list's order lines up with the commands.
/// </remarks>
internal sealed partial class RecordToolbar : UserControl
{
    private const double SearchMinimum = 110;
    private readonly Grid _root = new() { Padding = new Thickness(WorkspaceMetrics.Inset, 6, WorkspaceMetrics.Inset, 5) };
    private readonly StackPanel _history = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly StackPanel _commands = new() { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
    private bool? _wrapped;

    internal RecordToolbar(LocalizationController localization, RecordWorkspaceParts parts, string automationPrefix)
    {
        var resources = Application.Current.Resources;
        Back = Arrow("\uE72B", "Records.Back");
        Forward = Arrow("\uE72A", "Records.Forward");
        if (parts.HasHistory)
        {
            _history.Children.Add(Back);
            _history.Children.Add(Forward);
            _history.Margin = new Thickness(0, 0, WorkspaceMetrics.Gap, 0);
        }
        AutomationProperties.SetAutomationId(Search, automationPrefix + ".Search");
        Views.Style = (Style)resources["WorkspacePanelTabsStyle"];
        Views.Padding = new Thickness(0);
        Views.VerticalAlignment = VerticalAlignment.Center;
        localization.BindShared(Views, AutomationProperties.NameProperty, "Records.View");
        localization.BindShared(Order, AutomationProperties.NameProperty, "Records.Order");
        AutomationProperties.SetAutomationId(Order, automationPrefix + ".Order");
        Order.Visibility = Visibility.Collapsed;
        if (parts.SimpleOrders.Count > 0)
        {
            foreach (string view in new[] { "Simple", "Detailed" })
            {
                var tab = new SelectorBarItem { Style = (Style)resources["WorkspacePanelTabStyle"], MinHeight = WorkspaceMetrics.ControlHeight };
                localization.BindShared(tab, SelectorBarItem.TextProperty, "Records.View." + view);
                AutomationProperties.SetAutomationId(tab, automationPrefix + ".View." + view);
                Views.Items.Add(tab);
            }
            Views.SelectedItem = Views.Items[1];
            Order.ItemsSource = parts.SimpleOrders;
            Order.SelectedIndex = 0;
        }
        else
        {
            Views.Visibility = Visibility.Collapsed;
        }
        foreach (var command in parts.Commands)
        {
            _commands.Children.Add(command);
        }

        for (int i = 0; i < 5; i++)
        {
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        FrameworkElement[] items = [_history, Search, Views, Order, _commands];
        for (int i = 0; i < items.Length; i++)
        {
            Grid.SetColumn(items[i], i);
            _root.Children.Add(items[i]);
        }
        Order.HorizontalAlignment = HorizontalAlignment.Stretch;
        _commands.Margin = new Thickness(WorkspaceMetrics.Gap, 0, 0, 0);
        Wrap(false);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _root;
        _root.SizeChanged += (_, _) => Fit();

        Button Arrow(string glyph, string key)
        {
            var button = new Button
            {
                Content = new FontIcon { Glyph = glyph, FontSize = 14 },
                Style = (Style)resources["WorkspaceIconButtonStyle"],
                IsEnabled = false
            };
            localization.BindShared(button, AutomationProperties.NameProperty, key);
            localization.BindShared(button, ToolTipService.ToolTipProperty, key);
            AutomationProperties.SetAutomationId(button, automationPrefix + "." + key[8..]);
            return button;
        }
    }

    internal Button Back { get; }

    internal Button Forward { get; }

    internal TextBox Search { get; } = new() { MinWidth = 0 };

    internal SelectorBar Views { get; } = new();

    internal ComboBox Order { get; } = new() { MinWidth = 0 };

    /// <summary>Shows Back and Forward in this bar, or leaves them to the window's title bar.</summary>
    /// <param name="visible">False while the title bar has the buttons.</param>
    internal void ShowHistory(bool visible)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (_history.Children.Count == 0 || _history.Visibility == visibility)
        {
            return;
        }
        _history.Visibility = visibility;
        Fit();
    }

    /// <summary>Shows or hides the simple list's order.</summary>
    internal void ShowOrder(bool visible)
    {
        Order.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        Fit();
    }

    private void Fit()
    {
        double width = _root.ActualWidth - (2 * WorkspaceMetrics.Inset);
        if (width <= 0)
        {
            return;
        }
        var free = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
        double needed = SearchMinimum + (Order.Visibility == Visibility.Visible ? 110 : 0);
        foreach (var item in new FrameworkElement[] { _history, Views, _commands })
        {
            item.Measure(free);
            needed += item.DesiredSize.Width;
        }
        // DesiredSize includes Views' margin, which is the gap on one row and 0 when wrapped. Count the one-row gap
        // in both states, so the choice depends on the width alone; otherwise widths within one gap of the limit
        // flip between the two layouts on every size change (a layout cycle that closed the app).
        if (Views.Visibility == Visibility.Visible)
        {
            needed += WorkspaceMetrics.Gap - Views.Margin.Left;
        }
        if (needed > width != _wrapped)
        {
            Wrap(needed > width);
        }
    }

    private void Wrap(bool wrap)
    {
        _wrapped = wrap;
        Grid.SetRow(Views, wrap ? 1 : 0);
        Grid.SetColumn(Views, wrap ? 0 : 2);
        Grid.SetColumnSpan(Views, wrap ? 3 : 1);
        Views.Margin = wrap ? new Thickness(0, WorkspaceMetrics.Gap, 0, 0) : new Thickness(WorkspaceMetrics.Gap, 0, 0, 0);
        Grid.SetRow(Order, wrap ? 1 : 0);
        Grid.SetColumn(Order, wrap ? 4 : 3);
        Order.Margin = new Thickness(WorkspaceMetrics.Gap, wrap ? WorkspaceMetrics.Gap : 0, 0, 0);
    }
}
