using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Identifies an image preview as a native accessible group without replacing its descendant controls.</summary>
internal sealed class ImagePreviewControlAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Borrows the existing preview's automation properties, bounds and native descendants.</summary>
    /// <param name="owner">The retained image viewer whose application-provided identity is exposed.</param>
    internal ImagePreviewControlAutomationPeer(ImagePreviewControl owner) : base(owner)
    {
    }

    /// <summary>Returns the shared image viewer's invariant class name.</summary>
    /// <returns>The native control class name, independent of language or current image.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(ImagePreviewControl);
    }

    /// <summary>Groups image commands and the viewport without supplying another activation behavior.</summary>
    /// <returns>The platform group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
