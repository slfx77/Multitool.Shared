// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>One setting of a <see cref="SettingsGroup" />: an icon, its name with a short line, and its controls at the right.</summary>
/// <remarks>Controls that don't fit beside the name move below it.</remarks>
public sealed partial class SettingsRow : Panel
{
    private const double IconWidth = 22;
    private const double Gap = 14;
    private const double Side = 18;
    private const double Above = 15;
    private const double LeastHeight = 69;
    private const double LeastName = 170;
    private const double LeastStretch = 560;
    private readonly FontIcon _icon;
    private readonly StackPanel _names = new() { Spacing = 2 };
    private readonly FrameworkElement _control;
    private bool _below;

    /// <summary>Creates a setting.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationId">The stable automation identity.</param>
    /// <param name="glyph">The icon from the platform's icon font.</param>
    /// <param name="name">Reads the setting's name.</param>
    /// <param name="hint">Reads a short line below the name, or null.</param>
    /// <param name="control">The setting's controls, which name themselves.</param>
    public SettingsRow(LocalizationController localization, string automationId, string glyph, Func<IStringCatalog, string> name,
        Func<IStringCatalog, string>? hint, FrameworkElement control)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(control);
        AutomationProperties.SetAutomationId(this, automationId);
        _icon = new FontIcon { Glyph = glyph, FontSize = 20 };
        _control = control;
        var title = new TextBlock { FontSize = 14, LineHeight = 20, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap };
        localization.Bind(title, TextBlock.TextProperty, name);
        _names.Children.Add(title);
        if (hint is not null)
        {
            localization.Bind(Hint, TextBlock.TextProperty, hint);
            _names.Children.Add(Hint);
        }
        Children.Add(_icon);
        Children.Add(_names);
        Children.Add(control);
    }

    /// <summary>Gives the controls three fifths of the row, for a slider or a path.</summary>
    public bool Stretches { get; init; }

    /// <summary>Loads the setting's state when the page is initialized.</summary>
    public Func<CancellationToken, Task>? Initialize { get; init; }

    /// <summary>Refreshes the state when the page is shown again.</summary>
    public Func<CancellationToken, Task>? Refresh { get; init; }

    /// <summary>Drains the setting's accepted work before the page goes away.</summary>
    public Func<ValueTask>? Retire { get; init; }

    /// <summary>The short line below the name.</summary>
    internal TextBlock Hint { get; } = Line();

    /// <summary>Adds a line below the name.</summary>
    /// <param name="line">The line, made with <see cref="Line" />.</param>
    internal void AddLine(TextBlock line) => _names.Children.Add(line);

    /// <summary>A line of secondary text in the rows' one size.</summary>
    internal static TextBlock Line() =>
        new TextBlock { FontSize = 13, LineHeight = 18.5, TextWrapping = TextWrapping.Wrap, MaxWidth = 372, HorizontalAlignment = HorizontalAlignment.Left }
            .Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        var any = new Size(double.PositiveInfinity, double.PositiveInfinity);
        _icon.Measure(any);
        double width = double.IsInfinity(availableSize.Width) ? 972 : availableSize.Width;
        double room = Math.Max(0, width - 2 * Side - IconWidth - Gap);
        double beside = Math.Max(0, Stretches ? (room - Gap) * 0.6 : room - Gap - Math.Min(LeastName, room / 2));
        _control.Measure(Stretches ? new Size(beside, double.PositiveInfinity) : any);
        _below = Stretches ? room < LeastStretch : _control.DesiredSize.Width > beside;
        if (_below)
        {
            _control.Measure(new Size(room, double.PositiveInfinity));
        }
        double control = Stretches && !_below ? beside : _control.DesiredSize.Width;
        _names.Measure(new Size(_below ? room : Math.Max(0, room - Gap - control), double.PositiveInfinity));
        double height = _below ? _names.DesiredSize.Height + 10 + _control.DesiredSize.Height : Math.Max(_names.DesiredSize.Height, _control.DesiredSize.Height);
        return new Size(width, Math.Max(LeastHeight, height + 2 * Above));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        double left = Side + IconWidth + Gap, room = Math.Max(0, finalSize.Width - left - Side);
        double names = _names.DesiredSize.Height, control = _control.DesiredSize.Height;
        double top = _below ? Above : (finalSize.Height - names) / 2;
        double icon = _icon.DesiredSize.Height;
        _icon.Arrange(new Rect(Side, _below ? top + (names - icon) / 2 : (finalSize.Height - icon) / 2, IconWidth, icon));
        if (_below)
        {
            _names.Arrange(new Rect(left, top, room, names));
            _control.Arrange(new Rect(left, top + names + 10, Stretches ? room : Math.Min(room, _control.DesiredSize.Width), control));
            return finalSize;
        }
        double wide = Stretches ? (room - Gap) * 0.6 : _control.DesiredSize.Width;
        _names.Arrange(new Rect(left, top, Math.Max(0, room - Gap - wide), names));
        _control.Arrange(new Rect(left + room - wide, (finalSize.Height - control) / 2, wide, control));
        return finalSize;
    }
}
