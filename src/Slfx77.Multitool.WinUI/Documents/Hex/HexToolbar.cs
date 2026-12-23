// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The row of AWE Contents' controls above the hex view: the view mode and text encoding selectors, Previous and
///     Next page, the Go to offset box with Go, and Cancel.
/// </summary>
/// <remarks>
///     <para>
///         Ported from Shared AssetContentView, the Contents view AWE hosts: its selectors (Hex or Text; UTF-8, UTF-16
///         LE, UTF-16 BE or Latin-1, from <see cref="HexToolbarChoices" />), the E76B and E76C page buttons, the offset
///         box that takes a decimal or 0x offset, Go and Cancel, with AWE's automation id suffixes and captions. AWE's
///         three rows become one row in Shared's <see cref="ResponsiveCommandPanel" />, which wraps it in a narrow
///         pane; the page buttons and the offset box with Go wrap as pairs. AWE's search row moved to the search bar
///         (<see cref="HexSearchPanel" />).
///     </para>
///     <para>
///         The toolbar only reports intents. The view reads <see cref="OffsetText" /> through HexOffsetInput with the
///         layout's offset base, so the box takes and shows the offsets the offset column shows: from the base through
///         the base plus the source's length, which is 0 through the length for a source without a base. A refused
///         offset settles AssetContent.InvalidOffset on the status line, as AWE showed it, or
///         HexView.InvalidOffsetRange for a source with a base. Enter in the offset box reaches the view through its
///         key table, so the toolbar handles no key itself. Setting <see cref="Mode" /> or <see cref="Encoding" />
///         raises nothing; only the user's choice raises <see cref="ModeChanged" /> or <see cref="EncodingChanged" />.
///         Every member may be called before <see cref="Initialize" />; captions and names apply from then on. Use on
///         the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexToolbar : UserControl
{
    /// <summary>The Previous page glyph (AWE: Segoe Fluent Icons ChevronLeft).</summary>
    private const string PreviousGlyph = "\uE76B";

    /// <summary>The Next page glyph (AWE: Segoe Fluent Icons ChevronRight).</summary>
    private const string NextGlyph = "\uE76C";

    /// <summary>The page glyphs' size (AWE).</summary>
    private const double GlyphSize = 14;

    /// <summary>The longest offset text AWE accepted.</summary>
    private const int MaximumOffsetLength = 32;

    /// <summary>The gap inside the page and offset pairs (AWE's column spacing).</summary>
    private const double PairSpacing = 6;

    /// <summary>The unit's name beside the 38 px the platform keeps for the arrow.</summary>
    private const double FormatWidth = 74;

    private readonly Button _cancel = new() { MinWidth = 0 };
    private readonly ComboBox _encoding = new() { MinWidth = 120 };
    private readonly Button _go = new() { MinWidth = 0 };
    private readonly ComboBox _mode = new() { MinWidth = 110 };

    private readonly Button _next = new()
    {
        MinWidth = 0,
        Content = new FontIcon { Glyph = NextGlyph, FontSize = GlyphSize }
    };

    /// <summary>
    ///     The offset box: room for its hint and a 16-digit 0x offset, kept as the box is typed in; in a toolbar too
    ///     narrow for that beside Go it takes the room left (HexNarrowFit.OffsetBoxWidthFor).
    /// </summary>
    private readonly TextBox _offset = new()
    {
        Width = HexNarrowFit.OffsetBoxDefault,
        MaxLength = MaximumOffsetLength
    };

    private readonly Button _previous = new()
    {
        MinWidth = 0,
        Content = new FontIcon { Glyph = PreviousGlyph, FontSize = GlyphSize }
    };

    private readonly bool _document;
    private readonly ComboBox _offsetFormat = new()
    {
        MinWidth = 0,
        Width = FormatWidth,
        Padding = new Thickness(8, 3, 0, 4)
    };
    private bool _hexadecimal;
    private long _shownOffset;
    private long _shownBase;

    internal bool ShowAscii { get; private set; } = true;
    internal event EventHandler? ColumnsChanged;

    private readonly TextBlock _viewLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _encodingLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _offsetLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    internal Button CancelCommand => _cancel;

    private AssetContentEncoding _encodingValue;
    private bool _initialized;
    private HexViewMode _modeValue;
    private bool _selecting;

    /// <summary>
    ///     Builds the row with Hex and UTF-8 selected and every command off; it is named by <see cref="Initialize" />.
    /// </summary>
    public HexToolbar(bool alignBrowserCommands = false, bool document = false)
    {
        _document = document;
        _hexadecimal = document;
        if (document)
        {
            _mode.Items.Add(new ComboBoxItem { Tag = HexViewMode.Hex });
        }
        foreach (var choice in HexToolbarChoices.Modes)
        {
            _mode.Items.Add(new ComboBoxItem { Tag = choice.Mode });
        }

        foreach (var choice in HexToolbarChoices.Encodings)
        {
            _encoding.Items.Add(new ComboBoxItem { Tag = choice.Encoding });
        }

        Select(_mode, HexToolbarChoices.ModeIndex(_modeValue));
        Select(_encoding, HexToolbarChoices.EncodingIndex(_encodingValue));
        _offset.Text = document ? HexDocumentOffset.Format(0, 0, true) : HexOffsetInput.Format(0, offsetBase: 0);
        var row = new ResponsiveCommandPanel();
        if (!document)
        {
            row.Children.Add(_mode);
            row.Children.Add(_encoding);
        }
        if (alignBrowserCommands)
        {
            _offset.Width = double.NaN;
            row.Children.Add(_cancel);
            var commands = new StackPanel { Spacing = HexCommandColumns.Gap, MinWidth = 0 };
            commands.Children.Add(row);
            commands.Children.Add(HexCommandColumns.Pair(_previous, _next));
            commands.Children.Add(HexCommandColumns.Pair(_offset, _go));
            Content = commands;
        }
        else if (document)
        {
            Content = DocumentCommands();
        }
        else
        {
            row.Children.Add(Pair(_previous, _next));
            row.Children.Add(Pair(_offset, _go));
            row.Children.Add(_cancel);
            Content = row;
        }
        IsTabStop = false;
        _mode.SelectionChanged += OnModeSelected;
        _encoding.SelectionChanged += OnEncodingSelected;
        _previous.Click += (_, _) => PreviousRequested?.Invoke(this, EventArgs.Empty);
        _next.Click += (_, _) => NextRequested?.Invoke(this, EventArgs.Empty);
        _go.Click += (_, _) => GoRequested?.Invoke(this, EventArgs.Empty);
        _cancel.Click += (_, _) => CancelRequested?.Invoke(this, EventArgs.Empty);
        if (!alignBrowserCommands && !document)
        {
            SizeChanged += (_, _) => FitOffsetBox();
            _go.SizeChanged += (_, _) => FitOffsetBox();
        }
        SetCommandState(false, false, false, false);
    }

    // Keep display choices beside Search in the legend, leaving the address and paging row in place.
    private readonly TextBlock _viewCaption = new() { VerticalAlignment = VerticalAlignment.Center };
    internal Microsoft.UI.Xaml.Controls.Primitives.ToggleButton ViewOptions { get; } = new()
    {
        FontSize = 12,
        Padding = new Thickness(7, 2, 7, 3),
        MinWidth = 0,
        MinHeight = 26,
        VerticalAlignment = VerticalAlignment.Center
    };

    private Grid DocumentCommands()
    {
        var grid = new Grid { ColumnSpacing = 6 };
        var arrow = new FontIcon { FontSize = 10, Glyph = "\uE70D" };
        ViewOptions.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { _viewCaption, arrow }
        };
        void ShowOptions()
        {
            bool open = ViewOptions.IsChecked == true;
            arrow.Glyph = open ? "\uE70E" : "\uE70D";
            var state = open ? Visibility.Visible : Visibility.Collapsed;
            _viewLabel.Visibility = _mode.Visibility = _encodingLabel.Visibility = _encoding.Visibility = state;
        }
        ViewOptions.Checked += (_, _) => ShowOptions();
        ViewOptions.Unchecked += (_, _) => ShowOptions();
        ShowOptions();
        _viewLabel.Margin = _mode.Margin = _encodingLabel.Margin = _encoding.Margin = new Thickness(0, 6, 0, 0);
        _offset.Width = double.NaN;
        foreach (var control in new Control[] { _mode, _encoding, _offset, _go, _previous, _next })
        {
            control.MinWidth = 0;
            control.MinHeight = 32;
            control.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        _offset.FontFamily = new FontFamily("Consolas");
        _previous.Padding = _next.Padding = _go.Padding = new Thickness(4, 3, 4, 4);
        var address = new Grid { ColumnSpacing = 6 };
        address.ColumnDefinitions.Add(new ColumnDefinition());
        address.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _offsetFormat.Items.Add(new ComboBoxItem());
        _offsetFormat.Items.Add(new ComboBoxItem());
        _offsetFormat.SelectedIndex = 0;
        _offsetFormat.SelectionChanged += (_, _) =>
        {
            if (_offsetFormat.SelectedIndex < 0)
            {
                return;
            }
            _hexadecimal = _offsetFormat.SelectedIndex == 0;
            // Switching units re-displays the current position without requesting a read.
            _offset.Text = HexDocumentOffset.Format(_shownOffset, _shownBase, _hexadecimal);
        };
        address.Children.Add(_offset);
        Grid.SetColumn(_offsetFormat, 1);
        address.Children.Add(_offsetFormat);
        foreach (var child in new FrameworkElement[] { _offsetLabel, address, _go, _previous, _next,
                     _viewLabel, _mode, _encodingLabel, _encoding })
        {
            grid.Children.Add(child);
        }

        static void Cell(FrameworkElement child, int row, int column, int span = 1)
        {
            Grid.SetRow(child, row);
            Grid.SetColumn(child, column);
            Grid.SetColumnSpan(child, span);
        }
        int arranged = -1;
        void ArrangeCommands(double widthAvailable)
        {
            bool narrow = widthAvailable < 560;
            bool compact = widthAvailable <= 380;
            // The labels stand above when a 32-bit offset wouldn't fit beside them.
            bool tight = widthAvailable < 300;
            double labelWidth = tight ? 0 : compact ? 90 : narrow ? 104 : 80;
            int arrangement = tight ? 0 : (int)labelWidth;
            if (arranged == arrangement)
            {
                return;
            }
            arranged = arrangement;
            _previous.Margin = _next.Margin = new Thickness(0, narrow ? 6 : 0, 0, 0);
            // On a line of their own the page buttons are equally wide.
            _next.HorizontalAlignment = narrow && !tight ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            _next.MinWidth = narrow ? labelWidth : 0;
            _offsetFormat.Width = compact ? FormatWidth - 4 : FormatWidth;
            _offset.FontSize = _offsetFormat.FontSize = _go.FontSize = _previous.FontSize = _next.FontSize = compact ? 12 : 14;
            _encodingLabel.FontSize = _offsetLabel.FontSize = _viewLabel.FontSize = compact ? 12 : 13;
            _offset.Padding = compact ? new Thickness(4, 8, 4, 2) : new Thickness(10, 8, 10, 2);
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (var i = 0; i < (tight ? 7 : narrow ? 4 : 2); i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            double[] widths = narrow ? [labelWidth, 0, compact ? 44 : 60] : [labelWidth, 0, 104, 110, 110];
            foreach (var width in widths)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
            }
            _offsetLabel.Margin = new Thickness(0, 0, 0, tight ? 6 : 0);
            if (tight)
            {
                Cell(_offsetLabel, 0, 0, 3);
                Cell(address, 1, 0, 2);
                Cell(_go, 1, 2);
                Cell(_previous, 2, 0);
                Cell(_next, 2, 1);
                Cell(_viewLabel, 3, 0, 3);
                Cell(_mode, 4, 0, 3);
                Cell(_encodingLabel, 5, 0, 3);
                Cell(_encoding, 6, 0, 3);
                return;
            }
            // Keep both ways of moving through the file together, above the display settings.
            Cell(_offsetLabel, 0, 0);
            Cell(address, 0, 1);
            Cell(_go, 0, 2);
            Cell(_previous, narrow ? 1 : 0, narrow ? 0 : 3);
            Cell(_next, narrow ? 1 : 0, narrow ? 1 : 4, narrow ? 2 : 1);
            int displayRow = narrow ? 2 : 1;
            Cell(_viewLabel, displayRow, 0);
            Cell(_mode, displayRow, 1, narrow ? 2 : 1);
            Cell(_encodingLabel, narrow ? 3 : 1, narrow ? 0 : 2);
            Cell(_encoding, narrow ? 3 : 1, narrow ? 1 : 3, 2);
        }
        ArrangeCommands(560);
        grid.SizeChanged += (_, e) => ArrangeCommands(e.NewSize.Width);
        return grid;
    }

    /// <summary>Raised when the user picked another view mode.</summary>
    public event EventHandler<HexViewMode>? ModeChanged;

    /// <summary>Raised when the user picked another text encoding.</summary>
    public event EventHandler<AssetContentEncoding>? EncodingChanged;

    /// <summary>Raised when the user clicked Previous page.</summary>
    public event EventHandler? PreviousRequested;

    /// <summary>Raised when the user clicked Next page.</summary>
    public event EventHandler? NextRequested;

    /// <summary>Raised when the user clicked Go; the view reads <see cref="OffsetText" />.</summary>
    public event EventHandler? GoRequested;

    /// <summary>Raised when the user clicked Cancel; the view cancels its read and its search.</summary>
    public event EventHandler? CancelRequested;

    /// <summary>The selected view mode; setting it selects the mode and raises nothing.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a listed mode.</exception>
    public HexViewMode Mode
    {
        get => _modeValue;
        set
        {
            var index = HexToolbarChoices.ModeIndex(value);
            _modeValue = value;
            // The first two document layouts share the same byte navigator.
            if (_document && (value != HexViewMode.Hex || !ShowAscii))
            {
                index++;
            }
            Select(_mode, index);
        }
    }

    /// <summary>The selected text encoding; setting it selects the encoding and raises nothing.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a listed encoding.</exception>
    public AssetContentEncoding Encoding
    {
        get => _encodingValue;
        set
        {
            var index = HexToolbarChoices.EncodingIndex(value);
            _encodingValue = value;
            Select(_encoding, index);
        }
    }

    /// <summary>
    ///     The offset text for HexOffsetInput, including a hex prefix when that format is selected.
    /// </summary>
    public string OffsetText => _document ? HexDocumentOffset.Normalize(_offset.Text, _hexadecimal) : _offset.Text;

    /// <summary>Names the controls under the host's prefix and binds their captions, once.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">
    ///     The host's automation prefix; AWE's ids (.View, .Offset, .Go and so on) stay.
    /// </param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The toolbar was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_initialized)
        {
            throw new InvalidOperationException("The hex toolbar is already initialized.");
        }

        _initialized = true;
        if (_document)
        {
            HexViewStrings.BindChoice(localization, (ComboBoxItem)_mode.Items[0], "HexView.HexAndText");
            HexViewStrings.BindChoice(localization, (ComboBoxItem)_offsetFormat.Items[0], "AssetContent.Hex");
            HexViewStrings.BindChoice(localization, (ComboBoxItem)_offsetFormat.Items[1], "HexView.OffsetDecimal");
            HexViewStrings.Bind(localization, (ComboBoxItem)_offsetFormat.Items[0],
                ToolTipService.ToolTipProperty, "HexView.OffsetHexHint");
            HexViewStrings.Identify(localization, _offsetFormat, automationPrefix, "OffsetFormat", "HexView.OffsetFormat");
            HexViewStrings.Identify(localization, ViewOptions, automationPrefix, "ViewOptions", "AssetContent.View");
            HexViewStrings.Bind(localization, _viewCaption, TextBlock.TextProperty, "AssetContent.View");
            HexViewStrings.Bind(localization, _viewLabel, TextBlock.TextProperty, "AssetContent.View");
            HexViewStrings.Bind(localization, _encodingLabel, TextBlock.TextProperty, "AssetContent.Encoding");
            HexViewStrings.Bind(localization, _offsetLabel, TextBlock.TextProperty, "AssetContent.Offset");
            HexViewStrings.Bind(localization, _previous, ContentControl.ContentProperty, "AssetContent.Previous");
            HexViewStrings.Bind(localization, _next, ContentControl.ContentProperty, "AssetContent.Next");
        }
        for (var index = 0; index < HexToolbarChoices.Modes.Count; index++)
        {
            HexViewStrings.BindChoice(localization, (ComboBoxItem)_mode.Items[_document ? index + 1 : index],
                HexToolbarChoices.Modes[index].Key);
        }

        for (var index = 0; index < HexToolbarChoices.Encodings.Count; index++)
        {
            HexViewStrings.BindChoice(localization, (ComboBoxItem)_encoding.Items[index],
                HexToolbarChoices.Encodings[index].Key);
        }

        HexViewStrings.Identify(localization, _mode, automationPrefix, "View", "AssetContent.View");
        HexViewStrings.Identify(localization, _encoding, automationPrefix, "Encoding", "AssetContent.Encoding");
        HexViewStrings.Identify(localization, _previous, automationPrefix, "Previous", "AssetContent.Previous");
        HexViewStrings.Identify(localization, _next, automationPrefix, "Next", "AssetContent.Next");
        HexViewStrings.Identify(localization, _offset, automationPrefix, "Offset", "AssetContent.Offset");
        HexViewStrings.Identify(localization, _go, automationPrefix, "Go", "AssetContent.Go");
        HexViewStrings.Identify(localization, _cancel, automationPrefix, "Cancel", "AssetContent.Cancel");
        if (!_document)
        {
            HexViewStrings.Bind(localization, _offset, TextBox.PlaceholderTextProperty, "AssetContent.OffsetHint");
        }
        HexViewStrings.Bind(localization, _go, ContentControl.ContentProperty, "AssetContent.Go");
        HexViewStrings.Bind(localization, _cancel, ContentControl.ContentProperty, "AssetContent.Cancel");
    }

    /// <summary>
    ///     Shows the offset in the selected format with the layout's offset base added, as
    ///     the offset column shows it; text the user is typing in the box is kept.
    /// </summary>
    /// <param name="offset">The view's source offset.</param>
    /// <param name="offsetBase">The shown source's offset base; zero while no source is shown.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The offset or the base is negative, or their sum does not fit in a long.
    /// </exception>
    public void ShowOffset(long offset, long offsetBase)
    {
        var text = HexDocumentOffset.Format(offset, offsetBase, _hexadecimal);
        _shownOffset = offset;
        _shownBase = offsetBase;
        if (_offset.FocusState != FocusState.Unfocused || string.Equals(_offset.Text, text, StringComparison.Ordinal))
        {
            return;
        }

        _offset.Text = text;
    }

    /// <summary>Whether a key's element is the offset box, where Enter goes to the typed offset.</summary>
    /// <param name="element">The key event's original source.</param>
    /// <returns>True for the offset box itself.</returns>
    public bool IsOffsetBox(object? element) => ReferenceEquals(element, _offset);

    /// <summary>Turns the commands on or off for what the view can do now.</summary>
    /// <param name="available">
    ///     Whether a source is shown and the view is visible: the selectors, the box and Go.
    /// </param>
    /// <param name="busy">Whether a read or a search runs, which Cancel stops.</param>
    /// <param name="canGoPrevious">Whether Previous page has somewhere to go.</param>
    /// <param name="canGoNext">Whether Next page has somewhere to go.</param>
    public void SetCommandState(bool available, bool busy, bool canGoPrevious, bool canGoNext)
    {
        _mode.IsEnabled = available;
        _encoding.IsEnabled = available;
        _offset.IsEnabled = available;
        if (_document)
        {
            _offsetFormat.IsEnabled = available;
        }
        _go.IsEnabled = available;
        _previous.IsEnabled = canGoPrevious;
        _next.IsEnabled = canGoNext;
        _cancel.IsEnabled = available && busy;
        if (_document)
        {
            _cancel.Visibility = _cancel.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Reports the user's mode choice; the view's own selection is ignored.</summary>
    private void OnModeSelected(object sender, SelectionChangedEventArgs args)
    {
        if (_selecting || _mode.SelectedItem is not ComboBoxItem { Tag: HexViewMode mode })
        {
            return;
        }

        if (_document && mode == HexViewMode.Hex && ShowAscii != (_mode.SelectedIndex == 0))
        {
            ShowAscii = _mode.SelectedIndex == 0;
            ColumnsChanged?.Invoke(this, EventArgs.Empty);
        }

        if (mode == _modeValue)
        {
            return;
        }
        _modeValue = mode;
        ModeChanged?.Invoke(this, mode);
    }

    /// <summary>Reports the user's encoding choice; the view's own selection is ignored.</summary>
    private void OnEncodingSelected(object sender, SelectionChangedEventArgs args)
    {
        if (_selecting || _encoding.SelectedItem is not ComboBoxItem { Tag: AssetContentEncoding encoding } ||
            encoding == _encodingValue)
        {
            return;
        }

        _encodingValue = encoding;
        EncodingChanged?.Invoke(this, encoding);
    }

    /// <summary>Selects an item without reporting it as the user's choice.</summary>
    /// <param name="selector">The mode or the encoding selector.</param>
    /// <param name="index">The item's position.</param>
    private void Select(ComboBox selector, int index)
    {
        _selecting = true;
        try
        {
            selector.SelectedIndex = index;
        }
        finally
        {
            _selecting = false;
        }
    }

    /// <summary>
    ///     The toolbar's or Go's width changed: the offset box takes HexNarrowFit's width for the row beside Go, so the
    ///     offset pair fits a 288 DIP pane. Set only when it changes.
    /// </summary>
    private void FitOffsetBox()
    {
        var width = HexNarrowFit.OffsetBoxWidthFor(ActualWidth, _go.ActualWidth, PairSpacing);
        if (!HexNarrowFit.SameWidth(_offset.Width, width))
        {
            _offset.Width = width;
        }
    }

    /// <summary>Two controls that wrap together, such as Previous and Next.</summary>
    /// <param name="first">The left control.</param>
    /// <param name="second">The right control.</param>
    /// <returns>A horizontal pair with AWE's spacing.</returns>
    private static StackPanel Pair(FrameworkElement first, FrameworkElement second)
    {
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = PairSpacing };
        pair.Children.Add(first);
        pair.Children.Add(second);
        return pair;
    }
}
