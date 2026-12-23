// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Layout;
using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>The legend's flow panel: its swatch and label items in rows that wrap at the legend bar's width.</summary>
/// <remarks>
///     <para>
///         Replaces the Community Toolkit WrapPanel of BMT Raw View's legend (LegendPanel in HexViewerControl.xaml, 12
///         px across and 4 px down), so Shared WinUI takes no further package. The rule itself is
///         <see cref="HexLegendFlow" />, which HexLegendPanelTests pin without XAML. Children are measured at the
///         panel's width, so a label longer than the pane is clipped instead of widening it, and collapsed children
///         take no place.
///     </para>
///     <para>
///         The panel is a named group for UI Automation (<see cref="HexLegendPanelAutomationPeer" />); the legend bar
///         names it with the HexView.Legend key, so a screen reader announces the group before its labels. Use on the
///         window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexLegendPanel : WrappingRowPanel
{
    /// <summary>
    ///     Makes the legend a named group in the UI Automation tree; a plain panel has no peer of its own.
    /// </summary>
    /// <returns>The legend's group peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new HexLegendPanelAutomationPeer(this);
    }
}
