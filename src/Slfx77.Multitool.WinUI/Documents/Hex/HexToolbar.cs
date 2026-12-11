// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
        Width = HexNarrowFit.OffsetBoxDefault, MaxLength = MaximumOffsetLength
    };

    private readonly Button _previous = new()
    {
        MinWidth = 0,
        Content = new FontIcon { Glyph = PreviousGlyph, FontSize = GlyphSize }
    };

    private AssetContentEncoding _encodingValue;
    private bool _initialized;
    private HexViewMode _modeValue;
    private bool _selecting;

    /// <summary>
    ///     Builds the row with Hex and UTF-8 selected and every command off; it is named by <see cref="Initialize" />.
    /// </summary>
    public HexToolbar(bool alignBrowserCommands = false)
    {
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
        _offset.Text = HexOffsetInput.Format(0, offsetBase: 0);
        var row = new ResponsiveCommandPanel();
        row.Children.Add(_mode);
        row.Children.Add(_encoding);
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
        if (!alignBrowserCommands)
        {
            SizeChanged += (_, _) => FitOffsetBox();
            _go.SizeChanged += (_, _) => FitOffsetBox();
        }
        SetCommandState(false, false, false, false);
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
    ///     The offset box's text as typed; the view parses it with HexOffsetInput and the layout's offset base.
    /// </summary>
    public string OffsetText => _offset.Text;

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
        for (var index = 0; index < HexToolbarChoices.Modes.Count; index++)
        {
            HexViewStrings.BindChoice(localization, (ComboBoxItem)_mode.Items[index],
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
        HexViewStrings.Bind(localization, _offset, TextBox.PlaceholderTextProperty, "AssetContent.OffsetHint");
        HexViewStrings.Bind(localization, _go, ContentControl.ContentProperty, "AssetContent.Go");
        HexViewStrings.Bind(localization, _cancel, ContentControl.ContentProperty, "AssetContent.Cancel");
    }

    /// <summary>
    ///     Shows the offset the view moved to, in decimal as AWE showed it and with the layout's offset base added, as
    ///     the offset column shows it; text the user is typing in the box is kept.
    /// </summary>
    /// <param name="offset">The view's source offset.</param>
    /// <param name="offsetBase">The shown source's offset base; zero while no source is shown.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The offset or the base is negative, or their sum does not fit in a long.
    /// </exception>
    public void ShowOffset(long offset, long offsetBase)
    {
        var text = HexOffsetInput.Format(offset, offsetBase);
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
        _go.IsEnabled = available;
        _previous.IsEnabled = canGoPrevious;
        _next.IsEnabled = canGoNext;
        _cancel.IsEnabled = available && busy;
    }

    /// <summary>Reports the user's mode choice; the view's own selection is ignored.</summary>
    private void OnModeSelected(object sender, SelectionChangedEventArgs args)
    {
        if (_selecting || _mode.SelectedItem is not ComboBoxItem { Tag: HexViewMode mode } || mode == _modeValue)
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
