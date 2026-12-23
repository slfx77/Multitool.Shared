using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Windows.Foundation;
using Windows.System;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Rendering;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Owns one native scene view's camera commands, mouse gestures, keyboard motion and stationary-click
///     classification.
/// </summary>
/// <remarks>
///     All public members run on the view's UI thread. This owner borrows its view and source;
///     it owns no renderer, source lease, animation clock or GPU resource. Bind observes an already adopted
///     camera without sampling. External appearance changes revoke the binding and require explicit rebinding.
///     Movement ticks run only while the native viewport has input focus. Walk borrows an explicit collision
///     provider; camera motion never changes animation selection, sampling position or playback state.
///     The pure input rules (movement keys and axes, drag and click distances, look gain, wheel steps, the
///     button mask and the modifier swap) are evaluated by <see cref="ViewportCameraInputPolicy" />, shared
///     with the frame-driven <see cref="ViewportCameraInput" />, using this owner's own rule variants, so
///     every result is unchanged.
/// </remarks>
public sealed class NativeSceneCameraInput : IDisposable
{
    private readonly NativeSceneController _controller;
    private readonly HashSet<VirtualKey> _heldKeys = [];
    private readonly NativeSceneCameraInputOptions _options;
    private readonly RetiredResourceDisposal _subscriptions = new();
    private readonly NativeSceneView _view;
    private bool _acquiringCapture;
    private long _binding;
    private Exception? _cancellationDispatchFailure;
    private SwapChainPanel? _capturePanel;
    private Pointer? _capturePointer;
    private bool _cleaning;
    private object _clickContextAuthority = new();
    private ICameraCollisionProvider? _collision;
    private bool _deferredReleaseQueued;
    private bool _disposed;
    private NativeSceneCameraInputDomain? _domain;
    private Exception? _failure;
    private NativeSceneCameraGesture? _gesture;
    private int _installing;
    private CameraMotionState? _motion;
    private long _motionInputTimestamp;
    private DispatcherQueueTimer? _motionTimer;
    private long _motionTimestamp;
    private bool _notificationQueued;
    private Exception? _observedCameraFailure;
    private float _perspectiveFieldOfView = MathF.PI / 3;
    private int _platformCallbackDepth;
    private long _publishedCameras;
    private bool _releaseRequested;
    private bool _releasingCapture;
    private bool _retiringSubscriptions;
    private CancellationToken _sourceCancellation;
    private CameraNavigationState? _state;

