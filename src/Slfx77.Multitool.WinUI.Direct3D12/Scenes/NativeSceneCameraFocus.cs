using System.Runtime.InteropServices;
using Windows.System;
using Windows.UI.Core;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Checks actual native input ownership without installing global keyboard hooks.</summary>
/// <remarks>The partial declaration is required by the LibraryImport source generator.</remarks>
internal static partial class NativeSceneCameraFocus
{
    /// <summary>Compares this XAML island's containing native window with the current foreground window.</summary>
    /// <param name="root">The actual bound viewport root, accessed only on its owning thread.</param>
    /// <returns>Whether this exact native window currently owns foreground input.</returns>
    internal static bool IsForeground(XamlRoot root)
    {
        var window = Win32Interop.GetWindowFromWindowId(root.ContentIslandEnvironment.AppWindowId);
        return window != 0 && GetForegroundWindow() == window;
    }

    /// <summary>Checks physical thread key state so a release outside the viewport cannot leave movement held.</summary>
    /// <param name="key">Previously admitted virtual key.</param>
    /// <returns>Whether the current input thread still reports the key down.</returns>
    internal static bool IsKeyDown(VirtualKey key)
    {
        return (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
    }

    /// <summary>Gets the current foreground native window without changing activation or focus.</summary>
    /// <returns>The foreground window handle, or zero during a native activation transition.</returns>
    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();
}
