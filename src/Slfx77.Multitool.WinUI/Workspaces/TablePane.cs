// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A page that is one table: a search box and commands above it, the table over the whole page, its count below.</summary>
public sealed partial class TablePane : UserControl
{
    private readonly TextBlock _count = PanelRow.Note(string.Empty);
    private readonly LocalizationController _localization;

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="table">The table. It scrolls by itself.</param>
    /// <param name="searchHint">Reads what the search box searches, or null for a page without one.</param>
    /// <param name="automationPrefix">The start of the automation identities.</param>
    /// <param name="commands">The commands beside the search box, or at the left without one.</param>
    public TablePane(LocalizationController localization, FrameworkElement table, Func<IStringCatalog, string>? searchHint, string automationPrefix,
        params FrameworkElement[] commands)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentNullException.ThrowIfNull(commands);
        _localization = localization;
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
        foreach (var command in commands)
        {
            line.Children.Add(command);
        }
        var top = new Grid
        {
            Padding = new Thickness(WorkspaceMetrics.Inset),
            ColumnSpacing = searchHint is null || commands.Length == 0 ? 0 : WorkspaceMetrics.Gap,
            ColumnDefinitions = { new ColumnDefinition { Width = searchHint is null ? GridLength.Auto : new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } },
            Children = { line },
            Visibility = searchHint is null && commands.Length == 0 ? Visibility.Collapsed : Visibility.Visible
        };
        Grid.SetColumn(line, 1);
        if (searchHint is not null)
        {
            localization.Bind(Search, TextBox.PlaceholderTextProperty, searchHint);
            localization.Bind(Search, AutomationProperties.NameProperty, searchHint);
            AutomationProperties.SetAutomationId(Search, automationPrefix + ".Search");
            top.Children.Add(Search);
        }
        AutomationProperties.SetAutomationId(_count, automationPrefix + ".Count");
        AutomationProperties.SetLiveSetting(_count, AutomationLiveSetting.Polite);
        var foot = new ContentPresenter { Content = _count, Style = (Style)Application.Current.Resources["WorkspaceFooterStyle"] };
        Grid.SetRow(table, 1);
        Grid.SetRow(foot, 2);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new Grid
        {
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } },
            Children = { top, table, foot }
        };
    }

    /// <summary>The search box. The application filters its table by the text.</summary>
    public TextBox Search { get; } = new() { MinWidth = 0 };

    /// <summary>Writes the line below the table, such as how many rows it shows.</summary>
    /// <param name="count">Reads the localized line.</param>
    public void SetCount(Func<IStringCatalog, string> count) => _localization.Bind(_count, TextBlock.TextProperty, count);
}
