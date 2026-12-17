// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>
///     A list that a command opens over the page, such as the scenes of a chapter in their order. It has the head, rows
///     and counts of a side pane and closes once an entry is opened.
/// </summary>
public sealed class ListFlyout
{
    private const double Width = 480, LeastHeight = 320, GreatestHeight = 570;

    // Room for the window's edges and the command that opened the list.
    private const double Around = 120;

    private readonly Flyout _flyout;

    /// <summary>Creates the flyout around a list.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="title">Reads the flyout's title.</param>
    /// <param name="list">The entries; the kinds of the list are its choice of sources.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    /// <param name="sections">Sections below the list, such as its export commands.</param>
    public ListFlyout(LocalizationController localization, Func<IStringCatalog, string> title, EntryList list, string automationPrefix, params PanelSection[] sections)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(list);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentNullException.ThrowIfNull(sections);
        var name = WorkspacePane.Title(string.Empty);
        localization.Bind(name, TextBlock.TextProperty, title);
        var close = new Button { Height = WorkspaceMetrics.ControlHeight, Margin = new Thickness(WorkspaceMetrics.Gap), VerticalAlignment = VerticalAlignment.Center };
        localization.BindShared(close, ContentControl.ContentProperty, "Shortcuts.Close");
        AutomationProperties.SetAutomationId(close, automationPrefix + ".Close");
        Grid.SetColumn(close, 1);
        var count = new TextBlock { Style = (Style)Application.Current.Resources["ExploreMetadataStyle"], VerticalAlignment = VerticalAlignment.Center };
        var below = new StackPanel();
        // The first section stands under the counts and draws its divider only as a later child.
        if (sections.Length > 0)
        {
            below.Children.Add(new Border());
        }
        foreach (var section in sections)
        {
            below.Children.Add(section);
        }
        Grid.SetRow(below, 1);
        var pane = new WorkspacePane
        {
            Header = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { name, close } },
            Body = list,
            Footer = count
        };
        Content = new Grid { Width = Width, RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } }, Children = { pane, below } };
        AutomationProperties.SetAutomationId(Content, automationPrefix);
        var presenter = new Style(typeof(FlyoutPresenter)) { BasedOn = (Style)Application.Current.Resources["DefaultFlyoutPresenterStyle"] };
        presenter.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        presenter.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, Width + 2));
        presenter.Setters.Add(new Setter(FrameworkElement.MaxHeightProperty, double.PositiveInfinity));
        presenter.Setters.Add(new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled));
        _flyout = new Flyout { Content = Content, Placement = FlyoutPlacementMode.BottomEdgeAlignedRight, FlyoutPresenterStyle = presenter };
        close.Click += (_, _) => _flyout.Hide();
        list.SelectionChanged += (_, _) => _flyout.Hide();
        list.RowsChanged += (_, _) => Count();
        Count();

        void Count()
        {
            int shown = list.Shown.Count, total = list.Total;
            if (list.Kind is { CountKey: not null } kind)
            {
                localization.Bind(count, TextBlock.TextProperty, catalog => kind.Count(catalog, shown, total));
            }
            else
            {
                count.Text = string.Empty;
            }
        }
    }

    /// <summary>The list with its head, counts and sections.</summary>
    public Grid Content { get; }

    /// <summary>Opens the list at the command that asked for it.</summary>
    /// <param name="command">The command.</param>
    public void ShowAt(FrameworkElement command)
    {
        ArgumentNullException.ThrowIfNull(command);
        FitHeight(command.XamlRoot.Size.Height);
        _flyout.ShowAt(command);
    }

    /// <summary>Gives the list the height a window has for it.</summary>
    /// <param name="window">The window's height.</param>
    public void FitHeight(double window) => Content.Height = Math.Max(LeastHeight, Math.Min(GreatestHeight, window - Around));
}
