// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Shows the container a browser is currently inside, with a command to go up one level.</summary>
/// <remarks>
///     The application owns the hierarchy: it sets <see cref="Location" /> after entering a folder or archive and
///     answers <see cref="UpRequested" />. An empty location is the source root, where the bar takes no space.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class BrowserLocationBar : UserControl
{
    private readonly TextBlock _location = new()
    {
        MinWidth = 0, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        FontWeight = FontWeights.SemiBold
    };

    private readonly Button _up = new()
    {
        Content = new FontIcon { Glyph = "", FontSize = 14 }, MinWidth = 0, Width = 36, Height = 32,
        Padding = new Thickness(0)
    };

    /// <summary>Creates the retained native bar, hidden until a location is set.</summary>
    public BrowserLocationBar()
    {
        MinWidth = 0;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var row = new Grid { ColumnSpacing = 8, MinWidth = 0 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(_up);
        Grid.SetColumn(_location, 1);
        row.Children.Add(_location);
        Content = row;
        Visibility = Visibility.Collapsed;
        AutomationProperties.SetAutomationId(_up, "Browser.Up");
        var caption = SharedStrings.Create().GetString("Browser.Up");
        AutomationProperties.SetName(_up, caption);
        ToolTipService.SetToolTip(_up, caption);
        _up.Click += OnUpClick;
    }

    /// <summary>The entered container's display path; empty at the source root, which hides the bar.</summary>
    public string Location
    {
        get => _location.Text;
        set
        {
            var text = value ?? string.Empty;
            _location.Text = text;
            ToolTipService.SetToolTip(_location, text.Length == 0 ? null : text);
            Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Raised on the UI thread when the user asks to leave the current container.</summary>
    public event EventHandler? UpRequested;

    /// <summary>Uses the window's language owner for the Up command's name and tooltip.</summary>
    /// <param name="localization">The existing window display controller.</param>
    /// <exception cref="ArgumentNullException">The controller is null.</exception>
    public void Initialize(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        Bind(AutomationProperties.NameProperty, localization);
        Bind(ToolTipService.ToolTipProperty, localization);
    }

    private void Bind(DependencyProperty property, LocalizationController localization)
    {
        localization.Bind(_up, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)
                .GetString("Browser.Up"));
    }

    private void OnUpClick(object sender, RoutedEventArgs args) => UpRequested?.Invoke(this, EventArgs.Empty);
}
