// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The bar under the bytes: the position line (BMT Raw View's offset range plus the total length, the
///     HexView.Position key) and the status line (AWE Contents' statuses, the AssetContent.* keys), both with
///     selectable text.
/// </summary>
/// <remarks>
///     <para>
///         The status line keeps one settled status, the last thing that happened (<see cref="Settle" />), and shows
///         <see cref="HexViewStatus.Loading" /> over it only while a read waits for the source
///         (<see cref="ShowLoading" />, then <see cref="ShowSettled" />).
///     </para>
///     <para>
///         The position line keeps AWE's automation id suffix ".Range" and the status line its ".Status", so a host
///         that moves from AssetContentView keeps its ids. The status line is a polite live region. Both lines render
///         through <see cref="HexViewStrings" />, so they follow the window's language without reading again. Every
///         member may be called before <see cref="Initialize" />; text appears from then on. Use on the window's UI
///         thread.
///     </para>
/// </remarks>
internal sealed class HexPositionLine : UserControl
{
    private readonly TextBlock _position = new();
    private readonly TextBlock _status = new();
    private LocalizationController? _localization;
    private readonly Border _surface;
    private readonly Button _copyHex = new();
    private readonly Button _copyText = new();
    private readonly StackPanel _copies = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly bool _document;
    private object?[] _settledArguments = [];
    private bool _readsAsText;

    /// <summary>Builds the bar; nothing is shown until <see cref="Initialize" />.</summary>
    /// <param name="document">Whether it names the full document's chosen bytes, with their copy commands.</param>
    public HexPositionLine(bool document = false)
    {
        var resources = Application.Current.Resources;
        _document = document;
        _position.Style = (Style)resources[HexViewThemeRules.PositionTextStyleKey];
        _status.Style = (Style)resources[HexViewThemeRules.StatusTextStyleKey];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        if (document)
        {
            Content = _surface = new Border { Child = DocumentLine(resources) };
            return;
        }

        var lines = new StackPanel { Spacing = 2 };
        lines.Children.Add(_position);
        lines.Children.Add(_status);
        Content = _surface = new Border { Style = (Style)resources[HexViewThemeRules.BarBorderStyleKey], Child = lines };
    }

    /// <summary>The settled status's key, such as <see cref="HexViewStatus.Found" />.</summary>
    public string SettledKey { get; private set; } = HexViewStatus.Ready;

    /// <summary>Whether the line stands beside a report's page commands: the range alone, and the status only when it says something.</summary>
    internal bool ReadsAsText
    {
        set
        {
            _readsAsText = value;
            _copies.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            ShowSettled();
        }
    }

    /// <summary>Takes the window's localization owner and the host's automation prefix, once.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The bar was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (_localization is not null)
        {
            throw new InvalidOperationException("The position line is already initialized.");
        }

        AutomationProperties.SetAutomationId(_position, HexViewStrings.AutomationId(automationPrefix, "Range"));
        AutomationProperties.SetAutomationId(_status, HexViewStrings.AutomationId(automationPrefix, "Status"));
        _localization = localization;
        if (_document)
        {
            HexViewStrings.Identify(localization, _copyHex, automationPrefix, "CopyHex", "HexView.CopyHex", false);
            HexViewStrings.Identify(localization, _copyText, automationPrefix, "CopyText", "HexView.CopyText", false);
            HexViewStrings.Bind(localization, _copyHex, ContentControl.ContentProperty, "HexView.CopyHex");
            HexViewStrings.Bind(localization, _copyText, ContentControl.ContentProperty, "HexView.CopyText");
        }

