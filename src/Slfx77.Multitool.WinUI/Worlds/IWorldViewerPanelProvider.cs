// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Supplies a consumer's panel content for the side panel of a <see cref="WorldViewerHost" />.</summary>
/// <remarks>
///     Game-specific settings (the World tab's terrain, lighting and dangling-reference controls), export panels and a
///     rich inspection panel plug in here; the host keeps the generic controls. The host asks once per entry and view
///     for <see cref="WorldViewerPanelSlot.Settings" /> and <see cref="WorldViewerPanelSlot.Export" />, keeps the returned
///     elements while the entry is open and swaps them as the view changes, so their own state (expanded sections,
///     typed values) survives a switch; it never disposes them. An element may be returned for both views. Inspection
///     content comes from <see cref="GetInspectionContent" /> on every selection change instead. Calls happen on the UI
///     thread; an exception is reported in the host's status line and the slot falls back to the host's own content.
/// </remarks>
public interface IWorldViewerPanelProvider
{
    /// <summary>Gets consumer content for a settings or export slot.</summary>
    /// <param name="slot">The slot; the host asks for settings and export only.</param>
    /// <param name="mode">The view the content belongs to.</param>
    /// <param name="entry">The open entry, or null when no entry is open.</param>
    /// <returns>
    ///     The content, or null for none. Settings content is shown below the host's generic settings; export content
    ///     replaces the host's placeholder.
    /// </returns>
    FrameworkElement? GetPanel(WorldViewerPanelSlot slot, WorldViewerMode mode, WorldEntry? entry);

    /// <summary>Gets consumer content for the inspection slot after a selection change.</summary>
    /// <param name="selection">The selection, in either view.</param>
    /// <returns>The content, or null to show the host's shared inspection card.</returns>
    FrameworkElement? GetInspectionContent(WorldViewerSelectionEventArgs selection);
}
