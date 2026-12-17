// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using Slfx77.Multitool.ControlGallery.Rendering;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Sends real pointer and keyboard input for the opt-in physical route of the gallery context probe.</summary>
/// <remarks>
///     Windows delivers this input to the foreground window, so the probe verifies that it owns the foreground before
///     each gesture. Development diagnostics only; no application route uses these imports.
/// </remarks>
internal static partial class GalleryContextProbeInput
{
    /// <summary>Virtual-key code of F10.</summary>
    internal const byte F10Key = 0x79;

    /// <summary>Virtual-key code of the Menu (Applications) key.</summary>
    internal const byte MenuKey = 0x5D;

    private const byte ShiftKey = 0x10;
    private const uint KeyUp = 0x0002;
    private const uint RightButtonDown = 0x0008;
    private const uint RightButtonUp = 0x0010;

    /// <summary>Presses and releases the right button at the pointer's current position.</summary>
    internal static void RightClick()
    {
        MouseEvent(RightButtonDown, 0, 0, 0, 0);
        MouseEvent(RightButtonUp, 0, 0, 0, 0);
    }

    /// <summary>Presses and releases one key, optionally while holding Shift, releasing everything it pressed.</summary>
    /// <param name="key">The virtual-key code.</param>
    /// <param name="shift">Whether Shift is held around the key.</param>
    internal static void PressKey(byte key, bool shift)
    {
        if (shift) KeyboardEvent(ShiftKey, 0, 0, 0);
        KeyboardEvent(key, 0, 0, 0);
        KeyboardEvent(key, 0, KeyUp, 0);
        if (shift) KeyboardEvent(ShiftKey, 0, KeyUp, 0);
    }

    /// <summary>Moves the real pointer to a physical screen point.</summary>
    /// <param name="x">Horizontal screen coordinate in physical pixels.</param>
    /// <param name="y">Vertical screen coordinate in physical pixels.</param>
    /// <returns>Whether Windows accepted the move.</returns>
    [LibraryImport("user32.dll", EntryPoint = "SetCursorPos")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetCursorPosition(int x, int y);

    /// <summary>Reads the real pointer's physical screen position.</summary>
    /// <param name="point">The current position, restored by the probe when it finishes.</param>
    /// <returns>Whether the position was read.</returns>
    [LibraryImport("user32.dll", EntryPoint = "GetCursorPos")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetCursorPosition(out NativeGalleryPoint point);

    /// <summary>Reads the window that currently receives keyboard and pointer input.</summary>
    /// <returns>The foreground window handle, or zero.</returns>
    [LibraryImport("user32.dll", EntryPoint = "GetForegroundWindow")]
    internal static partial nint GetForegroundWindow();

    /// <summary>Asks Windows to bring the probe's own window to the foreground.</summary>
    /// <param name="window">The probe window handle.</param>
    /// <returns>Whether Windows granted the request.</returns>
    [LibraryImport("user32.dll", EntryPoint = "SetForegroundWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(nint window);

    /// <summary>Synthesizes one pointer button transition at the current pointer position.</summary>
    /// <param name="flags">The button transition flags.</param>
    /// <param name="dx">Unused horizontal movement.</param>
    /// <param name="dy">Unused vertical movement.</param>
    /// <param name="data">Unused wheel or button data.</param>
    /// <param name="extraInfo">Unused application data.</param>
    [LibraryImport("user32.dll", EntryPoint = "mouse_event")]
    private static partial void MouseEvent(uint flags, int dx, int dy, int data, nuint extraInfo);

    /// <summary>Synthesizes one key transition.</summary>
    /// <param name="key">The virtual-key code.</param>
    /// <param name="scanCode">Unused hardware scan code.</param>
    /// <param name="flags">Zero for a press, the key-up flag for a release.</param>
    /// <param name="extraInfo">Unused application data.</param>
    [LibraryImport("user32.dll", EntryPoint = "keybd_event")]
    private static partial void KeyboardEvent(byte key, byte scanCode, uint flags, nuint extraInfo);
}
