// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Code;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Localization;
using Windows.UI.ViewManagement;
using WinRT;

namespace Slfx77.Multitool.WinUI.Records;

/// <summary>Draws one record as a title, a caption and sections of named values in a single aligned grid.</summary>
/// <remarks>
///     <para>
///         Use on the window's UI thread. The view is built in code and knows only <see cref="RecordDocument" />:
///         the host builds that plain model from its own data and handles <see cref="LinkInvoked" /> itself. Call
///         <see cref="Initialize" /> once before the first record is shown.
///     </para>
///     <para>
///         Every section starts with a heading band. Its rows share three columns (a glyph gutter, the names, the
///         values), so all values of a record start on one line. Every second visible row of a section is shaded,
///         and the shading is assigned again whenever a row opens or closes. A row with children shows a chevron
///         and is operated by one button spanning the row; its children are built on first expansion.
///     </para>
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class RecordView : UserControl
{
    private readonly SolidColorBrush _bandBrush = new() { Opacity = RecordRowBanding.RowBandOpacity };
    private readonly Style? _bodyStrongStyle;
    private readonly Style? _bodyStyle;
    private readonly Style? _captionStyle;
    private readonly SolidColorBrush _headerBrush = new() { Opacity = RecordRowBanding.SectionHeaderOpacity };
    private readonly StackPanel _layout = new() { Padding = new Thickness(12, 8, 12, 12) };
    private readonly ScrollViewer _scroll;
    private readonly SolidColorBrush _secondaryBrush = new();
    private readonly Style? _subtitleStyle;
    private readonly UISettings _systemColors = new();
    private readonly HashSet<string> _folded = new(StringComparer.Ordinal);
    private RecordDocument? _document;
    private bool _followsSystemColors;
    private LocalizationController? _localization;
    private RecordRowFactory? _rows;

    /// <summary>Creates an empty view with the platform's text styles and the current theme's band colors.</summary>
    public RecordView()
    {
        _subtitleStyle = FindStyle("SubtitleTextBlockStyle");
        _bodyStrongStyle = FindStyle("BodyStrongTextBlockStyle");
        _bodyStyle = FindStyle("BodyTextBlockStyle");
        _captionStyle = FindStyle("CaptionTextBlockStyle");
        _scroll = new ScrollViewer
        {
            Content = _layout,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Content = _scroll;
        RefreshThemeBrushes();
        ActualThemeChanged += OnActualThemeChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>Raised when a person invokes a field's link, by pointer, keyboard or assistive technology.</summary>
    /// <remarks>The view does not navigate. The host receives the field's own target object and decides.</remarks>
    public event EventHandler<RecordLinkInvokedEventArgs>? LinkInvoked;

    /// <summary>Whether the record's title and caption start the view. A page that names the record above turns this off.</summary>
    public bool ShowsHeading { get; set; } = true;

    /// <summary>The space around the record, for a pane with its own insets.</summary>
    public Thickness Inset
    {
        get => _layout.Padding;
        set => _layout.Padding = value;
    }

    /// <summary>Gets the title of the record on show, the view's accessible name when the host gives none.</summary>
    /// <summary>Finds the record a word of a script names, or null for a word that is no link. Set it before showing a record.</summary>
    public Func<string, CodeLink?>? CodeLinks { get; set; }

    /// <summary>Builds what opens under a row with <see cref="RecordField.HasDetail" />, such as a texture's picture, the first time it opens.</summary>
    public Func<RecordField, UIElement?>? Details { get; set; }

    internal string? DocumentTitle => _document?.Title;

    /// <summary>Binds the view's own text (section counts, the final row of a capped list) to the display language.</summary>
    /// <param name="localization">The window's localization owner; its catalog's culture formats the numbers.</param>
    /// <exception cref="ArgumentNullException">The owner is null.</exception>
    /// <exception cref="InvalidOperationException">A different owner was already given.</exception>
    public void Initialize(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (_localization is not null)
        {
            if (!ReferenceEquals(_localization, localization))
            {
                throw new InvalidOperationException("The record view already has a different localization owner.");
            }

            return;
        }

        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        _rows = new RecordRowFactory((_bodyStrongStyle, _bodyStyle, _captionStyle), _bandBrush, _headerBrush,
            _secondaryBrush, localization, target => LinkInvoked?.Invoke(this, new RecordLinkInvokedEventArgs(target)))
        {
            CodeLinks = word => CodeLinks?.Invoke(word),
            Details = field => Details?.Invoke(field)
        };
    }

    /// <summary>Replaces everything on show with one record, or clears the view.</summary>
    /// <param name="document">The record to draw, or null to show nothing.</param>
    /// <remarks>The view returns to its top. Rows that were expanded by hand start again from their defaults.</remarks>
    /// <exception cref="InvalidOperationException">A record is given before <see cref="Initialize" />.</exception>
    public void Show(RecordDocument? document)
    {
        var rows = document is null ? null : _rows ??
            throw new InvalidOperationException("The record view has no localization owner yet; call Initialize first.");
        _document = document;
        _layout.Children.Clear();
        if (document is null || rows is null)
        {
            return;
        }

        RefreshThemeBrushes();
        bool heading = ShowsHeading && document.Title.Length > 0;
        if (heading)
        {
            var title = new TextBlock
            {
                Text = document.Title,
                Style = _subtitleStyle,
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true
            };
            AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
            _layout.Children.Add(title);
        }

        if (ShowsHeading && !string.IsNullOrEmpty(document.Caption))
        {
            _layout.Children.Add(new TextBlock
            {
                Text = document.Caption,
                Style = _captionStyle,
                Foreground = _secondaryBrush,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true
            });
        }

        var grid = RecordRowFactory.CreateRecordGrid();
        grid.Margin = new Thickness(0, heading ? 8 : 0, 0, 0);
        foreach (var section in document.Sections)
        {
            rows.AddSection(grid, section, _folded);
        }

        _layout.Children.Add(grid);
        _scroll.ChangeView(null, 0, null, true);
    }

    /// <summary>Exposes the view as a named group that contains its headings, texts, links and expanders.</summary>
    /// <returns>The view's peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new RecordViewAutomationPeer(this);
    }

    /// <summary>Finds one of the platform's text styles in the application's resources.</summary>
    /// <param name="key">The style's resource key.</param>
    /// <returns>The style, or null when the application does not provide it; the text then keeps its defaults.</returns>
    private static Style? FindStyle(string key)
    {
        return Application.Current.Resources.TryGetValue(key, out var value) && value is Style style ? style : null;
    }

    /// <summary>Derives the band, heading and secondary text brushes from the theme the view is shown in.</summary>
    /// <remarks>The brushes are shared by every row, so changing their colors recolors the whole record at once.</remarks>
    private void RefreshThemeBrushes()
    {
        var primary = RecordThemeColors.Primary(this);
        _bandBrush.Color = primary;
        _headerBrush.Color = primary;
        _secondaryBrush.Color = RecordThemeColors.Secondary(this);
    }

    /// <summary>Follows a change of the window's or the system's theme.</summary>
    /// <param name="sender">This view.</param>
    /// <param name="args">The theme notification.</param>
    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        RefreshThemeBrushes();
    }

    /// <summary>
    ///     Follows a contrast theme switched while the view is shown, which changes the system colors without changing
    ///     the element's theme. The notification arrives off the UI thread, so the refresh is queued to it.
    /// </summary>
    /// <param name="sender">The system color settings.</param>
    /// <param name="args">Unused.</param>
    private void OnSystemColorsChanged(UISettings sender, object args)
    {
        DispatcherQueue.TryEnqueue(RefreshThemeBrushes);
    }

    /// <summary>Reads the theme again once the view is in a window, where its own theme is known, and follows the
    /// system colors while it stays there.</summary>
    /// <param name="sender">This view.</param>
    /// <param name="args">The mount notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (!_followsSystemColors)
        {
            _systemColors.ColorValuesChanged += OnSystemColorsChanged;
            _followsSystemColors = true;
        }

        RefreshThemeBrushes();
    }

    /// <summary>Stops following the system colors while the view is out of the window.</summary>
    /// <param name="sender">This view.</param>
    /// <param name="args">The unmount notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (_followsSystemColors)
        {
            _systemColors.ColorValuesChanged -= OnSystemColorsChanged;
            _followsSystemColors = false;
        }
    }
}
