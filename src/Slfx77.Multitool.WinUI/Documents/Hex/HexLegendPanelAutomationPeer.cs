// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>Exposes the hex view's legend as one named group and keeps the text peers of its labels.</summary>
internal sealed class HexLegendPanelAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the peer with its legend panel.</summary>
    /// <param name="owner">The legend panel whose automation id and name are exposed.</param>
    internal HexLegendPanelAutomationPeer(HexLegendPanel owner) : base(owner)
    {
    }

    /// <summary>Identifies the legend as a grouping without adding a focus or selection owner.</summary>
    /// <returns>The native group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }

    /// <summary>Identifies the shared implementation to accessibility clients.</summary>
    /// <returns>The stable class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(HexLegendPanel);
    }
}
