// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.System;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>A named color below the color fields of a <see cref="BackgroundPicker" />.</summary>
/// <param name="Name">The localized name.</param>
/// <param name="Color">The color.</param>
public sealed record BackgroundSwatch(string Name, Color Color);

/// <summary>The controls of a preview background: a color or the user's own picture, with a sample in front of it.</summary>
/// <remarks>The application stores the choice, opens the picker and reads the picture; the control shows the state it is given.</remarks>
public sealed partial class BackgroundPicker : UserControl
{
    private const double FieldsWidth = 310;
    private readonly LocalizationController _localization;
    private readonly ComboBox _kind = new() { Width = 93, Height = WorkspaceMetrics.ControlHeight };
    private readonly Button _pick = new() { Width = 37, Height = WorkspaceMetrics.ControlHeight, Padding = new Thickness(6, 4, 6, 4) };
    private readonly TextBox _code = new() { Width = 80, Height = WorkspaceMetrics.ControlHeight, MaxLength = 7, MinWidth = 0 };
    private readonly Button _browse = new() { Height = WorkspaceMetrics.ControlHeight, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Button _default = new() { Width = 82, Height = WorkspaceMetrics.ControlHeight };
    private readonly ColorPicker _picker = new() { IsAlphaEnabled = false };
    private readonly SolidColorBrush _paint = new();
    private readonly Image _image = new() { Stretch = Stretch.UniformToFill };
    private readonly TextBlock _message;
    private readonly Grid _swatches = new() { ColumnSpacing = WorkspaceMetrics.Gap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly List<(Border Frame, Color Color)> _named = [];
    private readonly Color _standard;
    private bool _showing;

    /// <summary>Creates the controls at the default color.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationId">The stable automation identity of the setting.</param>
    /// <param name="standard">The color that Default brings back.</param>
    /// <param name="sample">What stands in front of the background, or null.</param>
    /// <param name="named">Colors that are one click away, or none.</param>
    public BackgroundPicker(LocalizationController localization, string automationId, Color standard, UIElement? sample,
        IReadOnlyList<BackgroundSwatch> named)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        ArgumentNullException.ThrowIfNull(named);
        _localization = localization;
        _standard = standard;
        foreach (string key in (string[])["Settings.Background.Color", "Settings.Background.Image"])
        {
            var item = new ComboBoxItem();
            localization.BindShared(item, ContentControl.ContentProperty, key);
            _kind.Items.Add(item);
        }
        _pick.Content = new Border { Height = 18, Width = 23, Background = _paint };
        _pick.Flyout = new Flyout { Content = _picker };
        Label(_kind, "Settings.Background.Kind", automationId + ".Kind");
        Label(_pick, "Settings.Background.Pick", automationId + ".Pick");
        Label(_code, "Settings.Background.Code", automationId + ".Code");
        Label(_browse, "Settings.Background.Browse", automationId + ".Browse");
        Label(_default, "Settings.Background.Default", automationId + ".Default");
        localization.BindShared(_browse, ContentControl.ContentProperty, "Settings.Background.Browse");
        localization.BindShared(_default, ContentControl.ContentProperty, "Settings.Background.Default");
        _message = SettingsRow.Line();
        _message.FontSize = 12;
        _message.Margin = new Thickness(0, 6, 0, 0);
        _message.HorizontalAlignment = HorizontalAlignment.Right;
        _message.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_message, AutomationLiveSetting.Polite);

        var line = new Grid { ColumnSpacing = WorkspaceMetrics.Gap };
        foreach (var width in (GridLength[])[GridLength.Auto, GridLength.Auto, new(1, GridUnitType.Star), GridLength.Auto])
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        foreach (var (control, column) in ((FrameworkElement, int)[])[(_kind, 0), (_pick, 1), (_code, 2), (_browse, 1), (_default, 3)])
        {
            Grid.SetColumn(control, column);
            line.Children.Add(control);
        }
        Grid.SetColumnSpan(_browse, 2);
        AddSwatches(named);
        AutomationProperties.SetAutomationId(_swatches, automationId + ".Named");
        var fields = new StackPanel { Width = FieldsWidth, VerticalAlignment = VerticalAlignment.Center, Children = { line, _swatches, _message } };
        var stage = new Grid { Width = 128, Height = 102, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Background = _paint, Children = { _image } }
            .Paint(Grid.BorderBrushProperty, "CardBorderBrush");
        if (sample is not null)
        {
            stage.Children.Add(sample);
        }
        Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Children = { fields, stage } };

