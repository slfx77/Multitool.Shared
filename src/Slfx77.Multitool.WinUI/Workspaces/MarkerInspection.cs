// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A map's Inspection page: what is selected, then every marker with a search box and the count under the list.</summary>
/// <remarks>It fills the panel and the list scrolls by itself. For <see cref="MapPanelPage.Inspection" /> of <see cref="MapWorkspaceParts.Pages" />.</remarks>
public sealed partial class MarkerInspection : UserControl
{
    private const double MostAbout = .5;

    /// <summary>Creates the page with an empty list.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="markers">The texts of the list: the hint of its search box and the count under it.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public MarkerInspection(LocalizationController localization, WorkspaceEntryKind markers, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(markers);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        Markers = new EntryList(localization, [markers], automationPrefix + ".Markers");
        var count = PanelRow.Note(string.Empty);
        Markers.RowsChanged += (_, _) => Count();
        Count();
        var about = new ScrollViewer { Content = About };
        SizeChanged += (_, size) => about.MaxHeight = Math.Floor(size.NewSize.Height * MostAbout);
        var list = new Border { Child = Markers, BorderThickness = new Thickness(0, 1, 0, 0) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        var foot = new ContentPresenter { Content = count, Style = (Style)Application.Current.Resources["WorkspaceFooterStyle"] };
        Grid.SetRow(list, 1);
        Grid.SetRow(foot, 2);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new Grid
        {
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } },
            Children = { about, list, foot }
        };

        void Count()
        {
            int shown = Markers.Shown.Count, total = Markers.Total;
            if (markers.CountKey is not null)
            {
                localization.Bind(count, TextBlock.TextProperty, catalog => markers.Count(catalog, shown, total));
            }
            else
            {
                localization.Bind(count, TextBlock.TextProperty, localization.SharedFormat("Entries.Count", shown, total));
            }
        }
    }

    /// <summary>The sections about the selected marker, or the line that nothing is selected.</summary>
    public StackPanel About { get; } = new();

    /// <summary>The markers.</summary>
    public EntryList Markers { get; }
}
