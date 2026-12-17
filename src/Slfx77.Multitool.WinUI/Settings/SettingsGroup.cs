// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Settings that belong together: a heading over one block of rows.</summary>
public sealed partial class SettingsGroup : UserControl
{
    private readonly StackPanel _rows = new();
    private readonly List<SettingsRow> _all = [];

    /// <summary>Creates a group.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationId">The stable automation identity.</param>
    /// <param name="name">Reads the heading.</param>
    /// <param name="scope">Reads what the group applies to, or null when that is every application.</param>
    /// <param name="rows">The first rows.</param>
    public SettingsGroup(LocalizationController localization, string automationId, Func<IStringCatalog, string> name,
        Func<IStringCatalog, string>? scope = null, params SettingsRow[] rows)
        : this(Heading(localization, name), automationId, rows)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (scope is null)
        {
            return;
        }
        var line = SettingsRow.Line();
        localization.Bind(line, TextBlock.TextProperty, scope);
        Head.Children.Add(line);
    }

    internal SettingsGroup(TextBlock heading, string automationId, params SettingsRow[] rows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        AutomationProperties.SetAutomationId(this, automationId);
        heading.FontSize = 16;
        heading.FontWeight = FontWeights.SemiBold;
        heading.LineHeight = 23;
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        Head.Children.Add(heading);
        var block = new Border
        {
            Style = (Style)Application.Current.Resources["WorkspaceCardStyle"],
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(5),
            Child = _rows
        };
        Content = new StackPanel { Spacing = 8, Children = { Head, block } };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        foreach (var row in rows)
        {
            Add(row);
        }
    }

    /// <summary>The rows in order.</summary>
    public IReadOnlyList<SettingsRow> Rows => _all;

    private StackPanel Head { get; } = new() { Orientation = Orientation.Horizontal, Spacing = 15 };

    /// <summary>Adds a row at the end.</summary>
    /// <param name="row">The setting.</param>
    public void Add(SettingsRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        _all.Add(row);
        Add((UIElement)row);
    }

    /// <summary>Adds a whole block, such as an application's older card, below the rows.</summary>
    internal void Add(UIElement block)
    {
        if (_rows.Children.Count > 0)
        {
            _rows.Children.Add(new Border { Height = 1 }.Paint(Border.BackgroundProperty, "CardBorderBrush"));
        }
        _rows.Children.Add(block);
    }

    private static TextBlock Heading(LocalizationController localization, Func<IStringCatalog, string> name)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(name);
        var heading = new TextBlock { TextWrapping = TextWrapping.Wrap };
        localization.Bind(heading, TextBlock.TextProperty, name);
        return heading;
    }
}
