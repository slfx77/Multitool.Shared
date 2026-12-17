// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     The pure decisions of viewport camera input: the key table, movement axes, button bindings, drag and click
///     classification, look gains and wheel steps.
/// </summary>
/// <remarks>
///     <para>
///         This file depends only on the base class library, so its rules are tested headlessly by linking it into
///         the WinUI test project; <see cref="ViewportCameraInput" /> and <c>NativeSceneCameraInput</c> both decide
///         through it. Keys are Win32 virtual-key codes, which are the numeric values of
///         <c>Windows.System.VirtualKey</c>. Pointer coordinates are device-independent pixels (DIPs).
///     </para>
///     <para>
///         Where Bethesda Multitool's World tab (donor snapshot 521559b8) and the existing native scene input differ,
///         both rules are kept and named: <see cref="ExceedsDragThreshold" /> is the World tab's strict click limit,
///         <see cref="ReachesDragThreshold" /> and <see cref="IsWithinClickDistance" /> are the scene input's,
///         <see cref="LookPerPixel" /> is the World tab's resolution-independent mouse look and
///         <see cref="LookPerHeight" /> the scene input's per-viewport-height gain.
///     </para>
/// </remarks>
public static class ViewportCameraInputPolicy
{
    /// <summary>
    ///     The World tab's mouse look, in radians per DIP of drag (<c>FlythroughCameraController.MouseSensitivity</c>).
    /// </summary>
    public const double WorldTabLookRadiansPerPixel = 0.003;

    /// <summary>
    ///     The World tab's click limit in DIPs (<c>ClickMoveThresholdPixels</c>); moving farther makes a drag.
    /// </summary>
    public const double WorldTabDragThreshold = 4;

    /// <summary>The raw wheel delta of one detent.</summary>
    public const int WheelDetent = 120;

    private const int Shift = 0x10;
    private const int Control = 0x11;
    private const int Escape = 0x1B;
    private const int Space = 0x20;
    private const int PageUp = 0x21;
    private const int PageDown = 0x22;
    private const int Home = 0x24;
    private const int KeyA = 0x41;
    private const int KeyD = 0x44;
    private const int KeyE = 0x45;
    private const int KeyF = 0x46;
    private const int KeyQ = 0x51;
    private const int KeyR = 0x52;
    private const int KeyS = 0x53;
    private const int KeyW = 0x57;

    /// <summary>
    ///     Whether a key moves the camera or modifies movement while held: W, A, S, D, Q, E, Shift, Ctrl, Space.
    /// </summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <returns>True for the movement and modifier keys shared by the World tab and the native scene input.</returns>
    public static bool IsMovementKey(int virtualKey)
    {
        return virtualKey is KeyW or KeyA or KeyS or KeyD or KeyQ or KeyE or Shift or Control or Space;
    }

    /// <summary>The movement one held key contributes, as (right, world up, forward) axes.</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <returns>
    ///     A unit axis for D, A, E, Q, W and S (E rises and Q sinks along world up; walking ignores that axis), zero
    ///     otherwise. Summing the held keys gives the movement input; opposite keys cancel and the camera motion
    ///     normalizes a diagonal.
    /// </returns>
    public static Vector3 MovementAxis(int virtualKey)
    {
        return virtualKey switch
        {
            KeyD => new Vector3(1, 0, 0),
            KeyA => new Vector3(-1, 0, 0),
            KeyE => new Vector3(0, 1, 0),
            KeyQ => new Vector3(0, -1, 0),
            KeyW => new Vector3(0, 0, 1),
            KeyS => new Vector3(0, 0, -1),
            _ => Vector3.Zero
        };
    }

    /// <summary>Whether a held key multiplies movement by the boost factor (Shift).</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <returns>True for Shift.</returns>
    public static bool IsBoostKey(int virtualKey)
    {
        return virtualKey == Shift;
    }

    /// <summary>Whether a held key multiplies movement by the slow factor (Ctrl).</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <returns>True for Ctrl.</returns>
    public static bool IsSlowKey(int virtualKey)
    {
        return virtualKey == Control;
    }

    /// <summary>Whether a held key jumps while walking (Space).</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <returns>True for Space.</returns>
    public static bool IsJumpKey(int virtualKey)
    {
        return virtualKey == Space;
    }

