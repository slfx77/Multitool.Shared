using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Immutable borrowed source and native-owner identities for one camera binding.</summary>
internal sealed class NativeSceneCameraInputDomain
{
    /// <summary>Captures identities only after the controller validates an adopted request.</summary>
    /// <param name="request">The exact adopted request; ownership remains with its controller.</param>
    internal NativeSceneCameraInputDomain(NativeSceneRequest request)
    {
        Request = request;
        Document = request.Prepared!.Document;
        SceneIndex = request.Prepared.SceneIndex;
        Viewport = request.Viewport!;
        Session = Viewport.Session!;
    }

    /// <summary>Gets the exact source owner, never a display-name identity.</summary>
    internal NativeSceneRequest Request { get; }

    /// <summary>Gets the immutable document from this request.</summary>
    internal ModelDocument Document { get; }

    /// <summary>Gets the original scene index.</summary>
    internal int SceneIndex { get; }

    /// <summary>Gets the retained native host, including through surface remount.</summary>
    internal NativeViewport Viewport { get; }

    /// <summary>Gets the exact native owner; presentation generation is a separate acknowledgement.</summary>
    internal NativeViewportSession Session { get; }

    /// <summary>Gets the real panel used for input coordinates and capture.</summary>
    internal SwapChainPanel Panel => Viewport.Panel;
}