        _kind.SelectionChanged += (_, _) =>
        {
            ShowKind();
            if (!_showing)
            {
                KindChanged?.Invoke(this, EventArgs.Empty);
            }
        };
        _browse.Click += (_, _) => BrowseRequested?.Invoke(this, EventArgs.Empty);
        _default.Click += (_, _) => Choose(_standard);
        _picker.ColorChanged += (_, args) => Choose(args.NewColor);
        _code.LostFocus += (_, _) => ReadCode();
        _code.KeyDown += (_, args) =>
        {
            if (args.Key != VirtualKey.Enter)
            {
                return;
            }
            ReadCode();
            args.Handled = true;
        };
        Show(_standard);
    }

    /// <summary>The color behind the previews while no picture is chosen.</summary>
    public Color Color { get; private set; }

    /// <summary>Whether the user's picture is chosen instead of a color.</summary>
    public bool UsesImage => _kind.SelectedIndex == 1;

    /// <summary>Raised when the user changed the color.</summary>
    public event EventHandler<Color>? ColorChanged;

    /// <summary>Raised when the user switched between the color and the picture.</summary>
    public event EventHandler? KindChanged;

    /// <summary>Raised when the user wants to choose a picture.</summary>
    public event EventHandler? BrowseRequested;

    /// <summary>Shows a saved color.</summary>
    /// <param name="color">The color.</param>
    public void Show(Color color)
    {
        _showing = true;
        _kind.SelectedIndex = 0;
        Set(color);
        _showing = false;
    }

    /// <summary>Shows a picture and its name.</summary>
    /// <param name="image">The picture.</param>
    /// <param name="name">The file's name.</param>
    public void Show(ImageSource image, string name)
    {
        _showing = true;
        _image.Source = image;
        _kind.SelectedIndex = 1;
        ShowMessage(name);
        _showing = false;
    }

    /// <summary>Shows the picture's name, or why it can't be used.</summary>
    /// <param name="text">A short localized line, or an empty text.</param>
    public void ShowMessage(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _message.Text = text;
        _message.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Choose(Color color)
    {
        if (_showing)
        {
            return;
        }
        Show(color);
        ShowMessage(string.Empty);
        ColorChanged?.Invoke(this, color);
    }

    private void Set(Color color)
    {
        Color = _paint.Color = color;
        _code.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        if (!_picker.Color.Equals(color))
        {
            _picker.Color = color;
        }
        foreach (var (frame, own) in _named)
        {
            if (own.Equals(color))
            {
                frame.Paint(Border.BorderBrushProperty, "AccentFillColorDefaultBrush");
            }
            else
            {
                frame.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            }
        }
        ShowKind();
    }

    private void ShowKind()
    {
        bool image = UsesImage;
        _pick.Visibility = _code.Visibility = image ? Visibility.Collapsed : Visibility.Visible;
        _swatches.Visibility = image || _named.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _browse.Visibility = _image.Visibility = image ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ReadCode()
    {
        string text = _code.Text.Trim().TrimStart('#');
        if (text.Length == 6 && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint code))
        {
            var color = Color.FromArgb(255, (byte)(code >> 16), (byte)(code >> 8), (byte)code);
            if (!color.Equals(Color))
            {
                Choose(color);
            }
        }
        else
        {
            Set(Color);
        }
    }

    private void AddSwatches(IReadOnlyList<BackgroundSwatch> named)
    {
        for (int i = 0; i < named.Count; i++)
        {
            var swatch = named[i];
            var button = new Button
            {
                Height = 28,
                MinWidth = 0,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = new Border { Background = new SolidColorBrush(swatch.Color), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) }
                    .Paint(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush")
            };
            AutomationProperties.SetName(button, swatch.Name);
            ToolTipService.SetToolTip(button, swatch.Name);
            button.Click += (_, _) => Choose(swatch.Color);
            var frame = new Border { Margin = new Thickness(-3), Padding = new Thickness(1), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(6), Child = button };
            _named.Add((frame, swatch.Color));
            _swatches.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(frame, i);
            _swatches.Children.Add(frame);
        }
        _localization.BindShared(_swatches, AutomationProperties.NameProperty, "Settings.Background.Named");
    }

    private void Label(FrameworkElement control, string key, string automationId)
    {
        _localization.BindShared(control, AutomationProperties.NameProperty, key);
        AutomationProperties.SetAutomationId(control, automationId);
    }
}
