// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;
using Slfx77.Multitool.Core.Presentation;
using VirtualKey = Windows.System.VirtualKey;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     The pointer, key and timing policy of one <see cref="ViewportCameraInput" />; immutable, copied with
///     <c>with</c>.
/// </summary>
/// <remarks>
///     <para>
///         Distances are device-independent pixels (DIPs). Movement units, speeds, physics and world up are not here:
///         they come with the camera in <see cref="CameraMotionOptions" /> when the input is bound.
///     </para>
///     <para>
///         <see cref="Default" /> matches the gestures of the shared native scene presenter (orbit start, left drag
///         orbits at a full turn per viewport height, middle and right drag pan, Ctrl or Shift swaps them in orbit,
///         0.8 dolly per detent, a 4 DIP drag limit, input advanced by its own timer). <see cref="WorldTab" />
///         reproduces Bethesda Multitool's World tab: fly start, frame-driven, 0.003 radians of look per DIP applied
///         from the first movement, a right click steps back through the selection, no pan, and every key handled.
///     </para>
/// </remarks>
public sealed record ViewportCameraInputOptions
{
    private static readonly IReadOnlyDictionary<VirtualKey, string> NoKeyCommands =
        FrozenDictionary<VirtualKey, string>.Empty;

    private readonly double _dragThreshold = ViewportCameraInputPolicy.WorldTabDragThreshold;
    private readonly CameraMotionMode _initialMode = CameraMotionMode.Orbit;
    private readonly IReadOnlyDictionary<VirtualKey, string> _keyCommands = NoKeyCommands;
    private readonly ViewportPointerBinding _leftButton = ViewportPointerBinding.Look;
    private readonly double? _lookRadiansPerPixel;
    private readonly double _maximumPolarAngle = 11 * Math.PI / 12;
    private readonly ViewportPointerBinding _middleButton = ViewportPointerBinding.Pan;
    private readonly double _minimumPolarAngle = Math.PI / 12;
    private readonly double _orbitRadiansPerHeight = 2 * Math.PI;
    private readonly ViewportPointerBinding _rightButton = ViewportPointerBinding.Pan;
    private readonly TimeSpan _timerInterval = TimeSpan.FromMilliseconds(16);
    private readonly double _wheelFactorPerDetent = 0.8;

    /// <summary>Gets the shared scene presenter's gestures, used by hosts that set no options.</summary>
    public static ViewportCameraInputOptions Default { get; } = new();

    /// <summary>Gets the policy of Bethesda Multitool's World tab, for world viewers.</summary>
    public static ViewportCameraInputOptions WorldTab { get; } = new()
    {
        LookRadiansPerPixel = ViewportCameraInputPolicy.WorldTabLookRadiansPerPixel,
        DragThreshold = ViewportCameraInputPolicy.WorldTabDragThreshold,
        ApplyLookBeforeDrag = true,
        LeftButton = ViewportPointerBinding.Look,
        RightButton = ViewportPointerBinding.Back,
        MiddleButton = ViewportPointerBinding.None,
        SwapLookAndPanWithControlOrShift = false,
        HandleAllKeys = true,
        FrameDriven = true,
        InitialMode = CameraMotionMode.Fly
    };

    /// <summary>
    ///     Gets the mouse look of fly and walk modes in radians per DIP of drag, or null to use
    ///     <see cref="OrbitRadiansPerHeight" /> over the surface height instead; default null, World tab 0.003.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive and finite.</exception>
    public double? LookRadiansPerPixel
    {
        get => _lookRadiansPerPixel;
        init => _lookRadiansPerPixel = value is { } radians ? Positive(radians, nameof(LookRadiansPerPixel)) : null;
    }

    /// <summary>
    ///     Gets the angle in radians of a drag of one surface height when orbiting, and when looking without a per-DIP
    ///     gain; default two pi, one full turn.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive and finite.</exception>
    public double OrbitRadiansPerHeight
    {
        get => _orbitRadiansPerHeight;
        init => _orbitRadiansPerHeight = Positive(value, nameof(OrbitRadiansPerHeight));
    }

    /// <summary>Gets the smallest orbit angle from world up, in radians; default pi/12.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between zero and pi.</exception>
    /// <remarks>The input rejects options whose minimum is not below the maximum when it is constructed.</remarks>
    public double MinimumPolarAngle
    {
        get => _minimumPolarAngle;
        init => _minimumPolarAngle = Polar(value, nameof(MinimumPolarAngle));
    }

    /// <summary>Gets the largest orbit angle from world up, in radians; default 11 pi/12.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between zero and pi.</exception>
    public double MaximumPolarAngle
    {
        get => _maximumPolarAngle;
        init => _maximumPolarAngle = Polar(value, nameof(MaximumPolarAngle));
    }

