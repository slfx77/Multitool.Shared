// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The parts an application supplies to <see cref="MapWorkspace" />. Everything but the map is optional.</summary>
/// <remarks>
///     A part whose Visibility is Collapsed takes no room, its bar, line or divider included, until it is shown again;
///     a collapsed list leaves no fold button. A page whose content is Collapsed has no tab meanwhile.
/// </remarks>
public sealed class MapWorkspaceParts
{
    /// <summary>The map itself.</summary>
    public required FrameworkElement Map { get; init; }

    /// <summary>The row above all panes, for example View, Layer and Palette.</summary>
    public FrameworkElement? Modes { get; init; }

    /// <summary>The bar over the map.</summary>
    public FrameworkElement? Commands { get; init; }

    /// <summary>The line under the map.</summary>
    public FrameworkElement? Status { get; init; }

    /// <summary>The list at the left, for example levels or locations.</summary>
    public FrameworkElement? List { get; init; }

    /// <summary>The list's localized title.</summary>
    public string ListTitle { get; init; } = string.Empty;

    /// <summary>Reads the list's title in the display language, which then follows language changes; null keeps <see cref="ListTitle" />.</summary>
    public Func<IStringCatalog, string>? ListName { get; init; }

    /// <summary>The commands for the whole list, such as Select visible, in a bar of their own under it.</summary>
    public FrameworkElement? ListCommands { get; init; }

    /// <summary>The line under the list.</summary>
    public FrameworkElement? ListFooter { get; init; }

    /// <summary>What belongs to the whole page, under the map and the side panel, for example a route's stops. It scrolls when it needs more than its share of the height.</summary>
    public FrameworkElement? Below { get; init; }

    /// <summary>The side panel's pages. A page that is left out has no tab. A <see cref="MarkerInspection" /> fills the panel; every other page scrolls.</summary>
    public IReadOnlyDictionary<MapPanelPage, UIElement> Pages { get; init; } = new Dictionary<MapPanelPage, UIElement>();

    /// <summary>Pages that fill the panel and scroll themselves, such as a table or a details view, instead of scrolling as a whole.</summary>
    public IReadOnlyCollection<MapPanelPage> FilledPages { get; init; } = [];

    /// <summary>Starting and minimum pane widths, or null for the common ones.</summary>
    public WorkspaceColumnSizes? Sizes { get; init; }
}