        ShowEmpty();
        ShowSettled();
    }

    /// <summary>Shows the range the view shows, as shown offsets in hex and decimal, and the source's length.</summary>
    /// <param name="layout">The source's row layout.</param>
    /// <param name="start">The source offset of the first byte shown.</param>
    /// <param name="end">The source offset after the last byte shown.</param>
    /// <exception cref="ArgumentNullException">The layout is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is outside the source.</exception>
    public void ShowPosition(HexRowLayout layout, long start, long end)
    {
        _ = HexPositionText.Arguments(layout, start, end, CultureInfo.InvariantCulture);
        if (_document && !_readsAsText)
        {
            return;
        }

        if (_localization is { } localization)
        {
            HexViewStrings.Bind(localization, _position, TextBlock.TextProperty, catalog =>
                catalog.Format(_readsAsText ? "HexView.ReportPosition" : HexPositionText.PositionKey,
                    HexPositionText.Arguments(layout, start, end, catalog.Culture)));
        }
    }

    /// <summary>Raised by the copy commands: true for the text, false for the hex digits.</summary>
    internal event EventHandler<bool>? CopyRequested;

    /// <summary>Names the chosen bytes of the full document.</summary>
    /// <param name="layout">The source's row layout.</param>
    /// <param name="chosen">The chosen bytes.</param>
    /// <param name="region">The label of the region the choice stands in, or null.</param>
    internal void ShowChosen(HexRowLayout layout, HexSelection chosen, string? region)
    {
        if (_readsAsText || _localization is not { } localization)
        {
            return;
        }

        HexViewStrings.Bind(localization, _position, TextBlock.TextProperty, catalog =>
        {
            var length = layout.Length.ToString("N0", catalog.Culture);
            var text = catalog.Format(region is null ? "HexView.Chosen" : "HexView.ChosenRegion", layout.FormatOffset(chosen.Cursor), length, region);
            return chosen.Count == 1 ? text : text + catalog.Format("HexView.ChosenCount", chosen.Count.ToString("N0", catalog.Culture));
        });
    }

    private Grid DocumentLine(ResourceDictionary resources)
    {
        foreach (var line in new[] { _position, _status })
        {
            line.Style = (Style)resources["ExploreMetadataStyle"];
            line.VerticalAlignment = VerticalAlignment.Center;
            line.TextWrapping = TextWrapping.NoWrap;
            line.TextTrimming = TextTrimming.CharacterEllipsis;
        }

        foreach (var command in new[] { _copyHex, _copyText })
        {
            command.FontSize = 12;
            command.MinHeight = 26;
            command.MinWidth = 0;
            command.Padding = new Thickness(7, 2, 7, 3);
            command.Click += (sender, _) => CopyRequested?.Invoke(this, ReferenceEquals(sender, _copyText));
            _copies.Children.Add(command);
        }

        var row = new Grid { ColumnSpacing = 12 };
        FrameworkElement[] parts = [_position, _status, _copies];
        for (int column = 0; column < parts.Length; column++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = column == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(parts[column], column);
            row.Children.Add(parts[column]);
        }

        return row;
    }

    /// <summary>Shows that no source is selected.</summary>
    public void ShowEmpty()
    {
        if (_localization is { } localization)
        {
            HexViewStrings.Bind(localization, _position, TextBlock.TextProperty, HexViewStatus.Empty);
        }
    }

    /// <summary>Makes a status the settled one and shows it.</summary>
    /// <param name="key">
    ///     A <see cref="HexViewStatus" /> key, <see cref="HexOffsetInput.InvalidOffsetKey" /> or
    ///     <see cref="HexOffsetInput.InvalidOffsetRangeKey" />.
    /// </param>
    /// <param name="arguments">Its format arguments, copied.</param>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    /// <exception cref="ArgumentNullException">The arguments are null.</exception>
    public void Settle(string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        SettledKey = key;
        _settledArguments = (object?[])arguments.Clone();
        ShowSettled();
    }

    /// <summary>
    ///     Settles the status for an offset the box refused, with the key and arguments of
    ///     <see cref="HexViewStatus.RefusedOffset" />, which words it as Core's
    ///     <see cref="HexOffsetInput.InvalidOffsetMessage" /> does.
    /// </summary>
    /// <param name="layout">The source's row layout, which knows its length and offset base.</param>
    /// <exception cref="ArgumentNullException">The layout is null.</exception>
    public void SettleRefusedOffset(HexRowLayout layout)
    {
        var (key, arguments) = HexViewStatus.RefusedOffset(layout);
        Settle(key, arguments);
    }

    /// <summary>
    ///     Settles after a Text-mode page: marks or clears undecodable bytes, keeping a match and its offset.
    /// </summary>
    /// <param name="hadInvalidBytes">Whether the page had bytes that do not decode.</param>
    public void SettleTextPage(bool hadInvalidBytes) =>
        Settle(HexViewStatus.ForTextPage(SettledKey, hadInvalidBytes), _settledArguments);

    /// <summary>Shows that a read waits for the source, over the settled status.</summary>
    public void ShowLoading() => Show(HexViewStatus.Loading, []);

    /// <summary>Shows the settled status again, after a read that waited.</summary>
    public void ShowSettled() => Show(SettledKey, _settledArguments);

    /// <summary>Binds the status line to a key.</summary>
    private void Show(string key, object?[] arguments)
    {
        _status.Visibility = _document && key is HexViewStatus.Ready or HexViewStatus.Found ? Visibility.Collapsed : Visibility.Visible;
        if (_localization is { } localization)
        {
            HexViewStrings.Bind(localization, _status, TextBlock.TextProperty, key, arguments);
        }
    }
}
