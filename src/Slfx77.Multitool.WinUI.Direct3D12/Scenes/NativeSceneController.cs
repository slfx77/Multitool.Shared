using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.ExceptionServices;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Coordinates exact source requests, one retained outer view and independently owned native sessions.</summary>
/// <remarks>
///     All commands and UI events run on the owning WinUI thread/context. External notifications
///     are queued after native callbacks and ownership mutations; observer exceptions do not retire resources.
/// </remarks>
internal sealed class NativeSceneController : IAsyncDisposable
{
    private readonly PresentationActivity _activity;
    private readonly NativeSceneAdoptionTimer _adoptions;
    private readonly Dictionary<NativeSceneRequest, CancellationTokenRegistration> _cancellations = [];
    private readonly HashSet<Exception> _cleanupFailures = new(ReferenceEqualityComparer.Instance);
    private readonly object _clickAuthority = new();
    private readonly NativeViewportFrameStatistics _frameStatistics = new();
    private readonly ContentControl _host;
    private readonly HashSet<Task> _operations = [];
    private readonly Dictionary<NativeSceneRequest, HashSet<Exception>> _requestCleanupFailures = [];
    private readonly HashSet<NativeSceneRequest> _requests = [];
    private readonly HashSet<NativeSceneCameraInput> _retiredCameraInputs = [];
    private bool _active = true;
    private long? _backgroundFrame;
    private long _cameraCommand;
    private NativeSceneCameraInput? _cameraInput;
    private bool _capturing;

    [SuppressMessage("Usage", "CA2213", Justification =
        "This is an alias into _requests, which owns each request before work starts. Shutdown drains that retained set; RetireRequestAsync removes an owner only after IsRetired, preserving failed native/source cleanup under the request's explicit retry contract.")]
    private NativeSceneRequest? _current;

    private bool _disposed;
    private Exception? _failure;
    private Direct3D12Graphics? _graphics;
    private bool _inspecting;
    private NativeSceneInspectionState? _inspection;
    private long _inspectionRetiringIdentity;
    private long _lastAppliedClickOrdinal;
    private long _nextClickOrdinal;
    private long _nextIdentity;
    private bool _notificationQueued;
    private bool _operationsDrained;

    [SuppressMessage("Usage", "CA2213", Justification =
        "This is an alias into _requests, which owns each request before work starts. Shutdown drains that retained set; RetireRequestAsync removes an owner only after IsRetired, preserving failed native/source cleanup under the request's explicit retry contract.")]
    private NativeSceneRequest? _pendingPreparation;

    private Task<Exception?> _preparationTail = Task.FromResult<Exception?>(null);
    private Task? _shutdown;

    /// <summary>Observes the stable host without acquiring a source or graphics device.</summary>
    /// <param name="host">The actual outer WinUI content control owned by its window.</param>
    internal NativeSceneController(ContentControl host)
    {
        _host = host;
        _activity = new PresentationActivity(host, StopOnDeparture, WakePresentation);
        _adoptions = new NativeSceneAdoptionTimer(host);
    }

    /// <summary>Gets the frame statistics shared by the viewports of every request; readable from any thread.</summary>
    internal NativeViewportFrameStatistics FrameStatistics => _frameStatistics;

    /// <summary>Raised on the owning UI thread after each adopted request's first presented frame.</summary>
    internal event EventHandler<NativeSceneAdoptionTiming>? AdoptionTimed
    {
        add => _adoptions.Timed += value;
        remove => _adoptions.Timed -= value;
    }

    /// <summary>Copies current complete source/sample identity and acknowledges only the matching actual native frame.</summary>
    internal NativeSceneViewSnapshot Snapshot
    {
        get
        {
            VerifyAccess();
            var request = _current;
            var prepared = request?.Prepared;
            var playback = request?.Playback;
            var viewport = request?.Viewport;
            var revision = request?.IsRetiring == false ? prepared?.Samples.Revision ?? 0 : 0;
            var presented = !_disposed && request is not null && !request.IsRetiring &&
                            !request.Token.IsCancellationRequested &&
                            viewport?.HasPresentedFrame == true && playback is not null &&
                            playback.CameraFailure is null &&
                            playback.PresentedGeneration == viewport.Session?.Generation &&
                            playback.PresentedSampleRevision == revision;
            var failure = _failure ?? playback?.SamplingFailure ?? playback?.CameraFailure;
            var state = _disposed
                ? NativeSceneViewState.Disposed
                : request is null
                    ? NativeSceneViewState.Empty
                    : _failure is not null || playback?.State == NativeViewportRenderState.Faulted
                        ? NativeSceneViewState.Faulted
                        : prepared is null
                            ? NativeSceneViewState.Preparing
                            : presented
                                ? NativeSceneViewState.Presented
                                : NativeSceneViewState.Prepared;
            return new NativeSceneViewSnapshot(state, request?.Identity ?? 0, prepared?.Document,
                prepared?.SceneIndex, revision, presented ? playback!.PresentedSampleRevision : 0,
                presented ? playback!.PresentedGeneration : 0, presented ? playback!.PresentedCamera : null,
                playback?.ClipIndex, playback?.Position ?? 0, playback?.IsPlaying == true, failure,
                _cleanupFailures.Count + _requests.Sum(static owner => owner.CleanupFailureCount) +
                _retiredCameraInputs.Count)
            {
                CanPlay = CanPlay(request),
                CanCapture = !_capturing && presented && CanPlay(request) &&
                             viewport?.Session?.Surface is Direct3D12Surface { CanCapture: true },
                PlaybackIntervalEndSeconds = playback?.PlaybackIntervalEndSeconds,
                PlaybackLoop = playback?.PlaybackLoop,
                PresentationTimeSeconds = playback?.PresentationTimeSeconds ?? 0,
                AnimationTimeline = playback?.Timeline,
                IsSourceCurrent = request is not null && IsCurrent(request),
                Wireframe = playback?.Appearance.Wireframe == true,
                DisplayFiltering = prepared?.Pixels.DisplayFiltering.FiltersDistance == true
                    ? prepared.Pixels.DisplayFilteringReport
                    : null,
                AuthoredCameraNodeIndex = playback?.AuthoredCameraNodeIndex
            };
        }
    }

    /// <summary>Copies current selection after expiring stale source or geometric evidence exactly once.</summary>
    internal NativeSceneInspectionSnapshot Inspection
    {
        get
        {
            VerifyAccess();
            RefreshInspection();
            return _inspection?.Snapshot() ?? new NativeSceneInspectionSnapshot(null, null, null, null, 0);
        }
    }

    /// <summary>Gets current camera command authority, separate from acknowledged native generation.</summary>
    internal long CameraCommand
    {
        get
        {
            VerifyAccess();
            return _cameraCommand;
        }
    }

    /// <summary>
    ///     Gets the screen background frame counter the shown scene, and every scene shown later, draws at; null until a
    ///     host sets one, when each scene draws its source's first frame.
    /// </summary>
    internal long? BackgroundFrame
    {
        get
        {
            VerifyAccess();
            return _backgroundFrame;
        }
    }

    /// <summary>Publishes shutdown before callbacks, retires all requests and drains outstanding operations.</summary>
    /// <returns>The active or successful task, or one explicit retry of retained requests after a settled failure.</returns>
    /// <remarks>
    ///     Admitted operations drain once. Their original tasks and the first shutdown retain their errors;
    ///     subsequent attempts report remaining request ownership and permanent control-cleanup failures.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        VerifyAccess();
        if (_capturing)
        {
            throw new InvalidOperationException("Native scene retirement cannot reenter frame capture.");
        }

        if (_shutdown is { IsCompleted: false } or { IsCompletedSuccessfully: true })
        {
            return new ValueTask(_shutdown);
        }

        var initialize = !_disposed;
        if (initialize)
        {
            _disposed = true;
            _cameraCommand++;
            _current = null;
            _pendingPreparation = null;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _shutdown = completion.Task;
        _ = ShutdownAsync(completion, [.. _requests], _operationsDrained ? [] : [.. _operations], initialize);
        return new ValueTask(completion.Task);
    }

    /// <summary>Reports current state only through a queued, exception-contained observer boundary.</summary>
    internal event EventHandler? StateChanged;

    /// <summary>Borrows the owning window's graphics provider exactly once.</summary>
    /// <param name="graphics">Window-owned provider disposed after all scene views retire.</param>
    internal void Configure(Direct3D12Graphics graphics)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(graphics);
        if (_graphics is not null)
        {
            throw new InvalidOperationException("The native scene view is already configured.");
        }

