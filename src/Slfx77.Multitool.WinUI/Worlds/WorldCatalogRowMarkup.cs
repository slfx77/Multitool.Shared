// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>The XAML of a world catalog row: the node's label on one line, trimmed at the pane's edge.</summary>
/// <remarks>
///     A node-mode TreeView hands its item template the row's <c>TreeViewNode</c>, so the label is
///     <c>{Binding Content}</c>; the pane sets each node's Content to its label and sets it again when the display
///     catalog changes, and the binding follows. A label longer than the pane (an Arena wilderness cell with its
///     coordinates, a random dungeon with its level count) ends in an ellipsis instead of being cut at the edge, and
///     the whole label is the row's tooltip, as the other trimmed texts of the shared panes carry theirs. The row stays
///     one line per entry, and its accessible name stays the node's label. Kept free of WinUI types so that the markup
///     is tested without a window.
/// </remarks>
internal static class WorldCatalogRowMarkup
{
    /// <summary>The DataTemplate markup the pane gives to <c>XamlReader.Load</c>.</summary>
    internal const string Text =
        """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <TextBlock Text="{Binding Content}" TextWrapping="NoWrap" TextTrimming="CharacterEllipsis"
                       VerticalAlignment="Center" ToolTipService.ToolTip="{Binding Content}" />
        </DataTemplate>
        """;
}
