// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A zoom command of a map.</summary>
public enum MapZoom
{
    /// <summary>One step out.</summary>
    Out,

    /// <summary>One step in.</summary>
    In,

    /// <summary>One picture pixel on one screen pixel.</summary>
    Actual,

    /// <summary>The whole map in its pane.</summary>
    Fit
}

/// <summary>A map's scale and its zoom commands, for the right end of the bar over the map.</summary>
public sealed partial class ZoomBar : UserControl
{
    private readonly LocalizationController _localization;
    private readonly TextBlock _scale = PanelRow.Note(string.Empty);

    /// <summary>Creates the commands.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    /// <param name="showsActual">Whether the map has an actual size, as a map that is one picture does.</param>
    public ZoomBar(LocalizationController localization, string automationPrefix, bool showsActual = false)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        (_scale.MinWidth, _scale.TextAlignment, _scale.VerticalAlignment) = (35, TextAlignment.Center, VerticalAlignment.Center);
        AutomationProperties.SetAutomationId(_scale, automationPrefix + ".Scale");
        localization.Bind(_scale, TextBlock.TextProperty, _ => Text);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap, Children = { _scale } };
        foreach (var (zoom, key, glyph) in new (MapZoom, string, string?)[]
                 { (MapZoom.Out, "Map.ZoomOut", "\uE71F"), (MapZoom.In, "Map.ZoomIn", "\uE8A3"), (MapZoom.Actual, "Map.ActualSize", null), (MapZoom.Fit, "Map.Fit", "\uE740") })
        {
            if (zoom == MapZoom.Actual && !showsActual)
            {
                continue;
            }
            var button = new Button();
            if (glyph is null)
            {
                localization.BindShared(button, ContentControl.ContentProperty, key);
            }
            else
            {
                button.Content = new FontIcon { Glyph = glyph, FontSize = 14 };
                button.Style = (Style)Application.Current.Resources["WorkspaceIconButtonStyle"];
            }
            localization.BindShared(button, AutomationProperties.NameProperty, key);
            if (glyph is not null)
            {
                localization.BindShared(button, ToolTipService.ToolTipProperty, key);
            }
            AutomationProperties.SetAutomationId(button, automationPrefix + "." + zoom);
            button.Click += (_, _) => Requested?.Invoke(this, zoom);
            row.Children.Add(button);
        }
        IsTabStop = false;
        Content = row;
    }

    /// <summary>The scale the map is drawn at; 1 is the actual size, and not a number leaves the text out while nothing is drawn.</summary>
    public double Zoom
    {
        get;
        set
        {
            field = value;
            _scale.Text = Text;
            _scale.Visibility = double.IsNaN(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    } = 1;

    /// <summary>Raised for every command. The application changes its view and then sets <see cref="Zoom" />.</summary>
    public event EventHandler<MapZoom>? Requested;

    private string Text => double.IsNaN(Zoom) ? string.Empty : Zoom.ToString("P0", _localization.Language.Culture);
}