        _graphics = graphics;
    }

    /// <summary>
    ///     Copies the currently displayed native image without sampling, changing appearance or advancing an independent
    ///     clock.
    /// </summary>
    /// <param name="cancellationToken">Additional cancellation observed before and after mandatory native retirement.</param>
    /// <returns>An owned opaque RGBA8 image at the surface's actual physical dimensions.</returns>
    /// <remarks>
    ///     The existing source, viewport and surface enclose readback ownership. Native work remains
    ///     on the owning UI thread, uses a non-pumping bounded fence wait, and invokes no diagnostic callbacks.
    ///     The 256 MiB budget covers native readback allocation and the one returned image buffer.
    /// </remarks>
    internal DecodedImage CaptureFrame(CancellationToken cancellationToken)
    {
        const long maximumReadbackBytes = 256L * 1024 * 1024;
        var request = RequirePrepared();
        cancellationToken.ThrowIfCancellationRequested();
        var before = Snapshot;
        if (!before.CanCapture || request.Viewport?.Session?.Surface is not Direct3D12Surface surface)
        {
            throw new InvalidOperationException(
                "Native frame capture requires a current, active, visible and fully presented scene.");
        }

        var viewport = request.Viewport;
        var session = viewport.Session!;
        var playback = request.Playback!;
        var frames = playback.PresentedFrames;
        var width = surface.PixelWidth;
        var height = surface.PixelHeight;
        using var linked = cancellationToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(request.Token, cancellationToken)
            : null;
        var token = linked?.Token ?? request.Token;
        token.ThrowIfCancellationRequested();
        _capturing = true;
        try
        {
            var bgra = surface.CapturePresentedFrame(maximumReadbackBytes, token);
            var rgba = NativeSceneCapturePixels.ToOpaqueRgbaInPlace(bgra, checked((int)width), checked((int)height),
                token);
            token.ThrowIfCancellationRequested();
            if (!IsCurrent(request) || !CanPlay(request) || !ReferenceEquals(request.Viewport, viewport) ||
                !ReferenceEquals(viewport.Session, session) || !ReferenceEquals(session.Surface, surface) ||
                !ReferenceEquals(request.Playback, playback) || surface.PixelWidth != width ||
                surface.PixelHeight != height ||
                playback.PresentedFrames != frames || playback.PresentedGeneration != before.PresentationGeneration ||
                playback.PresentedSampleRevision != before.PresentedRevision || !viewport.HasPresentedFrame)
            {
                throw new OperationCanceledException(
                    "The native capture source or presentation changed before image publication.", token);
            }

            return new DecodedImage(checked((int)width), checked((int)height), rgba);
        }
        finally
        {
            _capturing = false;
        }
    }

    /// <summary>
    ///     Copies reproducible render state from the exact current acknowledged image without rendering or acquiring
    ///     pixels.
    /// </summary>
    /// <returns>Immutable source indices, physical dimensions, camera, appearance and independent sampled clocks.</returns>
    /// <exception cref="InvalidOperationException">The view is not current, visible, active and acknowledged.</exception>
    /// <exception cref="OperationCanceledException">The source lifetime ended before publication.</exception>
    /// <remarks>Selection outlines are display-only overlays and are deliberately excluded from reproducible scene state.</remarks>
    internal SceneCaptureState CaptureState()
    {
        var request = RequirePrepared();
        var snapshot = Snapshot;
        if (!snapshot.CanCapture || snapshot.PresentedCamera is not { } camera ||
            request.Viewport?.Session?.Surface is not Direct3D12Surface surface)
        {
            throw new InvalidOperationException(
                "Native state capture requires a current, active, visible and fully presented scene.");
        }

        request.Token.ThrowIfCancellationRequested();
        var appearance = request.Playback!.Appearance;
        SceneAnimationLayer[]? layers = null;
        if (snapshot.AnimationTimeline is { } timeline)
        {
            layers = new SceneAnimationLayer[timeline.Clips.Count];
            timeline.Sample(snapshot.PresentationTimeSeconds, layers, request.Token);
        }

        var state = new SceneCaptureState(request.Prepared!.SceneIndex, checked((int)surface.PixelWidth),
            checked((int)surface.PixelHeight),
            camera.Pose, camera.Lens, appearance.Background, appearance.LightDirection, appearance.Ambient,
            appearance.LightIntensity, appearance.Wireframe, snapshot.ClipIndex, snapshot.Position,
            snapshot.PresentationTimeSeconds,
            layers, appearance.PreferredAspectRatio);
        request.Token.ThrowIfCancellationRequested();
        return state;
    }

    /// <summary>Opts in once to bounded geometric selection without preparing a provider or reading a pose.</summary>
    /// <param name="limits">Exact caller-selected preparation, scan and result bounds.</param>
    /// <param name="historyCapacity">Nonnegative maximum retained previous targets.</param>
    internal void ConfigureInspection(SceneTriangleInspectionLimits limits, int historyCapacity)
    {
        VerifyAlive();
        if (_inspection is not null)
        {
            throw new InvalidOperationException("Inspection is already configured.");
        }

        var inspection = new NativeSceneInspectionState(limits, historyCapacity);
        inspection.SetSource(_current is { } request && IsInspectionSourceCurrent(request) ? request : null);
        _inspection = inspection;
    }

    /// <summary>Borrows one acknowledged active pair synchronously and applies only a complete current batch.</summary>
    /// <param name="click">Actual classified packet from the current registered input of this view.</param>
    /// <param name="faces">Explicit posed-world winding policy.</param>
    /// <param name="missBehavior">Explicit accepted empty-batch selection policy.</param>
    /// <param name="cancellationToken">Additional query and final-publication cancellation.</param>
    /// <returns>Whether the packet was accepted and consumed; stale or foreign authority returns false.</returns>
    internal bool TryInspect(NativeSceneCameraClickEventArgs click, InspectionTriangleFaces faces,
        InspectionMissBehavior missBehavior, CancellationToken cancellationToken)
    {
        var inspection = RequireInspection();
        ArgumentNullException.ThrowIfNull(click);
        // A foreign packet cannot prepare a provider, read a sample or mutate this view's selection.
        if (!IsInspectionPacketCurrent(click))
        {
            return false;
        }

        if (faces is < InspectionTriangleFaces.Both or > InspectionTriangleFaces.Back)
        {
            throw new ArgumentOutOfRangeException(nameof(faces));
        }

        if (missBehavior is < InspectionMissBehavior.RetainSelection or > InspectionMissBehavior.ClearSelection)
        {
            throw new ArgumentOutOfRangeException(nameof(missBehavior));
        }

        cancellationToken.ThrowIfCancellationRequested();
        RefreshInspection();
        var previous = inspection.Snapshot();
        _inspecting = true;
        try
        {
            var request = _current!;
            var prepared = request.Prepared!;
            var playback = request.Playback!;
            var viewport = request.Viewport!;
            var session = viewport.Session!;
            var surface = session.Surface!;
            var width = surface.PixelWidth;
            var height = surface.PixelHeight;
            var panelWidth = viewport.Panel.ActualWidth;
            var panelHeight = viewport.Panel.ActualHeight;
            // Retirement is rejected before Prepared.Samples. No callback, await or message pump follows.
            if (!IsInspectionPacketCurrent(click) || !IsInspectionSourceCurrent(request))
            {
                return false;
            }

            var samples = prepared.Samples;
            if (!samples.HasSample || samples.Revision != click.Snapshot.PresentedRevision)
            {
                return false;
            }

            var revision = samples.Revision;
            var pose = samples.Pose;
            var normals = samples.Normals;
            var poseVersion = pose.Version;
            var normalVersion = normals.Version;
            if (!pose.HasPose || !normals.HasNormals || poseVersion <= 0 || normalVersion <= 0 ||
                normals.PoseVersion != poseVersion || !ReferenceEquals(samples.Document, prepared.Document) ||
                samples.SceneIndex != prepared.SceneIndex || !ReferenceEquals(pose.Document, prepared.Document) ||
                pose.SceneIndex != prepared.SceneIndex || !ReferenceEquals(normals.Document, prepared.Document) ||
                normals.SceneIndex != prepared.SceneIndex ||
                !ReferenceEquals(normals.Instances, pose.Instances))
            {
                return false;
            }

            using var linked = cancellationToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(request.Token, cancellationToken)
                : null;
            var token = linked?.Token ?? request.Token;
            token.ThrowIfCancellationRequested();
            var results = inspection.Query(request, pose, poseVersion, click.Snapshot.PresentedCamera!,
                click.Position, faces, width, height, token);
            token.ThrowIfCancellationRequested();
            if (!IsInspectionPacketCurrent(click) || !IsInspectionSourceCurrent(request) ||
                !ReferenceEquals(request.Prepared, prepared) || !ReferenceEquals(request.Playback, playback) ||
                !ReferenceEquals(request.Viewport, viewport) || !ReferenceEquals(viewport.Session, session) ||
                !ReferenceEquals(session.Surface, surface) || surface.PixelWidth != width ||
                surface.PixelHeight != height ||
                viewport.Panel.ActualWidth != panelWidth || viewport.Panel.ActualHeight != panelHeight)
            {
                return false;
            }

            if (!ReferenceEquals(prepared.Samples, samples) || samples.Revision != revision ||
                !ReferenceEquals(samples.Pose, pose) || !ReferenceEquals(samples.Normals, normals) ||
                pose.Version != poseVersion || normals.Version != normalVersion ||
                normals.PoseVersion != poseVersion)
            {
                return false;
            }

            token.ThrowIfCancellationRequested();
            // BeginQuery deliberately clears old evidence. Final cancellation keeps target/history and this packet retryable.
            if (!inspection.Apply(click, results, missBehavior, token))
            {
                return false;
            }

            _lastAppliedClickOrdinal = click.Ordinal;
            return true;
        }
        finally
        {
            _inspecting = false;
            RefreshInspection();
            if (inspection.DiffersFrom(previous))
            {
                QueueInspectionState();
            }
        }
    }

    /// <summary>Copies a bounded map from the coherent current sample under the existing synchronous inspection owner.</summary>
    /// <param name="coordinates">Explicit world identity, units and plane supplied by the admitted scene adapter.</param>
    /// <param name="cancellationToken">Additional cancellation observed through preparation and final publication.</param>
    /// <returns>An owned map sharing the native provider's exact domain and node occurrences.</returns>
    /// <exception cref="InvalidOperationException">The source, sample or active native surface is unavailable.</exception>
    /// <exception cref="OperationCanceledException">The source, sample or presentation changes before publication.</exception>
    internal ScenePlanMapPresentation CreatePlanMap(MapCoordinateSpace coordinates, CancellationToken cancellationToken)
    {
        var inspection = RequireInspection();
        ArgumentNullException.ThrowIfNull(coordinates);
        cancellationToken.ThrowIfCancellationRequested();
        var request = RequirePrepared();
        if (!IsInspectionSourceCurrent(request) || !CanPlay(request) ||
            request.Viewport?.Session?.Surface is not { } surface || surface.PixelWidth == 0 ||
            surface.PixelHeight == 0)
        {
            throw new InvalidOperationException("Map projection requires a current active native surface.");
        }

        RefreshInspection();
        var previous = inspection.Snapshot();
        _inspecting = true;
        try
        {
            var prepared = request.Prepared!;
            var playback = request.Playback!;
            var viewport = request.Viewport!;
            var session = viewport.Session!;
            var appearance = playback.Appearance;
            var width = surface.PixelWidth;
            var height = surface.PixelHeight;
            using var linked = cancellationToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(request.Token, cancellationToken)
                : null;
            var token = linked?.Token ?? request.Token;
            token.ThrowIfCancellationRequested();
            // No await, callbacks or message pumping may occur while this current sample is borrowed.
            if (!IsInspectionSourceCurrent(request))
            {
                throw new OperationCanceledException("The map source changed before projection.", token);
            }

            var samples = prepared.Samples;
            var revision = samples.Revision;
            var pose = samples.Pose;
            var normals = samples.Normals;
            var poseVersion = pose.Version;
            var normalVersion = normals.Version;
            if (!samples.HasSample || revision <= 0 || !pose.HasPose || !normals.HasNormals ||
                poseVersion <= 0 || normalVersion <= 0 || normals.PoseVersion != poseVersion ||
                !ReferenceEquals(samples.Document, prepared.Document) || samples.SceneIndex != prepared.SceneIndex ||
                !ReferenceEquals(pose.Document, prepared.Document) || pose.SceneIndex != prepared.SceneIndex ||
                !ReferenceEquals(normals.Document, prepared.Document) || normals.SceneIndex != prepared.SceneIndex ||
                !ReferenceEquals(normals.Instances, pose.Instances))
            {
                throw new InvalidOperationException("Map projection requires one complete coherent native pose.");
            }

            var map = inspection.CreatePlanMap(request, pose, coordinates,
                appearance.CreateFrame(width, height), token);
            token.ThrowIfCancellationRequested();
            if (!IsInspectionSourceCurrent(request) || !CanPlay(request) ||
                !ReferenceEquals(request.Prepared, prepared) || !ReferenceEquals(request.Playback, playback) ||
                !ReferenceEquals(request.Viewport, viewport) || !ReferenceEquals(viewport.Session, session) ||
                !ReferenceEquals(session.Surface, surface) || surface.PixelWidth != width ||
                surface.PixelHeight != height ||
                !ReferenceEquals(playback.Appearance, appearance) || !ReferenceEquals(prepared.Samples, samples) ||
                samples.Revision != revision || !ReferenceEquals(samples.Pose, pose) ||
                !ReferenceEquals(samples.Normals, normals) ||
                pose.Version != poseVersion || normals.Version != normalVersion || normals.PoseVersion != poseVersion)
            {
                throw new OperationCanceledException("The map source, pose or camera changed before publication.",
                    token);
            }

            token.ThrowIfCancellationRequested();
            return map;
        }
        finally
        {
            _inspecting = false;
            RefreshInspection();
            if (inspection.DiffersFrom(previous))
            {
                QueueInspectionState();
            }
        }
    }

    /// <summary>Fits a selected placement under the same serialized source, sample and surface guards as inspection.</summary>
    /// <param name="input">The registered camera command owner.</param>
    /// <param name="domain">Its exact adopted source and native owners.</param>
    /// <param name="binding">The captured input generation.</param>
    /// <param name="selected">The current exact selection, independent of expired hit evidence.</param>
    /// <param name="camera">The input owner's unchanged free camera.</param>
    /// <param name="cancellationToken">Additional input lifetime checked with the request token.</param>
    /// <returns>A fully measured candidate, without publishing a camera or changing history/playback.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The source, active surface, coherent sample or visible selection is
    ///     unavailable.
    /// </exception>
    /// <exception cref="OperationCanceledException">A captured owner or selection changes before the candidate is returned.</exception>
    internal CameraNavigationState CreateSelectionFrame(NativeSceneCameraInput input,
        NativeSceneCameraInputDomain domain, long binding, NativeSceneInspectionSnapshot selected,
        CameraNavigationState camera, CancellationToken cancellationToken)
    {
        var inspection = RequireInspection();
        cancellationToken.ThrowIfCancellationRequested();
        var request = domain.Request;
        if (_capturing || !input.IsBindingCurrent(domain, binding) || !CanNavigate(input, domain) ||
            !IsInspectionSourceCurrent(request) || request.Playback!.AuthoredCameraNodeIndex.HasValue ||
            !ReferenceEquals(input.State, camera) || domain.Session.Surface is not { } surface ||
            surface.PixelWidth == 0 || surface.PixelHeight == 0)
        {
            throw new InvalidOperationException(
                "Selection framing requires a current free camera and active native surface.");
        }

        RefreshInspection();
        var previous = inspection.Snapshot();
        if (selected.Domain is not { } selectionDomain || selected.SelectedTarget is null ||
            selected.SelectedNodeIndex is null || !ReferenceEquals(previous.Domain, selectionDomain) ||
            !ReferenceEquals(previous.SelectedTarget, selected.SelectedTarget) ||
            previous.SelectedNodeIndex != selected.SelectedNodeIndex ||
            !ReferenceEquals(selected.SelectedTarget.Domain, selectionDomain) ||
            !ReferenceEquals(selectionDomain.CatalogIdentity, domain.Document) ||
            selectionDomain.SourceGeneration != request.Identity)
        {
            throw new InvalidOperationException("Selection framing requires an exact current source placement.");
        }

        _inspecting = true;
        try
        {
            var prepared = request.Prepared!;
            var playback = request.Playback;
            var viewport = request.Viewport!;
            var session = viewport.Session!;
            var appearance = playback.Appearance;
            var width = surface.PixelWidth;
            var height = surface.PixelHeight;
            using var linked = cancellationToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(request.Token, cancellationToken)
                : null;
            var token = linked?.Token ?? request.Token;
            token.ThrowIfCancellationRequested();
            // No callback, await or message pump occurs while the current complete pair is borrowed.
            var samples = prepared.Samples;
            var revision = samples.Revision;
            var pose = samples.Pose;
            var normals = samples.Normals;
            var poseVersion = pose.Version;
            var normalVersion = normals.Version;
            if (!samples.HasSample || revision <= 0 || !pose.HasPose || !normals.HasNormals ||
                poseVersion <= 0 || normalVersion <= 0 || normals.PoseVersion != poseVersion ||
                !ReferenceEquals(samples.Document, prepared.Document) || samples.SceneIndex != prepared.SceneIndex ||
                !ReferenceEquals(pose.Document, prepared.Document) || pose.SceneIndex != prepared.SceneIndex ||
                !ReferenceEquals(normals.Document, prepared.Document) || normals.SceneIndex != prepared.SceneIndex ||
                !ReferenceEquals(normals.Instances, pose.Instances))
            {
                throw new InvalidOperationException("Selection framing requires one complete coherent native pose.");
            }

            var candidate = inspection.CreateSelectionFrame(request, pose, selected, camera,
                appearance.CreateFrame(width, height), token);
            token.ThrowIfCancellationRequested();
            var current = inspection.Snapshot();
            if (!input.IsBindingCurrent(domain, binding) || !CanNavigate(input, domain) ||
                !IsInspectionSourceCurrent(request) || !ReferenceEquals(input.State, camera) ||
                !ReferenceEquals(request.Prepared, prepared) || !ReferenceEquals(request.Playback, playback) ||
                !ReferenceEquals(request.Viewport, viewport) || !ReferenceEquals(viewport.Session, session) ||
                !ReferenceEquals(session.Surface, surface) || surface.PixelWidth != width ||
                surface.PixelHeight != height || !ReferenceEquals(playback.Appearance, appearance) ||
                !ReferenceEquals(prepared.Samples, samples) || samples.Revision != revision ||
                !ReferenceEquals(samples.Pose, pose) || !ReferenceEquals(samples.Normals, normals) ||
                pose.Version != poseVersion || normals.Version != normalVersion || normals.PoseVersion != poseVersion ||
                !ReferenceEquals(current.Domain, selected.Domain) ||
                !ReferenceEquals(current.SelectedTarget, selected.SelectedTarget) ||
                current.SelectedNodeIndex != selected.SelectedNodeIndex)
            {
                throw new OperationCanceledException("The selection, source, pose or camera changed before framing.",
                    token);
            }

            token.ThrowIfCancellationRequested();
            return candidate;
        }
        finally
        {
            _inspecting = false;
            RefreshInspection();
            if (inspection.DiffersFrom(previous))
            {
                QueueInspectionState();
            }
        }
    }

    /// <summary>Restores a map's exact native selection without reading pose data or replacing the inspection owner.</summary>
    /// <param name="domain">The domain returned by this source's native map preparation.</param>
    /// <param name="target">An exact domain occurrence, or null to retain history while selecting nothing.</param>
    /// <returns>Whether the still-current source accepted the selection; stale or foreign inputs do not mutate it.</returns>
    internal bool TryRestoreInspection(InspectionDomain domain, InspectionTarget? target)
    {
        var inspection = RequireInspection();
        ArgumentNullException.ThrowIfNull(domain);
        // Do not refresh stale state here: rejected foreign or queued-cancellation commands have no mutation authority.
        if (_current is not { } request || !IsInspectionSourceCurrent(request))
        {
            return false;
        }

        var previous = inspection.Snapshot();
        _inspecting = true;
        try
        {
            if (!IsInspectionSourceCurrent(request))
            {
                return false;
            }

            return inspection.TryRestore(request, domain, target);
        }
        finally
        {
            _inspecting = false;
            if (inspection.DiffersFrom(previous))
            {
                QueueInspectionState();
            }
        }
    }

    /// <summary>Restores one prior same-domain target without acquiring a pose or changing the camera.</summary>
    /// <returns>Whether a history entry was restored.</returns>
    internal bool BackInspection()
    {
        var inspection = RequireInspection();
        RefreshInspection();
        var previous = inspection.Snapshot();
        var restored = inspection.Back();
        if (inspection.DiffersFrom(previous))
        {
            QueueInspectionState();
        }

        return restored;
    }

    /// <summary>Clears selection/history while retaining the same live source's prepared mapping.</summary>
    internal void ClearInspection()
    {
        var inspection = RequireInspection();
        RefreshInspection();
        var previous = inspection.Snapshot();
        inspection.Clear();
        if (inspection.DiffersFrom(previous))
        {
            QueueInspectionState();
        }
    }

    /// <summary>Rejects unconfigured, overlapping or off-thread selection commands before mutation.</summary>
    /// <returns>The privately owned configured inspection state.</returns>
    private NativeSceneInspectionState RequireInspection()
    {
        VerifyAlive();
        if (_inspecting)
        {
            throw new InvalidOperationException("Native inspection operations cannot overlap or reenter.");
        }

        return _inspection ??
               throw new InvalidOperationException("Configure inspection before querying or changing selection.");
    }

    /// <summary>Clears source state before retirement and expires context evidence without a getter notification loop.</summary>
    private void RefreshInspection()
    {
        if (_inspection is not { } inspection)
        {
            return;
        }

        var request = _current is { } current && IsInspectionSourceCurrent(current) ? current : null;
        var changed = inspection.SetSource(request);
        if (inspection.EvidenceClick is { } click && !IsInspectionContextCurrent(click))
        {
            changed |= inspection.InvalidateEvidence();
        }

        if (changed)
        {
            QueueInspectionState();
        }
    }

    /// <summary>Unbinds an ended source before callbacks can observe its former mapping.</summary>
    /// <param name="request">New exact current request, or null when clearing or retiring.</param>
    private void SetInspectionSource(NativeSceneRequest? request)
    {
        if (_inspection?.SetSource(request) == true)
        {
            QueueInspectionState();
        }
    }

    /// <summary>Expires only geometric evidence before a camera, sample or input context changes.</summary>
    private void InvalidateInspectionEvidence()
    {
        if (_inspection?.InvalidateEvidence() == true)
        {
            QueueInspectionState();
        }
    }

    /// <summary>Retains an inspection notification failure without letting it bypass registered source/native drainage.</summary>
    private void QueueInspectionState()
    {
        try
        {
            QueueState();
        }
        catch (Exception failure)
        {
            _notificationQueued = false;
            _cleanupFailures.Add(failure);
        }
    }

    /// <summary>Rejects the current source from the start of teardown, before input-release callbacks can reenter.</summary>
    /// <param name="request">Exact source whose inspection state or borrow is being admitted.</param>
    /// <returns>Whether that source has not begun inspection retirement and remains the live current request.</returns>
    private bool IsInspectionSourceCurrent(NativeSceneRequest request)
    {
        return request.Identity != _inspectionRetiringIdentity && IsCurrent(request);
    }

    /// <summary>Rejects foreign, older or consumed clicks before current-frame and pose access.</summary>
    /// <param name="click">Opaque packet whose authority is being tested.</param>
    /// <returns>Whether this is the newest unconsumed packet in a still-valid native context.</returns>
    private bool IsInspectionPacketCurrent(NativeSceneCameraClickEventArgs click)
    {
        return ReferenceEquals(click.ViewAuthority, _clickAuthority) && click.Ordinal == _nextClickOrdinal &&
               click.Ordinal > _lastAppliedClickOrdinal && IsInspectionContextCurrent(click);
    }

    /// <summary>Checks frame evidence independently of click consumption or a later packet's ordinal.</summary>
    /// <param name="click">Previously admitted packet or retained scalar evidence context.</param>
    /// <returns>Whether its exact owner/input/source/camera/pair and native generation are still current.</returns>
    private bool IsInspectionContextCurrent(NativeSceneCameraClickEventArgs click)
    {
        if (!ReferenceEquals(click.ViewAuthority, _clickAuthority) || click.CameraCommand != _cameraCommand ||
            _current is not { } request || !IsInspectionSourceCurrent(request) ||
            _cameraInput is not { } input || !input.IsClickContextCurrent(click.InputAuthority, click.InputBinding) ||
            !CanPlay(request))
        {
            return false;
        }

        var current = Snapshot;
        var observed = click.Snapshot;
        return current.State == NativeSceneViewState.Presented && current.IsSourceCurrent &&
               observed.State == NativeSceneViewState.Presented && observed.IsSourceCurrent &&
               current.RequestIdentity == observed.RequestIdentity &&
               ReferenceEquals(current.Document, observed.Document) &&
               current.SceneIndex == observed.SceneIndex && current.SampleRevision > 0 &&
               current.SampleRevision == current.PresentedRevision &&
               current.SampleRevision == observed.SampleRevision &&
               current.PresentedRevision == observed.PresentedRevision && current.PresentedCamera is not null &&
               ReferenceEquals(current.PresentedCamera, observed.PresentedCamera) &&
               current.PresentationGeneration == observed.PresentationGeneration &&
               request.Viewport!.Session!.Generation == observed.PresentationGeneration;
    }

    /// <summary>Mints a checked click ordinal only after the actual registered input classifies a release.</summary>
    /// <param name="input">Exact registered input owner.</param>
    /// <param name="inputAuthority">Opaque current input context with no resource ownership.</param>
    /// <param name="binding">Original input binding ordinal.</param>
    /// <param name="cameraCommand">Camera command captured by the stationary gesture.</param>
    /// <param name="position">Finite normalized in-panel release coordinates.</param>
    /// <param name="snapshot">Actual acknowledged frame already checked by the input.</param>
    /// <returns>A new view-owned packet, or null when the native context changed before publication.</returns>
    internal NativeSceneCameraClickEventArgs? CreateCameraClick(NativeSceneCameraInput input, object inputAuthority,
        long binding, long cameraCommand, Vector2 position, NativeSceneViewSnapshot snapshot)
    {
        VerifyAccess();
        if (!ReferenceEquals(_cameraInput, input) || cameraCommand != _cameraCommand ||
            !input.IsClickContextCurrent(inputAuthority, binding))
        {
            return null;
        }

        var packet = new NativeSceneCameraClickEventArgs(position, snapshot, _clickAuthority, inputAuthority,
            binding, cameraCommand, checked(_nextClickOrdinal + 1));
        if (!IsInspectionContextCurrent(packet))
        {
            return null;
        }

        _nextClickOrdinal = packet.Ordinal;
        return packet;
    }

    /// <summary>Registers a new exact request before cancellation or input factories can call back into the view.</summary>
    /// <param name="acquire">Creates a fresh owned normalized input inside its invocation.</param>
    /// <param name="preparation">Independent CPU/image preparation limits.</param>
    /// <param name="appearance">Initial explicit camera and lighting settings.</param>
    /// <param name="limits">Independent native payload limits.</param>
    /// <param name="sourceCancellation">Source lifetime, observed after preparation as well as during it.</param>
    /// <returns>True after current source preparation and native-host attachment, not proof of an actual frame.</returns>
    internal Task<bool> ReplaceAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions preparation, NativeSceneAppearance appearance, NativeSceneLimits limits,
        CancellationToken sourceCancellation)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(acquire);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(limits);
        if (_graphics is null)
        {
            throw new InvalidOperationException("Configure the owning window's graphics before opening a scene.");
        }

        var request = new NativeSceneRequest(checked(++_nextIdentity), sourceCancellation);
        var previous = _current;
        var pending = _pendingPreparation;
        var preparationTail = _preparationTail;
        _pendingPreparation = null;
        _requests.Add(request);
        _adoptions.Requested(request, 0);
        _current = request;
        _cameraCommand++;
        SetInspectionSource(request);
        _failure = null;
        _cancellations.Add(request, request.Token.Register(() => QueueSourceCancellation(request)));
        QueueState();
        return TrackAsync(() => ReplaceCoreAsync(request, previous, acquire, preparation, appearance, limits, pending,
            preparationTail));
    }

    /// <summary>Prepares one registered replacement while preserving the currently presented source and camera.</summary>
    /// <param name="acquire">Creates a fresh owned input only after any older pending preparation drains.</param>
    /// <param name="options">Explicit CPU/image budgets; rest framing uses the same bounded sample.</param>
    /// <param name="sourceCancellation">The replacement source lifetime, independent of the current source.</param>
    /// <param name="requestedTimestamp">
    ///     The presenter's Stopwatch timestamp for the host's request, which starts the adoption timing; zero starts it
    ///     here.
    /// </param>
    /// <returns>The still-pending prepared request, or null after cancellation or supersession and complete cleanup.</returns>
    /// <exception cref="NativeSceneCapabilityException">CPU scene admission requires unsupported behavior.</exception>
    /// <remarks>Returned requests remain controller-owned. Commit or abort them; neither operation transfers source ownership.</remarks>
    internal Task<NativeSceneRequest?> PrepareReplacementAsync(
        Func<CancellationToken, Task<NativeSceneInput>> acquire, NativeScenePreparationOptions options,
        CancellationToken sourceCancellation, long requestedTimestamp = 0)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(acquire);
        ArgumentNullException.ThrowIfNull(options);
        if (_graphics is null)
        {
            throw new InvalidOperationException("Configure the owning window's graphics before opening a scene.");
        }

        var request = new NativeSceneRequest(checked(++_nextIdentity), sourceCancellation);
        var previous = _pendingPreparation;
        var predecessor = _preparationTail;
        var completion = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _requests.Add(request);
        _adoptions.Requested(request, requestedTimestamp);
        _pendingPreparation = request;
        _preparationTail = completion.Task;
        _cancellations.Add(request, request.Token.Register(() => QueueSourceCancellation(request)));
        return TrackAsync(() => PrepareReplacementCoreAsync(request, previous, predecessor, acquire, options),
            completion);
    }

    /// <summary>Commits the exact staged sample after framing succeeds, then retires the previous native graph.</summary>
    /// <param name="request">The still-pending request returned by this controller's preparation method.</param>
    /// <param name="appearance">Camera and lighting resolved from the staged rest bounds.</param>
    /// <param name="limits">Independent GPU allocation limits, unchanged by CPU staging.</param>
    /// <returns>True after mounting; false when the prepared request was canceled or superseded.</returns>
    /// <exception cref="ArgumentException">The request is foreign, or its preparation is incomplete.</exception>
    /// <exception cref="InvalidOperationException">The same request has already been committed.</exception>
    internal Task<bool> CommitPreparedAsync(NativeSceneRequest request, NativeSceneAppearance appearance,
        NativeSceneLimits limits)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(limits);
        if (ReferenceEquals(_current, request) || request.Viewport is not null)
        {
            throw new InvalidOperationException("A prepared native request can be committed only once.");
        }

        if (!_requests.Contains(request))
        {
            if (request.IsRetired)
            {
                return Task.FromResult(false);
            }

            throw new ArgumentException("The prepared request belongs to another controller.", nameof(request));
        }

        if (IsPendingPreparation(request) && request.Prepared is null)
        {
            throw new ArgumentException("The request has not completed preparation.", nameof(request));
        }

        return TrackAsync(() => CommitPreparedCoreAsync(request, appearance, limits));
    }

    /// <summary>Drains an uncommitted candidate without clearing a current source or a newer pending request.</summary>
    /// <param name="request">The exact controller-owned candidate, including one superseded or canceled earlier.</param>
    /// <returns>Complete source cleanup; retained cleanup failures remain observable on repeated calls.</returns>
    /// <remarks>May run after controller shutdown begins. A committed request remains under its ordinary native lifetime.</remarks>
    internal Task AbortPreparedAsync(NativeSceneRequest request)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(request);
        if (ReferenceEquals(_current, request) || request.Viewport is not null || request.IsRetired)
        {
            return Task.CompletedTask;
        }

        if (!_requests.Contains(request))
        {
            throw new ArgumentException("The prepared request belongs to another controller.", nameof(request));
        }

        if (ReferenceEquals(_pendingPreparation, request))
        {
            _pendingPreparation = null;
        }

        return TrackAsync(async () =>
        {
            await RetireRequestAsync(request);
            return true;
        });
    }

    /// <summary>Removes the current selection and retires its independently tracked source/native graph.</summary>
    /// <returns>Completion after that source and its native dependents retire.</returns>
    internal Task ClearAsync()
    {
        VerifyAlive();
        var previous = _current;
        var pending = _pendingPreparation;
        var preparationTail = _preparationTail;
        _current = null;
        _pendingPreparation = null;
        _cameraCommand++;
        SetInspectionSource(null);
        _failure = null;
        QueueState();
        return TrackAsync(async () =>
        {
            try
            {
                var retirements = new List<Task>(3);
                if (previous is not null)
                {
                    retirements.Add(RetireRequestAsync(previous));
                }

                if (pending is not null)
                {
                    retirements.Add(RetireRequestAsync(pending));
                }

                retirements.Add(DrainPreparationTailAsync(preparationTail));
                await Task.WhenAll(retirements);
            }
            finally
            {
                // Explicit clear acknowledges a completed chain while failed owners remain retained for shutdown.
                if (ReferenceEquals(_preparationTail, preparationTail) && preparationTail.IsCompleted)
                {
                    _preparationTail = Task.FromResult<Exception?>(null);
                }
            }

            return true;
        });
    }

    /// <summary>Updates camera/lighting on the current scene while invalidating its old presentation proof.</summary>
    /// <param name="appearance">Complete immutable camera and lighting settings.</param>
    /// <exception cref="NotSupportedException">
    ///     The appearance adds or removes a screen background; the scene keeps the presence it was opened with. Nothing
    ///     changes, including the camera input's binding.
    /// </exception>
    internal void SetAppearance(NativeSceneAppearance appearance)
    {
        var request = RequirePrepared();
        ArgumentNullException.ThrowIfNull(appearance);
        if (appearance.ScreenBackground is null != request.Playback!.Appearance.ScreenBackground is null)
        {
            throw new NotSupportedException("A shown scene keeps the screen background presence it was opened with.");
        }

        var command = ++_cameraCommand;
        InvalidateInspectionEvidence();
        _cameraInput?.InvalidateForAppearance();
        if (!IsCurrent(request) || command != _cameraCommand)
        {
            throw new OperationCanceledException("A newer source or camera command superseded this appearance.");
        }

        request.Viewport!.ResetPresentation();
        request.Playback.SetAppearance(appearance);
        QueueState();
    }

    /// <summary>Updates rasterization without rebinding camera input or touching the current sample and clock.</summary>
    /// <param name="wireframe">Whether to display triangle edges.</param>
    /// <remarks>
    ///     The source and selection remain owned. Frame evidence expires until the requested fill
    ///     has actually drawn; an older camera command cannot overwrite the replacement appearance.
    /// </remarks>
    internal void SetWireframe(bool wireframe)
    {
        var request = RequirePrepared();
        var appearance = request.Playback!.Appearance;
        if (appearance.Wireframe == wireframe)
        {
            return;
        }

        var command = ++_cameraCommand;
        InvalidateInspectionEvidence();
        if (!IsCurrent(request) || command != _cameraCommand)
        {
            throw new OperationCanceledException("A newer source or appearance command superseded this fill mode.");
        }

        request.Viewport!.ResetPresentation();
        request.Playback.SetAppearance(appearance.WithWireframe(wireframe), true);
        QueueState();
    }

    /// <summary>Gets the state of every layer set of the current source by identity, or an empty table.</summary>
    /// <remarks>The table is a snapshot; it does not follow later changes.</remarks>
    internal IReadOnlyDictionary<string, bool> LayerSetStates
    {
        get
        {
            VerifyAccess();
            return _current is { IsRetiring: false } request && request.Prepared?.Layers is { } layers
                ? layers.States
                : ReadOnlyDictionary<string, bool>.Empty;
        }
    }

    internal bool HasCollisionOverlay
    {
        get
        {
            VerifyAccess();
            return _current is { IsRetiring: false, Prepared.CollisionOverlay: not null };
        }
    }

    internal bool SetCollisionOverlayVisible(bool visible)
    {
        var request = RequirePrepared();
        var playback = request.Playback!;
        if (request.Prepared!.CollisionOverlay is null || playback.CollisionOverlayVisible == visible)
        {
            return false;
        }

        request.Viewport!.ResetPresentation();
        var changed = playback.SetCollisionOverlayVisible(visible);
        QueueState();
        return changed;
    }

    /// <summary>Shows or hides one layer set of the current source without sampling, restaging or moving the camera.</summary>
    /// <param name="id">The layer set's exact identity.</param>
    /// <param name="shown">True to show the set; showing it hides the other sets of its exclusive group.</param>
    /// <returns>True when any set's state changed; false when the set already had this state.</returns>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ArgumentException">The current source declares no layer set with this identity.</exception>
    /// <exception cref="InvalidOperationException">There is no usable prepared source, or it declares no layer set.</exception>
    /// <remarks>
    ///     The source keeps its sample, images and GPU resources; one frame redraws the new draw order. Frame and
    ///     inspection evidence expire until that frame has drawn, and an older camera command cannot overwrite it.
    /// </remarks>
    internal bool SetLayerSetVisible(string id, bool shown)
    {
        ArgumentNullException.ThrowIfNull(id);
        var request = RequirePrepared();
        var layers = request.Prepared!.Layers ??
                     throw new InvalidOperationException("The current scene declares no layer set.");
        if (!layers.States.TryGetValue(id, out var current))
        {
            throw new ArgumentException("The current scene declares no layer set with this identity.", nameof(id));
        }

        if (current == shown)
        {
            return false;
        }

        var command = ++_cameraCommand;
        InvalidateInspectionEvidence();
        if (!IsCurrent(request) || command != _cameraCommand)
        {
            throw new OperationCanceledException("A newer source or appearance command superseded this layer change.");
        }

        request.Viewport!.ResetPresentation();
        var changed = request.Playback!.SetLayerSetVisible(id, shown);
        RefreshInspection();
        QueueState();
        return changed;
    }

    /// <summary>Samples exact rest state using the current prepared source.</summary>
    /// <param name="cancellationToken">Optional additional synchronous sample cancellation.</param>
    /// <returns>Whether both pose and normals published successfully.</returns>
    internal bool SampleRest(CancellationToken cancellationToken)
    {
        var request = RequirePrepared();
        return FinishSample(request, request.Playback!.SampleRest(cancellationToken));
    }

    /// <summary>Samples an exact clip index at absolute time without implicit looping.</summary>
    /// <param name="clipIndex">Original document clip index.</param>
    /// <param name="seconds">Finite nonnegative absolute time.</param>
    /// <param name="cancellationToken">Optional additional synchronous sample cancellation.</param>
    /// <returns>Whether the complete sample published.</returns>
    internal bool Seek(int clipIndex, float seconds, CancellationToken cancellationToken)
    {
        var request = RequirePrepared();
        return FinishSample(request, request.Playback!.Seek(clipIndex, seconds, cancellationToken));
    }

    /// <summary>Samples a bounded time while preserving the same clip's prior play intent.</summary>
    /// <param name="clipIndex">Original document clip index.</param>
    /// <param name="seconds">Finite time within the inclusive interval.</param>
    /// <param name="durationSeconds">Positive finite explicit interval end.</param>
    /// <param name="loop">Explicit next-frame loop policy.</param>
    /// <param name="cancellationToken">Additional synchronous sample cancellation.</param>
    /// <returns>Whether the paired sample and clock update succeeded.</returns>
    internal bool SeekPlayback(int clipIndex, float seconds, float durationSeconds, bool loop,
        CancellationToken cancellationToken)
    {
        var request = RequirePrepared();
        return FinishSample(request, request.Playback!.SeekPlayback(clipIndex, seconds, durationSeconds,
            loop, cancellationToken));
    }

    /// <summary>Starts an explicitly bounded clip only while this presentation is active and visible.</summary>
    /// <param name="clipIndex">Original document clip index.</param>
    /// <param name="durationSeconds">Explicit positive interval end.</param>
    /// <param name="loop">Whether that interval repeats.</param>
    /// <returns>False when hidden/inactive or starting sample preparation fails.</returns>
    internal bool Play(int clipIndex, float durationSeconds, bool loop)
    {
        VerifyAccess();
        var request = _current;
        if (!CanPlay(request))
        {
            return false;
        }

        return FinishSample(request, request.Playback!.Play(clipIndex, durationSeconds, loop));
    }

    /// <summary>Seeks a simultaneous selection through the current source's existing sample and retirement owner.</summary>
    /// <param name="timeline">The immutable policy for the exact prepared document.</param>
    /// <param name="seconds">Finite nonnegative global time.</param>
    /// <param name="cancellationToken">Additional sample cancellation.</param>
    /// <returns>Whether a complete layer sample and clock position published.</returns>
    internal bool SeekTimeline(SceneAnimationTimeline timeline, double seconds, CancellationToken cancellationToken)
    {
        var request = RequirePrepared();
        return FinishSample(request, request.Playback!.SeekTimeline(timeline, seconds, cancellationToken));
    }

    /// <summary>Starts concurrent clips only while the retained presentation is current, active and visible.</summary>
    /// <param name="timeline">The exact source's immutable concurrent selection.</param>
    /// <returns>False when presentation is inactive or a complete starting sample fails.</returns>
    internal bool PlayTimeline(SceneAnimationTimeline timeline)
    {
        VerifyAccess();
        var request = _current;
        if (!CanPlay(request))
        {
            return false;
        }

        return FinishSample(request, request.Playback!.PlayTimeline(timeline));
    }

    /// <summary>Pauses at the last successfully sampled frame.</summary>
    internal void Pause()
    {
        RequirePrepared().Playback!.Pause();
        QueueState();
    }

    /// <summary>Stops playback and samples the selected clip start, or rest when no clip is selected.</summary>
    /// <returns>Whether the reset sample completed.</returns>
    internal bool Stop()
    {
        var request = RequirePrepared();
        return FinishSample(request, request.Playback!.Stop());
    }

    /// <summary>Publishes containing-pane activity and stops/resets animation on departure.</summary>
    /// <param name="active">Whether the pane is selected; the containing application calls this for retained navigation panes.</param>
    internal void SetPresentationActive(bool active)
    {
        VerifyAlive();
        _active = active;
        if (!active)
        {
            StopOnDeparture();
        }

        _current?.Viewport?.SetPresentationActive(active);
        QueueState();
    }

    /// <summary>Sets the screen background frame counter for the shown scene and every scene this view shows later.</summary>
    /// <param name="frame">The nonnegative counter.</param>
    /// <exception cref="ArgumentOutOfRangeException">The counter is negative.</exception>
    /// <exception cref="ObjectDisposedException">The view is disposed.</exception>
    /// <exception cref="InvalidOperationException">The call is off the view's thread or overlaps a frame capture.</exception>
    /// <remarks>
    ///     A change invalidates one frame of a scene that draws a screen background. It resets no presentation proof,
    ///     inspection evidence, camera command or playback position, and a replaced scene continues the counter.
    /// </remarks>
    internal void SetBackgroundFrame(long frame)
    {
        VerifyAlive();
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        _backgroundFrame = frame;
        if (_current is { } request && IsCurrent(request))
        {
            request.Playback?.SetBackgroundFrame(frame);
        }
    }

    /// <summary>Prepares one pending owner without changing the current source, camera or failure state.</summary>
    /// <param name="request">Already registered pending source owner.</param>
    /// <param name="previous">Superseded pending owner to cancel and drain before acquisition.</param>
    /// <param name="predecessor">Full preceding preparation chain, including owners waiting on earlier factories.</param>
    /// <param name="acquire">Creates one new independently owned scene input.</param>
    /// <param name="options">Explicit preparation budgets including the retained rest sample.</param>
    /// <returns>The same prepared request, or null after canceled or superseded work drains.</returns>
    private async Task<NativeSceneRequest?> PrepareReplacementCoreAsync(NativeSceneRequest request,
        NativeSceneRequest? previous, Task<Exception?> predecessor,
        Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions options)
    {
        try
        {
            var retirement = previous is null ? Task.CompletedTask : RetireRequestAsync(previous);
            await Task.WhenAll(retirement, DrainPreparationTailAsync(predecessor));
            if (!IsPendingPreparation(request))
            {
                await RetireRequestAsync(request);
                return null;
            }

            _adoptions.PreparationStarted(request);
            var adopted = await request.PrepareAsync(acquire, options, true);
            VerifyAccess();
            _adoptions.Prepared(request);
            if (!adopted || !IsPendingPreparation(request))
            {
                await RetireRequestAsync(request);
                return null;
            }

            return request;
        }
        catch (OperationCanceledException) when (request.Token.IsCancellationRequested)
        {
            await RetireRequestAsync(request);
            return null;
        }
        catch (Exception failure)
        {
            try
            {
                await RetireRequestAsync(request);
            }
            catch (Exception cleanup)
            {
                failure = new AggregateException(failure, cleanup);
            }

            ExceptionDispatchInfo.Capture(failure).Throw();
            return null;
        }
    }

    /// <summary>Promotes one fully prepared owner without acquiring or sampling the source again.</summary>
    /// <param name="request">The exact staged candidate after successful framing.</param>
    /// <param name="appearance">Validated initial camera and lighting settings.</param>
    /// <param name="limits">Independent native allocation limits.</param>
    /// <returns>Whether the prepared request became the mounted current source.</returns>
    private async Task<bool> CommitPreparedCoreAsync(NativeSceneRequest request, NativeSceneAppearance appearance,
        NativeSceneLimits limits)
    {
        try
        {
            if (!IsPendingPreparation(request))
            {
                await RetireRequestAsync(request);
                return false;
            }

            _adoptions.CommitStarted(request);
            var previous = _current;
            _pendingPreparation = null;
            _current = request;
            _cameraCommand++;
            SetInspectionSource(request);
            _failure = null;
            QueueState();
            if (previous is not null)
            {
                await RetireRequestAsync(previous);
            }

            if (!IsCurrent(request) || !MountPreparedRequest(request, appearance, limits))
            {
                await RetireRequestAsync(request);
                return false;
            }

            QueueState();
            return true;
        }
        catch (OperationCanceledException) when (request.Token.IsCancellationRequested)
        {
            if (ReferenceEquals(_current, request))
            {
                _current = null;
                _failure = null;
                SetInspectionSource(null);
            }

            await RetireRequestAsync(request);
            QueueState();
            return false;
        }
        catch (Exception failure)
        {
            if (ReferenceEquals(_current, request))
            {
                _failure = failure;
            }

            try
            {
                await RetireRequestAsync(request);
            }
            catch (Exception cleanup)
            {
                failure = new AggregateException(failure, cleanup);
            }

            QueueState();
            ExceptionDispatchInfo.Capture(failure).Throw();
            return false;
        }
    }

    /// <summary>Retires the prior graph before preparing and attaching the still-current replacement.</summary>
    /// <param name="request">Already registered new source owner.</param>
    /// <param name="previous">Previous source owner, if any.</param>
    /// <param name="acquire">Invoked source acquisition factory.</param>
    /// <param name="preparation">Explicit preparation budgets.</param>
    /// <param name="appearance">Initial camera/lighting settings.</param>
    /// <param name="limits">Explicit native allocation limits.</param>
    /// <param name="pending">Any superseded staged preparation, drained before acquisition.</param>
    /// <param name="preparationTail">Full staged chain captured before replacing the source.</param>
    /// <returns>Whether this exact request attached its prepared source.</returns>
    private async Task<bool> ReplaceCoreAsync(NativeSceneRequest request, NativeSceneRequest? previous,
        Func<CancellationToken, Task<NativeSceneInput>> acquire, NativeScenePreparationOptions preparation,
        NativeSceneAppearance appearance, NativeSceneLimits limits, NativeSceneRequest? pending,
        Task<Exception?> preparationTail)
    {
        try
        {
            var retirement = pending is null ? Task.CompletedTask : RetireRequestAsync(pending);
            await Task.WhenAll(retirement, DrainPreparationTailAsync(preparationTail));
            if (previous is not null)
            {
                await RetireRequestAsync(previous);
            }

            if (!IsCurrent(request))
            {
                await RetireRequestAsync(request);
                return false;
            }

            _adoptions.PreparationStarted(request);
            var adopted = await request.PrepareAsync(acquire, preparation);
            VerifyAccess();
            _adoptions.Prepared(request);
            if (!adopted || !IsCurrent(request))
            {
                await RetireRequestAsync(request);
                return false;
            }

            if (!MountPreparedRequest(request, appearance, limits))
            {
                await RetireRequestAsync(request);
                return false;
            }

            QueueState();
            return true;
        }
        catch (OperationCanceledException) when (request.Token.IsCancellationRequested)
        {
            if (ReferenceEquals(_current, request))
            {
                _current = null;
                _failure = null;
                SetInspectionSource(null);
            }

            await RetireRequestAsync(request);
            QueueState();
            return false;
        }
        catch (Exception failure)
        {
            if (ReferenceEquals(_current, request))
            {
                _failure = failure;
            }

            try
            {
                await RetireRequestAsync(request);
            }
            catch (Exception cleanup)
            {
                failure = new AggregateException(failure, cleanup);
            }

            QueueState();
            ExceptionDispatchInfo.Capture(failure).Throw();
            return false;
        }
    }

    /// <summary>Attaches one prepared native graph while rechecking ownership after synchronous UI callbacks.</summary>
    /// <param name="request">Current owner whose prepared sample is reused by the renderer.</param>
    /// <param name="appearance">Initial camera and lighting settings.</param>
    /// <param name="limits">Explicit native allocation limits.</param>
    /// <returns>Whether this owner remains current after native configuration and visual mounting.</returns>
    private bool MountPreparedRequest(NativeSceneRequest request, NativeSceneAppearance appearance,
        NativeSceneLimits limits)
    {
        _adoptions.Mounted(request);
        var viewport = request.CreateViewport(appearance, limits, _frameStatistics);
        StartBackgroundFrame(request.Playback!, appearance);
        AutomationProperties.SetAutomationId(viewport.Panel, "NativeSceneView.Viewport");
        viewport.StateChanged += OnViewportStateChanged;
        viewport.FrameCompleted += OnViewportStateChanged;
        viewport.FrameTimed += OnViewportFrameTimed;
        viewport.PresentationSuspended += OnViewportSuspended;
        viewport.Failed += OnViewportFailed;
        viewport.SetPresentationActive(_active);
        request.ConfigureViewport(_graphics!);
        if (!IsCurrent(request))
        {
            return false;
        }

        _host.Content = viewport;
        return IsCurrent(request);
    }

    /// <summary>Hands a newly created renderer the view's screen background counter before its first frame.</summary>
    /// <param name="playback">The unconfigured renderer of the scene being mounted.</param>
    /// <param name="appearance">The appearance the scene opens with.</param>
    /// <exception cref="ArgumentException">The appearance's source declares an invalid clock.</exception>
    /// <remarks>
    ///     A replaced scene continues the counter a host set; until a host sets one, a scene with a screen background
    ///     draws its source's first frame.
    /// </remarks>
    private void StartBackgroundFrame(ScenePlaybackRenderer playback, NativeSceneAppearance appearance)
    {
        if (appearance.ScreenBackground is not { } source)
        {
            return;
        }

        ScreenBackgroundClock.Validate(source);
        playback.SetBackgroundFrame(_backgroundFrame ?? source.FirstFrame);
    }

    /// <summary>Stops native use before visual detachment, then drains source release without losing failed owners.</summary>
    /// <param name="request">Exact registered owner to retire.</param>
    private async Task RetireRequestAsync(NativeSceneRequest request)
    {
        VerifyAccess();
        var failures = new List<Exception>();
        _adoptions.Forget(request);
        if (ReferenceEquals(_pendingPreparation, request))
        {
            _pendingPreparation = null;
        }

        try
        {
            if (ReferenceEquals(_current, request))
            {
                _inspectionRetiringIdentity = request.Identity;
                SetInspectionSource(null);
            }
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            _cleanupFailures.Add(failure);
        }

        // Input cleanup cannot bypass the already registered native/source retirement operation.
        try
        {
            if (_cameraInput is { } input && input.IsBoundTo(request))
            {
                input.InvalidateForLifecycle(true);
            }
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            _cleanupFailures.Add(failure);
        }

        try
        {
            if (_cancellations.Remove(request, out var registration))
            {
                registration.Dispose();
            }
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            _cleanupFailures.Add(failure);
        }

        var viewport = request.Viewport;
        try
        {
            if (viewport is not null)
            {
                viewport.StateChanged -= OnViewportStateChanged;
                viewport.FrameCompleted -= OnViewportStateChanged;
                viewport.FrameTimed -= OnViewportFrameTimed;
                viewport.PresentationSuspended -= OnViewportSuspended;
                viewport.Failed -= OnViewportFailed;
            }
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            _cleanupFailures.Add(failure);
        }

        ValueTask retirement = default;
        try
        {
            retirement = request.DisposeAsync();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            _cleanupFailures.Add(failure);
        }

        try
        {
            if (viewport is not null && ReferenceEquals(_host.Content, viewport))
            {
                _host.Content = null;
            }
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            _cleanupFailures.Add(failure);
        }

        // A property callback failure must never bypass the already-started asynchronous source drain.
        try
        {
            await retirement;
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            if (!_requestCleanupFailures.TryGetValue(request, out var retained))
            {
                retained = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
                _requestCleanupFailures.Add(request, retained);
            }

            retained.Add(failure);
        }

        VerifyAccess();
        if (request.IsRetired)
        {
            _requests.Remove(request);
            _requestCleanupFailures.Remove(request);
        }

        try
        {
            QueueState();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            _cleanupFailures.Add(failure);
        }

        if (failures.Count != 0)
        {
            throw new AggregateException("Native scene retirement failed.", failures);
        }
    }

    /// <summary>Rejects superseded/canceled requests without comparing document labels or paths.</summary>
    /// <param name="request">Exact request whose continuation is being considered.</param>
    /// <returns>Whether this request still owns the selected source.</returns>
    private bool IsCurrent(NativeSceneRequest request)
    {
        return !_disposed && !request.IsRetiring &&
               !request.Token.IsCancellationRequested && ReferenceEquals(_current, request);
    }

    /// <summary>Checks staged ownership independently of the source still mounted in the view.</summary>
    /// <param name="request">Exact pending request considered for preparation or commit.</param>
    /// <returns>Whether this request is the uncanceled current candidate.</returns>
    private bool IsPendingPreparation(NativeSceneRequest request)
    {
        return !_disposed && !request.IsRetiring && !request.Token.IsCancellationRequested &&
               ReferenceEquals(_pendingPreparation, request);
    }

    /// <summary>Uses one side-effect-free native admission rule for snapshots and actual Play commands.</summary>
    /// <param name="request">The exact current candidate source owner.</param>
    /// <returns>Whether a live ready native session can advance in the active visible presentation.</returns>
    private bool CanPlay([NotNullWhen(true)] NativeSceneRequest? request)
    {
        return request is not null && IsCurrent(request) && _failure is null && request.Prepared is not null &&
               request.Playback?.State == NativeViewportRenderState.Ready && _active && _activity.IsActive &&
               request.Viewport is
               {
                   IsMounted: true, IsPresentationActive: true, Session:
                   {
                       IsInitialized: true,
                       IsRetired: false, IsOperating: false, RetirementPending: false, CleanupPending: false,
                       State: NativeViewportRenderState.Ready
                   }
               };
    }

    /// <summary>Requires a live prepared source for explicit camera and playback operations.</summary>
    /// <returns>The exact current request and native adapter.</returns>
    private NativeSceneRequest RequirePrepared()
    {
        VerifyAlive();
        var request = _current;
        if (_failure is not null || request is null || !IsCurrent(request) || request.Playback is null ||
            request.Viewport is null ||
            request.Playback.State == NativeViewportRenderState.Faulted)
        {
            throw new InvalidOperationException("The native scene view has no usable prepared source.");
        }

        return request;
    }

    /// <summary>Expires the old frame after an external route change without resampling or rebinding input.</summary>
    internal void RequestRedraw()
    {
        InvalidatePresentation(RequirePrepared());
        QueueState();
    }

    private void InvalidatePresentation(NativeSceneRequest request)
    {
        if (ReferenceEquals(_current, request))
        {
            InvalidateInspectionEvidence();
        }

        request.Viewport!.ResetPresentation();
        request.Viewport.Invalidate();
    }

    /// <summary>Invalidates proof only after a successful complete CPU sample and queues current state reporting.</summary>
    /// <param name="request">Exact owner that attempted the sample.</param>
    /// <param name="succeeded">Whether the paired sample or explicit play transition succeeded.</param>
    /// <returns>The supplied success result.</returns>
    private bool FinishSample(NativeSceneRequest request, bool succeeded)
    {
        if (succeeded)
        {
            InvalidatePresentation(request);
        }

        QueueState();
        return succeeded;
    }

    /// <summary>Stops and resets a departing pane once; repeated hidden/unload signals do not resample zero.</summary>
    private void StopOnDeparture()
    {
        InvalidateInspectionEvidence();
        _cameraInput?.InvalidateForLifecycle(false);
        if (_disposed || _current is not { } request || !IsCurrent(request) || request.Playback is not { } playback)
        {
            return;
        }

        if (!playback.IsPlaying && playback.Position == 0 &&
            (playback.Timeline is null || playback.PresentationTimeSeconds == 0))
        {
            return;
        }

        try
        {
            FinishSample(request, playback.Stop());
        }
        catch (Exception failure)
        {
            _failure = failure;
            QueueState();
        }
    }

    /// <summary>Redraws a restored visible pane without reviving its stopped animation intent.</summary>
    private void WakePresentation()
    {
        if (_disposed || !_active || _current is not { } request || !IsCurrent(request))
        {
            return;
        }

        request.Viewport?.Invalidate();
        QueueState();
    }

    /// <summary>Queues current state after the owned native callback has completed.</summary>
    /// <param name="sender">The exact inner viewport.</param>
    /// <param name="args">State or real-frame completion notification.</param>
    private void OnViewportStateChanged(object? sender, EventArgs args)
    {
        if (ReferenceEquals(sender, _current?.Viewport))
        {
            RefreshInspection();
            QueueState();
        }
    }

    /// <summary>Completes the current request's adoption timing at its first presented frame.</summary>
    /// <param name="sender">The exact inner viewport.</param>
    /// <param name="timing">The recorded frame.</param>
    private void OnViewportFrameTimed(object? sender, NativeViewportFrameTiming timing)
    {
        if (_current is { } request && ReferenceEquals(sender, request.Viewport))
        {
            _adoptions.Presented(request, timing.PresentTimestamp);
        }
    }

    /// <summary>Stops animation when the current inner viewport leaves presentation.</summary>
    /// <param name="sender">The exact inner viewport.</param>
    /// <param name="args">Presentation departure notification.</param>
    private void OnViewportSuspended(object? sender, EventArgs args)
    {
        if (ReferenceEquals(sender, _current?.Viewport))
        {
            StopOnDeparture();
        }
    }

    /// <summary>Retains a current native failure without treating it as successful cleanup.</summary>
    /// <param name="sender">The exact failed viewport.</param>
    /// <param name="args">Actual native/lifecycle error.</param>
    private void OnViewportFailed(object? sender, NativeViewportFailureEventArgs args)
    {
        if (!ReferenceEquals(sender, _current?.Viewport))
        {
            return;
        }

        InvalidateInspectionEvidence();
        _cameraInput?.InvalidateForLifecycle(true);
        _failure = args.Exception;
        QueueState();
    }

    /// <summary>Marshals source cancellation and rechecks the exact request after reaching the UI thread.</summary>
    /// <param name="request">The request whose linked source lifetime ended.</param>
    private void QueueSourceCancellation(NativeSceneRequest request)
    {
        if (!_host.DispatcherQueue.TryEnqueue(() =>
            {
                if (_disposed)
                {
                    return;
                }

                if (ReferenceEquals(_pendingPreparation, request))
                {
                    _ = ObserveBackgroundAsync(AbortPreparedAsync(request), request.Identity);
                }
                else if (ReferenceEquals(_current, request))
                {
                    _current = null;
                    _cameraCommand++;
                    SetInspectionSource(null);
                    _failure = null;
                    QueueState();
                    _ = ObserveBackgroundAsync(TrackAsync(async () =>
                    {
                        await RetireRequestAsync(request);
                        return true;
                    }), request.Identity);
                }
            }))
        {
            request.RetainCleanupFailure(new InvalidOperationException(
                "The native scene source ended after its dispatcher stopped; the request remains retained for shutdown."));
        }
    }

    /// <summary>Observes a tracked background cancellation operation so its cleanup failure is never unobserved.</summary>
    /// <param name="operation">Already tracked source-retirement work.</param>
    /// <param name="requestIdentity">The exact selection epoch that initiated this clear.</param>
    private async Task ObserveBackgroundAsync(Task operation, long requestIdentity)
    {
        try
        {
            await operation;
        }
        catch (Exception failure)
        {
            // The failed request remains in _requests for cleanup reporting; it cannot fault a newer source.
            if (!_disposed && _current is null && _nextIdentity == requestIdentity)
            {
                _failure = failure;
            }

            QueueState();
        }
    }

    /// <summary>Registers a public operation before invoking code that may synchronously request shutdown.</summary>
    /// <param name="action">The owned replacement or clear operation.</param>
    /// <param name="preparationCompletion">Optional already published full staged-chain completion.</param>
    /// <returns>The externally visible tracked completion.</returns>
    /// <typeparam name="T">The operation's externally visible result type.</typeparam>
    private Task<T> TrackAsync<T>(Func<Task<T>> action, TaskCompletionSource<Exception?>? preparationCompletion = null)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _operations.Add(completion.Task);
        _ = CompleteOperationAsync(action, completion, preparationCompletion);
        return completion.Task;
    }

    /// <summary>Observes an operation before removing it from shutdown's tracked set.</summary>
    /// <param name="action">Registered asynchronous operation.</param>
    /// <param name="completion">Already published external completion.</param>
    /// <param name="preparationCompletion">Optional staging tail that retains cleanup failures but no candidate result.</param>
    /// <typeparam name="T">The tracked result type.</typeparam>
    private async Task CompleteOperationAsync<T>(Func<Task<T>> action, TaskCompletionSource<T> completion,
        TaskCompletionSource<Exception?>? preparationCompletion)
    {
        try
        {
            var result = await action();
            _operations.Remove(completion.Task);
            preparationCompletion?.TrySetResult(null);
            completion.TrySetResult(result);
        }
        catch (Exception failure)
        {
            _operations.Remove(completion.Task);
            preparationCompletion?.TrySetResult(ContainsCleanupFailure(failure) ? failure : null);
            completion.TrySetException(failure);
        }
    }

    /// <summary>Drains the entire earlier staging chain while preserving cleanup errors independently of admission errors.</summary>
    /// <param name="preparationTail">Already published completion for all earlier staged acquisition and retirement.</param>
    /// <returns>
    ///     Completion after the chain drains; resolved input errors and ordinary admission errors do not poison
    ///     successors.
    /// </returns>
    private async Task DrainPreparationTailAsync(Task<Exception?> preparationTail)
    {
        var failure = await preparationTail;
        if (failure is not null &&
            (!NativeSceneInputRetirement.IsResolvedFailure(failure) || ContainsCleanupFailure(failure)))
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>
    ///     Recognizes retained cleanup evidence within an operation failure without classifying ordinary admission
    ///     errors.
    /// </summary>
    /// <param name="failure">The operation's original failure or aggregate containing retained retirement failures.</param>
    /// <returns>Whether any exception is an owned cleanup failure already retained by the request or controller.</returns>
    private bool ContainsCleanupFailure(Exception failure)
    {
        var resolvedInputs = NativeSceneInputRetirement.IsResolvedFailure(failure);
        var pending = new Stack<Exception>();
        var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        pending.Push(failure);
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current))
            {
                continue;
            }

            if (_cleanupFailures.Contains(current) ||
                _requestCleanupFailures.Values.Any(retained => retained.Contains(current)))
            {
                return true;
            }

            if (current is NativeSceneCleanupException)
            {
                if (!resolvedInputs)
                {
                    return true;
                }

                // Earlier callers retain their error; released inputs no longer poison later staging through context.
                continue;
            }

            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Push(inner);
                }
            }
            else if (current.InnerException is { } inner)
            {
                pending.Push(inner);
            }
        }

        return false;
    }

    /// <summary>Coalesces notifications outside native operations and contains individual subscriber failures.</summary>
    private void QueueState()
    {
        if (_notificationQueued)
        {
            return;
        }

        _notificationQueued = true;
        if (!_host.DispatcherQueue.TryEnqueue(() =>
            {
                SynchronizeInspectionOutline();
                _notificationQueued = false;
                if (StateChanged is not { } handlers)
                {
                    return;
                }

                foreach (EventHandler handler in handlers.GetInvocationList())
                {
                    try
                    {
                        handler(this, EventArgs.Empty);
                    }
                    catch (Exception)
                    {
                        /* Observers cannot change resource-release permission. */
                    }
                }
            }))
        {
            _notificationQueued = false;
        }
    }

    /// <summary>Copies the live source's existing selection to its renderer after native callbacks finish.</summary>
    /// <remarks>
    ///     Source retirement never touches an old renderer. Coalescing keeps this update outside
    ///     sampling and frame recording; selection changes invalidate a frame without restarting playback.
    /// </remarks>
    private void SynchronizeInspectionOutline()
    {
        if (_current is not { } request || !IsInspectionSourceCurrent(request) ||
            request.Playback is not { State: NativeViewportRenderState.Ready } playback)
        {
            return;
        }

        try
        {
            playback.SetSelection(_inspection?.Snapshot().SelectedNodeIndex);
        }
        catch (Exception failure)
        {
            _failure = failure;
        }
    }

    /// <summary>Attempts every owned request and observes earlier operations before final window graphics release.</summary>
    /// <param name="completion">Already published shutdown marker.</param>
    /// <param name="requests">Exact owned requests captured after rejecting new work.</param>
    /// <param name="operations">Earlier tracked source operations to drain.</param>
    /// <param name="initialize">Whether to retire controller bindings before the first complete operation drain.</param>
    private async Task ShutdownAsync(TaskCompletionSource completion, NativeSceneRequest[] requests, Task[] operations,
        bool initialize)
    {
        if (initialize)
        {
            try
            {
                SetInspectionSource(null);
            }
            catch (Exception failure)
            {
                _cleanupFailures.Add(failure);
            }

            if (_cameraInput is { } input)
            {
                _cameraInput = null;
                _retiredCameraInputs.Add(input);
            }

            try
            {
                DrainCameraInputs();
            }
            catch (Exception failure)
            {
                _cleanupFailures.Add(failure);
            }

            try
            {
                _activity.Dispose();
            }
            catch (Exception failure)
            {
                _cleanupFailures.Add(failure);
            }

            try
            {
                QueueState();
            }
            catch (Exception failure)
            {
                _cleanupFailures.Add(failure);
            }
        }

        try
        {
            var retirements = requests.Select(RetireRequestAsync).ToArray();
            var all = Task.WhenAll(retirements.Concat(operations));
            var failures = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
            try
            {
                await all;
            }
            catch (Exception failure)
            {
                AddFailures(failures, all.Exception ?? failure);
            }
            finally
            {
                // WhenAll has settled every admitted worker and request even when its result is faulted.
                _operationsDrained = true;
            }

            // Native detachment may have released a previously failed pointer capture.
            if (initialize)
            {
                try
                {
                    DrainCameraInputs();
                }
                catch (Exception failure)
                {
                    _cleanupFailures.Add(failure);
                }
            }

            foreach (var pending in _retiredCameraInputs)
            {
                AddFailures(failures,
                    pending.Failure ?? new InvalidOperationException("Camera input cleanup remains pending."));
            }

            if (_requests.Count != 0)
            {
                AddFailures(failures,
                    new InvalidOperationException("Native scene requests remain retained after shutdown."));
            }

            foreach (var failure in _cleanupFailures)
            {
                AddFailures(failures, failure);
            }

            if (failures.Count != 0)
            {
                throw new AggregateException("Native scene shutdown includes incomplete cleanup.", failures);
            }

            // The owned work has actually drained and every request released. Earlier callers keep
            // their faulted tasks; the disposed control no longer needs to root their source graphs.
            _preparationTail = Task.FromResult<Exception?>(null);
            _failure = null;
            completion.TrySetResult();
        }
        catch (Exception failure)
        {
            completion.TrySetException(failure);
        }
    }

    /// <summary>Registers one borrowed input owner without acquiring source or graphics resources.</summary>
    /// <param name="input">The owner retained until explicit unregistration and successful cleanup.</param>
    internal void RegisterCameraInput(NativeSceneCameraInput input)
    {
        VerifyAlive();
        if (_cameraInput is not null || _retiredCameraInputs.Count != 0)
        {
            throw new InvalidOperationException("This scene view already owns active or unretired camera input.");
        }

        _cameraInput = input;
        _cameraCommand++;
        InvalidateInspectionEvidence();
    }

    /// <summary>Revokes admission while retaining any exact input owner whose cleanup is unfinished.</summary>
    /// <param name="input">The owner being disposed or retrying disposal.</param>
    internal void UnregisterCameraInput(NativeSceneCameraInput input)
    {
        VerifyAccess();
        if (ReferenceEquals(_cameraInput, input))
        {
            _cameraInput = null;
            _cameraCommand++;
            InvalidateInspectionEvidence();
        }

        UpdateCameraInputRetention(input);
    }

    /// <summary>Updates the strong retention root independently of active camera admission.</summary>
    /// <param name="input">Exact owner of pending native input cleanup.</param>
    internal void UpdateCameraInputRetention(NativeSceneCameraInput input)
    {
        VerifyAccess();
        if (input.HasPendingCleanup)
        {
            _retiredCameraInputs.Add(input);
        }
        else
        {
            _retiredCameraInputs.Remove(input);
        }

        try
        {
            QueueState();
        }
        catch (Exception failure)
        {
            _cleanupFailures.Add(failure);
        }
    }

    /// <summary>Invalidates older in-flight camera commands before an explicit input rebind.</summary>
    /// <param name="input">Currently registered input owner.</param>
    internal void AdvanceCameraInputCommand(NativeSceneCameraInput input)
    {
        VerifyAlive();
        if (!ReferenceEquals(_cameraInput, input))
        {
            throw new InvalidOperationException("The camera input owner is no longer registered.");
        }

        _cameraCommand++;
        InvalidateInspectionEvidence();
        if (_current is { } request && IsCurrent(request) &&
            request.Playback is { AuthoredCameraNodeIndex: not null } playback)
        {
            request.Viewport!.ResetPresentation();
            playback.SetAuthoredCamera(null);
        }
    }

    /// <summary>Captures the exact adopted native domain for one explicit input binding.</summary>
    /// <param name="input">Currently registered borrowed input.</param>
    /// <returns>Immutable borrowed identities, including the actual panel and session.</returns>
    internal NativeSceneCameraInputDomain GetCameraInputDomain(NativeSceneCameraInput input)
    {
        var request = RequirePrepared();
        if (!ReferenceEquals(_cameraInput, input) || request.Prepared is null || request.Viewport?.Session is null)
        {
            throw new InvalidOperationException("The scene has no adopted camera input domain.");
        }

        return new NativeSceneCameraInputDomain(request);
    }

    /// <summary>Creates visual surface queries tied to the exact prepared source.</summary>
    internal ICameraCollisionProvider CreateGeometryCollisionProvider(float eyeHeight, float maximumStepHeight,
        float maximumRayDistance, int maximumTriangles, CancellationToken cancellationToken)
    {
        var request = RequirePrepared();
        return new NativeSceneGeometryCollisionProvider(this, request, eyeHeight, maximumStepHeight,
            maximumRayDistance, maximumTriangles, null, null, cancellationToken);
    }

    /// <summary>Creates an explicitly dimensioned visual walk body tied to the current prepared source.</summary>
    /// <param name="body">Body dimensions and contact offset in document units.</param>
    /// <param name="maximumRayDistance">Bounded ground and ceiling query length.</param>
    /// <param name="maximumTriangles">Complete selected-geometry scan budget.</param>
    /// <param name="cancellationToken">Cancellation during provider preparation.</param>
    /// <returns>A source-bound floor, ceiling and continuous wall provider.</returns>
    internal ICameraCollisionProvider CreateGeometryCollisionProvider(SceneWalkBody body,
        float maximumRayDistance, int maximumTriangles, CancellationToken cancellationToken)
    {
        return CreateGeometryCollisionProvider(body, maximumRayDistance, maximumTriangles, null, cancellationToken);
    }

    /// <summary>Creates an explicitly dimensioned visual walk body over the prepared source's admitted nodes.</summary>
    /// <param name="body">Body dimensions and contact offset in document units.</param>
    /// <param name="maximumRayDistance">Bounded ground and ceiling query length.</param>
    /// <param name="maximumTriangles">Complete selected-geometry scan budget, counted over every node.</param>
    /// <param name="includeNode">Optional node policy over the presented document's node indices; null admits every node.</param>
    /// <param name="cancellationToken">Cancellation during provider preparation.</param>
    /// <returns>A source-bound floor, ceiling and continuous wall provider.</returns>
    internal ICameraCollisionProvider CreateGeometryCollisionProvider(SceneWalkBody body,
        float maximumRayDistance, int maximumTriangles, Func<int, bool>? includeNode,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = RequirePrepared();
        return new NativeSceneGeometryCollisionProvider(this, request, body.EyeHeight, body.MaximumStepHeight,
            maximumRayDistance, maximumTriangles, body, includeNode, cancellationToken);
    }

    /// <summary>Borrows the current complete pose for a synchronous collision query on the owning UI thread.</summary>
    /// <param name="request">Exact source that created the collision provider.</param>
    /// <param name="cancellationToken">The current camera command cancellation.</param>
    /// <returns>Borrowed geometry; the caller must not await, pump messages or retain it outside this query.</returns>
    internal ScenePoseWorkspace GetCollisionPose(NativeSceneRequest request, CancellationToken cancellationToken)
    {
        VerifyAlive();
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsCurrent(request) || request.Prepared is not { } prepared || request.Playback is null ||
            _failure is not null || !prepared.Samples.HasSample)
        {
            throw new OperationCanceledException("The collision source is no longer current.", cancellationToken);
        }

        request.Token.ThrowIfCancellationRequested();
        return prepared.Samples.Pose;
    }

    /// <summary>Checks source and native owner identity without requiring a freshly presented camera.</summary>
    /// <param name="input">Registered input owner.</param>
    /// <param name="domain">Exact binding identities.</param>
    /// <returns>Whether those identities still own the source and backend.</returns>
    internal bool IsCameraInputCurrent(NativeSceneCameraInput input, NativeSceneCameraInputDomain domain)
    {
        VerifyAccess();
        var request = domain.Request;
        return ReferenceEquals(_cameraInput, input) && IsCurrent(request) &&
               ReferenceEquals(request.Prepared?.Document, domain.Document) &&
               request.Prepared?.SceneIndex == domain.SceneIndex &&
               ReferenceEquals(request.Viewport, domain.Viewport) &&
               ReferenceEquals(domain.Viewport.Session, domain.Session) &&
               _failure is null && request.Playback?.State != NativeViewportRenderState.Faulted;
    }

    /// <summary>Applies the same live/ready/visible native admission used for playback, independent of clip selection.</summary>
    /// <param name="input">Registered input owner.</param>
    /// <param name="domain">Exact binding identities.</param>
    /// <returns>Whether a real current surface can accept pointer camera changes.</returns>
    internal bool CanNavigate(NativeSceneCameraInput input, NativeSceneCameraInputDomain domain)
    {
        return IsCameraInputCurrent(input, domain) && CanPlay(domain.Request) && domain.Session.Surface is not null;
    }

    /// <summary>Reads the actual renderer appearance instead of maintaining a second camera cache.</summary>
    /// <param name="input">Registered input owner.</param>
    /// <param name="domain">Exact current binding.</param>
    /// <returns>The current immutable appearance.</returns>
    internal NativeSceneAppearance GetCameraAppearance(NativeSceneCameraInput input,
        NativeSceneCameraInputDomain domain)
    {
        if (!IsCameraInputCurrent(input, domain))
        {
            throw new OperationCanceledException("The camera source changed.");
        }

        return domain.Request.Playback!.Appearance;
    }

    /// <summary>Commits one fully preflighted camera without canceling its own continuing input gesture.</summary>
    /// <param name="input">Exact registered command owner.</param>
    /// <param name="domain">Expected source/native domain.</param>
    /// <param name="binding">Expected input binding generation.</param>
    /// <param name="state">Complete immutable navigation result.</param>
    /// <returns>False when a newer command wins before desired-state publication.</returns>
    internal bool TrySetCamera(NativeSceneCameraInput input, NativeSceneCameraInputDomain domain, long binding,
        CameraNavigationState state)
    {
        if (_capturing || !input.IsBindingCurrent(domain, binding) || !CanNavigate(input, domain) ||
            domain.Request.Playback!.AuthoredCameraNodeIndex.HasValue)
        {
            return false;
        }

        var surface = domain.Session.Surface!;
        var appearance = domain.Request.Playback!.Appearance.WithCamera(state.Pose, state.Lens);
        _ = appearance.CreateFrame(surface.PixelWidth, surface.PixelHeight);
        var command = ++_cameraCommand;
        InvalidateInspectionEvidence();
        domain.Viewport.ResetPresentation();
        domain.Request.Playback.SetAppearance(appearance);
        QueueState();
        return command == _cameraCommand && input.IsBindingCurrent(domain, binding) &&
               IsCameraInputCurrent(input, domain) && ReferenceEquals(domain.Request.Playback.Appearance, appearance);
    }

    /// <summary>Chooses a camera placement from the same current pose after complete source and projection checks.</summary>
    /// <param name="input">Exact registered input owner.</param>
    /// <param name="domain">Expected source/native domain.</param>
    /// <param name="binding">Expected input binding generation.</param>
    /// <param name="nodeIndex">Original selected-scene camera node, or null to restore the retained free camera.</param>
    /// <returns>False when capture, retirement or a newer camera command prevents publication.</returns>
    /// <exception cref="ArgumentException">The placement is invalid for the current scene.</exception>
    /// <exception cref="ArithmeticException">The current authored pose or projection is unrepresentable.</exception>
    internal bool TrySetAuthoredCamera(NativeSceneCameraInput input, NativeSceneCameraInputDomain domain,
        long binding, int? nodeIndex)
    {
        if (_capturing || !input.IsBindingCurrent(domain, binding) || !CanNavigate(input, domain))
        {
            return false;
        }

        var playback = domain.Request.Playback!;
        var surface = domain.Session.Surface!;
        var aspect = SceneViewportFraming.Resolve(surface.PixelWidth, surface.PixelHeight,
            playback.Appearance.PreferredAspectRatio).AspectRatio;
        var camera = nodeIndex.HasValue
            ? SceneAuthoredCamera.ResolveFrame(domain.Request.Prepared!.Samples.Pose, nodeIndex.Value, aspect,
                domain.Request.Token)
            : playback.Appearance.CreateFrame(aspect);
        _ = playback.Appearance.CreateParameters(camera);
        var command = ++_cameraCommand;
        InvalidateInspectionEvidence();
        domain.Viewport.ResetPresentation();
        playback.SetAuthoredCamera(nodeIndex);
        QueueState();
        return command == _cameraCommand && input.IsBindingCurrent(domain, binding) &&
               IsCameraInputCurrent(input, domain) && playback.AuthoredCameraNodeIndex == nodeIndex;
    }

    /// <summary>Retries retained input owners while preserving every failure for a later attempt.</summary>
    private void DrainCameraInputs()
    {
        foreach (var input in _retiredCameraInputs.ToArray())
        {
            try
            {
                input.Dispose();
            }
            catch (Exception failure)
            {
                _cleanupFailures.Add(failure);
            }

            UpdateCameraInputRetention(input);
        }
    }

    /// <summary>Collects aggregate leaves, including empty aggregates, without dropping a reported failure.</summary>
    /// <param name="destination">The shutdown error set, deduplicated by reference.</param>
    /// <param name="failure">One observed callback, operation or earlier cleanup failure.</param>
    private static void AddFailures(HashSet<Exception> destination, Exception failure)
    {
        var pending = new Stack<Exception>();
        var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        pending.Push(failure);
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current))
            {
                continue;
            }

            if (current is AggregateException aggregate && aggregate.InnerExceptions.Count != 0)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Push(inner);
                }
            }
            else
            {
                destination.Add(current);
            }
        }
    }

    /// <summary>Rejects new commands after shutdown begins.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_capturing)
        {
            throw new InvalidOperationException("Native scene commands cannot overlap or reenter frame capture.");
        }
    }

    /// <summary>Requires the actual host's owning WinUI thread.</summary>
    private void VerifyAccess()
    {
        if (!_host.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Native scene view operations require the owning WinUI thread.");
        }
    }
}