    /// <summary>Gets the orbit distance multiplier of one detent away from the user; default 0.8.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not strictly between zero and one.</exception>
    public double WheelFactorPerDetent
    {
        get => _wheelFactorPerDetent;
        init => _wheelFactorPerDetent = double.IsFinite(value) && value is > 0 and < 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(WheelFactorPerDetent));
    }

    /// <summary>
    ///     Gets the click limit in DIPs: a press that moves strictly farther is a drag, exactly this far is still a
    ///     click (the World tab's rule); default 4.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive and finite.</exception>
    public double DragThreshold
    {
        get => _dragThreshold;
        init => _dragThreshold = Positive(value, nameof(DragThreshold));
    }

    /// <summary>
    ///     Gets whether a look drag turns the view from its first movement (the World tab) rather than after the
    ///     click limit, when it catches up from the press (the native scene input); default false. A press that turned
    ///     the view a little and stayed within the limit still clicks.
    /// </summary>
    public bool ApplyLookBeforeDrag { get; init; }

    /// <summary>Gets what the left button (and touch or pen contact) does; default and World tab look.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined binding.</exception>
    public ViewportPointerBinding LeftButton
    {
        get => _leftButton;
        init => _leftButton = Binding(value, nameof(LeftButton));
    }

    /// <summary>Gets what the right button does; default pan, World tab back.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined binding.</exception>
    public ViewportPointerBinding RightButton
    {
        get => _rightButton;
        init => _rightButton = Binding(value, nameof(RightButton));
    }

    /// <summary>Gets what the middle button does; default pan, World tab nothing.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined binding.</exception>
    public ViewportPointerBinding MiddleButton
    {
        get => _middleButton;
        init => _middleButton = Binding(value, nameof(MiddleButton));
    }

    /// <summary>
    ///     Gets whether Ctrl or Shift at a press swaps look and pan while orbiting; default true, World tab false.
    /// </summary>
    public bool SwapLookAndPanWithControlOrShift { get; init; } = true;

    /// <summary>
    ///     Gets the host's own key commands, raised as <see cref="ViewportKeyCommand.Custom" /> with the mapped
    ///     identifier: the World tab maps its digits (layer toggles), Enter (door warp) and P (copy pose). Empty by
    ///     default. The table is copied.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">
    ///     A key is reserved by the input (<see cref="ViewportCameraInputPolicy.IsReservedKey" />) or an identifier is
    ///     blank.
    /// </exception>
    public IReadOnlyDictionary<VirtualKey, string> KeyCommands
    {
        get => _keyCommands;
        init => _keyCommands = Commands(value, nameof(KeyCommands));
    }

    /// <summary>
    ///     Gets whether every key that reaches the surface is marked handled, as the World tab does, rather than only
    ///     the keys the input uses; default false.
    /// </summary>
    public bool HandleAllKeys { get; init; }

    /// <summary>
    ///     Gets whether the renderer advances the input once per frame through
    ///     <see cref="ViewportCameraInput.AdvanceFrame" /> (the World tab, which samples the camera after waiting for
    ///     its frame slot), rather than the input advancing itself on a timer; default false.
    /// </summary>
    public bool FrameDriven { get; init; }

    /// <summary>
    ///     Gets the mode a new binding starts in; walk falls back to fly without ground support; default orbit, World
    ///     tab fly.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined mode.</exception>
    public CameraMotionMode InitialMode
    {
        get => _initialMode;
        init => _initialMode = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(InitialMode));
    }

    /// <summary>
    ///     Gets the tick interval of a timer-driven input; default 16 ms. Ignored when <see cref="FrameDriven" />.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The interval is not positive.</exception>
    public TimeSpan TimerInterval
    {
        get => _timerInterval;
        init => _timerInterval = value > TimeSpan.Zero
            ? value
            : throw new ArgumentOutOfRangeException(nameof(TimerInterval));
    }

    /// <summary>Rejects options whose orbit interval is empty, before any handler is installed.</summary>
    /// <param name="parameterName">The caller's parameter that carries these options, named in the exception.</param>
    /// <exception cref="ArgumentException">The minimum polar angle is not below the maximum.</exception>
    internal void Validate(string parameterName)
    {
        if (MinimumPolarAngle >= MaximumPolarAngle)
        {
            throw new ArgumentException("The minimum polar angle must be below the maximum.", parameterName);
        }
    }

    /// <summary>Admits a positive finite gain or distance.</summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The property name for the exception.</param>
    /// <returns>The value.</returns>
    private static double Positive(double value, string name)
    {
        return double.IsFinite(value) && value > 0 ? value : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Admits an angle from world up strictly between the poles.</summary>
    /// <param name="value">The angle in radians.</param>
    /// <param name="name">The property name for the exception.</param>
    /// <returns>The angle.</returns>
    private static double Polar(double value, string name)
    {
        return double.IsFinite(value) && value > 0 && value < Math.PI
            ? value
            : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Admits a defined button binding.</summary>
    /// <param name="value">The binding.</param>
    /// <param name="name">The property name for the exception.</param>
    /// <returns>The binding.</returns>
    private static ViewportPointerBinding Binding(ViewportPointerBinding value, string name)
    {
        return Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Copies a host key table after rejecting reserved keys and blank identifiers.</summary>
    /// <param name="value">The host's table.</param>
    /// <param name="name">The property name for the exception.</param>
    /// <returns>A frozen copy.</returns>
    private static FrozenDictionary<VirtualKey, string> Commands(IReadOnlyDictionary<VirtualKey, string> value,
        string name)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Keys.Any(key => ViewportCameraInputPolicy.IsReservedKey((int)key)))
        {
            throw new ArgumentException("A key command cannot use a movement key or a reserved input key.", name);
        }

        if (value.Values.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("A key command needs a non-blank identifier.", name);
        }

        return value.ToFrozenDictionary();
    }
}
