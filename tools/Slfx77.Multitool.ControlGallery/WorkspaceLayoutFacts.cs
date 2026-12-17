// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The side panel of the Bethesda Layouts page: the open document's command, facts and folding sections.</summary>
internal sealed class WorkspaceLayoutFacts
{
    /// <summary>The panel's content.</summary>
    internal StackPanel View { get; } = new();

    internal static string Id(JsonElement form) => form.GetUInt32().ToString("X8", CultureInfo.InvariantCulture);

    internal static string Or(string? text) => string.IsNullOrEmpty(text) ? "—" : text;

    /// <summary>Starts a document's facts.</summary>
    internal void Show(string command, params (string Label, string Value)[] facts)
    {
        View.Children.Clear();
        View.Children.Add(new StackPanel
        {
            // The next section's line lies over the last fact's own.
            Spacing = 8, Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Inset, WorkspaceMetrics.Inset, 0), Margin = new Thickness(0, 0, 0, -1),
            Children = { new Button { Content = command }, PanelRow.Facts(facts) }
        });
    }

    internal void AddPlaces(JsonElement placed)
    {
        var places = placed[1].EnumerateArray().ToArray();
        int count = placed[0].GetInt32();
        List<UIElement> rows = [.. places.Select(static place => Entry(new TextBlock { Text = place[1].GetString() ?? "Unknown cell", TextWrapping = TextWrapping.Wrap }, "Reference " + Id(place[0])))];
        if (count == 0) rows.Add(PanelRow.Note("No placements in this master."));
        else if (count > places.Length) rows.Add(PanelRow.Note($"and {count - places.Length:N0} more"));
        View.Children.Add(new PanelSection($"Where placed ({count:N0})", folds: true, open: false, [.. rows]));
    }

    /// <summary>Adds a section of links to other documents or pages, the open one marked.</summary>
    internal void AddLinks(string title, IEnumerable<(string Name, string Detail, Action Open, bool IsOpen)> links)
    {
        UIElement[] rows = [.. links.Select(Link)];
        if (rows.Length == 0) return;
        var list = new StackPanel();
        foreach (var row in rows) list.Children.Add(row);
        View.Children.Add(new PanelSection(title, list));
    }

    internal void AddSource(params (string Label, string Value)[] facts) => View.Children.Add(new PanelSection("Source details", folds: true, open: false, PanelRow.Facts(facts)));

    private static UIElement Link((string Name, string Detail, Action Open, bool IsOpen) link)
    {
        var name = new HyperlinkButton
        {
            Content = new TextBlock { Text = link.Name, TextWrapping = TextWrapping.Wrap }, Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"]
        };
        name.Click += (_, _) => link.Open();
        var row = new Border { Padding = new Thickness(0, 1, 0, 5), Child = Entry(name, link.Detail) };
        if (!link.IsOpen) return row;
        return new Border
        {
            Margin = new Thickness(-WorkspaceMetrics.Inset, 0, -WorkspaceMetrics.Inset, 0), Padding = new Thickness(9, 0, 12, 0), BorderThickness = new Thickness(3, 0, 0, 0), Child = row
        }.Paint(Border.BorderBrushProperty, "AccentFillColorDefaultBrush").Paint(Border.BackgroundProperty, "ExploreSelectionBrush");
    }

    private static StackPanel Entry(FrameworkElement name, string detail) => new()
    {
        Margin = new Thickness(0, 0, 0, -1),
        Children = { name, new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] } }
    };
}