    /// <summary>
    ///     Decodes a key press with the World tab's table (<c>WorldView3DControl.Input.cs</c>, OnRenderPanelKeyDown).
    /// </summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <param name="walking">
    ///     Whether the camera is in walk mode, where E and Q stop moving vertically and become commands.
    /// </param>
    /// <param name="customMapped">Whether the host mapped this key to a command of its own.</param>
    /// <param name="textEntryFocused">Whether a text field holds focus, which leaves R to the field.</param>
    /// <returns>
    ///     The command, in the World tab's order: F toggles walking, Page Up and Page Down change the draw distance,
    ///     Escape clears the selection, E and Q pick and step back while walking, R (outside text entry) and Home
    ///     reframe; any other host-mapped key is <see cref="ViewportKeyCommand.Custom" />. The host cannot remap a
    ///     reserved key (<see cref="IsReservedKey" />), so a mapping never hides a movement key or a generic command.
    /// </returns>
    public static ViewportKeyCommand KeyCommandFor(int virtualKey, bool walking, bool customMapped,
        bool textEntryFocused)
    {
        return virtualKey switch
        {
            KeyF => ViewportKeyCommand.ToggleWalk,
            PageUp => ViewportKeyCommand.IncreaseDrawDistance,
            PageDown => ViewportKeyCommand.DecreaseDrawDistance,
            Escape => ViewportKeyCommand.ClearSelection,
            KeyE when walking => ViewportKeyCommand.PickCenter,
            KeyQ when walking => ViewportKeyCommand.SelectPrevious,
            KeyR when !textEntryFocused => ViewportKeyCommand.Reframe,
            Home => ViewportKeyCommand.Reframe,
            _ when customMapped && !IsReservedKey(virtualKey) => ViewportKeyCommand.Custom,
            _ => ViewportKeyCommand.None
        };
    }

    /// <summary>
    ///     Whether a command fires once per press rather than on every keyboard repeat (the World tab's latch).
    /// </summary>
    /// <param name="command">A decoded command.</param>
    /// <returns>True for every command except <see cref="ViewportKeyCommand.ClearSelection" /> and None.</returns>
    public static bool IsLatched(ViewportKeyCommand command)
    {
        return command is not (ViewportKeyCommand.None or ViewportKeyCommand.ClearSelection);
    }

    /// <summary>Whether a key belongs to the input itself, so a host cannot map it to a custom command.</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <returns>True for the movement keys and for F, R, Home, Escape, Page Up and Page Down.</returns>
    /// <remarks>
    ///     Digits, Enter, P and the remaining keys stay free for host commands (the World tab's layer toggles, door
    ///     warp and pose copy).
    /// </remarks>
    public static bool IsReservedKey(int virtualKey)
    {
        return IsMovementKey(virtualKey) || virtualKey is KeyF or KeyR or Home or Escape or PageUp or PageDown;
    }

    /// <summary>Builds the pressed-button mask used to recognize a single-button gesture.</summary>
    /// <param name="left">The left button (or touch and pen contact).</param>
    /// <param name="right">The right button.</param>
    /// <param name="middle">The middle button.</param>
    /// <param name="extra">Either extended button, which never starts a gesture.</param>
    /// <returns>Bit 1 left, 2 right, 4 middle and 8 for an extended button.</returns>
    public static int ButtonMask(bool left, bool right, bool middle, bool extra)
    {
        return (left ? 1 : 0) | (right ? 2 : 0) | (middle ? 4 : 0) | (extra ? 8 : 0);
    }

    /// <summary>Resolves what a press does from the buttons it holds.</summary>
    /// <param name="buttonMask">A mask from <see cref="ButtonMask" />.</param>
    /// <param name="left">The left button's binding.</param>
    /// <param name="right">The right button's binding.</param>
    /// <param name="middle">The middle button's binding.</param>
    /// <returns>
    ///     The binding of the single pressed button, or None for a chord, an extended button or no button.
    /// </returns>
    public static ViewportPointerBinding BindingFor(int buttonMask, ViewportPointerBinding left,
        ViewportPointerBinding right, ViewportPointerBinding middle)
    {
        return buttonMask switch
        {
            1 => left,
            2 => right,
            4 => middle,
            _ => ViewportPointerBinding.None
        };
    }

    /// <summary>
    ///     Whether a press swaps looking and panning (the native scene input's orbit-mode modifier option).
    /// </summary>
    /// <param name="swapEnabled">Whether the option is on.</param>
    /// <param name="orbiting">Whether the free camera is orbiting.</param>
    /// <param name="controlOrShift">Whether Ctrl or Shift is held at the press.</param>
    /// <returns>True only when all three hold.</returns>
    public static bool SwapsLookAndPan(bool swapEnabled, bool orbiting, bool controlOrShift)
    {
        return swapEnabled && orbiting && controlOrShift;
    }

    /// <summary>Applies <see cref="SwapsLookAndPan" /> to a binding.</summary>
    /// <param name="binding">The button's binding.</param>
    /// <param name="swap">Whether the press swaps looking and panning.</param>
    /// <returns>Pan for Look and Look for Pan when swapping; otherwise the binding unchanged.</returns>
    public static ViewportPointerBinding Swap(ViewportPointerBinding binding, bool swap)
    {
        if (!swap)
        {
            return binding;
        }

        return binding switch
        {
            ViewportPointerBinding.Look => ViewportPointerBinding.Pan,
            ViewportPointerBinding.Pan => ViewportPointerBinding.Look,
            _ => binding
        };
    }

