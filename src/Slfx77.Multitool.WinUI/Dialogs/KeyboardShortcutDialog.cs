// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Dialogs;

/// <summary>A localized entry from the host's shortcut registry. Keys are display text.</summary>
public sealed record ShortcutEntry(string Group, string Keys, string Action);

/// <summary>Builds the searchable shortcuts window without registering or changing the host's key bindings.</summary>
public static class KeyboardShortcutDialog
{
    private const double KeysShare = 0.36;

    /// <summary>Creates the window for the current language. The caller shows it.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="application">The application's name.</param>
    /// <param name="entries">The shortcuts in display order.</param>
    public static DialogFrame Create(LocalizationController localization, string application, IEnumerable<ShortcutEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(application);
        ArgumentNullException.ThrowIfNull(entries);

        var groups = entries.GroupBy(entry => entry.Group, StringComparer.Ordinal).ToArray();
        var frame = new DialogFrame(536, 648) { Caption = application, Title = Text("Shortcuts.Title") };
        AutomationProperties.SetAutomationId(frame, "Shortcuts");
        var search = new TextBox { PlaceholderText = Text("Shortcuts.Search"), MinWidth = 0 };
        AutomationProperties.SetAutomationId(search, "Shortcuts.Search");
        AutomationProperties.SetName(search, search.PlaceholderText);
        var sections = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = 0,
            ItemsSource = groups.Select(group => group.Key).Prepend(Text("Shortcuts.AllSections")).ToArray()
        };
        AutomationProperties.SetAutomationId(sections, "Shortcuts.Section");
        AutomationProperties.SetName(sections, Text("Shortcuts.Section"));
        Grid.SetColumn(sections, 1);
        frame.Top.Margin = new Thickness(0, 12, 0, 0);
        frame.Top.Children.Add(new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() },
            ColumnSpacing = 8,
            Children = { search, sections }
        });

        var results = new StackPanel { Padding = new Thickness(22, 0, 22, 14) };
        var scroll = new ScrollViewer { Content = results, IsTabStop = true };
        AutomationProperties.SetName(scroll, frame.Title);
        frame.Body.Children.Add(scroll);
        var close = frame.AddCommand(Text("Shortcuts.Close"), primary: true);
        close.Click += (_, _) => frame.Close();
        search.TextChanged += (_, _) => Refresh();
        sections.SelectionChanged += (_, _) => Refresh();
        search.Loaded += (_, _) => search.Focus(FocusState.Programmatic);
        Refresh();
        return frame;

        string Text(string key) => localization.Shared(key)(localization.Language.Catalog);

        void Refresh()
        {
            string query = Compact(search.Text);
            int count = 0;
            results.Children.Clear();
            for (int index = 0; index < groups.Length; index++)
            {
                if (sections.SelectedIndex > 0 && sections.SelectedIndex != index + 1)
                {
                    continue;
                }
                ShortcutEntry[] shown =
                [
                    .. groups[index].Where(entry => Compact(entry.Group + entry.Keys + entry.Action).Contains(query, StringComparison.OrdinalIgnoreCase))
                ];
                if (shown.Length == 0)
                {
                    continue;
                }
                results.Children.Add(Heading(groups[index].Key));
                for (int row = 0; row < shown.Length; row++)
                {
                    results.Children.Add(Row(shown[row], isLast: row == shown.Length - 1));
                }
                count += shown.Length;
            }
            if (count == 0)
            {
                results.Children.Add(new TextBlock { Text = Text("Shortcuts.Empty"), Margin = new Thickness(0, 14, 0, 0) });
            }
            frame.Status.Text = count == 1 ? Text("Shortcuts.Count.One") : localization.SharedFormat("Shortcuts.Count", count)(localization.Language.Catalog);
            scroll.ChangeView(null, 0, null, disableAnimation: true);
        }
    }

    private static TextBlock Heading(string text)
    {
        var heading = new TextBlock
        {
            Text = text,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            Margin = new Thickness(0, 14, 0, 6)
        }.Paint(TextBlock.ForegroundProperty, "ExploreAccentBrush");
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        return heading;
    }

    private static Border Row(ShortcutEntry entry, bool isLast)
    {
        var key = new Border
        {
            Child = new TextBlock { Text = entry.Keys, FontSize = 13, TextWrapping = TextWrapping.Wrap },
            Padding = new Thickness(7, 2, 7, 2),
            BorderThickness = new Thickness(1, 1, 1, 2),
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        }.Paint(Border.BackgroundProperty, "ControlFillColorDefaultBrush").Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        var action = new TextBlock { Text = entry.Action, FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(action, 1);
        return new Border
        {
            Child = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = new GridLength(KeysShare, GridUnitType.Star) },
                    new ColumnDefinition { Width = new GridLength(1 - KeysShare, GridUnitType.Star) }
                },
                ColumnSpacing = 12,
                Children = { key, action }
            },
            Padding = new Thickness(0, 7, 0, 7),
            BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1)
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }

    private static string Compact(string value) => string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
}
