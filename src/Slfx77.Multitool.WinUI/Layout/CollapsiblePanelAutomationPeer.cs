using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Exposes a named shared side-panel group while retaining the native header, body and button peers.</summary>
internal sealed class CollapsiblePanelAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the accessible group with its existing panel owner.</summary>
    /// <param name="owner">The retained native panel whose properties supply its name and identity.</param>
    public CollapsiblePanelAutomationPeer(CollapsiblePanel owner) : base(owner)
    {
    }

    /// <summary>Identifies the shared native control independently from a localized panel title.</summary>
    /// <returns>The invariant shared control class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(CollapsiblePanel);
    }

    /// <summary>Groups the current native panel content and disclosure commands.</summary>
    /// <returns>The standard accessible group role.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
