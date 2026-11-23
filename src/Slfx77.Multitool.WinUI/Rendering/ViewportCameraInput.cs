// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Presentation;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     Camera input for any viewport surface: orbit, fly and walk over <see cref="CameraNavigation" />,
///     <see cref="CameraMotion" /> and an optional <see cref="ICameraCollisionProvider" />, owned by the input rather
///     than by a scene view.
/// </summary>
/// <remarks>
///     <para>
///         Pointer and wheel input accumulate, and held keys are sampled, when the camera advances. With
///         <see cref="ViewportCameraInputOptions.FrameDriven" /> the renderer calls <see cref="AdvanceFrame" /> once
///         per frame after waiting for its frame slot, so the frame draws the freshest pose (Bethesda Multitool's World
///         tab); otherwise the input advances itself on a dispatcher timer while keys are held or the camera walks, and
///         applies pointer and wheel input at once. Either way the measured interval passes through a
///         <see cref="FrameDeltaFilter" /> (median of three, then the motion's ceiling), so speed follows elapsed time,
///         not the rate of input events, and a lone stalled frame cannot jump the camera.
///     </para>
///     <para>
///         Within one advance the order is the World tab's: pan, then (when orbiting) orbit and dolly, or (when flying
///         or walking) wheel speed, look, movement and walk physics through <see cref="CameraMotion.Advance" />. Key
///         commands and clicks are decoded by <see cref="ViewportCameraInputPolicy" /> and reported through
///         <see cref="KeyCommand" /> and <see cref="Click" />; the input itself performs only the fly and walk toggle,
///         never picking, framing or selection.
///     </para>
///     <para>
///         All members run on the surface's UI thread. The input subscribes to the surface for its lifetime and acts
///         only while bound; it owns no renderer, scene or source and borrows the collision provider. Pointer capture
///         taken by a gesture is released on release, cancellation, unbinding and disposal; releases requested from
///         a layout, focus or render callback are deferred to a later dispatcher turn. Projection presets (S4.4) and
///         picking orchestration (S4.5) build on this type and are not part of it. Adapted from the World tab's input
///         (donor snapshot 521559b8, see this directory's NOTICE.md).
///     </para>
/// </remarks>
public sealed class ViewportCameraInput : IDisposable
{
    private readonly HashSet<VirtualKey> _heldKeys = [];
    private readonly HashSet<VirtualKey> _latchedKeys = [];
    private readonly Control _surface;
    private readonly DispatcherQueueTimer? _timer;
    private bool _bound;
    private ICameraCollisionProvider? _collision;
    private bool _disposed;
    private Exception? _failure;
    private FrameDeltaFilter _filter = new();
    private bool _frameRequested;
    private ViewportPointerBinding _gesture;
    private bool _gestureCaptured;
    private bool _gestureDragged;
    private Point _gestureLast;
    private Pointer? _gesturePointer;
    private Point _gesturePress;
    private bool _hasLook;
    private bool _hasPan;
    private double _lookX;
    private double _lookY;
    private CameraMotionState? _motion;
    private bool _notificationQueued;
    private double _panX;
    private double _panY;
    private CancellationToken _sourceCancellation;
    private CameraNavigationState? _state;
    private long _tickTimestamp;
    private int _wheel;

    /// <summary>
    ///     Subscribes to one surface without binding a camera; input is ignored until <see cref="Bind" />.
    /// </summary>
    /// <param name="surface">The focusable viewport control, normally a <see cref="NativeViewport" />.</param>
    /// <param name="options">The pointer, key and timing policy.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The options' orbit interval is empty.</exception>
    /// <exception cref="InvalidOperationException">The caller is not on the surface's UI thread.</exception>
    public ViewportCameraInput(Control surface, ViewportCameraInputOptions options)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate(nameof(options));
        _surface = surface;
        Options = options;
        VerifyAccess();
        if (!options.FrameDriven)
        {
            _timer = surface.DispatcherQueue.CreateTimer();
            _timer.Interval = options.TimerInterval;
            _timer.IsRepeating = true;
            _timer.Tick += OnTick;
        }

