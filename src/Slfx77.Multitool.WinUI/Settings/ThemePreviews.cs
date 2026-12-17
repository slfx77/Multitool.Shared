// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>The theme choice as three small windows, backed by the selector the compact Settings page shows.</summary>
internal static class ThemePreviews
{
    internal static Grid Create(ComboBox source, LocalizationController localization, out Action synchronize)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        source.Visibility = Visibility.Collapsed;
        grid.Children.Add(source);
        var style = (Style)Application.Current.Resources["WorkspacePictureChoiceStyle"];
        List<RadioButton> choices = [];
        foreach (ComboBoxItem item in source.Items)
        {
            int index = choices.Count;
            string mode = item.Tag?.ToString() ?? string.Empty;
            var name = new TextBlock { FontSize = 13, LineHeight = 18.5, VerticalAlignment = VerticalAlignment.Center };
            SettingsTextBinding.Bind(localization, name, TextBlock.TextProperty, "Settings." + mode);
            var choice = new RadioButton { Style = style, GroupName = "Settings.Theme", Content = ThemePicture.Create(mode), Tag = name };
            SettingsTextBinding.Bind(localization, choice, AutomationProperties.NameProperty, "Settings." + mode);
            AutomationProperties.SetAutomationId(choice, "Settings.Preview." + mode);
            choice.Checked += (_, _) => source.SelectedIndex = index;
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(choice, index);
            grid.Children.Add(choice);
            choices.Add(choice);
        }
        void Sync()
        {
            for (int i = 0; i < choices.Count; i++)
            {
                if (source.SelectedIndex == i)
                {
                    choices[i].IsChecked = true;
                }
                choices[i].IsEnabled = source.IsEnabled;
            }
        }
        source.SelectionChanged += (_, _) => Sync();
        // A collapsed ComboBox can finish initialization before it raises enabled-state changes.
        synchronize = Sync;
        grid.Loaded += (_, _) => Sync();
        Sync();
        return grid;
    }
}
