// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using WinRT;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     One page of a <see cref="PanelRail" />: the resource key of its caption, the glyph of its rail icon, an optional
///     automation identity for that icon and, in an <see cref="AssetBrowserLayout" />, the content the preview column
///     shows while the page is open.
/// </summary>
/// <remarks>
///     The caption key names the icon's tooltip and accessible name and, in the layout, the preview column's heading.
///     It resolves through the window's catalog, which falls back to the Shared catalog. Set the caption, glyph and
///     automation identity before the page reaches a rail; the rail reads them when it builds the icon. The layout reads
///     <see cref="Content" /> each time it shows a page.
/// </remarks>
[ContentProperty(Name = nameof(Content))]
[GeneratedWinRTExposedType]
public sealed class PanelRailPage : DependencyObject
{
    /// <summary>The resource key of the page's caption, for example BMT's <c>AssetExtract_Settings</c>.</summary>
    public string CaptionKey { get; set; } = string.Empty;

    /// <summary>The Segoe Fluent Icons glyph of the page's rail icon, for example <c>&#xEDE1;</c>.</summary>
    public string Glyph { get; set; } = string.Empty;

    /// <summary>The rail icon's UI Automation identity, or null to give it none.</summary>
    public string? AutomationId { get; set; }

    /// <summary>Whether the content reaches the pane's edges and brings its own insets, as a panel of divided sections does.</summary>
    public bool FillsPane { get; set; }

    /// <summary>The page's retained native content; the layout presents it while the page is open.</summary>
    public object? Content { get; set; }
}
