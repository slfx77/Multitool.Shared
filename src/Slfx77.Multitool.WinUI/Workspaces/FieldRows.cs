// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The paths and choices at the top of a page, in one label column. Empty, it takes no space.</summary>
internal sealed partial class FieldRows : StackPanel
{
    private const double LabelWidth = 96;
    private readonly string _automationPrefix;
    private readonly LocalizationController _localization;

    internal FieldRows(LocalizationController localization, string automationPrefix)
    {
        (_localization, _automationPrefix) = (localization, automationPrefix);
        Style = (Style)Application.Current.Resources["WorkspaceFieldsStyle"];
        Visibility = Visibility.Collapsed;
        Result.Visibility = Visibility.Collapsed;
        Result.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => Result.Visibility = Result.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed);
        AutomationProperties.SetLiveSetting(Result, AutomationLiveSetting.Polite);
        Children.Add(Result);
    }

    /// <summary>One short line under the fields; empty, it takes no space.</summary>
    internal TextBlock Result { get; } = PanelRow.Note(string.Empty);

    /// <summary>Appends a line: its label, the control that takes the width, and the commands after it.</summary>
    internal FrameworkElement Add(string id, Func<IStringCatalog, string> label, FrameworkElement control, FrameworkElement[] commands)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(commands);
        var row = new Grid { MinHeight = WorkspaceMetrics.ControlHeight, ColumnSpacing = WorkspaceMetrics.Gap };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelWidth + 2) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        var name = new TextBlock
        {
            Style = (Style)Application.Current.Resources["BodyTextBlockStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        }.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        _localization.Bind(name, TextBlock.TextProperty, label);
        _localization.Bind(control, AutomationProperties.NameProperty, label);
        AutomationProperties.SetAutomationId(control, $"{_automationPrefix}.{id}");
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        row.Children.Add(name);
        row.Children.Add(control);
        foreach (var command in commands)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            command.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(command, row.ColumnDefinitions.Count - 1);
            row.Children.Add(command);
        }

        Children.Insert(Children.Count - 1, row);
        Visibility = Visibility.Visible;
        return row;
    }
}
