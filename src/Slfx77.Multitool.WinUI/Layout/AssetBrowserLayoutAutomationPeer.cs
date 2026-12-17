// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Exposes the shared asset browser layout as one group and keeps the peers of its panes, rail and content.</summary>
internal sealed class AssetBrowserLayoutAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the peer with its layout.</summary>
    /// <param name="owner">The layout whose attached identity is exposed.</param>
    internal AssetBrowserLayoutAutomationPeer(AssetBrowserLayout owner) : base(owner)
    {
    }

    /// <summary>Identifies this grouping without adding a focus or selection owner.</summary>
    /// <returns>The native group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }

    /// <summary>Identifies the shared implementation to accessibility clients.</summary>
    /// <returns>The stable control class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(AssetBrowserLayout);
    }
}
