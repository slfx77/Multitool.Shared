// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Exposes the shared native workspace and retains automation peers for its application-owned content.</summary>
internal sealed class BrowserWorkspaceAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the peer with its retained workspace.</summary>
    /// <param name="owner">The native workspace whose attached identity is exposed.</param>
    internal BrowserWorkspaceAutomationPeer(BrowserWorkspace owner) : base(owner)
    {
    }

    /// <summary>Identifies this grouping without inventing a second focus or selection owner.</summary>
    /// <returns>The native group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }

    /// <summary>Identifies the shared implementation to accessibility clients.</summary>
    /// <returns>The stable control class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(BrowserWorkspace);
    }
}
