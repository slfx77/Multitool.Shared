// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     Exposes the shared table as one group and keeps the native peers inside it: the header's sort buttons, captions,
///     resize handles and check-all box, and the list of rows with their check boxes.
/// </summary>
internal sealed class ItemTableAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the peer with its table.</summary>
    /// <param name="owner">The table whose attached name and identity are exposed.</param>
    internal ItemTableAutomationPeer(ItemTable owner) : base(owner)
    {
    }

    /// <summary>Identifies this grouping without adding a focus or selection owner; the row list keeps its own.</summary>
    /// <returns>The native group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }

    /// <summary>Identifies the shared implementation to accessibility clients.</summary>
    /// <returns>The stable control class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(ItemTable);
    }
}