    /// <summary>
    ///     The World tab's drag rule: a press becomes a drag once it has moved strictly farther than the limit.
    /// </summary>
    /// <param name="dx">Rightward displacement from the press, in DIPs.</param>
    /// <param name="dy">Downward displacement from the press, in DIPs.</param>
    /// <param name="threshold">The click limit in DIPs.</param>
    /// <returns>True beyond the limit; exactly at the limit is still a click.</returns>
    public static bool ExceedsDragThreshold(double dx, double dy, double threshold)
    {
        return Math.Sqrt(dx * dx + dy * dy) > threshold;
    }

    /// <summary>
    ///     The native scene input's drag rule: a press becomes a drag once it has moved at least the threshold.
    /// </summary>
    /// <param name="dx">Rightward displacement from the press, in DIPs.</param>
    /// <param name="dy">Downward displacement from the press, in DIPs.</param>
    /// <param name="threshold">The drag threshold in DIPs.</param>
    /// <returns>True at or beyond the threshold.</returns>
    public static bool ReachesDragThreshold(double dx, double dy, double threshold)
    {
        return Math.Sqrt(dx * dx + dy * dy) >= threshold;
    }

    /// <summary>The native scene input's release rule: a stationary click ends strictly inside the threshold.</summary>
    /// <param name="dx">Rightward displacement from the press, in DIPs.</param>
    /// <param name="dy">Downward displacement from the press, in DIPs.</param>
    /// <param name="threshold">The drag threshold in DIPs.</param>
    /// <returns>True strictly inside the threshold; false for a non-finite displacement.</returns>
    public static bool IsWithinClickDistance(double dx, double dy, double threshold)
    {
        return Math.Sqrt(dx * dx + dy * dy) < threshold;
    }

    /// <summary>The World tab's mouse look: a fixed angle per DIP, independent of the viewport size.</summary>
    /// <param name="dx">Rightward drag in DIPs.</param>
    /// <param name="dy">Downward drag in DIPs.</param>
    /// <param name="radiansPerPixel">
    ///     Radians per DIP; the World tab uses <see cref="WorldTabLookRadiansPerPixel" />.
    /// </param>
    /// <returns>Yaw right and pitch up in radians: dragging right turns right, dragging down looks down.</returns>
    public static Vector2 LookPerPixel(double dx, double dy, double radiansPerPixel)
    {
        return new Vector2((float)(dx * radiansPerPixel), (float)(-dy * radiansPerPixel));
    }

    /// <summary>The native scene input's look and orbit gain: a fixed angle per viewport height.</summary>
    /// <param name="dx">Rightward drag in DIPs.</param>
    /// <param name="dy">Downward drag in DIPs.</param>
    /// <param name="radiansPerHeight">Radians for a drag of one viewport height.</param>
    /// <param name="height">The viewport height in DIPs.</param>
    /// <returns>Yaw right and pitch up in radians; the same drag turns less on a taller viewport.</returns>
    public static Vector2 LookPerHeight(double dx, double dy, double radiansPerHeight, double height)
    {
        return new Vector2((float)(radiansPerHeight * dx / height), (float)(-radiansPerHeight * dy / height));
    }

    /// <summary>Converts a raw wheel delta, or a sum of deltas, to detents.</summary>
    /// <param name="rawDelta">The raw delta; 120 is one detent away from the user.</param>
    /// <returns>Signed detents; positive speeds flight up.</returns>
    public static float WheelSteps(int rawDelta)
    {
        return rawDelta / 120f;
    }

    /// <summary>The orbit dolly factor of a raw wheel delta.</summary>
    /// <param name="factorPerDetent">Distance multiplier of one positive detent, between zero and one.</param>
    /// <param name="rawDelta">The raw delta, or a sum of deltas.</param>
    /// <returns>
    ///     <paramref name="factorPerDetent" /> raised to the number of detents; positive detents move inward.
    /// </returns>
    public static double DollyFactor(double factorPerDetent, int rawDelta)
    {
        return Math.Pow(factorPerDetent, rawDelta / 120d);
    }

    /// <summary>Whether a point lies in the closed rectangle of a laid-out surface.</summary>
    /// <param name="x">Horizontal position in DIPs.</param>
    /// <param name="y">Vertical position in DIPs.</param>
    /// <param name="width">The surface width in DIPs.</param>
    /// <param name="height">The surface height in DIPs.</param>
    /// <returns>False for an empty or non-finite surface and for a non-finite point; edges are inside.</returns>
    public static bool IsInside(double x, double y, double width, double height)
    {
        return double.IsFinite(width) && width > 0 &&
               double.IsFinite(height) && height > 0 && double.IsFinite(x) && double.IsFinite(y) &&
               x >= 0 && x <= width && y >= 0 && y <= height;
    }
}
