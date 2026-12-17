// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Keep the label and input edges shared across both source rows and the manual check.
    private static Grid HashField(string caption, FrameworkElement field, Button? command = null)
    {
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
        line.ColumnDefinitions.Add(new ColumnDefinition());
        var label = Label(caption, "ExploreMetadataStyle");
        label.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(label);
        AutomationProperties.SetLabeledBy(field, label);
        Grid.SetColumn(field, 1);
        line.Children.Add(field);
        if (command != null)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(command, 2);
            line.Children.Add(command);
        }
        return line;
    }

    private static Border HashRank(ReviewCandidate? item, Action<string> accept)
    {
        var row = new Grid { ColumnSpacing = 8 };
        foreach (var width in new[] { 0, 64, 64, 78 })
        {
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width)
            });
        }
        void Add(int column, FrameworkElement field)
        {
            field.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(field, column);
            row.Children.Add(field);
        }
        string style = item is null ? "BodyStrongTextBlockStyle" : "BodyTextBlockStyle";
        Add(0, Label(item?.Name ?? "Candidate", style));
        Add(1, Label(item?.Score.ToString(CultureInfo.InvariantCulture) ?? "Score", style));
        Add(2, Label(item?.Length.ToString(CultureInfo.InvariantCulture) ?? "Length", style));
        if (item is not null)
        {
            var button = Command("Accept", () => accept(item.Name));
            AutomationProperties.SetName(button, $"Accept {item.Name}");
            Add(3, button);
        }
        return new Border
        {
            Padding = new Thickness(8, item is null ? 7 : 3, 8, item is null ? 7 : 3),
            BorderBrush = (Brush)Application.Current.Resources["ExploreDividerBrush"],
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = item is null ? (Brush)Application.Current.Resources["ExploreHeaderBrush"] : null,
            Child = row
        };
    }

    // Show only pending keys, in the existing ranked order. Filtering the picker must
    // never rebuild the review session or change which candidate is being inspected.
    private static async Task<string?> PickPendingHashAsync(XamlRoot root, ReviewQueue source,
        List<string> keys, int current)
    {
        var term = new TextBox { PlaceholderText = "Search hashes, files or names" };
        AutomationProperties.SetName(term, term.PlaceholderText);
        AutomationProperties.SetAutomationId(term, "Nmt.Hash.Filter");
        var types = keys.Select(k => source.Rows[k].Type).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var type = Options("Nmt.Hash.Type", "Filter by type", ["All types", .. types]);
        var summary = Label("", "ExploreMetadataStyle");
        var rows = new ListView { MaxHeight = 290, SelectionMode = ListViewSelectionMode.Single };
        AutomationProperties.SetAutomationId(rows, "Nmt.Hash.Pending");
        AutomationProperties.SetName(rows, "Pending hashes");
        var dialog = new ContentDialog
        {
            Title = "Pending hashes",
            Content = Column(term, type, summary, rows),
            XamlRoot = root,
            PrimaryButtonText = "Go to hash",
            CloseButtonText = "Cancel"
        };
        string[] matches = [];
        void Filter()
        {
            var query = term.Text.Trim();
            bool Found(string text) => text.Contains(query, StringComparison.OrdinalIgnoreCase);
            bool Match(string key)
            {
                var item = source.Rows[key];
                return (type.SelectedIndex <= 0 ||
                        string.Equals(item.Type, types[type.SelectedIndex - 1], StringComparison.OrdinalIgnoreCase))
                    && (query.Length == 0 || Found(key) || item.Files.Any(Found) || item.Candidates.Any(c => Found(c.Name)));
            }
            matches = keys.Where(Match).ToArray();
            summary.Text = matches.Length == 0 ? "No matching hashes" : $"{matches.Length} of {keys.Count} pending";
            rows.ItemsSource = matches.Select(key =>
            {
                var item = source.Rows[key];
                string file = item.Files.FirstOrDefault() ?? "No source files listed";
                return $"{key}   ·   {item.Type}   ·   {item.Candidates.Length} candidates\n{file}";
            }).ToArray();
            rows.SelectedIndex = matches.Length == 0 ? -1 : Math.Max(0, Array.IndexOf(matches, keys[current]));
            dialog.IsPrimaryButtonEnabled = rows.SelectedIndex >= 0;
        }
        rows.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = rows.SelectedIndex >= 0;
        term.TextChanged += (_, _) => Filter();
        type.SelectionChanged += (_, _) => Filter();
        dialog.Opened += (_, _) =>
        {
            if (rows.SelectedItem is { } selected)
            {
                rows.ScrollIntoView(selected);
            }
            term.Focus(FocusState.Programmatic);
        };
        Filter();
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary && rows.SelectedIndex >= 0 ? matches[rows.SelectedIndex] : null;
    }
}