        surface.PointerPressed += OnPointerPressed;
        surface.PointerMoved += OnPointerMoved;
        surface.PointerReleased += OnPointerReleased;
        surface.PointerCanceled += OnPointerLost;
        surface.PointerCaptureLost += OnPointerLost;
        surface.PointerWheelChanged += OnPointerWheelChanged;
        surface.KeyDown += OnKeyDown;
        surface.KeyUp += OnKeyUp;
        surface.GotFocus += OnGotFocus;
        surface.LostFocus += OnLostFocus;
        surface.Unloaded += OnUnloaded;
    }

    /// <summary>Gets the policy this input was created with.</summary>
    public ViewportCameraInputOptions Options { get; }

    /// <summary>
    ///     Gets whether the renderer drives this input through <see cref="AdvanceFrame" /> (no own timer).
    /// </summary>
    public bool FrameDriven => Options.FrameDriven;

    /// <summary>Gets whether a camera is bound and its source has not been canceled.</summary>
    public bool IsBound
    {
        get
        {
            VerifyAccess();
            return IsCurrent;
        }
    }

    /// <summary>Gets the camera of the last applied frame, or null while unbound.</summary>
    public CameraNavigationState? State
    {
        get
        {
            VerifyAccess();
            return IsCurrent ? _state : null;
        }
    }

    /// <summary>Gets the mode, speeds and walk physics of the last applied frame, or null while unbound.</summary>
    public CameraMotionState? Motion
    {
        get
        {
            VerifyAccess();
            return IsCurrent ? _motion : null;
        }
    }

    /// <summary>Gets the current navigation mode; an unbound input reports orbit.</summary>
    public CameraMotionMode Mode
    {
        get
        {
            VerifyAccess();
            return IsCurrent ? _motion!.Mode : CameraMotionMode.Orbit;
        }
    }

    /// <summary>Gets whether the bound collision provider samples ground, which walking requires.</summary>
    public bool CanWalk
    {
        get
        {
            VerifyAccess();
            return IsCurrent && CameraMotion.CanUseMode(CameraMotionMode.Walk, _collision);
        }
    }

    /// <summary>
    ///     Gets whether the camera still needs frames: it walks, a movement key is held, or pointer or wheel input
    ///     waits for the next advance. A renderer that idles can report this through its own
    ///     <see cref="INativeViewportRenderer.RequiresContinuousFrames" />.
    /// </summary>
    public bool RequiresContinuousFrames
    {
        get
        {
            VerifyAccess();
            return IsCurrent && (_motion!.Mode == CameraMotionMode.Walk || _heldKeys.Count > 0 || _hasLook ||
                                 _hasPan || _wheel != 0);
        }
    }

    /// <summary>Gets the last input, provider or subscriber failure; cleared by <see cref="Bind" />.</summary>
    public Exception? Failure
    {
        get
        {
            VerifyAccess();
            return _failure;
        }
    }

    /// <summary>Gets whether a binding exists, the input is alive and its source is not canceled.</summary>
    private bool IsCurrent => !_disposed && _bound && !_sourceCancellation.IsCancellationRequested;

    /// <summary>Detaches every handler, stops the timer and releases any pointer capture; idempotent.</summary>
    /// <exception cref="InvalidOperationException">The caller is not on the surface's UI thread.</exception>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        VerifyAccess();
        Unbind(false);
        _disposed = true;
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= OnTick;
        }

        _surface.PointerPressed -= OnPointerPressed;
        _surface.PointerMoved -= OnPointerMoved;
        _surface.PointerReleased -= OnPointerReleased;
        _surface.PointerCanceled -= OnPointerLost;
        _surface.PointerCaptureLost -= OnPointerLost;
        _surface.PointerWheelChanged -= OnPointerWheelChanged;
        _surface.KeyDown -= OnKeyDown;
        _surface.KeyUp -= OnKeyUp;
        _surface.GotFocus -= OnGotFocus;
        _surface.LostFocus -= OnLostFocus;
        _surface.Unloaded -= OnUnloaded;
    }

    /// <summary>
    ///     Reports, on a later dispatcher turn, that the camera, mode, speed, binding or failure changed.
    /// </summary>
    public event EventHandler? StateChanged;

    /// <summary>Reports a click of a <see cref="ViewportPointerBinding.Look" /> button, for picking.</summary>
    public event EventHandler<ViewportClickEventArgs>? Click;

    /// <summary>Reports a decoded key command or a <see cref="ViewportPointerBinding.Back" /> click.</summary>
    public event EventHandler<ViewportKeyCommandEventArgs>? KeyCommand;

    /// <summary>
    ///     Raised once when frame-driven input arrives and no frame has run since; a renderer that draws only when
    ///     invalidated calls <see cref="NativeViewport.Invalidate" /> here.
    /// </summary>
    public event EventHandler? FrameRequested;

    /// <summary>Binds a camera, replacing any previous binding, its held input and its walk physics.</summary>
    /// <param name="camera">The camera the view currently shows.</param>
    /// <param name="motion">Movement units, speeds, physics and world up of this camera's document.</param>
    /// <param name="collision">The document's collision queries, borrowed; ground sampling enables walking.</param>
    /// <param name="sourceCancellation">
    ///     The lifetime of the document; once canceled, input stops and the binding clears.
    /// </param>
    /// <remarks>
    ///     The binding starts in <see cref="ViewportCameraInputOptions.InitialMode" />, walk falling back to fly
    ///     without ground support, and a walking start is seated on the ground at once. Speeds start from
    ///     <paramref name="motion" />; use <see cref="SetCamera" /> to move a bound camera without resetting them.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The camera or the motion options are null.</exception>
    /// <exception cref="OperationCanceledException">The source is already canceled.</exception>
    /// <exception cref="ObjectDisposedException">The input is disposed.</exception>
    public void Bind(CameraNavigationState camera, CameraMotionOptions motion, ICameraCollisionProvider? collision,
        CancellationToken sourceCancellation = default)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(motion);
        sourceCancellation.ThrowIfCancellationRequested();
        var mode = Options.InitialMode == CameraMotionMode.Walk &&
                   !CameraMotion.CanUseMode(CameraMotionMode.Walk, collision)
            ? CameraMotionMode.Fly
            : Options.InitialMode;
        var state = CameraMotion.Create(motion, mode, collision);
        ResetInput(false);
        _filter = new FrameDeltaFilter(motion.MaximumDeltaSeconds);
        _state = camera;
        _motion = state;
        _collision = collision;
        _sourceCancellation = sourceCancellation;
        _bound = true;
        _failure = null;
        if (mode == CameraMotionMode.Walk)
        {
            Seat();
        }

        RefreshTimer();
        QueueStateChanged();
    }

    /// <summary>Unbinds the camera, dropping held input and releasing pointer capture.</summary>
    /// <exception cref="ObjectDisposedException">The input is disposed.</exception>
    public void ClearBinding()
    {
        VerifyAlive();
        Unbind(false);
        QueueStateChanged();
    }

    /// <summary>
    ///     Switches between orbit, fly and walk, keeping the camera and the speeds of both movement modes.
    /// </summary>
    /// <param name="mode">The new mode; walk needs ground support.</param>
    /// <remarks>Entering walk seats the camera on the ground at once, as the World tab does.</remarks>
    /// <exception cref="NotSupportedException">Walk was requested without ground support.</exception>
    /// <exception cref="InvalidOperationException">No camera is bound.</exception>
    /// <exception cref="OperationCanceledException">The bound source was canceled; the binding is cleared.</exception>
    public void SetMode(CameraMotionMode mode)
    {
        VerifyAlive();
        RequireCurrent();
        SetModeCore(mode);
    }

    /// <summary>
    ///     Moves the bound camera (framing, focus transfer, navigation to an element) without resetting speeds.
    /// </summary>
    /// <param name="camera">The new camera.</param>
    /// <remarks>
    ///     Pointer and wheel input still waiting for a frame is dropped and walk physics restart, so a walking camera
    ///     is seated at the new place at once instead of falling or easing from the old one.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The camera is null.</exception>
    /// <exception cref="InvalidOperationException">No camera is bound.</exception>
    /// <exception cref="OperationCanceledException">The bound source was canceled; the binding is cleared.</exception>
    public void SetCamera(CameraNavigationState camera)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(camera);
        RequireCurrent();
        var mode = _motion!.Mode;
        _motion = CameraMotion.ChangeMode(CameraMotion.ChangeMode(_motion, CameraMotionMode.Orbit), mode, _collision);
        ClearPending();
        _state = camera;
        if (mode == CameraMotionMode.Walk)
        {
            Seat();
        }

        QueueStateChanged();
    }

    /// <summary>
    ///     Advances the camera by one rendered frame; called by the renderer after it waits for its frame slot.
    /// </summary>
    /// <param name="seconds">The measured interval since the previous frame; finite and not negative.</param>
    /// <returns>The camera to draw this frame, or null while unbound.</returns>
    /// <remarks>
    ///     The interval is filtered (median of three, then the motion's ceiling); a filtered interval of zero applies
    ///     nothing and keeps pending input for the next frame, as the World tab does. Clamped and raw intervals give
    ///     the same result, so <see cref="NativeViewportFrame.DeltaSeconds" /> may be passed directly. Provider and
    ///     arithmetic failures are recorded in <see cref="Failure" /> and leave the previous camera in place.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The interval is negative or not finite.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The input is timer-driven, or the caller is on another thread.
    /// </exception>
    public CameraNavigationState? AdvanceFrame(double seconds)
    {
        VerifyAccess();
        if (!double.IsFinite(seconds) || seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (!Options.FrameDriven)
        {
            throw new InvalidOperationException("A timer-driven camera input advances itself.");
        }

        _frameRequested = false;
        if (!Admit())
        {
            return null;
        }

        var elapsed = _filter.Push((float)Math.Min(seconds, float.MaxValue));
        if (elapsed > 0)
        {
            ApplyInput(elapsed);
        }

        return IsCurrent ? _state : null;
    }

    /// <summary>Admits input for the current binding, clearing it once its source is canceled.</summary>
    /// <returns>Whether the event may change the camera.</returns>
    private bool Admit()
    {
        if (_disposed || !_bound)
        {
            return false;
        }

        if (!_sourceCancellation.IsCancellationRequested)
        {
            return true;
        }

        Unbind(true);
        QueueStateChanged();
        return false;
    }

    /// <summary>Requires a live binding for an explicit command, clearing a canceled one.</summary>
    /// <exception cref="InvalidOperationException">No camera is bound.</exception>
    /// <exception cref="OperationCanceledException">The bound source was canceled.</exception>
    private void RequireCurrent()
    {
        if (!_bound)
        {
            throw new InvalidOperationException("No camera is bound to this input.");
        }

        if (!_sourceCancellation.IsCancellationRequested)
        {
            return;
        }

        var token = _sourceCancellation;
        Unbind(false);
        QueueStateChanged();
        throw new OperationCanceledException("The bound camera's source was canceled.", token);
    }

    /// <summary>Changes mode for a live binding and seats a walking camera.</summary>
    /// <param name="mode">The requested mode.</param>
    /// <exception cref="NotSupportedException">Walk was requested without ground support.</exception>
    private void SetModeCore(CameraMotionMode mode)
    {
        var motion = CameraMotion.ChangeMode(_motion!, mode, _collision);
        if (ReferenceEquals(motion, _motion))
        {
            return;
        }

        _motion = motion;
        if (mode == CameraMotionMode.Walk)
        {
            Seat();
        }

        RefreshTimer();
        QueueStateChanged();
    }

    /// <summary>Seats a walking camera with a zero-time advance, recording a provider failure.</summary>
    private void Seat()
    {
        try
        {
            var result = CameraMotion.Advance(_state!, _motion!, default, 0, _collision, _sourceCancellation);
            _state = result.Camera;
            _motion = result.Motion;
        }
        catch (Exception failure)
        {
            RecordFailure(failure);
        }
    }

    /// <summary>Drops the binding and all transient input.</summary>
    /// <param name="deferRelease">Whether pointer capture must be released on a later dispatcher turn.</param>
    private void Unbind(bool deferRelease)
    {
        ResetInput(deferRelease);
        _bound = false;
        _state = null;
        _motion = null;
        _collision = null;
        _sourceCancellation = default;
        _timer?.Stop();
    }

    /// <summary>Drops held keys, latches, the gesture and pending pointer input.</summary>
    /// <param name="deferRelease">Whether pointer capture must be released on a later dispatcher turn.</param>
    private void ResetInput(bool deferRelease)
    {
        _heldKeys.Clear();
        _latchedKeys.Clear();
        EndGesture(deferRelease);
        ClearPending();
        _frameRequested = false;
    }

    /// <summary>Drops pointer and wheel input not yet applied.</summary>
    private void ClearPending()
    {
        _hasLook = false;
        _hasPan = false;
        _lookX = 0;
        _lookY = 0;
        _panX = 0;
        _panY = 0;
        _wheel = 0;
    }

    /// <summary>
    ///     Applies pending pointer and wheel input, held keys and walk physics over one filtered interval.
    /// </summary>
    /// <param name="elapsed">Filtered seconds; zero applies pointer and wheel input without movement.</param>
    private void ApplyInput(float elapsed)
    {
        PruneReleasedKeys();
        var camera = _state!;
        var motion = _motion!;
        var hasLook = _hasLook;
        var lookX = _lookX;
        var lookY = _lookY;
        var hasPan = _hasPan;
        var panX = _panX;
        var panY = _panY;
        var wheel = _wheel;
        ClearPending();
        try
        {
            if (hasPan)
            {
                camera = Pan(camera, panX, panY);
            }

            if (motion.Mode == CameraMotionMode.Orbit)
            {
                if (hasLook)
                {
                    camera = Orbit(camera, motion.Options.WorldUp, lookX, lookY);
                }

                if (wheel != 0)
                {
                    camera = CameraNavigation.Dolly(camera,
                        ViewportCameraInputPolicy.DollyFactor(Options.WheelFactorPerDetent, wheel));
                }
            }
            else if (motion.Mode == CameraMotionMode.Walk || _heldKeys.Count > 0 || hasLook || wheel != 0)
            {
                var input = HeldInput(hasLook ? LookRadians(lookX, lookY) : Vector2.Zero, wheel);
                var result = CameraMotion.Advance(camera, motion, input, elapsed, _collision, _sourceCancellation);
                camera = result.Camera;
                motion = result.Motion;
            }
        }
        catch (OperationCanceledException) when (_sourceCancellation.IsCancellationRequested)
        {
            Unbind(true);
            QueueStateChanged();
            return;
        }
        catch (Exception failure)
        {
            RecordFailure(failure);
            return;
        }

        Publish(camera, motion);
    }

    /// <summary>Builds one motion sample from the held keys, a look angle and a wheel sum.</summary>
    /// <param name="look">Yaw right and pitch up in radians.</param>
    /// <param name="wheel">The raw wheel delta accumulated since the last advance.</param>
    /// <returns>The sample for <see cref="CameraMotion.Advance" />.</returns>
    private CameraMotionInput HeldInput(Vector2 look, int wheel)
    {
        var movement = Vector3.Zero;
        var boost = false;
        var slow = false;
        var jump = false;
        foreach (var key in _heldKeys)
        {
            var code = (int)key;
            movement += ViewportCameraInputPolicy.MovementAxis(code);
            boost |= ViewportCameraInputPolicy.IsBoostKey(code);
            slow |= ViewportCameraInputPolicy.IsSlowKey(code);
            jump |= ViewportCameraInputPolicy.IsJumpKey(code);
        }

        return new CameraMotionInput(movement, look, ViewportCameraInputPolicy.WheelSteps(wheel), boost, slow, jump);
    }

    /// <summary>Converts an accumulated look drag to radians with the configured gain.</summary>
    /// <param name="dx">Rightward drag in DIPs.</param>
    /// <param name="dy">Downward drag in DIPs.</param>
    /// <returns>Yaw right and pitch up; zero while the surface has no height for a per-height gain.</returns>
    private Vector2 LookRadians(double dx, double dy)
    {
        if (Options.LookRadiansPerPixel is { } perPixel)
        {
            return ViewportCameraInputPolicy.LookPerPixel(dx, dy, perPixel);
        }

        var height = _surface.ActualHeight;
        return HasExtent(height)
            ? ViewportCameraInputPolicy.LookPerHeight(dx, dy, Options.OrbitRadiansPerHeight, height)
            : Vector2.Zero;
    }

    /// <summary>Moves eye and pivot so the geometry under the pivot follows the drag.</summary>
    /// <param name="camera">The current camera.</param>
    /// <param name="dx">Rightward drag in DIPs.</param>
    /// <param name="dy">Downward drag in DIPs.</param>
    /// <returns>The panned camera, or the same camera while the surface has no size.</returns>
    private CameraNavigationState Pan(CameraNavigationState camera, double dx, double dy)
    {
        var width = _surface.ActualWidth;
        var height = _surface.ActualHeight;
        if (!HasExtent(width) || !HasExtent(height))
        {
            return camera;
        }

        return CameraNavigation.Pan(camera, new Vector2((float)dx, (float)dy), (float)width, (float)height);
    }

    /// <summary>
    ///     Orbits around the pivot: yaw about world up, then the angle from up clamped to the options' interval.
    /// </summary>
    /// <param name="camera">The current camera.</param>
    /// <param name="up">The motion's normalized world up.</param>
    /// <param name="dx">Rightward drag in DIPs.</param>
    /// <param name="dy">Downward drag in DIPs.</param>
    /// <returns>The orbited camera with its roll restored to world up.</returns>
    /// <remarks>
    ///     The native scene input's orbit, without its exact polar re-admission: this input owns its camera, so a
    ///     result rounded just outside the interval is accepted and clamped again by the next drag.
    /// </remarks>
    private CameraNavigationState Orbit(CameraNavigationState camera, Vector3 up, double dx, double dy)
    {
        var height = _surface.ActualHeight;
        if (!HasExtent(height))
        {
            return camera;
        }

        var yaw = -Options.OrbitRadiansPerHeight * dx / height;
        var yawRotation = Quaternion.CreateFromAxisAngle(up, (float)yaw);
        var yawed = IsPole(camera, up)
            ? CameraNavigation.Orbit(camera, yawRotation)
            : CameraNavigation.OrbitWithUpHint(camera, yawRotation, up);
        var polar = Polar(yawed, up);
        var desired = Math.Clamp(polar - Options.OrbitRadiansPerHeight * dy / height, Options.MinimumPolarAngle,
            Options.MaximumPolarAngle);
        var pitched = CameraNavigation.OrbitWithUpHint(yawed,
            Quaternion.CreateFromAxisAngle(yawed.Pose.Right, (float)(desired - polar)), up);
        return new CameraNavigationState(pitched.Pose.Position, pitched.Pivot, up, pitched.Lens, pitched.Limits);
    }

    /// <summary>Whether the camera looks from outside the orbit interval, as a named pole view does.</summary>
    /// <param name="camera">The current camera.</param>
    /// <param name="up">The motion's normalized world up.</param>
    /// <returns>True outside the configured polar interval.</returns>
    private bool IsPole(CameraNavigationState camera, Vector3 up)
    {
        var angle = Polar(camera, up);
        return angle < Options.MinimumPolarAngle || angle > Options.MaximumPolarAngle;
    }

    /// <summary>Measures the angle between world up and the pivot-to-eye direction in double precision.</summary>
    /// <param name="camera">A finite camera.</param>
    /// <param name="up">The motion's normalized world up.</param>
    /// <returns>The angle in radians, zero looking straight down at the pivot.</returns>
    private static double Polar(CameraNavigationState camera, Vector3 up)
    {
        var dot = ((double)camera.Pose.Position.X - camera.Pivot.X) * up.X +
                  ((double)camera.Pose.Position.Y - camera.Pivot.Y) * up.Y +
                  ((double)camera.Pose.Position.Z - camera.Pivot.Z) * up.Z;
        return Math.Acos(Math.Clamp(dot / camera.Distance, -1, 1));
    }

    /// <summary>Stores an applied frame and notifies observers when the camera, mode or a speed changed.</summary>
    /// <param name="camera">The applied camera.</param>
    /// <param name="motion">The applied motion state.</param>
    private void Publish(CameraNavigationState camera, CameraMotionState motion)
    {
        var previous = _motion!;
        // Any change notifies, so speeds compare by bit pattern (exact), never within a tolerance.
        var changed = !ReferenceEquals(camera, _state) || motion.Mode != previous.Mode ||
                      BitConverter.SingleToInt32Bits(motion.FlySpeed) !=
                      BitConverter.SingleToInt32Bits(previous.FlySpeed) ||
                      BitConverter.SingleToInt32Bits(motion.WalkSpeed) !=
                      BitConverter.SingleToInt32Bits(previous.WalkSpeed);
        _state = camera;
        _motion = motion;
        if (changed)
        {
            QueueStateChanged();
        }
    }

    /// <summary>Drops held keys whose physical key is up, for releases that happened outside the surface.</summary>
    private void PruneReleasedKeys()
    {
        _heldKeys.RemoveWhere(static key =>
            (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) == 0);
    }

    /// <summary>Asks for the next frame (frame-driven) or applies pointer and wheel input now (timer-driven).</summary>
    private void RequestApply()
    {
        if (Options.FrameDriven)
        {
            RequestFrame();
        }
        else
        {
            ApplyInput(0);
        }
    }

    /// <summary>Raises <see cref="FrameRequested" /> once until the next frame runs.</summary>
    private void RequestFrame()
    {
        if (!Options.FrameDriven || _frameRequested)
        {
            return;
        }

        _frameRequested = true;
        Raise(FrameRequested);
    }

    /// <summary>
    ///     Runs the timer while a timer-driven camera walks or a movement key is held in the focused surface.
    /// </summary>
    private void RefreshTimer()
    {
        if (_timer is null)
        {
            return;
        }

        var needed = IsCurrent && _surface.FocusState != FocusState.Unfocused &&
                     (_motion!.Mode == CameraMotionMode.Walk ||
                      (_motion.Mode == CameraMotionMode.Fly && _heldKeys.Count > 0));
        if (needed == _timer.IsRunning)
        {
            return;
        }

        if (!needed)
        {
            _timer.Stop();
            return;
        }

        _tickTimestamp = Stopwatch.GetTimestamp();
        _timer.Start();
    }

    /// <summary>Advances a timer-driven camera by the filtered interval since the previous tick.</summary>
    /// <param name="sender">The input's timer.</param>
    /// <param name="args">Unused tick data.</param>
    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        if (!Admit() || _surface.FocusState == FocusState.Unfocused)
        {
            _timer?.Stop();
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var raw = Math.Min(Stopwatch.GetElapsedTime(_tickTimestamp, now).TotalSeconds, float.MaxValue);
        _tickTimestamp = now;
        ApplyInput(_filter.Push((float)raw));
        RefreshTimer();
    }

    /// <summary>
    ///     Starts a gesture for the single pressed button's binding; touch and pen contact count as left.
    /// </summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">The press.</param>
    private void OnPointerPressed(object sender, PointerRoutedEventArgs args)
    {
        // A back press is not captured, so its release can happen elsewhere; a new press replaces it.
        if (_gestureCaptured || !Admit())
        {
            return;
        }

        EndGesture(false);
        var point = args.GetCurrentPoint(_surface);
        var properties = point.Properties;
        var mask = ViewportCameraInputPolicy.ButtonMask(properties.IsLeftButtonPressed,
            properties.IsRightButtonPressed, properties.IsMiddleButtonPressed,
            properties.IsXButton1Pressed || properties.IsXButton2Pressed);
        var swap = ViewportCameraInputPolicy.SwapsLookAndPan(Options.SwapLookAndPanWithControlOrShift,
            _motion!.Mode == CameraMotionMode.Orbit,
            (args.KeyModifiers & (VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift)) != 0);
        var binding = ViewportCameraInputPolicy.Swap(ViewportCameraInputPolicy.BindingFor(mask,
            Options.LeftButton, Options.RightButton, Options.MiddleButton), swap);
        if (binding == ViewportPointerBinding.None)
        {
            return;
        }

        _gesture = binding;
        _gesturePointer = args.Pointer;
        _gesturePress = point.Position;
        _gestureLast = point.Position;
        _gestureDragged = binding == ViewportPointerBinding.Pan;
        args.Handled = true;
        _surface.Focus(FocusState.Pointer);
        if (binding == ViewportPointerBinding.Back || _gesturePointer is null)
        {
            return;
        }

        _gestureCaptured = _surface.CapturePointer(args.Pointer);
        if (!_gestureCaptured)
        {
            EndGesture(false);
        }
    }

    /// <summary>Classifies the drag and accumulates look or pan displacement for the next advance.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">The move.</param>
    private void OnPointerMoved(object sender, PointerRoutedEventArgs args)
    {
        if (_gesturePointer is not { } pointer || args.Pointer.PointerId != pointer.PointerId)
        {
            return;
        }

        args.Handled = true;
        if (!Admit())
        {
            return;
        }

        var position = args.GetCurrentPoint(_surface).Position;
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y))
        {
            return;
        }

        if (!_gestureDragged && ViewportCameraInputPolicy.ExceedsDragThreshold(position.X - _gesturePress.X,
                position.Y - _gesturePress.Y, Options.DragThreshold))
        {
            _gestureDragged = true;
        }

        if (_gesture == ViewportPointerBinding.Look && (_gestureDragged || Options.ApplyLookBeforeDrag))
        {
            _lookX += position.X - _gestureLast.X;
            _lookY += position.Y - _gestureLast.Y;
            _hasLook = true;
        }
        else if (_gesture == ViewportPointerBinding.Pan)
        {
            _panX += position.X - _gestureLast.X;
            _panY += position.Y - _gestureLast.Y;
            _hasPan = true;
        }
        else
        {
            return;
        }

        _gestureLast = position;
        RequestApply();
    }

    /// <summary>
    ///     Ends the gesture, then reports a click (look button) or a step back (back button) when it did not drag.
    /// </summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">The release.</param>
    private void OnPointerReleased(object sender, PointerRoutedEventArgs args)
    {
        if (_gesturePointer is not { } pointer || args.Pointer.PointerId != pointer.PointerId)
        {
            return;
        }

        args.Handled = true;
        var gesture = _gesture;
        var position = args.GetCurrentPoint(_surface).Position;
        var dragged = _gestureDragged || ViewportCameraInputPolicy.ExceedsDragThreshold(
            position.X - _gesturePress.X, position.Y - _gesturePress.Y, Options.DragThreshold);
        var width = _surface.ActualWidth;
        var height = _surface.ActualHeight;
        EndGesture(false);
        if (dragged || !ViewportCameraInputPolicy.IsInside(position.X, position.Y, width, height) || !Admit())
        {
            return;
        }

        if (gesture == ViewportPointerBinding.Look)
        {
            Raise(Click, new ViewportClickEventArgs(position, new Size(width, height), _state!, _motion!.Mode,
                args.KeyModifiers));
        }
        else if (gesture == ViewportPointerBinding.Back)
        {
            Raise(KeyCommand, new ViewportKeyCommandEventArgs(ViewportKeyCommand.SelectPrevious, null, null));
        }
    }

    /// <summary>Ends the gesture without a click when the pointer is canceled or its capture is lost.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">The cancellation or capture loss.</param>
    private void OnPointerLost(object sender, PointerRoutedEventArgs args)
    {
        if (_gesturePointer?.PointerId != args.Pointer.PointerId)
        {
            return;
        }

        // The capture is already gone; releasing it again from inside this callback is never needed.
        _gestureCaptured = false;
        EndGesture(false);
    }

    /// <summary>Accumulates vertical wheel detents: flight or walk speed, or the orbit dolly.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">The wheel event.</param>
    private void OnPointerWheelChanged(object sender, PointerRoutedEventArgs args)
    {
        if (!Admit())
        {
            return;
        }

        var properties = args.GetCurrentPoint(_surface).Properties;
        if (properties.IsHorizontalMouseWheel || properties.MouseWheelDelta == 0)
        {
            return;
        }

        _wheel = (int)Math.Clamp((long)_wheel + properties.MouseWheelDelta, int.MinValue, int.MaxValue);
        args.Handled = true;
        RequestApply();
    }

    /// <summary>Decodes commands with their first-press latch, holds movement keys, and marks keys handled.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">The key press, including keyboard repeats.</param>
    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (!Admit())
        {
            return;
        }

        var key = args.Key;
        var code = (int)key;
        var mode = _motion!.Mode;
        var custom = Options.KeyCommands.TryGetValue(key, out var identifier);
        var command = ViewportCameraInputPolicy.KeyCommandFor(code, mode == CameraMotionMode.Walk, custom,
            IsTextEntryFocused(_surface.XamlRoot));
        if (command != ViewportKeyCommand.None)
        {
            args.Handled = true;
            if (!ViewportCameraInputPolicy.IsLatched(command) || _latchedKeys.Add(key))
            {
                Execute(command, key, command == ViewportKeyCommand.Custom ? identifier : null);
            }

            return;
        }

        if (ViewportCameraInputPolicy.IsMovementKey(code) && mode != CameraMotionMode.Orbit)
        {
            args.Handled = true;
            if (!_heldKeys.Add(key))
            {
                return;
            }

            RefreshTimer();
            RequestFrame();
            return;
        }

        if (Options.HandleAllKeys)
        {
            args.Handled = true;
        }
    }

    /// <summary>Releases a held key or a command latch.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">The key release.</param>
    private void OnKeyUp(object sender, KeyRoutedEventArgs args)
    {
        var latched = _latchedKeys.Remove(args.Key);
        var held = _heldKeys.Remove(args.Key);
        if (latched || held || (Options.HandleAllKeys && IsCurrent))
        {
            args.Handled = true;
        }

        if (held)
        {
            RefreshTimer();
        }
    }

    /// <summary>Carries out the fly and walk toggle and reports every command.</summary>
    /// <param name="command">The decoded command.</param>
    /// <param name="key">The key that raised it.</param>
    /// <param name="identifier">The host identifier of a custom command.</param>
    private void Execute(ViewportKeyCommand command, VirtualKey key, string? identifier)
    {
        if (command == ViewportKeyCommand.ToggleWalk)
        {
            ToggleWalk();
        }

        Raise(KeyCommand, new ViewportKeyCommandEventArgs(command, key, identifier));
    }

    /// <summary>F: walk to fly, fly to walk where ground can be sampled, orbit to fly.</summary>
    private void ToggleWalk()
    {
        var target = _motion!.Mode switch
        {
            CameraMotionMode.Walk => CameraMotionMode.Fly,
            CameraMotionMode.Fly when CameraMotion.CanUseMode(CameraMotionMode.Walk, _collision) =>
                CameraMotionMode.Walk,
            _ => CameraMotionMode.Fly
        };
        try
        {
            SetModeCore(target);
        }
        catch (Exception failure)
        {
            RecordFailure(failure);
        }
    }

    /// <summary>Restarts a timer-driven camera when the surface regains focus.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">Unused.</param>
    private void OnGotFocus(object sender, RoutedEventArgs args)
    {
        RefreshTimer();
    }

    /// <summary>Drops held keys and latches when focus leaves, so no movement sticks; a gesture continues.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">Unused.</param>
    private void OnLostFocus(object sender, RoutedEventArgs args)
    {
        _heldKeys.Clear();
        _latchedKeys.Clear();
        RefreshTimer();
    }

    /// <summary>Drops all transient input when the surface leaves the tree; the capture is released later.</summary>
    /// <param name="sender">The surface.</param>
    /// <param name="args">Unused.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        ResetInput(true);
        RefreshTimer();
    }

    /// <summary>Clears the gesture first, so capture-loss callbacks see none, then releases its capture.</summary>
    /// <param name="deferRelease">Whether to release on a later dispatcher turn, outside a platform callback.</param>
    private void EndGesture(bool deferRelease)
    {
        var pointer = _gesturePointer;
        var captured = _gestureCaptured;
        _gesture = ViewportPointerBinding.None;
        _gesturePointer = null;
        _gestureCaptured = false;
        _gestureDragged = false;
        if (!captured || pointer is null)
        {
            return;
        }

        if (!deferRelease)
        {
            ReleaseCapture(pointer);
            return;
        }

        if (!_surface.DispatcherQueue.TryEnqueue(() => ReleaseCapture(pointer)))
        {
            RecordFailure(new InvalidOperationException("The UI dispatcher declined a deferred pointer release."));
        }
    }

    /// <summary>Releases one pointer's capture unless a newer gesture took the same pointer.</summary>
    /// <param name="pointer">The pointer an ended gesture captured.</param>
    private void ReleaseCapture(Pointer pointer)
    {
        if (_gesturePointer?.PointerId == pointer.PointerId)
        {
            return;
        }

        try
        {
            _surface.ReleasePointerCapture(pointer);
        }
        catch (Exception failure)
        {
            RecordFailure(failure);
        }
    }

    /// <summary>Records a failure and notifies observers.</summary>
    /// <param name="failure">The observed exception.</param>
    private void RecordFailure(Exception failure)
    {
        _failure = failure;
        QueueStateChanged();
    }

    /// <summary>Queues one <see cref="StateChanged" /> notification for a later dispatcher turn.</summary>
    private void QueueStateChanged()
    {
        if (_notificationQueued || _disposed)
        {
            return;
        }

        _notificationQueued = true;
        if (!_surface.DispatcherQueue.TryEnqueue(RaiseStateChanged))
        {
            _notificationQueued = false;
        }
    }

    /// <summary>Delivers a queued <see cref="StateChanged" /> notification.</summary>
    private void RaiseStateChanged()
    {
        _notificationQueued = false;
        if (!_disposed)
        {
            Raise(StateChanged);
        }
    }

    /// <summary>Invokes every subscriber, recording rather than propagating a subscriber's failure.</summary>
    /// <param name="handlers">The event's subscribers.</param>
    private void Raise(EventHandler? handlers)
    {
        foreach (var handler in handlers?.GetInvocationList() ?? [])
        {
            try
            {
                ((EventHandler)handler)(this, EventArgs.Empty);
            }
            catch (Exception failure)
            {
                _failure = failure;
            }
        }
    }

    /// <summary>Invokes every subscriber, recording rather than propagating a subscriber's failure.</summary>
    /// <typeparam name="T">The event data type.</typeparam>
    /// <param name="handlers">The event's subscribers.</param>
    /// <param name="args">The event data.</param>
    private void Raise<T>(EventHandler<T>? handlers, T args)
    {
        foreach (var handler in handlers?.GetInvocationList() ?? [])
        {
            try
            {
                ((EventHandler<T>)handler)(this, args);
            }
            catch (Exception failure)
            {
                RecordFailure(failure);
            }
        }
    }

    /// <summary>Whether a laid-out dimension can scale pointer input.</summary>
    /// <param name="extent">A width or height in DIPs.</param>
    /// <returns>True for a positive finite extent.</returns>
    private static bool HasExtent(double extent)
    {
        return double.IsFinite(extent) && extent > 0;
    }

    /// <summary>
    ///     Whether a text field holds focus, which keeps R for typing (the World tab's text-entry guard).
    /// </summary>
    /// <param name="root">The surface's root, or null before it is in a tree.</param>
    /// <returns>True for a focused text box, rich edit box, password box, suggestion box or number box.</returns>
    private static bool IsTextEntryFocused(XamlRoot? root)
    {
        return root is not null && FocusManager.GetFocusedElement(root)
            is TextBox or RichEditBox or PasswordBox or AutoSuggestBox or NumberBox;
    }

    /// <summary>Requires a live input on its UI thread.</summary>
    /// <exception cref="ObjectDisposedException">The input is disposed.</exception>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects calls from another thread instead of dispatching them implicitly.</summary>
    /// <exception cref="InvalidOperationException">The caller is not on the surface's UI thread.</exception>
    private void VerifyAccess()
    {
        if (!_surface.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Camera input requires the surface's UI thread.");
        }
    }
}
