// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>The Text-mode page: one decoded page of the source in a read-only, no-wrap monospace text box.</summary>
/// <remarks>
///     <para>
///         Ported from AWE Contents (Shared AssetContentView's content box): the page is the text
///         AssetContentFormatting.FormatText made of the page's bytes, with control characters made safe and bytes
///         that do not decode shown as replacement characters; the tooltip explains those rules. The box keeps AWE's
///         automation id suffix ".Content", so a host that moves from AssetContentView keeps its id. The box handles
///         its own caret and scrolling keys; the view routes only its search and offset keys past it.
///     </para>
///     <para>
///         Every member may be called before <see cref="Initialize" />; the name and tooltip apply from then on. Use on
///         the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexTextPresenter : UserControl
{
    private readonly TextBox _page = new();
    private bool _initialized;

    /// <summary>Builds the page box; it is named by <see cref="Initialize" />.</summary>
    public HexTextPresenter()
    {
        _page.Style = (Style)Application.Current.Resources[HexViewThemeRules.TextPageStyleKey];
        Content = _page;
        IsTabStop = false;
    }

    /// <summary>Puts the text on the pane's own ground, without the frame of an input.</summary>
    internal void ReadAsReport()
    {
        var clear = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { string.Empty, "PointerOver", "Focused", "Disabled" })
        {
            _page.Resources["TextControlBackground" + state] = clear;
            _page.Resources["TextControlBorderBrush" + state] = clear;
        }

        _page.Background = clear;
        _page.BorderThickness = new Thickness(0);
        _page.Padding = new Thickness(12, 12, 12, 12);
    }

    /// <summary>Names the page under the host's prefix and binds its tooltip, once.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The page was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_initialized)
        {
            throw new InvalidOperationException("The text page is already initialized.");
        }

        _initialized = true;
        HexViewStrings.Identify(localization, _page, automationPrefix, "Content", "AssetContent.Content", false);
        HexViewStrings.Bind(localization, _page, ToolTipService.ToolTipProperty, "AssetContent.Boundaries");
    }

    /// <summary>Shows a decoded page.</summary>
    /// <param name="text">The page's text (AssetContentTextPage.Text); the source's data, never translated.</param>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public void Show(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _page.Text = text;
    }

    /// <summary>Empties the page.</summary>
    public void Clear() => _page.Text = string.Empty;
}
