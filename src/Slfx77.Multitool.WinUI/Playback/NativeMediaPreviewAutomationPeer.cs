using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Identifies the shared native preview group while preserving the SDK's child transport peers.</summary>
internal sealed class NativeMediaPreviewAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the accessible group with its retained native preview owner.</summary>
    public NativeMediaPreviewAutomationPeer(NativeMediaPreview owner) : base(owner)
    {
    }

    /// <summary>Reports the shared host's class without changing native child control identities.</summary>
    protected override string GetClassNameCore()
    {
        return nameof(NativeMediaPreview);
    }

    /// <summary>Groups the stock player controls for automation and assistive technology.</summary>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
