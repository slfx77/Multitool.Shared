using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Identifies the native scene viewport while retaining the platform's descendant-peer discovery.</summary>
internal sealed class NativeSceneViewAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the accessible group with its retained native scene owner.</summary>
    /// <param name="owner">The existing view whose automation properties and bounds remain authoritative.</param>
    public NativeSceneViewAutomationPeer(NativeSceneView owner) : base(owner)
    {
    }

    /// <summary>Reports the shared viewport class independently of an application's display language.</summary>
    /// <returns>The stable native scene view class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(NativeSceneView);
    }

    /// <summary>Groups the native viewport without changing its children or introducing an activation command.</summary>
    /// <returns>The platform group control type.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
