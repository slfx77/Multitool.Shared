// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A few live figures in equal columns over a page's table, each under its name.</summary>
public sealed partial class MetricStrip : UserControl
{
    private const string Missing = "\u2014";
    private readonly LocalizationController _localization;
    private readonly string _automationPrefix;
    private readonly Grid _grid = new();
    private readonly Dictionary<string, TextBlock> _values = [];

    /// <summary>Creates an empty strip; <see cref="Add" /> appends figures in display order.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public MetricStrip(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        (_localization, _automationPrefix) = (localization, automationPrefix);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new Border { Child = _grid, BorderThickness = new Thickness(0, 0, 0, 1) }
            .Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExplorePaneBrush");
    }

    /// <summary>Appends a figure without a value yet.</summary>
    /// <param name="id">The figure's stable identity, also used for automation.</param>
    /// <param name="name">Reads the localized name.</param>
    public void Add(string id, Func<IStringCatalog, string> name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(name);
        var label = new TextBlock { FontSize = 13, LineHeight = 19, TextTrimming = TextTrimming.CharacterEllipsis }.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        _localization.Bind(label, TextBlock.TextProperty, name);
        var value = new TextBlock { Text = Missing, FontSize = 19, LineHeight = 27, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        _localization.Bind(value, AutomationProperties.HelpTextProperty, name);
        AutomationProperties.SetAutomationId(value, $"{_automationPrefix}.{id}");
        var cell = new StackPanel { Spacing = 3, Padding = new Thickness(WorkspaceMetrics.Inset, 8, WorkspaceMetrics.Inset, 8), Children = { label, value } };
        Grid.SetColumn(cell, _grid.ColumnDefinitions.Count);
        _grid.ColumnDefinitions.Add(new ColumnDefinition());
        _grid.Children.Add(cell);
        _values.Add(id, value);
    }

    /// <summary>Shows a figure's value.</summary>
    /// <param name="id">The figure.</param>
    /// <param name="value">The formatted value, or null for none.</param>
    public void Show(string id, string? value) => _values[id].Text = string.IsNullOrEmpty(value) ? Missing : value;
}
