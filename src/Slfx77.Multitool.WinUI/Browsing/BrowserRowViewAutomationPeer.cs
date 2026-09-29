// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Preserves caller-supplied row identity and the native peers of its display and content slots.</summary>
internal sealed class BrowserRowViewAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates an accessible group with the existing retained browser row.</summary>
    /// <param name="owner">The native row carrying caller-owned automation metadata.</param>
    public BrowserRowViewAutomationPeer(BrowserRowView owner) : base(owner)
    {
    }

    /// <summary>Reports the actual shared row type without inferring any domain identity or selection state.</summary>
    /// <returns>The stable native control class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(BrowserRowView);
    }

    /// <summary>Groups the row's native text and optional content without replacing their individual peers.</summary>
    /// <returns>The native group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
