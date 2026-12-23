// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The source line of the Explore pages: path and text commands, with the detected game and platform below.</summary>
/// <remarks>The labels share one column, so the game's name starts under the path. The application owns the operations.</remarks>
public sealed partial class SourceBar : UserControl
{
    private readonly LocalizationController _localization;
    private readonly TextBox _path = new() { IsReadOnly = true, MinWidth = 0 };
    private readonly WrappingRowPanel _commands = new() { HorizontalSpacing = WorkspaceMetrics.Gap, MinimumLeadingWidth = 180 };
    private readonly TextBlock _detected = new();
    private readonly WrappingRowPanel _detection = new() { HorizontalSpacing = WorkspaceMetrics.Gap };
    private readonly TextBlock _game = new();
    private readonly TextBlock _platform = new();
    private readonly TextBlock _detail = new();
    private readonly Border _badge = new();

    /// <summary>Creates the line without a source or commands.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="emptySourceKey">The application's text for an unopened source.</param>
    public SourceBar(LocalizationController localization, string emptySourceKey)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(emptySourceKey);
        _localization = localization;
        var resources = Application.Current.Resources;
        var label = new TextBlock { Style = (Style)resources["WorkspaceSourceTextStyle"] };
        _path.Style = (Style)resources["WorkspaceSourcePathStyle"];
        foreach (var text in new[] { _detected, _game })
        {
            text.Style = (Style)resources["WorkspaceSourceTextStyle"];
        }
        foreach (var text in new[] { label, _detected })
        {
            text.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        }
        _platform.Style = (Style)resources["CaptionTextBlockStyle"];
        _detail.Style = (Style)resources["ExploreMetadataStyle"];
        _detail.VerticalAlignment = VerticalAlignment.Center;
        _badge.Style = (Style)resources["WorkspaceBadgeStyle"];
        _badge.Child = _platform;
        foreach (var text in new[] { _game, _platform, _detail })
        {
            text.TextWrapping = TextWrapping.Wrap;
        }

        // Keep the same button instances, focus order and automation identities as the window resizes.
        label.VerticalAlignment = _detected.VerticalAlignment = VerticalAlignment.Top;
        label.Margin = new Thickness(0, 5, 0, 0);
        _commands.Children.Add(_path);
        _detection.Children.Add(_game);
        _detection.Children.Add(_badge);
        _detection.Children.Add(_detail);

        var grid = new Grid { Style = (Style)resources["WorkspaceSourceBarStyle"] };
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star) })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Place(grid, label, 0, 0);
        Place(grid, _commands, 0, 1);
        Place(grid, _detected, 1, 0);
        Place(grid, _detection, 1, 1);

        localization.Bind(label, TextBlock.TextProperty, catalog => Shared(catalog, "Explore.SourceLabel"));
        localization.Bind(_detected, TextBlock.TextProperty, catalog => Shared(catalog, "Explore.DetectedLabel"));
        localization.Bind(_path, TextBox.PlaceholderTextProperty, emptySourceKey);
        AutomationProperties.SetLabeledBy(_path, label);
        AutomationProperties.SetAutomationId(_path, "Explore.SourcePath");
        AutomationProperties.SetAutomationId(_game, "Explore.DetectedGame");
        AutomationProperties.SetAutomationId(_platform, "Explore.DetectedPlatform");
        SetDetection(null);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = grid;
    }

    /// <summary>The open source's exact path; empty shows the placeholder.</summary>
    public string SourcePath
    {
        get => _path.Text;
        set
        {
            _path.Text = value ?? string.Empty;
            ToolTipService.SetToolTip(_path, _path.Text.Length == 0 ? null : _path.Text);
        }
    }

    /// <summary>Shows the detected game, its platform badge and an optional detail such as the open plugin.</summary>
    /// <param name="game">The game, or null to hide the row.</param>
    /// <param name="platform">The badge's text, or null without a badge.</param>
    /// <param name="detail">A short text after the badge, or null.</param>
    public void SetDetection(string? game, string? platform = null, string? detail = null)
    {
        _game.Text = game ?? string.Empty;
        _platform.Text = platform ?? string.Empty;
        _detail.Text = detail ?? string.Empty;
        _badge.Visibility = Visible(platform);
        _detail.Visibility = Visible(detail);
        _detected.Visibility = _detection.Visibility = Visible(game);
    }

    /// <summary>Adds a text command at the right end, in call order.</summary>
    /// <param name="key">The caption's resource key.</param>
    /// <param name="automationId">The command's stable automation identity.</param>
    /// <param name="handler">The application's operation.</param>
    /// <param name="glyph">An icon to show instead of the caption, which is then the hover text: for Reload and Cancel.</param>
    /// <returns>The button; the application controls its state.</returns>
    public Button AddCommand(string key, string automationId, RoutedEventHandler? handler = null, string? glyph = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        var button = new Button { Style = (Style)Application.Current.Resources["WorkspaceSourceButtonStyle"] };
        AutomationProperties.SetAutomationId(button, automationId);
        if (glyph is null)
        {
            _localization.Bind(button, ContentControl.ContentProperty, key);
        }
        else
        {
            (button.Width, button.Padding, button.Content) = (30, new Thickness(0), new FontIcon { Glyph = glyph, FontSize = 14 });
            _localization.Bind(button, AutomationProperties.NameProperty, key);
            _localization.Bind(button, ToolTipService.ToolTipProperty, key);
        }
        if (handler is not null)
        {
            button.Click += handler;
        }
        _commands.Children.Add(button);
        return button;
    }

    private string Shared(IStringCatalog catalog, string key) =>
        SharedStrings.Create(catalog.Culture, _localization.Language.IsPseudoLocalized).GetString(key);

    private static Visibility Visible(string? text) =>
        string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;

    private static void Place(Grid grid, FrameworkElement child, int row, int column)
    {
        Grid.SetRow(child, row);
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }
}
