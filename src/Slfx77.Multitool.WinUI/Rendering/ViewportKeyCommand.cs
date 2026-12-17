// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     A viewport command decoded from a key press or a <see cref="ViewportPointerBinding.Back" /> click.
/// </summary>
/// <remarks>
///     The key table is Bethesda Multitool's World tab (<see cref="ViewportCameraInputPolicy.KeyCommandFor" />).
///     The input carries out only <see cref="ToggleWalk" /> itself; every command is reported through
///     <see cref="ViewportCameraInput.KeyCommand" /> so the host can act on it or keep its controls in step.
/// </remarks>
public enum ViewportKeyCommand
{
    /// <summary>The key is not a command: a movement key, or a key the input ignores.</summary>
    None,

    /// <summary>A key the host mapped in <see cref="ViewportCameraInputOptions.KeyCommands" />.</summary>
    Custom,

    /// <summary>F: switches between fly and walk (walk only where ground can be sampled).</summary>
    ToggleWalk,

    /// <summary>R (unless a text field has focus) or Home: frame the current scene again.</summary>
    Reframe,

    /// <summary>Escape: clear the selection. Unlike the other commands it repeats while the key is held.</summary>
    ClearSelection,

    /// <summary>E while walking: pick whatever lies at the center of the view.</summary>
    PickCenter,

    /// <summary>
    ///     Q while walking, or a click of a <see cref="ViewportPointerBinding.Back" /> button: the previous selection.
    /// </summary>
    SelectPrevious,

    /// <summary>Page Up: draw farther (the World tab multiplies its draw distance by 1.25).</summary>
    IncreaseDrawDistance,

    /// <summary>Page Down: draw nearer (the World tab divides its draw distance by 1.25).</summary>
    DecreaseDrawDistance
}
