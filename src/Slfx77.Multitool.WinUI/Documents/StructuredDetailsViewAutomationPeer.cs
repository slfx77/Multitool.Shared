// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Exposes a structured inspector as an accessible group containing its native rows and workflow controls.</summary>
internal sealed class StructuredDetailsViewAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Borrows the retained inspector's automation identity, bounds and child controls.</summary>
    /// <param name="owner">The shared inspector carrying the application's stable automation properties.</param>
    internal StructuredDetailsViewAutomationPeer(StructuredDetailsView owner) : base(owner)
    {
    }

    /// <summary>Reports the shared inspector's invariant control class.</summary>
    /// <returns>The control name, independent of display language or current source.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(StructuredDetailsView);
    }

    /// <summary>Groups native selectable values and reference actions without replacing their own peers.</summary>
    /// <returns>The platform's accessible group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