    /// <summary>Registers one input owner without acquiring a source or installing native handlers.</summary>
    /// <param name="view">The actual configured view, retained by its containing window.</param>
    /// <param name="options">Complete explicit mouse policy; no game-unit defaults are inferred.</param>
    /// <exception cref="InvalidOperationException">The thread is wrong or the view already has an input owner.</exception>
    public NativeSceneCameraInput(NativeSceneView view, NativeSceneCameraInputOptions options)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(options);
        _view = view;
        _controller = view.CameraController;
        _options = options;
        _controller.RegisterCameraInput(this);
    }

    /// <summary>Gets the retained free camera while the exact source binding remains current.</summary>
    public CameraNavigationState? State
    {
        get
        {
            VerifyAccess();
            return IsBound ? _state : null;
        }
    }

    /// <summary>Gets whether an uncanceled exact source/native binding exists, including while temporarily hidden.</summary>
    public bool IsBound
    {
        get
        {
            VerifyAccess();
            return _domain is { } domain && IsBindingCurrent(domain, _binding);
        }
    }

    /// <summary>Gets the exact input generation for controls that retain a binding across queued callbacks.</summary>
    public long BindingIdentity
    {
        get
        {
            VerifyAccess();
            return _binding;
        }
    }

    /// <summary>Gets the current navigation mode; an unbound owner reports Orbit.</summary>
    public CameraMotionMode Mode
    {
        get
        {
            VerifyAccess();
            return IsBound ? _motion!.Mode : CameraMotionMode.Orbit;
        }
    }

    /// <summary>Gets whether the exact current source supplies actual ground queries for walking and jumping.</summary>
    public bool CanWalk
    {
        get
        {
            VerifyAccess();
            return IsBound && CameraMotion.CanUseMode(CameraMotionMode.Walk, _collision);
        }
    }

    /// <summary>Gets original camera-placement node indices in the current bound scene.</summary>
    public IReadOnlyList<int> AuthoredCameras
    {
        get
        {
            VerifyAccess();
            return IsBound ? _domain!.Request.Playback!.AuthoredCameras : Array.Empty<int>();
        }
    }

    /// <summary>Gets the selected authored placement, or null when the retained free camera is active.</summary>
    public int? AuthoredCameraNodeIndex
    {
        get
        {
            VerifyAccess();
            return IsBound ? _domain!.Request.Playback!.AuthoredCameraNodeIndex : null;
        }
    }

    /// <summary>Gets the borrowed exact document for camera captions; this read acquires no source ownership.</summary>
    internal ModelDocument? AuthoredCameraDocument
    {
        get
        {
            VerifyAccess();
            return IsBound ? _domain!.Document : null;
        }
    }

    /// <summary>Gets an input/cleanup error or the current recoverable authored-camera sampling error.</summary>
    public Exception? Failure
    {
        get
        {
            VerifyAccess();
            return _failure ?? Volatile.Read(ref _cancellationDispatchFailure) ??
                (IsBound ? _domain!.Request.Playback!.CameraFailure : null);
        }
    }

    /// <summary>Gets whether requested retirement still owns a native capture, handlers or an executing cleanup callback.</summary>
    internal bool HasPendingCleanup => _cleaning ||
                                       (_retiringSubscriptions && (_installing != 0 || _subscriptions.HasPending)) ||
                                       (_releaseRequested && (_capturePointer is not null || _acquiringCapture ||
                                                              _releasingCapture));

    /// <summary>Revokes registration immediately and retains failed native cleanup in the controller for explicit retry.</summary>
    /// <remarks>
    ///     A native callback still executing is pending, not a successful disposal. Source/native view drainage
    ///     proceeds independently and may release capture before the controller's final retry.
    /// </remarks>
    public void Dispose()
    {
        VerifyAccess();
        if (!_disposed)
        {
            _disposed = true;
            RevokeBinding();
            _controller.UnregisterCameraInput(this);
        }

        DrainCleanup();
    }

    /// <summary>Checks that retained controls borrow this exact view's current input owner.</summary>
    /// <param name="view">The view associated with the controls' source binding.</param>
    /// <returns>True only for this view and a live, uncanceled input binding.</returns>
    internal bool IsBoundToView(NativeSceneView view)
    {
        return ReferenceEquals(_view, view) && IsBound;
    }

    /// <summary>Reports queued input state after ownership mutations; subscriber errors are contained and retained.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Reports a stationary left release with its actual current presented camera, never a drag.</summary>
    public event EventHandler<NativeSceneCameraClickEventArgs>? ClickRequested;

    /// <summary>Observes an adopted exact camera and installs handlers without changing appearance or sample revision.</summary>
    /// <param name="state">Navigation pivot/limits whose pose and lens exactly match the current appearance.</param>
    /// <param name="sourceCancellation">Optional additional binding lifetime; cancellation is checked before every input.</param>
    /// <remarks>
    ///     The compatibility overload uses classic-unit movement defaults; adapters with different units
    ///     must use the explicit motion-options overload before exposing Fly or Walk.
    /// </remarks>
    /// <exception cref="ArgumentException">The camera, fixed-up basis or polar interval does not match this policy.</exception>
    /// <exception cref="OperationCanceledException">Cancellation or a newer command supersedes the binding.</exception>
    /// <exception cref="InvalidOperationException">No adopted domain exists or prior cleanup is still executing.</exception>
    public void Bind(CameraNavigationState state, CancellationToken sourceCancellation = default)
    {
        Bind(state, new CameraMotionOptions(_options.WorldUp), sourceCancellation: sourceCancellation);
    }

    /// <summary>Observes an adopted camera with explicit movement units and a borrowed source-bound collision provider.</summary>
    /// <param name="state">Navigation pivot and limits exactly matching the adopted appearance.</param>
    /// <param name="motionOptions">Movement units, speeds and physics using the same world up as mouse navigation.</param>
    /// <param name="collision">Optional actual geometry queries; no floor or horizontal collision is inferred.</param>
    /// <param name="sourceCancellation">Additional exact binding lifetime, observed by keys, gestures and ticks.</param>
    /// <exception cref="ArgumentException">Camera, axes or polar limits do not match the adopted input policy.</exception>
    /// <exception cref="InvalidOperationException">The view is unavailable or prior native cleanup remains pending.</exception>
    public void Bind(CameraNavigationState state, CameraMotionOptions motionOptions,
        ICameraCollisionProvider? collision = null, CancellationToken sourceCancellation = default)
    {
        BindInitial(state, motionOptions, collision, CameraMotionMode.Orbit, sourceCancellation);
    }

    /// <summary>Apply the presentation's mode with all initial framing checks still enabled.</summary>
    internal void BindInitial(CameraNavigationState state, CameraMotionOptions motionOptions,
        ICameraCollisionProvider? collision, CameraMotionMode mode, CancellationToken sourceCancellation)
    {
        BindCore(state, motionOptions, collision, mode, false, sourceCancellation);
    }

    /// <summary>Rebinds a previously captured valid camera, including named poles, after a source recomposition.</summary>
    /// <param name="state">The exact camera captured from this input owner before replacement.</param>
    /// <param name="motionOptions">Movement distances and speeds in the replacement source's explicit units.</param>
    /// <param name="collision">The newly source-bound geometry provider.</param>
    /// <param name="mode">The captured mode, admitted against the replacement provider.</param>
    /// <param name="sourceCancellation">The replacement selection/source lifetime.</param>
    /// <remarks>
    ///     Only the initial orbit-axis and polar restrictions are skipped for this already valid camera.
    ///     Exact appearance, source, frame, thread and capability checks remain; held input and vertical velocity reset.
    ///     An orthographic restoration keeps this owner's remembered perspective angle for a later projection switch.
    /// </remarks>
    internal void BindPreserved(CameraNavigationState state, CameraMotionOptions motionOptions,
        ICameraCollisionProvider? collision, CameraMotionMode mode, CancellationToken sourceCancellation)
    {
        BindCore(state, motionOptions, collision, mode, true, sourceCancellation);
    }

    /// <summary>Admits one source-bound input state through the same native ownership and subscription path.</summary>
    /// <param name="state">The camera that must exactly match the newly adopted appearance.</param>
    /// <param name="motionOptions">Validated explicit world-up and movement policy.</param>
    /// <param name="collision">Optional collision capabilities belonging to the current native source.</param>
    /// <param name="mode">The requested initial mode; ordinary new sources always request orbit.</param>
    /// <param name="preserveCamera">True only when restoring this owner's previously valid named or interactive camera.</param>
    /// <param name="sourceCancellation">The exact binding cancellation.</param>
    private void BindCore(CameraNavigationState state, CameraMotionOptions motionOptions,
        ICameraCollisionProvider? collision, CameraMotionMode mode, bool preserveCamera,
        CancellationToken sourceCancellation)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(motionOptions);
        if (Vector3.Distance(motionOptions.WorldUp, _options.WorldUp) > 0.000001f)
        {
            throw new ArgumentException("Movement and mouse navigation must use the same world up.",
                nameof(motionOptions));
        }

        var motion = CameraMotion.Create(motionOptions, mode, collision);
        _controller.AdvanceCameraInputCommand(this);
        var binding = RevokeBinding();
        DrainCleanup();
        RequireVacant(binding);
        sourceCancellation.ThrowIfCancellationRequested();
        var domain = _controller.GetCameraInputDomain(this);
        var appearance = _controller.GetCameraAppearance(this, domain);
        if (!SameCamera(state.Pose, state.Lens, appearance.Camera, appearance.Lens))
        {
            throw new ArgumentException("The navigation camera must exactly match the adopted appearance.",
                nameof(state));
        }

        if (!preserveCamera)
        {
            var fixedPose = CameraPose.LookAt(state.Pose.Position, state.Pivot, _options.WorldUp);
            if (fixedPose.Right != state.Pose.Right || fixedPose.Up != state.Pose.Up)
            {
                throw new ArgumentException("The navigation basis must use the configured fixed world up.",
                    nameof(state));
            }

            var polar = Polar(state);
            if (polar < _options.MinimumPolarAngle || polar > _options.MaximumPolarAngle)
            {
                throw new ArgumentException("The camera lies outside the configured polar interval.", nameof(state));
            }
        }

        if (domain.Session.Surface is { } surface)
        {
            _ = appearance.CreateFrame(surface.PixelWidth, surface.PixelHeight);
        }

        _domain = domain;
        _state = state;
        _motion = motion;
        _collision = collision;
        if (state.Lens.IsPerspective)
        {
            _perspectiveFieldOfView = state.Lens.VerticalExtent;
        }
        else if (!preserveCamera)
        {
            _perspectiveFieldOfView = MathF.PI / 3;
        }

        _sourceCancellation = sourceCancellation;
        _retiringSubscriptions = false;
        try
        {
            InstallHandlers(domain, binding, sourceCancellation);
            RequireCurrent(domain, binding);
            _failure = null;
            Interlocked.Exchange(ref _cancellationDispatchFailure, null);
            QueueState();
        }
        catch (Exception failure)
        {
            if (_binding == binding)
            {
                RevokeBinding();
            }

            try
            {
                DrainCleanup();
            }
            catch (Exception cleanup)
            {
                throw new AggregateException(failure, cleanup);
            }

            throw;
        }
    }

    /// <summary>Changes interaction mode without changing the current camera or animation playback.</summary>
    /// <param name="mode">Orbit, fly, or walk when the bound provider supplies ground queries.</param>
    public void SetMode(CameraMotionMode mode)
    {
        var domain = BeginCameraCommand();
        var binding = _binding;
        var previous = _motion!;
        var motion = CameraMotion.ChangeMode(previous, mode, _collision);
        RequireCurrent(domain, binding);
        if (!ReferenceEquals(_motion, previous))
        {
            throw new OperationCanceledException("A newer mode command superseded this command.");
        }

        _motion = motion;
        RefreshMotionTimer(domain, binding);
        QueueState();
    }

    /// <summary>Follows an authored camera using the existing scene clock, or restores the retained free camera.</summary>
    /// <param name="nodeIndex">Original camera-placement node in the bound scene, or null for free navigation.</param>
    /// <exception cref="InvalidOperationException">The viewport is inactive, unbound or awaiting input cleanup.</exception>
    /// <exception cref="ArgumentException">The node is not a valid camera placement in the current scene.</exception>
    /// <exception cref="ArithmeticException">The current authored transform or lens cannot be represented.</exception>
    /// <exception cref="OperationCanceledException">Source replacement or a newer command supersedes selection.</exception>
    /// <remarks>Free pose, lens, pivot and motion mode stay intact. Selection never samples or advances animation.</remarks>
    public void SelectAuthoredCamera(int? nodeIndex)
    {
        VerifyAlive();
        if (_domain is not { } domain || !IsBindingCurrent(domain, _binding) || !_controller.CanNavigate(this, domain))
        {
            throw new InvalidOperationException("Camera selection requires an active bound native viewport.");
        }

        var binding = _binding;
        CancelMotion();
        CancelGesture();
        DrainCleanup();
        RequireCurrent(domain, binding);
        if (HasPendingCleanup)
        {
            throw new InvalidOperationException("Camera input cleanup remains pending.");
        }

        if (!_controller.TrySetAuthoredCamera(this, domain, binding, nodeIndex))
        {
            throw new OperationCanceledException("A newer source or camera command superseded selection.");
        }

        _failure = null;
        QueueState();
    }

    /// <summary>Switches projection at the current pivot-plane scale without changing the sampled scene.</summary>
    /// <param name="projection">Perspective or orthographic projection.</param>
    public void SetProjection(CameraProjection projection)
    {
        var domain = BeginCameraCommand();
        PublishCamera(domain, _binding, CameraViewCommands.SetProjection(_state!, projection, _perspectiveFieldOfView));
    }

    /// <summary>Applies a named orientation, including exact pole views and orthographic isometric/trimetric presets.</summary>
    /// <param name="view">Orientation relative to the adapter's explicit document front and fixed world up.</param>
    public void SetNamedView(CameraNamedView view)
    {
        var domain = BeginCameraCommand();
        PublishCamera(domain, _binding,
            CameraViewCommands.SetView(_state!, view, _options.WorldUp, _options.NamedViewFront));
    }

    /// <summary>Frames the current coherent pose bounds without resampling animation or replacing its clock.</summary>
    public void Frame()
    {
        var domain = BeginCameraCommand();
        var binding = _binding;
        var bounds = ScenePoseBounds.Measure(domain.Request.Prepared!.Samples.Pose, _sourceCancellation)
                     ?? throw new InvalidOperationException("The current scene has no finite geometry to frame.");
        RequireCurrent(domain, binding);
        var surface = domain.Session.Surface ??
                      throw new InvalidOperationException("The viewport has no current surface.");
        PublishCamera(domain, binding, CameraViewCommands.Frame(_state!, bounds,
            SceneViewportFraming.Resolve(surface.PixelWidth, surface.PixelHeight,
                domain.Request.Playback!.Appearance.PreferredAspectRatio).AspectRatio, _state!.Limits.MinimumDistance));
    }

    /// <summary>Frames the exact selected placement in the current pose while retaining playback and selection history.</summary>
    /// <remarks>
    ///     Uses current deformation and camera presentation, not retained hit coordinates or another occurrence of
    ///     the same mesh. The ordinary Frame command continues to frame the complete scene. This command changes
    ///     only the free camera and its pivot; inspection hit evidence expires through normal camera publication.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     The free camera, active surface or visible geometric selection is
    ///     unavailable.
    /// </exception>
    /// <exception cref="OperationCanceledException">The source, input binding or selected placement changes.</exception>
    /// <exception cref="ArithmeticException">The selected geometry or fitted camera is not representable.</exception>
    public void FrameSelection()
    {
        FrameSelectionCore();
    }

    internal bool TryFrameSelection()
    {
        VerifyAccess();
        try
        {
            return FrameSelectionCore();
        }
        catch (Exception failure) when (IsCameraCommandRefusal(failure))
        {
            return false;
        }
    }

    private bool FrameSelectionCore()
    {
        var domain = BeginCameraCommand();
        var binding = _binding;
        var selected = _view.Inspection;
        var previous = _state!;
        var candidate = _controller.CreateSelectionFrame(this, domain, binding, selected, previous,
            _sourceCancellation);
        RequireCurrent(domain, binding);
        var current = _view.Inspection;
        if (!ReferenceEquals(_state, previous) || !ReferenceEquals(current.Domain, selected.Domain) ||
            !ReferenceEquals(current.SelectedTarget, selected.SelectedTarget) ||
            current.SelectedNodeIndex != selected.SelectedNodeIndex)
        {
            throw new OperationCanceledException("The selected placement or camera changed before framing.");
        }

        return PublishCamera(domain, binding, candidate);
    }

    internal bool TryApplyCamera(CameraNavigationState camera)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(camera);
        try
        {
            var domain = BeginCameraCommand();
            var binding = _binding;
            var previous = _state;
            var motion = _motion!;
            var result = CameraMotion.Advance(camera, motion, default, 0, _collision, _sourceCancellation);
            RequireCurrent(domain, binding);
            if (!ReferenceEquals(_state, previous) || !ReferenceEquals(_motion, motion) ||
                !PublishCamera(domain, binding, result.Camera))
            {
                return false;
            }

            _motion = result.Motion;
            return true;
        }
        catch (Exception failure) when (IsCameraCommandRefusal(failure))
        {
            return false;
        }
    }

    private static bool IsCameraCommandRefusal(Exception failure) =>
        failure is ArgumentException or InvalidOperationException or ArithmeticException or OperationCanceledException
            or InvalidDataException or NotSupportedException;

    /// <summary>Applies current-domain map focus through the existing camera command owner, preserving height and lens.</summary>
    /// <param name="focus">The retained source-bound map center and optional selected placement.</param>
    /// <param name="coordinates">The current adapter's explicit world/cell/plane declaration.</param>
    /// <returns>False for stale input, a different frame, an inactive surface or an unrepresentable translation.</returns>
    internal bool TryRestoreMapFocus(MapFocus focus, MapCoordinateSpace coordinates)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(focus);
        ArgumentNullException.ThrowIfNull(coordinates);
        if (_domain is not { } original || !IsBindingCurrent(original, _binding) ||
            !_controller.CanNavigate(this, original) || AuthoredCameraNodeIndex.HasValue ||
            _state is not { } previous)
        {
            return false;
        }

        var inspection = _view.Inspection;
        if (inspection.Domain is not { } domain ||
            !focus.TryApplyToCamera(domain, coordinates, previous, out var candidate))
        {
            return false;
        }

        var input = BeginCameraCommand();
        if (!ReferenceEquals(input, original) || !ReferenceEquals(previous, _state) ||
            !ReferenceEquals(domain, _view.Inspection.Domain))
        {
            return false;
        }

        PublishCamera(input, _binding, candidate);
        return ReferenceEquals(_state, candidate);
    }

    /// <summary>Retires transient input before admitting a command against the same active source and native surface.</summary>
    /// <returns>The exact source/native domain retained through the command.</returns>
    private NativeSceneCameraInputDomain BeginCameraCommand()
    {
        VerifyAlive();
        if (_domain is not { } domain || !IsBindingCurrent(domain, _binding) || !_controller.CanNavigate(this, domain))
        {
            throw new InvalidOperationException("Camera commands require an active bound native viewport.");
        }

        if (AuthoredCameraNodeIndex.HasValue)
        {
            throw new InvalidOperationException("Select the free camera before changing navigation.");
        }

        var binding = _binding;
        CancelMotion();
        CancelGesture();
        DrainCleanup();
        RequireCurrent(domain, binding);
        if (_motion is { Mode: CameraMotionMode.Walk } motion)
        {
            var reset = CameraMotion.ChangeMode(CameraMotion.ChangeMode(motion, CameraMotionMode.Orbit),
                CameraMotionMode.Walk, _collision);
            RequireCurrent(domain, binding);
            if (!ReferenceEquals(_motion, motion))
            {
                throw new OperationCanceledException("A newer camera command superseded this command.");
            }

            _motion = reset;
        }

        if (HasPendingCleanup)
        {
            throw new InvalidOperationException("Camera input cleanup remains pending.");
        }

        return domain;
    }

    /// <summary>Revokes input admission before releasing capture and native subscriptions; cleanup failure remains retryable.</summary>
    public void ClearBinding()
    {
        VerifyAlive();
        _controller.AdvanceCameraInputCommand(this);
        InvalidateBinding();
    }

    /// <summary>Tests exact request ownership for source retirement without using labels or presentation epochs.</summary>
    /// <param name="request">The request beginning retirement.</param>
    /// <returns>Whether the current binding borrows that owner.</returns>
    internal bool IsBoundTo(NativeSceneRequest request)
    {
        return ReferenceEquals(_domain?.Request, request);
    }

    /// <summary>Checks live binding/source identity independently of the acknowledged camera.</summary>
    /// <param name="domain">The exact domain captured by the caller.</param>
    /// <param name="binding">The input generation before any callback.</param>
    /// <returns>Whether the caller still owns admission.</returns>
    internal bool IsBindingCurrent(NativeSceneCameraInputDomain domain, long binding)
    {
        return !_disposed &&
               binding == _binding && ReferenceEquals(_domain, domain) &&
               !_sourceCancellation.IsCancellationRequested &&
               _controller.IsCameraInputCurrent(this, domain);
    }

    /// <summary>Checks original click authority against the current registered input and live surface.</summary>
    /// <param name="authority">Opaque original input context.</param>
    /// <param name="binding">Original binding ordinal.</param>
    /// <returns>Whether this exact input context still admits inspection.</returns>
    internal bool IsClickContextCurrent(object authority, long binding)
    {
        return ReferenceEquals(authority, _clickContextAuthority) && !HasPendingCleanup && _state is not null &&
               _domain is { } domain &&
               IsBindingCurrent(domain, binding) && _controller.CanNavigate(this, domain);
    }

    /// <summary>Revokes binding for an already reserved external camera command without creating another command.</summary>
    internal void InvalidateBinding()
    {
        VerifyAccess();
        RevokeBinding();
        DrainCleanup();
        QueueState();
    }

    /// <summary>Revokes input for an external appearance, allowing a newer camera while earlier native cleanup is executing.</summary>
    /// <remarks>
    ///     The executing outer operation retains and drains this owner. A merely pending earlier failure
    ///     still requires a real cleanup attempt here and propagates before the appearance can change.
    /// </remarks>
    internal void InvalidateForAppearance()
    {
        VerifyAccess();
        RevokeBinding();
        if (!_cleaning && _installing == 0 && !_acquiringCapture && !_releasingCapture)
        {
            DrainCleanup();
        }

        QueueState();
    }

    /// <summary>Contains input cleanup errors at lifecycle boundaries so native/source retirement still runs.</summary>
    /// <param name="clearBinding">True for source replacement; false for departure, resize or surface remount.</param>
    internal void InvalidateForLifecycle(bool clearBinding)
    {
        try
        {
            if (clearBinding)
            {
                RevokeBinding();
            }
            else
            {
                _clickContextAuthority = new object();
                CancelMotion();
                CancelGesture();
            }

            DrainCleanup();
            QueueState();
        }
        catch (Exception failure)
        {
            RecordFailure(failure);
        }
    }

    /// <summary>Revokes identities before any fallible native operation and returns the new input generation.</summary>
    /// <returns>The generation used to reject callbacks that try to resume older work.</returns>
    private long RevokeBinding()
    {
        _clickContextAuthority = new object();
        ++_binding;
        _domain = null;
        _state = null;
        _motion = null;
        _observedCameraFailure = null;
        _collision = null;
        _sourceCancellation = default;
        _retiringSubscriptions = true;
        CancelGesture();
        CancelMotion();
        _controller.UpdateCameraInputRetention(this);
        return _binding;
    }

    /// <summary>Publishes cancellation before a synchronous capture-release callback can run.</summary>
    private void CancelGesture()
    {
        _gesture = null;
        if (_capturePointer is not null || _acquiringCapture)
        {
            _releaseRequested = true;
        }
    }

    /// <summary>Installs only binding-owned handlers, retaining every inverse operation before native subscription.</summary>
    /// <param name="domain">Exact panel and native host.</param>
    /// <param name="binding">Generation checked after each subscription.</param>
    /// <param name="token">Additional cancellation lifetime.</param>
    private void InstallHandlers(NativeSceneCameraInputDomain domain, long binding, CancellationToken token)
    {
        var panel = domain.Panel;
        var timer = _view.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(16);
        timer.IsRepeating = true;
        _motionTimer = timer;
        TypedEventHandler<DispatcherQueueTimer, object> tick = (_, _) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnMotionTick(domain, binding);
            }
        };
        KeyEventHandler keyDown = (sender, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnKeyDown(sender, args, domain, binding);
            }
        };
        KeyEventHandler keyUp = (_, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnKeyUp(args, domain, binding);
            }
        };
        RoutedEventHandler lostFocus = (_, _) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                RunPlatformCallback(() => InvalidateForLifecycle(false));
            }
        };
        RoutedEventHandler gotFocus = (_, _) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnMotionFocus(domain, binding);
            }
        };
        Install(() => timer.Tick += tick, () =>
        {
            timer.Stop();
            timer.Tick -= tick;
        }, domain, binding);
        Install(() => domain.Viewport.KeyDown += keyDown, () => domain.Viewport.KeyDown -= keyDown, domain, binding);
        Install(() => domain.Viewport.KeyUp += keyUp, () => domain.Viewport.KeyUp -= keyUp, domain, binding);
        Install(() => domain.Viewport.LostFocus += lostFocus, () => domain.Viewport.LostFocus -= lostFocus, domain,
            binding);
        Install(() => domain.Viewport.GotFocus += gotFocus, () => domain.Viewport.GotFocus -= gotFocus, domain,
            binding);
        var pressed = BindPointerHandler(OnPointerPressed, domain, binding);
        var moved = BindPointerHandler(OnPointerMoved, domain, binding);
        var released = BindPointerHandler(OnPointerReleased, domain, binding);
        var canceled = BindPointerHandler(OnPointerCanceled, domain, binding);
        var wheel = BindPointerHandler(OnPointerWheel, domain, binding);
        TappedEventHandler tapped = (sender, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnTapped(sender, args);
            }
        };
        SizeChangedEventHandler size = (sender, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnSizeChanged(sender, args);
            }
        };
        TypedEventHandler<SwapChainPanel, object> scale = (sender, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnScaleChanged(sender, args);
            }
        };
        EventHandler suspended = (sender, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnSuspended(sender, args);
            }
        };
        EventHandler changed = (sender, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                OnViewStateChanged(sender, args);
            }
        };
        Install(() => panel.PointerPressed += pressed, () => panel.PointerPressed -= pressed, domain, binding);
        Install(() => panel.PointerMoved += moved, () => panel.PointerMoved -= moved, domain, binding);
        Install(() => panel.PointerReleased += released, () => panel.PointerReleased -= released, domain, binding);
        Install(() => panel.PointerCanceled += canceled, () => panel.PointerCanceled -= canceled, domain, binding);
        Install(() => panel.PointerCaptureLost += canceled, () => panel.PointerCaptureLost -= canceled, domain,
            binding);
        Install(() => panel.PointerWheelChanged += wheel, () => panel.PointerWheelChanged -= wheel, domain, binding);
        Install(() => panel.Tapped += tapped, () => panel.Tapped -= tapped, domain, binding);
        Install(() => panel.SizeChanged += size, () => panel.SizeChanged -= size, domain, binding);
        Install(() => panel.CompositionScaleChanged += scale, () => panel.CompositionScaleChanged -= scale, domain,
            binding);
        Install(() => domain.Viewport.SurfaceRetiring += suspended, () => domain.Viewport.SurfaceRetiring -= suspended,
            domain, binding);
        Install(() => domain.Viewport.PresentationSuspended += suspended,
            () => domain.Viewport.PresentationSuspended -= suspended, domain, binding);
        Install(() => _view.StateChanged += changed, () => _view.StateChanged -= changed, domain, binding);
        CancellationTokenRegistration registration = default;
        Install(() => registration = token.Register(() => QueueCancellation(domain, binding)),
            () => registration.Dispose(), domain, binding);
    }

    /// <summary>Binds every native invocation to the exact subscription generation, including same-panel rebinds.</summary>
    /// <param name="handler">The input operation to invoke only while this subscription remains current.</param>
    /// <param name="domain">Exact domain that installed the native handler.</param>
    /// <param name="binding">Generation that installed the native handler.</param>
    /// <returns>The same captured delegate retained by its matching native removal action.</returns>
    private PointerEventHandler BindPointerHandler(PointerEventHandler handler, NativeSceneCameraInputDomain domain,
        long binding)
    {
        return (sender, args) =>
        {
            if (OwnsSubscription(domain, binding))
            {
                handler(sender, args);
            }
        };
    }

    /// <summary>Rejects an old native invocation list before it can affect a newer same-panel binding.</summary>
    /// <param name="domain">Original subscription domain.</param>
    /// <param name="binding">Original subscription generation.</param>
    /// <returns>Whether this subscription still owns its input binding, including cancellation cleanup.</returns>
    private bool OwnsSubscription(NativeSceneCameraInputDomain domain, long binding)
    {
        return !_disposed && binding == _binding && ReferenceEquals(_domain, domain);
    }

    /// <summary>Defers removal during an in-flight native add so reentrant retirement cannot miss a late subscription.</summary>
    /// <param name="add">The actual native subscription.</param>
    /// <param name="remove">Its retained retryable inverse.</param>
    /// <param name="domain">Expected binding domain.</param>
    /// <param name="binding">Expected generation.</param>
    private void Install(Action add, Action remove, NativeSceneCameraInputDomain domain, long binding)
    {
        _subscriptions.Add(remove, "camera input subscription");
        _installing++;
        try
        {
            add();
        }
        finally
        {
            _installing--;
        }

        RequireCurrent(domain, binding);
    }

    /// <summary>Dispatches exact-token cancellation without using the canceled source from a worker thread.</summary>
    /// <param name="domain">Original domain captured by the registration.</param>
    /// <param name="binding">Original input generation.</param>
    private void QueueCancellation(NativeSceneCameraInputDomain domain, long binding)
    {
        // Every synchronous admission also checks the token if dispatcher shutdown rejects this notification.
        try
        {
            if (!_view.DispatcherQueue.TryEnqueue(() =>
                {
                    if (binding == _binding && ReferenceEquals(_domain, domain))
                    {
                        InvalidateForLifecycle(true);
                    }
                }))
            {
                Interlocked.CompareExchange(ref _cancellationDispatchFailure,
                    new InvalidOperationException("The UI dispatcher declined camera input cancellation cleanup."),
                    null);
            }
        }
        catch (Exception failure)
        {
            Interlocked.CompareExchange(ref _cancellationDispatchFailure, failure, null);
        }
    }

    /// <summary>Attempts independent handler cleanup even when native capture release fails, retaining the exact owner.</summary>
    private void DrainCleanup()
    {
        var action = NativeSceneCameraCleanup.Decide(_cleaning, _installing, _acquiringCapture, _releasingCapture,
            _platformCallbackDepth, _releaseRequested, _capturePointer is not null);
        if (action == NativeSceneCameraCleanupAction.Busy)
        {
            _controller.UpdateCameraInputRetention(this);
            if (HasPendingCleanup)
            {
                throw new InvalidOperationException("Camera input cleanup is still executing a native callback.");
            }

            return;
        }

        // A platform layout or input callback is on the stack. Revoking admission here is safe, but mutating
        // native pointer capture inside that pass terminates the process, so defer only the native release.
        if (action == NativeSceneCameraCleanupAction.Defer)
        {
            _controller.UpdateCameraInputRetention(this);
            QueueDeferredRelease();
            return;
        }

        _cleaning = true;
        List<Exception>? failures = null;
        try
        {
            try
            {
                ReleaseCapture();
            }
            catch (Exception failure)
            {
                (failures ??= []).Add(failure);
            }

            try
            {
                if (_retiringSubscriptions)
                {
                    _subscriptions.Dispose();
                }
            }
            catch (Exception failure)
            {
                (failures ??= []).Add(failure);
            }
        }
        finally
        {
            _cleaning = false;
            _controller.UpdateCameraInputRetention(this);
        }

        if (failures is not null)
        {
            var failure = new AggregateException("Camera input cleanup remains pending.", failures);
            RecordFailure(failure);
            throw failure;
        }
    }

    /// <summary>Runs one platform layout or input callback with native capture release deferred out of that pass.</summary>
    /// <param name="callback">The lifecycle operation invoked by the platform.</param>
    private void RunPlatformCallback(Action callback)
    {
        _platformCallbackDepth++;
        try
        {
            callback();
        }
        finally
        {
            _platformCallbackDepth--;
        }
    }

    /// <summary>Releases native capture on a clean dispatcher turn, outside the platform callback that requested it.</summary>
    /// <remarks>
    ///     The release is never bound to a generation: this owner's native capture must be released even after
    ///     its binding changes. <see cref="HasPendingCleanup" /> stays true until the queued drain succeeds, so admission
    ///     remains revoked and the controller keeps retaining this owner.
    /// </remarks>
    private void QueueDeferredRelease()
    {
        if (_deferredReleaseQueued)
        {
            return;
        }

        _deferredReleaseQueued = true;
        try
        {
            if (_view.DispatcherQueue.TryEnqueue(() =>
                {
                    _deferredReleaseQueued = false;
                    try
                    {
                        DrainCleanup();
                        QueueState();
                    }
                    catch (Exception failure)
                    {
                        RecordFailure(failure);
                    }
                }))
            {
                return;
            }

            _deferredReleaseQueued = false;
            Interlocked.CompareExchange(ref _cancellationDispatchFailure,
                new InvalidOperationException("The UI dispatcher declined deferred camera capture release."), null);
        }
        catch (Exception failure)
        {
            _deferredReleaseQueued = false;
            Interlocked.CompareExchange(ref _cancellationDispatchFailure, failure, null);
        }
    }

    /// <summary>Releases only this owner's actual pointer and clears ownership only after verified absence.</summary>
    private void ReleaseCapture()
    {
        if (!_releaseRequested || _capturePointer is not { } pointer || _capturePanel is not { } panel)
        {
            return;
        }

        _releasingCapture = true;
        try
        {
            if (panel.PointerCaptures?.Any(item => item.PointerId == pointer.PointerId) == true)
            {
                panel.ReleasePointerCapture(pointer);
            }

            if (panel.PointerCaptures?.Any(item => item.PointerId == pointer.PointerId) == true)
            {
                throw new InvalidOperationException("The native panel still retains this camera pointer capture.");
            }

            _capturePointer = null;
            _capturePanel = null;
            _releaseRequested = false;
        }
        finally
        {
            _releasingCapture = false;
        }
    }

    /// <summary>Admits one real mouse press, recording its owner before focus and native capture can call back.</summary>
    /// <param name="sender">Actual panel.</param>
    /// <param name="args">Native pointer event.</param>
    private void OnPointerPressed(object sender, PointerRoutedEventArgs args)
    {
        var binding = _binding;
        try
        {
            if (!Admit(sender, out var domain) || args.Pointer.PointerDeviceType != PointerDeviceType.Mouse)
            {
                return;
            }

            var point = args.GetCurrentPoint(domain.Panel);
            if (!IsBindingCurrent(domain, binding))
            {
                return;
            }

            var button = Buttons(point.Properties);
            var authored = AuthoredCameraNodeIndex.HasValue;
            if (authored && button != 1)
            {
                return;
            }

            if (_gesture is not null || _capturePointer is not null || button is not (1 or 2 or 4))
            {
                InvalidateForLifecycle(false);
                return;
            }

            if (!InsideContent(point.Position, domain))
            {
                return;
            }

            var pan = button != 1;
            if (ViewportCameraInputPolicy.SwapsLookAndPan(_options.SwapPanWithControlOrShift,
                    !authored && Mode == CameraMotionMode.Orbit,
                    (args.KeyModifiers & (VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift)) != 0))
            {
                pan = !pan;
            }

            var gesture = new NativeSceneCameraGesture(domain, _binding, args.Pointer.PointerId, button, pan,
                point.Position, _controller.CameraCommand);
            _gesture = gesture;
            args.Handled = true;
            domain.Viewport.Focus(FocusState.Pointer);
            RefreshMotionTimer(domain, binding);
            if (!GestureCurrent(gesture))
            {
                if (ReferenceEquals(_gesture, gesture))
                {
                    CancelGesture();
                }

                return;
            }

            if (domain.Panel.PointerCaptures?.Any(item => item.PointerId == args.Pointer.PointerId) == true)
            {
                throw new InvalidOperationException(
                    "This pointer already has a panel capture owned by another interaction.");
            }

            _capturePanel = domain.Panel;
            _capturePointer = args.Pointer;
            _acquiringCapture = true;
            bool captured;
            try
            {
                captured = domain.Panel.CapturePointer(args.Pointer);
            }
            finally
            {
                _acquiringCapture = false;
            }

            if (!captured || !GestureCurrent(gesture))
            {
                CancelGesture();
                DrainCleanup();
            }
        }
        catch (Exception failure)
        {
            FailGesture(failure, binding);
        }
    }

    /// <summary>Classifies displacement before computing one immutable orbit or pan result.</summary>
    /// <param name="sender">Actual panel.</param>
    /// <param name="args">Native pointer event.</param>
    private void OnPointerMoved(object sender, PointerRoutedEventArgs args)
    {
        if (_gesture is not { } gesture || args.Pointer.PointerId != gesture.PointerId)
        {
            return;
        }

        args.Handled = true;
        var arrival = Stopwatch.GetTimestamp();
        var published = _publishedCameras;
        try
        {
            var point = args.GetCurrentPoint(gesture.Domain.Panel);
            if (!ReferenceEquals(sender, gesture.Domain.Panel) || !GestureCurrent(gesture) ||
                Buttons(point.Properties) != gesture.Button)
            {
                if (ReferenceEquals(_gesture, gesture))
                {
                    InvalidateForLifecycle(false);
                }

                return;
            }

            var x = point.Position.X;
            var y = point.Position.Y;
            if (!double.IsFinite(x) || !double.IsFinite(y))
            {
                throw new ArithmeticException("Pointer coordinates are not finite.");
            }

            var fromX = x - gesture.Press.X;
            var fromY = y - gesture.Press.Y;
            if (!gesture.Dragged &&
                ViewportCameraInputPolicy.ReachesDragThreshold(fromX, fromY, _options.DragThresholdDip))
            {
                gesture.Dragged = true;
            }

            if (!gesture.Dragged || AuthoredCameraNodeIndex.HasValue)
            {
                return;
            }

            var dx = x - gesture.Last.X;
            var dy = y - gesture.Last.Y;
            var state = _state!;
            if (_motion!.Mode != CameraMotionMode.Orbit && !gesture.Pan)
            {
                AdvanceMotion(gesture.Domain, gesture.Binding, new CameraMotionInput(Vector3.Zero,
                    ViewportCameraInputPolicy.LookPerHeight(dx, dy, _options.OrbitRadiansPerHeight,
                        gesture.ContentHeight)), 0);
                if (GestureCurrent(gesture))
                {
                    gesture.Last = point.Position;
                }

                return;
            }

            var candidate = gesture.Pan
                ? CameraNavigation.Pan(state, new Vector2((float)(dx * gesture.PixelWidth / gesture.Width),
                    (float)(dy * gesture.PixelHeight / gesture.Height)), gesture.Framing.Width, gesture.Framing.Height)
                : Orbit(state, dx, dy, gesture.ContentHeight);
            if (gesture.Pan && IsPole(state))
            {
                PublishCamera(gesture.Domain, gesture.Binding, candidate);
            }
            else
            {
                CommitCamera(gesture.Domain, gesture.Binding, candidate);
            }

            if (GestureCurrent(gesture))
            {
                gesture.Last = point.Position;
            }
        }
        catch (Exception failure)
        {
            FailGesture(failure, gesture.Binding);
        }
        finally
        {
            RecordInputArrival(arrival, published);
        }
    }

    /// <summary>Reports a routed event's arrival to the view's frame statistics once the event published a camera.</summary>
    /// <param name="arrival">Stopwatch timestamp taken as the event arrived.</param>
    /// <param name="published">The published-camera count before the event was handled.</param>
    /// <remarks>An event that changed nothing is not recorded, so it cannot pair with a later, unrelated frame.</remarks>
    private void RecordInputArrival(long arrival, long published)
    {
        if (_publishedCameras != published)
        {
            _controller.FrameStatistics.RecordInput(arrival);
        }
    }

    /// <summary>Creates a fixed-up orbit result with explicit yaw sign and clamped polar policy before any publication.</summary>
    /// <param name="state">Current immutable navigation camera.</param>
    /// <param name="dx">Measured rightward displacement in DIPs.</param>
    /// <param name="dy">Measured downward displacement in DIPs.</param>
    /// <param name="height">Actual panel height in the same units.</param>
    /// <returns>A complete candidate; failed arithmetic leaves the prior state untouched.</returns>
    private CameraNavigationState Orbit(CameraNavigationState state, double dx, double dy, double height)
    {
        var yaw = -_options.OrbitRadiansPerHeight * dx / height;
        if (!double.IsFinite(yaw) || !float.IsFinite((float)yaw))
        {
            throw new ArithmeticException("Orbit yaw is unrepresentable.");
        }

        var yawRotation = Quaternion.CreateFromAxisAngle(_options.WorldUp, (float)yaw);
        var yawed = IsPole(state)
            ? CameraNavigation.Orbit(state, yawRotation)
            : CameraNavigation.OrbitWithUpHint(state, yawRotation, _options.WorldUp);
        var polar = Polar(yawed);
        var desired = polar - _options.OrbitRadiansPerHeight * dy / height;
        if (!double.IsFinite(desired))
        {
            throw new ArithmeticException("Orbit elevation is unrepresentable.");
        }

        desired = Math.Clamp(desired, _options.MinimumPolarAngle, _options.MaximumPolarAngle);
        return CameraNavigation.OrbitWithUpHint(yawed,
            Quaternion.CreateFromAxisAngle(yawed.Pose.Right, (float)(desired - polar)), _options.WorldUp);
    }

    /// <summary>Measures the current radial angle using finite double arithmetic and the explicit world-up direction.</summary>
    /// <param name="state">The finite navigation camera.</param>
    /// <returns>The angle in radians from the configured world up.</returns>
    private double Polar(CameraNavigationState state)
    {
        var up = _options.WorldUp;
        var dot = ((double)state.Pose.Position.X - state.Pivot.X) * up.X +
                  ((double)state.Pose.Position.Y - state.Pivot.Y) * up.Y +
                  ((double)state.Pose.Position.Z - state.Pivot.Z) * up.Z;
        var upLength = Math.Sqrt((double)up.X * up.X + (double)up.Y * up.Y + (double)up.Z * up.Z);
        return Math.Acos(Math.Clamp(dot / (state.Distance * upLength), -1, 1));
    }

    /// <summary>
    ///     Restores fixed up and exact polar admission before publishing under the same input/source appearance
    ///     authority.
    /// </summary>
    /// <param name="domain">Expected source/native domain.</param>
    /// <param name="binding">Expected binding generation.</param>
    /// <param name="candidate">Calculated immutable camera; an original reference no-op stays unchanged.</param>
    private void CommitCamera(NativeSceneCameraInputDomain domain, long binding, CameraNavigationState candidate)
    {
        if (ReferenceEquals(candidate, _state))
        {
            return;
        }

        candidate = new CameraNavigationState(candidate.Pose.Position, candidate.Pivot, _options.WorldUp,
            candidate.Lens, candidate.Limits);
        candidate = AdmitPolar(candidate);
        PublishCamera(domain, binding, candidate);
    }

    /// <summary>Publishes a complete camera through the existing appearance owner without touching playback.</summary>
    /// <param name="domain">Exact current source/native domain.</param>
    /// <param name="binding">Original input generation.</param>
    /// <param name="candidate">Validated camera, including the explicit roll of named pole views.</param>
    /// <returns>True when the camera is already current or the controller accepted it.</returns>
    private bool PublishCamera(NativeSceneCameraInputDomain domain, long binding, CameraNavigationState candidate)
    {
        if (ReferenceEquals(candidate, _state))
        {
            return true;
        }

        if (!_controller.TrySetCamera(this, domain, binding, candidate))
        {
            return false;
        }

        _publishedCameras++;
        _state = candidate;
        if (candidate.Lens.IsPerspective)
        {
            _perspectiveFieldOfView = candidate.Lens.VerticalExtent;
        }

        QueueState();
        return true;
    }

    /// <summary>Detects named pole views outside the ordinary fixed-up mouse interval.</summary>
    /// <param name="state">The current valid camera, possibly using an explicit pole roll.</param>
    /// <returns>Whether pan/dolly must preserve the supplied basis and orbit must first leave the pole.</returns>
    private bool IsPole(CameraNavigationState state)
    {
        var angle = Polar(state);
        return angle < _options.MinimumPolarAngle || angle > _options.MaximumPolarAngle;
    }

    /// <summary>Clears admitted keys before stopping their private movement scheduler.</summary>
    private void CancelMotion()
    {
        _heldKeys.Clear();
        _motionTimestamp = 0;
        _motionInputTimestamp = 0;
        _motionTimer?.Stop();
    }

    /// <summary>Checks real focus in this viewport and the foreground native window before admitting keys or ticks.</summary>
    /// <param name="domain">Exact panel whose containing window must own foreground input.</param>
    /// <returns>Whether text fields, other panes and background windows cannot consume movement here.</returns>
    private static bool HasMotionFocus(NativeSceneCameraInputDomain domain)
    {
        var root = domain.Panel.XamlRoot;
        if (root is null || !NativeSceneCameraFocus.IsForeground(root))
        {
            return false;
        }

        var focused = FocusManager.GetFocusedElement(root);
        return ReferenceEquals(focused, domain.Panel) || ReferenceEquals(focused, domain.Viewport);
    }

    /// <summary>Starts movement only for held flight keys or supported active walking; focus departure stops it.</summary>
    /// <param name="domain">Original native/source binding.</param>
    /// <param name="binding">Exact generation that owns the timer.</param>
    private void RefreshMotionTimer(NativeSceneCameraInputDomain domain, long binding)
    {
        if (!IsBindingCurrent(domain, binding) || HasPendingCleanup || !_controller.CanNavigate(this, domain) ||
            AuthoredCameraNodeIndex.HasValue || !HasMotionFocus(domain) || _motion is null ||
            _motion.Mode == CameraMotionMode.Orbit ||
            (_motion.Mode == CameraMotionMode.Fly && _heldKeys.Count == 0))
        {
            CancelMotion();
            return;
        }

        if (_motionTimer is { IsRunning: false } timer)
        {
            _motionTimestamp = Stopwatch.GetTimestamp();
            timer.Start();
        }
    }

    /// <summary>Contains focus-triggered scheduler failures before they can escape a native event callback.</summary>
    /// <param name="domain">Original focus subscription domain.</param>
    /// <param name="binding">Original binding generation.</param>
    private void OnMotionFocus(NativeSceneCameraInputDomain domain, long binding)
    {
        try
        {
            RefreshMotionTimer(domain, binding);
        }
        catch (Exception failure)
        {
            FailGesture(failure, binding);
        }
    }

    /// <summary>Admits movement keys only from the current focused native viewport, retaining physical key identity.</summary>
    /// <param name="sender">The viewport that owns the routed handler.</param>
    /// <param name="args">Actual routed key press; repeats do not reset motion time.</param>
    /// <param name="domain">Original subscription domain.</param>
    /// <param name="binding">Original input generation.</param>
    private void OnKeyDown(object sender, KeyRoutedEventArgs args, NativeSceneCameraInputDomain domain, long binding)
    {
        var arrival = Stopwatch.GetTimestamp();
        var published = _publishedCameras;
        try
        {
            if (!ReferenceEquals(sender, domain.Viewport) || !IsBindingCurrent(domain, binding) ||
                HasPendingCleanup || !_controller.CanNavigate(this, domain) || !HasMotionFocus(domain))
            {
                return;
            }

            if (AuthoredCameraNodeIndex.HasValue && args.Key != VirtualKey.Escape)
            {
                return;
            }

            if (args.Key is VirtualKey.Home or VirtualKey.R)
            {
                args.Handled = true;
                Frame();
                return;
            }

            if (args.Key == VirtualKey.Escape)
            {
                args.Handled = true;
                InvalidateForLifecycle(false);
                return;
            }

            if (_motion!.Mode == CameraMotionMode.Orbit ||
                !ViewportCameraInputPolicy.IsMovementKey((int)args.Key))
            {
                return;
            }

            if (args.Key == VirtualKey.Space && _motion.Mode != CameraMotionMode.Walk)
            {
                return;
            }

            args.Handled = true;
            var pressed = _heldKeys.Add(args.Key);
            RefreshMotionTimer(domain, binding);
            if (pressed && _motionTimer?.IsRunning == true)
            {
                // The movement tick that first moves the camera reports this press as its input.
                _motionInputTimestamp = arrival;
            }
        }
        catch (Exception failure)
        {
            FailGesture(failure, binding);
        }
        finally
        {
            RecordInputArrival(arrival, published);
        }
    }

    /// <summary>Removes only an admitted key, preventing unrelated key releases from controlling another pane.</summary>
    /// <param name="args">Actual key release.</param>
    /// <param name="domain">Original native/source domain.</param>
    /// <param name="binding">Original input generation.</param>
    private void OnKeyUp(KeyRoutedEventArgs args, NativeSceneCameraInputDomain domain, long binding)
    {
        try
        {
            if (!_heldKeys.Remove(args.Key))
            {
                return;
            }

            args.Handled = true;
            RefreshMotionTimer(domain, binding);
        }
        catch (Exception failure)
        {
            FailGesture(failure, binding);
        }
    }

    /// <summary>Integrates one monotonic movement tick independently of the native animation clock.</summary>
    /// <param name="domain">Original scheduler source/native domain.</param>
    /// <param name="binding">Original scheduler generation.</param>
    private void OnMotionTick(NativeSceneCameraInputDomain domain, long binding)
    {
        try
        {
            if (!IsBindingCurrent(domain, binding) || HasPendingCleanup || !_controller.CanNavigate(this, domain) ||
                AuthoredCameraNodeIndex.HasValue || !HasMotionFocus(domain))
            {
                InvalidateForLifecycle(false);
                return;
            }

            // A release outside the panel may never route here; do not keep a stale physical key held.
            _heldKeys.RemoveWhere(static key => !NativeSceneCameraFocus.IsKeyDown(key));
            if (_motion!.Mode == CameraMotionMode.Orbit ||
                (_motion.Mode == CameraMotionMode.Fly && _heldKeys.Count == 0))
            {
                CancelMotion();
                return;
            }

            var now = Stopwatch.GetTimestamp();
            var elapsed = (float)Stopwatch.GetElapsedTime(_motionTimestamp, now).TotalSeconds;
            _motionTimestamp = now;
            var published = _publishedCameras;
            AdvanceMotion(domain, binding, HeldMotionInput(), elapsed);
            if (_motionInputTimestamp != 0 && _publishedCameras != published)
            {
                _controller.FrameStatistics.RecordInput(_motionInputTimestamp);
                _motionInputTimestamp = 0;
            }
        }
        catch (Exception failure)
        {
            FailGesture(failure, binding);
        }
    }

    /// <summary>Samples portable movement and publishes only if collision callbacks preserved the original camera authority.</summary>
    /// <param name="domain">Exact source/native owner borrowed by collision queries.</param>
    /// <param name="binding">Original input generation.</param>
    /// <param name="input">One already classified motion command.</param>
    /// <param name="seconds">Elapsed monotonic seconds; zero applies mouse look or speed changes without translation.</param>
    private void AdvanceMotion(NativeSceneCameraInputDomain domain, long binding, CameraMotionInput input,
        float seconds)
    {
        if (AuthoredCameraNodeIndex.HasValue)
        {
            return;
        }

        var camera = _state!;
        var motion = _motion!;
        var command = _controller.CameraCommand;
        var result = CameraMotion.Advance(camera, motion, input, seconds, _collision, _sourceCancellation);
        if (!IsBindingCurrent(domain, binding) || !_controller.CanNavigate(this, domain) ||
            !ReferenceEquals(_state, camera) || !ReferenceEquals(_motion, motion) ||
            command != _controller.CameraCommand)
        {
            return;
        }

        PublishCamera(domain, binding, result.Camera);
        if (IsBindingCurrent(domain, binding) && ReferenceEquals(_state, result.Camera))
        {
            _motion = result.Motion;
        }
    }

    /// <summary>Sums the admitted keys' signed axes and modifiers; diagonal normalization belongs to portable motion.</summary>
    /// <returns>One movement sample: D/A right, E/Q world up, W/S forward, Shift boost, Ctrl slow, Space jump.</returns>
    /// <remarks>Each axis is minus one, zero or one, exactly the former per-axis key difference.</remarks>
    private CameraMotionInput HeldMotionInput()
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

        return new CameraMotionInput(movement, Vector2.Zero, boost: boost, slow: slow, jump: jump);
    }

    /// <summary>Retains an admitted camera or selects only an immediate Float32 eye neighbor satisfying all exact bounds.</summary>
    /// <param name="candidate">A fully constructed fixed-up camera whose original eye defines displacement ranking.</param>
    /// <returns>The same admitted candidate, or the closest admissible neighbor with unchanged pivot, lens and limits.</returns>
    /// <exception cref="ArithmeticException">
    ///     None of the 27 immediate eye candidates satisfies constructor and polar
    ///     admission.
    /// </exception>
    /// <remarks>
    ///     Squared displacement is ranked first, then sorted absolute component errors as in Core eye admission.
    ///     Exact ties keep the first candidate in fixed lower/original/upper X/Y/Z enumeration order. No interval is widened.
    /// </remarks>
    private CameraNavigationState AdmitPolar(CameraNavigationState candidate)
    {
        var polar = Polar(candidate);
        if (polar >= _options.MinimumPolarAngle && polar <= _options.MaximumPolarAngle)
        {
            return candidate;
        }

        var original = candidate.Pose.Position;
        CameraNavigationState? best = null;
        var bestError = double.PositiveInfinity;
        var bestComponents = (double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        for (var ix = -1; ix <= 1; ix++)
        for (var iy = -1; iy <= 1; iy++)
        for (var iz = -1; iz <= 1; iz++)
        {
            var eye = new Vector3(PolarNeighbor(original.X, ix), PolarNeighbor(original.Y, iy),
                PolarNeighbor(original.Z, iz));
            if (!float.IsFinite(eye.X) || !float.IsFinite(eye.Y) || !float.IsFinite(eye.Z))
            {
                continue;
            }

            CameraNavigationState neighbor;
            try
            {
                neighbor = new CameraNavigationState(eye, candidate.Pivot, _options.WorldUp, candidate.Lens,
                    candidate.Limits);
            }
            catch (ArgumentOutOfRangeException)
            {
                continue;
            }

            var angle = Polar(neighbor);
            if (angle < _options.MinimumPolarAngle || angle > _options.MaximumPolarAngle)
            {
                continue;
            }

            var dx = (double)eye.X - original.X;
            var dy = (double)eye.Y - original.Y;
            var dz = (double)eye.Z - original.Z;
            var error = dx * dx + dy * dy + dz * dz;
            var components = PolarOrderedErrors(dx, dy, dz);
            if (error > bestError || (error == bestError && components.CompareTo(bestComponents) >= 0))
            {
                continue;
            }

            best = neighbor;
            bestError = error;
            bestComponents = components;
        }

        return best ??
               throw new ArithmeticException(
                   "No immediate Float32 eye neighbor satisfies the exact camera polar and navigation bounds.");
    }

    /// <summary>Returns one adjacent Float32 coordinate without iterative nudging or an angular tolerance.</summary>
    /// <param name="value">Original finite eye component.</param>
    /// <param name="direction">Minus one, zero or one for the lower, original or upper coordinate.</param>
    /// <returns>The selected coordinate, possibly infinite at a finite exponent boundary.</returns>
    private static float PolarNeighbor(float value, int direction)
    {
        return direction switch
        {
            -1 => float.BitDecrement(value),
            1 => float.BitIncrement(value),
            _ => value
        };
    }

    /// <summary>Preserves component error ordering when a squared sum loses a smaller term.</summary>
    /// <param name="x">First signed endpoint displacement.</param>
    /// <param name="y">Second signed endpoint displacement.</param>
    /// <param name="z">Third signed endpoint displacement.</param>
    /// <returns>Absolute errors sorted largest, middle and smallest for deterministic lexicographic ranking.</returns>
    private static (double Largest, double Middle, double Smallest) PolarOrderedErrors(double x, double y, double z)
    {
        x = Math.Abs(x);
        y = Math.Abs(y);
        z = Math.Abs(z);
        if (x < y)
        {
            (x, y) = (y, x);
        }

        if (y < z)
        {
            (y, z) = (z, y);
        }

        if (x < y)
        {
            (x, y) = (y, x);
        }

        return (x, y, z);
    }

    /// <summary>Uses the raw vertical wheel delta with an explicit per-detent gain, without a second animation clock.</summary>
    /// <param name="sender">Actual panel.</param>
    /// <param name="args">Native wheel event.</param>
    private void OnPointerWheel(object sender, PointerRoutedEventArgs args)
    {
        var binding = _binding;
        var arrival = Stopwatch.GetTimestamp();
        var published = _publishedCameras;
        try
        {
            if (!Admit(sender, out var domain) || args.Pointer.PointerDeviceType != PointerDeviceType.Mouse ||
                _gesture is not null || AuthoredCameraNodeIndex.HasValue)
            {
                return;
            }

            var point = args.GetCurrentPoint(domain.Panel);
            if (!IsBindingCurrent(domain, binding))
            {
                return;
            }

            if (point.Properties.IsHorizontalMouseWheel || point.Properties.MouseWheelDelta == 0 ||
                !InsideContent(point.Position, domain))
            {
                return;
            }

            args.Handled = true;
            if (_motion!.Mode != CameraMotionMode.Orbit)
            {
                AdvanceMotion(domain, binding, new CameraMotionInput(Vector3.Zero, Vector2.Zero,
                    ViewportCameraInputPolicy.WheelSteps(point.Properties.MouseWheelDelta)), 0);
                return;
            }

            var factor = ViewportCameraInputPolicy.DollyFactor(_options.WheelFactorPerDetent,
                point.Properties.MouseWheelDelta);
            var candidate = CameraNavigation.Dolly(_state!, factor);
            if (IsPole(_state!))
            {
                PublishCamera(domain, binding, candidate);
            }
            else
            {
                CommitCamera(domain, binding, candidate);
            }
        }
        catch (Exception failure)
        {
            FailGesture(failure, binding);
        }
        finally
        {
            RecordInputArrival(arrival, published);
        }
    }

    /// <summary>Releases capture before publishing a stationary click, then rechecks the actual current acknowledged frame.</summary>
    /// <param name="sender">Actual panel.</param>
    /// <param name="args">Native release event.</param>
    private void OnPointerReleased(object sender, PointerRoutedEventArgs args)
    {
        if (_gesture is not { } gesture || args.Pointer.PointerId != gesture.PointerId)
        {
            return;
        }

        var inputAuthority = _clickContextAuthority;
        args.Handled = true;
        try
        {
            var point = args.GetCurrentPoint(gesture.Domain.Panel);
            var dx = point.Position.X - gesture.Press.X;
            var dy = point.Position.Y - gesture.Press.Y;
            var click = ReferenceEquals(sender, gesture.Domain.Panel) && GestureCurrent(gesture) &&
                        gesture.Button == 1 &&
                        !gesture.Pan && !gesture.Dragged &&
                        ViewportCameraInputPolicy.IsWithinClickDistance(dx, dy, _options.DragThresholdDip) &&
                        Buttons(point.Properties) == 0 && InsideContent(point.Position, gesture.Domain);
            if (ReferenceEquals(_gesture, gesture))
            {
                CancelGesture();
            }

            DrainCleanup();
            if (click)
            {
                PublishClick(gesture, point.Position, inputAuthority);
            }
        }
        catch (Exception failure)
        {
            FailGesture(failure, gesture.Binding);
        }
    }

    /// <summary>Emits an inspection candidate only from a matching actual native sample, camera and allocation.</summary>
    /// <param name="gesture">The released stationary gesture.</param>
    /// <param name="position">Finite in-panel coordinates; out-of-panel releases are never clamped.</param>
    /// <param name="inputAuthority">Opaque context captured before release cleanup could invoke native callbacks.</param>
    private void PublishClick(NativeSceneCameraGesture gesture, Point position, object inputAuthority)
    {
        if (!IsClickContextCurrent(inputAuthority, gesture.Binding) || !DomainGeometryCurrent(gesture) ||
            gesture.CameraCommand != _controller.CameraCommand || _state is not { } state)
        {
            return;
        }

        var snapshot = _view.Snapshot;
        if (snapshot.State != NativeSceneViewState.Presented || !snapshot.IsSourceCurrent ||
            snapshot.RequestIdentity != gesture.Domain.Request.Identity ||
            !ReferenceEquals(snapshot.Document, gesture.Domain.Document) ||
            snapshot.SceneIndex != gesture.Domain.SceneIndex || snapshot.SampleRevision <= 0 ||
            snapshot.SampleRevision != snapshot.PresentedRevision || snapshot.PresentedCamera is not { } camera ||
            snapshot.AuthoredCameraNodeIndex != AuthoredCameraNodeIndex ||
            (!snapshot.AuthoredCameraNodeIndex.HasValue &&
             !SameCamera(state.Pose, state.Lens, camera.Pose, camera.Lens)) ||
            camera.AspectRatio != gesture.Framing.AspectRatio)
        {
            return;
        }

        var normalized = new Vector2((float)(position.X / gesture.Width), (float)(position.Y / gesture.Height));
        if (!gesture.Framing.IsFullSurface)
        {
            // Quantize the admitted physical pixel before the float packet: rounding an exact inset edge through
            // normalized Float32 could otherwise move it into the adjacent bar. Full-surface input stays unchanged.
            if (!gesture.Framing.TryGetPixel(position.X, position.Y, gesture.Width, gesture.Height,
                    out var column, out var row))
            {
                return;
            }

            normalized = new Vector2((column + .5f) / gesture.PixelWidth, (row + .5f) / gesture.PixelHeight);
        }

        var packet = _controller.CreateCameraClick(this, inputAuthority, gesture.Binding,
            gesture.CameraCommand, normalized, snapshot);
        if (packet is null)
        {
            return;
        }

        foreach (var handler in ClickRequested?.GetInvocationList() ?? [])
        {
            if (!IsClickContextCurrent(inputAuthority, gesture.Binding) || !DomainGeometryCurrent(gesture) ||
                gesture.CameraCommand != _controller.CameraCommand)
            {
                break;
            }

            var current = _view.Snapshot;
            if (current.State != NativeSceneViewState.Presented || !current.IsSourceCurrent ||
                current.RequestIdentity != snapshot.RequestIdentity ||
                current.SampleRevision != snapshot.SampleRevision ||
                current.PresentedRevision != snapshot.PresentedRevision ||
                !ReferenceEquals(current.PresentedCamera, snapshot.PresentedCamera))
            {
                break;
            }

            try
            {
                ((EventHandler<NativeSceneCameraClickEventArgs>)handler)(this, packet);
            }
            catch (Exception failure)
            {
                RecordFailure(failure);
            }
        }
    }

    /// <summary>Cancels native loss/cancellation without allowing a later release to become a click.</summary>
    /// <param name="sender">Actual panel.</param>
    /// <param name="args">Native cancellation or capture-loss event.</param>
    private void OnPointerCanceled(object sender, PointerRoutedEventArgs args)
    {
        if (_gesture?.PointerId == args.Pointer.PointerId || _capturePointer?.PointerId == args.Pointer.PointerId)
        {
            CancelGesture();
            // The outer release verifies native absence; never recursively release the same capture.
            if (!_releasingCapture && !_acquiringCapture)
            {
                InvalidateForLifecycle(false);
            }
        }
    }

    /// <summary>Consumes the raw tap route; inspection must use the single classified ClickRequested event.</summary>
    /// <param name="sender">Actual bound panel.</param>
    /// <param name="args">Native synthesized tap.</param>
    private void OnTapped(object sender, TappedRoutedEventArgs args)
    {
        if (_domain is { } domain && ReferenceEquals(sender, domain.Panel))
        {
            args.Handled = true;
        }
    }

    /// <summary>Cancels a gesture before native surface retirement or presentation suspension.</summary>
    /// <param name="sender">Bound native host.</param>
    /// <param name="args">Lifecycle notification.</param>
    private void OnSuspended(object? sender, EventArgs args)
    {
        RunPlatformCallback(() => InvalidateForLifecycle(false));
    }

    /// <summary>Cancels coordinate-dependent gestures when native panel layout changes.</summary>
    /// <param name="sender">Bound panel.</param>
    /// <param name="args">Actual layout change.</param>
    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        RunPlatformCallback(() => InvalidateForLifecycle(false));
    }

    /// <summary>Cancels a gesture when the panel's composition scale changes.</summary>
    /// <param name="sender">Bound panel.</param>
    /// <param name="args">Actual scale notification.</param>
    private void OnScaleChanged(SwapChainPanel sender, object args)
    {
        RunPlatformCallback(() => InvalidateForLifecycle(false));
    }

    /// <summary>
    ///     Reconciles source identity while allowing temporary missing presentation proof after this owner's camera
    ///     updates.
    /// </summary>
    /// <param name="sender">Borrowed view.</param>
    /// <param name="args">Queued public state notification.</param>
    private void OnViewStateChanged(object? sender, EventArgs args)
    {
        if (_domain is not { } domain)
        {
            return;
        }

        if (!IsBindingCurrent(domain, _binding))
        {
            RunPlatformCallback(() => InvalidateForLifecycle(true));
        }
        else if (!_controller.CanNavigate(this, domain) && (_gesture is not null || _motionTimer?.IsRunning == true))
        {
            RunPlatformCallback(() => InvalidateForLifecycle(false));
        }

        if (IsBindingCurrent(domain, _binding))
        {
            var failure = domain.Request.Playback?.CameraFailure;
            if (!ReferenceEquals(failure, _observedCameraFailure))
            {
                _observedCameraFailure = failure;
                QueueState();
            }
        }
    }

    /// <summary>Admits native input from the actual current panel and active surface without requiring fresh presentation.</summary>
    /// <param name="sender">Native event source.</param>
    /// <param name="domain">Exact admitted source/native domain.</param>
    /// <returns>Whether this event may attempt a camera operation.</returns>
    private bool Admit(object sender, [NotNullWhen(true)] out NativeSceneCameraInputDomain? domain)
    {
        domain = _domain;
        return domain is not null && ReferenceEquals(sender, domain.Panel) && IsBindingCurrent(domain, _binding) &&
               !HasPendingCleanup && _controller.CanNavigate(this, domain);
    }

    /// <summary>Checks gesture ownership and dimensions without comparing acknowledged presentation generations.</summary>
    /// <param name="gesture">The press whose continuation is being admitted.</param>
    /// <returns>Whether the same gesture and native domain remain usable.</returns>
    private bool GestureCurrent(NativeSceneCameraGesture gesture)
    {
        return ReferenceEquals(_gesture, gesture) && DomainGeometryCurrent(gesture);
    }

    /// <summary>Validates exact source/session identity and actual layout/allocation after callback-producing operations.</summary>
    /// <param name="gesture">The original press context.</param>
    /// <returns>Whether input and coordinate authority remain unchanged.</returns>
    private bool DomainGeometryCurrent(NativeSceneCameraGesture gesture)
    {
        return IsBindingCurrent(gesture.Domain, gesture.Binding) &&
               _controller.CanNavigate(this, gesture.Domain) && gesture.Domain.Panel.ActualWidth == gesture.Width &&
               gesture.Domain.Panel.ActualHeight == gesture.Height && gesture.Domain.Session.Surface is { } surface &&
               ReferenceEquals(surface, gesture.Surface) && surface.PixelWidth == gesture.PixelWidth &&
               surface.PixelHeight == gesture.PixelHeight && gesture.Framing ==
               SceneViewportFraming.Resolve(surface.PixelWidth, surface.PixelHeight,
                   gesture.Domain.Request.Playback!.Appearance.PreferredAspectRatio);
    }

    /// <summary>Admits a pointer only inside the physical scene rectangle, leaving black bars inert.</summary>
    /// <param name="point">Panel-relative DIPs.</param>
    /// <param name="domain">The current source and physical surface.</param>
    /// <returns>True only for a finite point in the fitted scene.</returns>
    private static bool InsideContent(Point point, NativeSceneCameraInputDomain domain)
    {
        if (!Inside(point, domain.Panel.ActualWidth, domain.Panel.ActualHeight) ||
            domain.Session.Surface is not { } surface)
        {
            return false;
        }

        var framing = SceneViewportFraming.Resolve(surface.PixelWidth, surface.PixelHeight,
            domain.Request.Playback!.Appearance.PreferredAspectRatio);
        return framing.TryGetPixel(point.X, point.Y, domain.Panel.ActualWidth, domain.Panel.ActualHeight,
            out _, out _);
    }

    /// <summary>Extracts an exact mouse chord so changing or adding a button cancels the initiating gesture.</summary>
    /// <param name="properties">Actual pointer properties.</param>
    /// <returns>Left/right/middle mask, with extra buttons represented by a rejecting fourth bit.</returns>
    private static int Buttons(PointerPointProperties properties)
    {
        return ViewportCameraInputPolicy.ButtonMask(properties.IsLeftButtonPressed, properties.IsRightButtonPressed,
            properties.IsMiddleButtonPressed, properties.IsXButton1Pressed || properties.IsXButton2Pressed);
    }

    /// <summary>Rejects invalid layout and outside releases without inventing a clamped inspection coordinate.</summary>
    /// <param name="point">Panel-relative DIPs.</param>
    /// <param name="width">Actual layout width.</param>
    /// <param name="height">Actual layout height.</param>
    /// <returns>Whether the point lies in the finite closed panel rectangle.</returns>
    private static bool Inside(Point point, double width, double height)
    {
        return ViewportCameraInputPolicy.IsInside(point.X, point.Y, width, height);
    }

    /// <summary>Compares all stored pose/lens components rather than unrelated wrapper identities.</summary>
    /// <param name="leftPose">First camera pose.</param>
    /// <param name="leftLens">First lens.</param>
    /// <param name="rightPose">Second camera pose.</param>
    /// <param name="rightLens">Second lens.</param>
    /// <returns>Whether the complete camera is exactly equal.</returns>
    private static bool SameCamera(CameraPose leftPose, CameraLens leftLens, CameraPose rightPose, CameraLens rightLens)
    {
        return leftPose.Position == rightPose.Position && leftPose.Forward == rightPose.Forward &&
               leftPose.Right == rightPose.Right &&
               leftPose.Up == rightPose.Up && leftLens.IsPerspective == rightLens.IsPerspective &&
               leftLens.VerticalExtent == rightLens.VerticalExtent &&
               leftLens.Near == rightLens.Near && leftLens.Far == rightLens.Far &&
               leftLens.IsAuthored == rightLens.IsAuthored && leftLens.SourceNear.Equals(rightLens.SourceNear) &&
               leftLens.SourceFar.Equals(rightLens.SourceFar) &&
               leftLens.AuthoredFieldOfViewRadians.Equals(rightLens.AuthoredFieldOfViewRadians) &&
               leftLens.AuthoredAspectRatio.Equals(rightLens.AuthoredAspectRatio) &&
               leftLens.AuthoredHorizontalHalfExtent.Equals(rightLens.AuthoredHorizontalHalfExtent) &&
               leftLens.AuthoredVerticalHalfExtent.Equals(rightLens.AuthoredVerticalHalfExtent);
    }

    /// <summary>Retains the original input failure and still attempts native cleanup after canceling classification.</summary>
    /// <param name="failure">Actual pointer/arithmetic/native callback failure.</param>
    /// <param name="binding">Original command generation; a newer gesture is never canceled by the old failure.</param>
    private void FailGesture(Exception failure, long binding)
    {
        if (_binding == binding)
        {
            CancelMotion();
            CancelGesture();
        }

        try
        {
            DrainCleanup();
        }
        catch (Exception cleanup)
        {
            failure = new AggregateException(failure, cleanup);
        }

        RecordFailure(failure);
    }

    /// <summary>Records input failures outside the renderer fault path and keeps pending owners strongly reachable.</summary>
    /// <param name="failure">Actual observed exception.</param>
    private void RecordFailure(Exception failure)
    {
        _failure = failure;
        try
        {
            _controller.UpdateCameraInputRetention(this);
        }
        catch (Exception reporting)
        {
            _failure = new AggregateException(failure, reporting);
        }

        QueueState();
    }

    /// <summary>Queues observers after mutations and contains each subscriber independently.</summary>
    private void QueueState()
    {
        if (_notificationQueued || _disposed)
        {
            return;
        }

        _notificationQueued = true;
        try
        {
            if (!_view.DispatcherQueue.TryEnqueue(() =>
                {
                    _notificationQueued = false;
                    foreach (var handler in StateChanged?.GetInvocationList() ?? [])
                    {
                        if (_disposed)
                        {
                            break;
                        }

                        try
                        {
                            ((EventHandler)handler)(this, EventArgs.Empty);
                        }
                        catch (Exception failure)
                        {
                            _failure = failure;
                        }
                    }
                }))
            {
                _notificationQueued = false;
            }
        }
        catch (Exception failure)
        {
            _notificationQueued = false;
            _failure = failure;
        }
    }

    /// <summary>Rejects superseded work after native callbacks without restoring an older binding.</summary>
    /// <param name="domain">Expected exact domain.</param>
    /// <param name="binding">Expected generation.</param>
    private void RequireCurrent(NativeSceneCameraInputDomain domain, long binding)
    {
        if (!IsBindingCurrent(domain, binding))
        {
            throw new OperationCanceledException("A newer source or input command superseded camera binding.");
        }
    }

    /// <summary>Requires successful previous cleanup and no intervening command before installing a new binding.</summary>
    /// <param name="binding">Generation reserved before cleanup.</param>
    private void RequireVacant(long binding)
    {
        VerifyAlive();
        if (_binding != binding)
        {
            throw new OperationCanceledException("A newer input command superseded this binding.");
        }

        if (HasPendingCleanup)
        {
            throw new InvalidOperationException("Previous camera input cleanup remains pending.");
        }
    }

    /// <summary>Requires a live input owner on its actual WinUI thread.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects worker-thread access instead of dispatching mutable camera commands implicitly.</summary>
    private void VerifyAccess()
    {
        if (!_view.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Camera input requires the owning WinUI thread.");
        }
    }
}
