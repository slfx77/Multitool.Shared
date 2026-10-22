// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Automation.Peers;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Exposes one overlay strip of a scene preview as a named group around its text and its chevron.</summary>
/// <remarks>
///     The group's name is the strip's automation name (Statistics or Controls help); its children are the text and the
///     chevron's peers, as the base class finds them.
/// </remarks>
internal sealed class NativeSceneOverlayStripAutomationPeer : FrameworkElementAutomationPeer
{
    /// <summary>Associates the accessible group with its strip.</summary>
    /// <param name="owner">The strip whose automation properties supply the group's name and identity.</param>
    public NativeSceneOverlayStripAutomationPeer(NativeSceneOverlayStrip owner) : base(owner)
    {
    }

    /// <summary>Identifies the shared strip independently from its localized name.</summary>
    /// <returns>The invariant shared class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(NativeSceneOverlayStrip);
    }

    /// <summary>Groups the strip's text and its chevron.</summary>
    /// <returns>The standard accessible group role.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }
}
