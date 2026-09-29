using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Groups dialogue metadata and native transport while retaining their individual accessibility peers.</summary>
internal sealed class NativeDialoguePreviewAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the peer with the retained dialogue composite.</summary>
    /// <param name="owner">The native control represented by this accessible group.</param>
    public NativeDialoguePreviewAutomationPeer(NativeDialoguePreview owner) : base(owner)
    {
    }

    /// <summary>Reports the actual shared control type to automation clients.</summary>
    /// <returns>The stable native dialogue control class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(NativeDialoguePreview);
    }

    /// <summary>Groups the source metadata and stock transport controls without replacing their child peers.</summary>
    /// <returns>The native group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
