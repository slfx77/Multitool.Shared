// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The search bar between the bytes and the position line: the query with Find previous and Find next, the Search
///     button, the result line, Text or Hex, Match case, and AWE's Cancel with a progress bar while a scan runs.
/// </summary>
/// <remarks>
///     <para>
///         Ported from BMT Raw View's search panel (HexViewerControl.xaml): a bar with 8 by 6 px of padding and its top
///         corners rounded over the position line; on its first row a bordered field holding the 220 px query box, a
///         divider and the E010 and E011 buttons, then the accent Search button and the result line; on its second row
///         the Text and Hex choices and Match case. A query that starts with 0x is read as hex even with Text chosen,
///         as BMT read it (Core's BytePattern). From AWE Contents: Cancel, on the first row at the right, and the scan
///         running off the UI thread; the bar adds a progress bar beside the options while it runs.
///     </para>
///     <para>
///         The bar's parts are laid out by a <see cref="HexSearchRow" />, so in a pane narrower than the columns (which
///         then scroll sideways, BMT review update 141) Search and the count stay in view: the query box narrows, and
///         in a still narrower pane the count and Cancel go to a line of their own under the field and Search
///         (<see cref="HexSearchRowFlow" />). In a wide pane the parts sit where BMT's grid put them, the progress bar
///         under the count. The bar itself sits below the rows and never scrolls with them.
///     </para>
///     <para>
///         The bar only reports intents and shows results; <see cref="HexSearchRunner" /> runs the scans, latest only,
///         over Core's ByteSearch. Enter, Shift+Enter, F3, Shift+F3 and Esc reach the view through its key table (F3
///         and Shift+F3 also through the view's window-wide accelerators while the bar is open), so no control here
///         handles a key or carries a keyboard accelerator. The Search, Find previous and Find next buttons follow the
///         view's availability; the query box and the options stay editable, so typing is never cut off when a source
///         is replaced. Every member may be called before <see cref="Initialize" />; names apply and results show from
///         then on. Use on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexSearchPanel : UserControl
{
    /// <summary>WinUI's accent button style, BMT's Search button.</summary>
    private const string AccentButtonStyleKey = "AccentButtonStyle";

    /// <summary>The Find previous glyph (BMT: Segoe Fluent Icons ScrollChevronUpLegacy).</summary>
    private const string PreviousGlyph = "\uE010";

    /// <summary>The Find next glyph (BMT: Segoe Fluent Icons ScrollChevronDownLegacy).</summary>
    private const string NextGlyph = "\uE011";

    /// <summary>The longest query AWE accepted: 4096 pattern bytes written as spaced hex pairs.</summary>
    private const int MaximumQueryLength = 12288;

    /// <summary>The options' font size (BMT).</summary>
    private const double OptionFontSize = 12;

    /// <summary>The space before the Hex choice and Match case (BMT).</summary>
    private const double OptionGap = 16;

    /// <summary>The progress bar's width beside the options.</summary>
    private const double ProgressWidth = 160;

    private readonly Button _cancel = CommandButton();
    private readonly Button _findNext = new();
    private readonly Button _findPrevious = new();
    private readonly RadioButton _hexMode = Option(OptionGap);
    private readonly CheckBox _matchCase = new();

    private readonly ProgressBar _progress = new()
    {
        Minimum = 0,
        Maximum = 100,
        Width = ProgressWidth,
        Margin = new Thickness(12, 6, 0, 0),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed
    };

    private readonly TextBox _query = new() { MaxLength = MaximumQueryLength };

    private readonly TextBlock _results = new()
    {
        TextWrapping = TextWrapping.NoWrap,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    private readonly Button _run = CommandButton();
    private readonly RadioButton _textMode = Option(0);
    private LocalizationController? _localization;

    /// <summary>Builds the bar with Text chosen and nothing found; it is named by <see cref="Initialize" />.</summary>
    public HexSearchPanel(bool alignBrowserCommands = false)
    {
        var resources = Application.Current.Resources;
        _query.Style = (Style)resources[HexViewThemeRules.SearchBoxStyleKey];
        _query.VerticalContentAlignment = VerticalAlignment.Center;
        _findPrevious.Style = (Style)resources[HexViewThemeRules.FieldButtonStyleKey];
        _findNext.Style = (Style)resources[HexViewThemeRules.FieldButtonStyleKey];
        _findPrevious.Content = FieldIcon(resources, PreviousGlyph);
        _findNext.Content = FieldIcon(resources, NextGlyph);
        if (resources.TryGetValue(AccentButtonStyleKey, out var accent) && accent is Style accentStyle)
        {
            _run.Style = accentStyle;
        }

        _results.Style = (Style)resources[HexViewThemeRules.ResultTextStyleKey];
        _textMode.IsChecked = true;
        _matchCase.MinWidth = 0;
        _matchCase.Padding = new Thickness(4, 0, 4, 0);
        _matchCase.Margin = new Thickness(OptionGap, 0, 0, 0);
        _matchCase.VerticalAlignment = VerticalAlignment.Center;
        _matchCase.VerticalContentAlignment = VerticalAlignment.Center;
        _matchCase.FontSize = OptionFontSize;
        _cancel.IsEnabled = false;
        // The two choices share this parent and no group name, so they form one group per view.
        Panel options = alignBrowserCommands
            ? new ResponsiveCommandPanel()
            : new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        options.Children.Add(_textMode);
        options.Children.Add(_hexMode);
        options.Children.Add(_matchCase);
        if (alignBrowserCommands)
        {
            var status = new ResponsiveCommandPanel();
            status.Children.Add(_findPrevious);
            status.Children.Add(_findNext);
            status.Children.Add(_results);
            status.Children.Add(_cancel);
            status.Children.Add(_progress);
            var commands = new StackPanel { Spacing = HexCommandColumns.Gap, MinWidth = 0 };
            commands.Children.Add(HexCommandColumns.Pair(_query, _run));
            commands.Children.Add(options);
            commands.Children.Add(status);
            Content = commands;
        }
        else
        {
            var field = new StackPanel { Orientation = Orientation.Horizontal };
            field.Children.Add(_query);
            field.Children.Add(new Border { Style = (Style)resources[HexViewThemeRules.DividerStyleKey] });
            field.Children.Add(_findPrevious);
            field.Children.Add(_findNext);
            var fieldBorder = new Border
            {
                Style = (Style)resources[HexViewThemeRules.SearchFieldBorderStyleKey],
                Child = field
            };
            Content = new Border
            {
                Style = (Style)resources[HexViewThemeRules.BarBorderStyleKey],
                Padding = new Thickness(8, 6, 8, 6),
                CornerRadius = new CornerRadius(4, 4, 0, 0),
                Child = new HexSearchRow(fieldBorder, _query, _run, _results, _cancel, options, _progress)
            };
        }
        IsTabStop = false;
        _run.Click += (_, _) => SearchRequested?.Invoke(this, EventArgs.Empty);
        _findNext.Click += (_, _) => FindNextRequested?.Invoke(this, EventArgs.Empty);
        _findPrevious.Click += (_, _) => FindPreviousRequested?.Invoke(this, EventArgs.Empty);
        _cancel.Click += (_, _) => CancelRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Raised when the user clicked Search.</summary>
    public event EventHandler? SearchRequested;

    /// <summary>Raised when the user clicked Find next.</summary>
    public event EventHandler? FindNextRequested;

    /// <summary>Raised when the user clicked Find previous.</summary>
    public event EventHandler? FindPreviousRequested;

    /// <summary>Raised when the user clicked Cancel; the view cancels the running scan.</summary>
    public event EventHandler? CancelRequested;

    /// <summary>The query as typed.</summary>
    public string Query => _query.Text;

    /// <summary>Whether Hex is chosen; a query that starts with 0x is read as hex either way.</summary>
    public bool IsHexMode => _hexMode.IsChecked == true;

    /// <summary>Whether Match case is checked; hex queries ignore it.</summary>
    public bool MatchCase => _matchCase.IsChecked == true;

    /// <summary>Names the bar's controls under the host's prefix and binds their captions, once.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix; the query box keeps AWE's ".Search" id.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The search bar was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_localization is not null)
        {
            throw new InvalidOperationException("The search bar is already initialized.");
        }

        _localization = localization;
        HexViewStrings.Identify(localization, _query, automationPrefix, "Search", "AssetContent.Search", false);
        HexViewStrings.Bind(localization, _query, TextBox.PlaceholderTextProperty, "HexView.SearchHint");
        HexViewStrings.Identify(localization, _findPrevious, automationPrefix, "FindPrevious", "HexView.FindPrevious");
        HexViewStrings.Identify(localization, _findNext, automationPrefix, "Find", "HexView.FindNext");
        Caption(localization, _run, automationPrefix, "SearchRun", "HexView.Search");
        Caption(localization, _textMode, automationPrefix, "SearchMode.Text", "HexView.SearchText");
        Caption(localization, _hexMode, automationPrefix, "SearchMode.Hex", "HexView.SearchHex");
        Caption(localization, _matchCase, automationPrefix, "MatchCase", "HexView.MatchCase");
        Caption(localization, _cancel, automationPrefix, "SearchCancel", "AssetContent.Cancel");
        HexViewStrings.Identify(localization, _progress, automationPrefix, "SearchProgress", "AssetContent.Searching",
            false);
        AutomationProperties.SetAutomationId(_results, HexViewStrings.AutomationId(automationPrefix, "SearchResults"));
    }

    /// <summary>
    ///     Whether a key's element is the query box, where Enter searches and Shift+Enter finds the previous match.
    /// </summary>
    /// <param name="element">The key event's original source.</param>
    /// <returns>True for the query box itself.</returns>
    public bool IsQueryBox(object? element) => ReferenceEquals(element, _query);

    /// <summary>Focuses the query box and selects its text, as Ctrl+F did in BMT.</summary>
    /// <remarks>
    ///     A bar made visible a moment ago may not take focus before its layout; the focus is then tried once more.
    /// </remarks>
    public void FocusQuery()
    {
        if (_query.Focus(FocusState.Programmatic))
        {
            _query.SelectAll();
            return;
        }

        _ = DispatcherQueue?.TryEnqueue(() =>
        {
            if (_query.Focus(FocusState.Programmatic))
            {
                _query.SelectAll();
            }
        });
    }

    /// <summary>Shows the current match's number and the match count, with a plus while more may follow.</summary>
    /// <param name="number">The current match's number, from 1.</param>
    /// <param name="total">The matches counted so far.</param>
    /// <param name="capped">Whether more matches may follow the counted ones.</param>
    /// <exception cref="ArgumentOutOfRangeException">The number is below 1 or above the count.</exception>
    public void ShowResult(long number, long total, bool capped)
    {
        _ = HexSearchFeedback.ResultArguments(number, total, CultureInfo.InvariantCulture);
        if (_localization is { } localization)
        {
            var key = HexSearchFeedback.ResultKey(capped);
            HexViewStrings.Bind(localization, _results, TextBlock.TextProperty, catalog =>
                catalog.Format(key, HexSearchFeedback.ResultArguments(number, total, catalog.Culture)));
        }
    }

    /// <summary>Shows that the search found nothing.</summary>
    public void ShowNoResults() => ShowLine(HexSearchFeedback.NoResultsKey);

    /// <summary>Shows that a hex query is not whole hexadecimal bytes.</summary>
    public void ShowInvalidHex() => ShowLine(HexSearchFeedback.InvalidHexKey);

    /// <summary>Empties the result line.</summary>
    public void ClearResult()
    {
        if (_localization is { } localization)
        {
            localization.SetRaw(_results, TextBlock.TextProperty, string.Empty);
        }
        else
        {
            _results.Text = string.Empty;
        }
    }

    /// <summary>Turns Cancel on and shows the progress bar from zero while a scan runs; hides it after.</summary>
    /// <param name="searching">Whether a scan runs.</param>
    public void SetSearching(bool searching)
    {
        _cancel.IsEnabled = searching;
        if (searching)
        {
            _progress.Value = 0;
        }

        _progress.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Shows how much of the source the running scan has read.</summary>
    /// <param name="offset">The offset the scan has read up to.</param>
    /// <param name="length">The source's length.</param>
    /// <exception cref="ArgumentOutOfRangeException">The offset or the length is negative.</exception>
    public void ShowProgress(long offset, long length)
    {
        _progress.Value = HexSearchFeedback.ProgressPercent(offset, length);
    }

    /// <summary>Turns Search, Find previous and Find next on while a source is shown and visible.</summary>
    /// <param name="available">Whether the view can search now.</param>
    public void SetAvailable(bool available)
    {
        _run.IsEnabled = available;
        _findPrevious.IsEnabled = available;
        _findNext.IsEnabled = available;
    }

    /// <summary>Binds the result line to a key without arguments.</summary>
    /// <param name="key">A <see cref="HexSearchFeedback" /> key.</param>
    private void ShowLine(string key)
    {
        if (_localization is { } localization)
        {
            HexViewStrings.Bind(localization, _results, TextBlock.TextProperty, key);
        }
    }

    /// <summary>Names a captioned control and binds its caption to the same key.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="control">A button, choice or check box.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <param name="suffix">The control's automation id suffix.</param>
    /// <param name="key">The shared key of its caption and accessible name.</param>
    private static void Caption(LocalizationController localization, ContentControl control, string automationPrefix,
        string suffix, string key)
    {
        HexViewStrings.Identify(localization, control, automationPrefix, suffix, key, false);
        HexViewStrings.Bind(localization, control, ContentControl.ContentProperty, key);
    }

    /// <summary>A Search or Cancel button on the first row: 28 px tall, 8 px after its left neighbor (BMT).</summary>
    private static Button CommandButton() => new()
    {
        Height = 28,
        Margin = new Thickness(8, 0, 0, 0),
        Padding = new Thickness(12, 0, 12, 0),
        VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>A Text or Hex choice as BMT drew it: 12 pt, no minimum width, 4 px padding.</summary>
    /// <param name="gap">The space before it.</param>
    private static RadioButton Option(double gap) => new()
    {
        MinWidth = 0,
        Padding = new Thickness(4, 0, 4, 0),
        Margin = new Thickness(gap, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
        FontSize = OptionFontSize
    };

    /// <summary>An icon of the search field's buttons.</summary>
    /// <param name="resources">The application's resources.</param>
    /// <param name="glyph">The icon's glyph.</param>
    private static FontIcon FieldIcon(ResourceDictionary resources, string glyph) => new()
    {
        Style = (Style)resources[HexViewThemeRules.FieldIconStyleKey],
        Glyph = glyph
    };
}
