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
    private object?[] _settledArguments = [];

    /// <summary>Builds the bar; nothing is shown until <see cref="Initialize" />.</summary>
    public HexPositionLine()
    {
        var resources = Application.Current.Resources;
        _position.Style = (Style)resources[HexViewThemeRules.PositionTextStyleKey];
        _status.Style = (Style)resources[HexViewThemeRules.StatusTextStyleKey];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        var lines = new StackPanel { Spacing = 2 };
        lines.Children.Add(_position);
        lines.Children.Add(_status);
        Content = new Border { Style = (Style)resources[HexViewThemeRules.BarBorderStyleKey], Child = lines };
    }

    /// <summary>The settled status's key, such as <see cref="HexViewStatus.Found" />.</summary>
    public string SettledKey { get; private set; } = HexViewStatus.Ready;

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
        if (_localization is { } localization)
        {
            HexViewStrings.Bind(localization, _position, TextBlock.TextProperty, catalog =>
                catalog.Format(HexPositionText.PositionKey,
                    HexPositionText.Arguments(layout, start, end, catalog.Culture)));
        }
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
        if (_localization is { } localization)
        {
            HexViewStrings.Bind(localization, _status, TextBlock.TextProperty, key, arguments);
        }
    }
}
