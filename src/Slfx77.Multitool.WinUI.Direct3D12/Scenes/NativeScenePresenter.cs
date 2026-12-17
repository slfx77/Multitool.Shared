using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Workflows;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Composes existing native scene, camera, animation and inspection owners for a persistent preview.</summary>
/// <remarks>
///     Adapters supply normalized scenes and admission policy. This presenter owns no navigation or browser
///     session; it borrows window services and retains exact source leases only through NativeSceneInput.
/// </remarks>
public sealed class NativeScenePresenter : IAsyncDisposable
{
    private readonly NativeSceneAnimationControls _animationControls;
    private readonly NativeSceneCameraControls _cameraControls;
    private readonly List<Exception> _controlRetirementFailures = [];
    private readonly TextBlock _details;
    private readonly NativeSceneDiagnosticControls? _diagnosticControls;
    private readonly RetainedAsyncDisposal _failedAcquisitionCleanup = new();

    [SuppressMessage("Usage", "CA2213", Justification =
        "RetireControlsAsync disposes camera input after scene workers drain. Failed native input cleanup remains retained by the scene controller; control-retirement failures remain explicit blockers rather than permitting more presentation work.")]
    private readonly NativeSceneCameraInput _input;

    private readonly NativeSceneInspectionControls? _inspectionControls;

    [SuppressMessage("Usage", "CA2213", Justification =
        "RetireControlsAsync disposes the map coordinator through its independent control-retirement helper. Cleanup exceptions are retained as permanent retirement blockers; this does not claim arbitrary control cleanup is replayable.")]
    private readonly NativeSceneMapCoordinator? _mapCoordinator;

    private readonly NativeScenePreviewMessagePanel? _message;
    private readonly Action<NativeSceneInspectionSnapshot>? _navigateSource;
    private readonly NativeSceneOverlayStage? _overlay;
    private readonly NativeSceneRenderControls? _renderControls;

    [SuppressMessage("Usage", "CA2213", Justification =
        "RetireControlsAsync first revokes scene-selection admission, then disposes these controls through its independent helper. Cleanup exceptions remain explicit permanent retirement blockers.")]
    private readonly NativeSceneSelectionControls? _sceneControls;

    private readonly HashSet<Task> _sceneTasks = [];
    private readonly Action<string, object>? _trace;
    private readonly NativeSceneView _view;
    private readonly IWindowWorkflowServices _window;
    private CancellationToken _adoptedCancellation;
    private object? _adoptedIdentity;
    private long _adoptedOperation;
    private long _adoptedRequest;
    private BrowserSnapshot? _adoptedSource;
    private ScopedWindowWorkflowServices? _adoptedStatus;
    private bool _controlRetirementStarted;
    private Task? _disposal;
    private bool _disposed;
    private ModelDocument? _expectedDocument;
    private bool _failureReported;
    private Task? _latestSceneAttempt;
    private TaskCompletionSource<float>? _layoutCompletion;
    private bool _legacyFollowsAuthoredCamera;
    private NativeSceneInspectionSnapshot? _legacyInspection;
    private bool _nativeDisposalRecorded;
    private long _operation;

    [SuppressMessage("Usage", "CA2213", Justification =
        "The selection worker disposes an unpromoted source in finally; promotion transfers it to _selectedSceneLifetime. ResetSceneSelection retires both lifetimes and attempts disposal even when cancellation callbacks throw.")]
    private CancellationTokenSource? _pendingScene;

    private NativeScenePresentation? _presentation;
    private float? _sceneEyeHeight;
    private BrowserSnapshot? _sceneSource;
    private CancellationToken _sceneSourceCancellation;
    private ScopedWindowWorkflowServices? _sceneStatus;
    private CancellationTokenSource? _selectedSceneLifetime;

    /// <summary>Binds window-owned graphics to a persistent native preview without opening a device yet.</summary>
    /// <param name="view">The retained native view on its owning UI thread.</param>
    /// <param name="details">The shared-localized inspection text owned by the containing pane.</param>
    /// <param name="animationControls">Retained shared controls whose bindings are retired before the native view.</param>
    /// <param name="cameraControls">Retained shared camera commands bound to this presenter's existing input owner.</param>
    /// <param name="graphics">The borrowed graphics owner retained until this view retires.</param>
    /// <param name="window">The containing window's borrowed localization and diagnostic services.</param>
    /// <param name="trace">Optional borrowed developer trace; ordinary previews perform no trace serialization.</param>
    /// <exception cref="ArgumentNullException">Required controls or window services are null.</exception>
    public NativeScenePresenter(NativeSceneView view, TextBlock details,
        NativeSceneAnimationControls animationControls, NativeSceneCameraControls cameraControls,
        Direct3D12Graphics graphics, IWindowWorkflowServices window, Action<string, object>? trace = null)
        : this(view, details, animationControls, cameraControls, graphics, window, trace, null, null, null, null)
    {
    }

    /// <summary>Binds the retained shared layout, including its actual inspection commands, to the existing window owners.</summary>
    /// <param name="preview">The pane's persistent shared native composition.</param>
    /// <param name="graphics">Borrowed window graphics retained through source retirement.</param>
    /// <param name="window">Borrowed window localization and diagnostics.</param>
    /// <param name="trace">Optional existing developer trace.</param>
    /// <param name="navigateSource">Optional real producer navigation for a freshly validated source-domain selection.</param>
    public NativeScenePresenter(NativeScenePreview preview, Direct3D12Graphics graphics,
        IWindowWorkflowServices window, Action<string, object>? trace = null,
        Action<NativeSceneInspectionSnapshot>? navigateSource = null)
        : this((preview ?? throw new ArgumentNullException(nameof(preview))).View, preview.InspectionText,
            preview.AnimationControls, preview.CameraControls, graphics, window, trace, preview.InspectionControls,
            navigateSource,
            preview.RenderControls, preview)
    {
    }

    /// <summary>Initializes the same source, camera and inspection owners for either retained composition API.</summary>
    /// <param name="view">The existing native viewport.</param>
    /// <param name="details">The retained summary text.</param>
    /// <param name="animationControls">The shared animation transport.</param>
    /// <param name="cameraControls">The shared camera commands.</param>
    /// <param name="graphics">Borrowed graphics ownership.</param>
    /// <param name="window">Borrowed window services.</param>
    /// <param name="trace">Optional existing diagnostic callback.</param>
    /// <param name="inspectionControls">The optional actual shared inspection panel.</param>
    /// <param name="navigateSource">Optional producer navigation; null hides the command.</param>
    /// <param name="renderControls">Optional shared fill controls in the preview's command row.</param>
    /// <param name="preview">Optional shared composition supporting a source-bound geometry map.</param>
    private NativeScenePresenter(NativeSceneView view, TextBlock details,
        NativeSceneAnimationControls animationControls, NativeSceneCameraControls cameraControls,
        Direct3D12Graphics graphics, IWindowWorkflowServices window, Action<string, object>? trace,
        NativeSceneInspectionControls? inspectionControls, Action<NativeSceneInspectionSnapshot>? navigateSource,
        NativeSceneRenderControls? renderControls, NativeScenePreview? preview)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(animationControls);
        ArgumentNullException.ThrowIfNull(cameraControls);
        _window = window;
        _view = view;
        _details = details;
        _inspectionControls = inspectionControls;
        _navigateSource = navigateSource;
        _animationControls = animationControls;
        _cameraControls = cameraControls;
        _renderControls = renderControls;
        _diagnosticControls = preview?.DiagnosticControls;
        _overlay = preview?.Overlay;
        _message = preview?.MessagePanel;
        _trace = trace;
        _view.Configure(graphics);
        _view.ConfigureInspection(new SceneTriangleInspectionLimits(16_384, 65_536, 2_000_000, 16_384), 64);
        // Complete fallible localization before registering an input owner that the containing pane has not received yet.
        if (_inspectionControls is null)
        {
            BindInspection("SceneInspection.Prompt");
        }
        else
        {
            _inspectionControls.SetLocalization(_window.Localization);
        }

        _animationControls.SetLocalization(_window.Localization);
        _cameraControls.SetLocalization(_window.Localization);
        _renderControls?.SetLocalization(_window.Localization);
        _diagnosticControls?.SetLocalization(_window.Localization);
        _overlay?.SetLocalization(_window.Localization);
        _message?.SetLocalization(_window.Localization);
        _renderControls?.SetWindowServices(_window);
        _input = new NativeSceneCameraInput(view, new NativeSceneCameraInputOptions(Vector3.UnitY,
            Math.PI / 12, 11 * Math.PI / 12, 2 * Math.PI, 0.8, 4, true, -Vector3.UnitZ));
        _input.StateChanged += OnCameraChanged;
        _input.ClickRequested += OnClick;
        if (preview is not null)
        {
            _mapCoordinator = new NativeSceneMapCoordinator(preview, _input, window, trace);
            _sceneControls = new NativeSceneSelectionControls(preview.SceneSelector, preview.SceneSelectionMessage,
                window, OnSceneSelectionRequested);
        }

        _view.StateChanged += OnStateChanged;
    }

    /// <summary>
    ///     Publishes one retirement task before callbacks, then drains the view while its borrowed window graphics remain
    ///     alive.
    /// </summary>
    /// <returns>The shared active or successful retirement, or an explicit retry through the retained native view.</returns>
    /// <remarks>
    ///     Controls and actual scene workers retire once. Settled worker failures remain on their original task;
    ///     unrelated control failures remain blockers on every attempt. The native view retries its retained cleanup
    ///     through existing request owners. Rejected acquisition cleanup is retried only on a later explicit call,
    ///     after the view has drained its preparation factories.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null && !_disposal.IsFaulted && !_disposal.IsCanceled)
        {
            return new ValueTask(_disposal);
        }

        var retryAcquisitionCleanup = _controlRetirementStarted;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = DisposeObservedAsync(completion, retryAcquisitionCleanup);
        return new ValueTask(completion.Task);
    }

    /// <summary>Reports one current adopted request's rendering failure on the UI dispatcher.</summary>
    /// <remarks>
    ///     The observer owns and tracks fallback work. The model, snapshot and request identify the failed attempt;
    ///     no source lease transfers through this event, and cancellation or retirement does not raise it.
    /// </remarks>
    public event Action<object, BrowserSnapshot?, long, Exception>? PresentationFailed;

    /// <summary>Runs adapter preparation under the existing request identity, then adopts its exact native source.</summary>
    /// <param name="prepare">Cancellable adapter admission and conversion; null output means an unsupported source.</param>
    /// <param name="snapshot">The exact existing browser snapshot, or null for independently owned prepared arrays.</param>
    /// <param name="cancellationToken">The caller's source and selection cancellation.</param>
    /// <param name="preserveCamera">Retains the current valid pose, pivot, lens and movement mode during recomposition.</param>
    /// <param name="eyeHeight">Optional positive world-space walk eye height; null retains the radius-scaled model policy.</param>
    /// <returns>True after adoption and control binding; actual presentation acknowledgement remains separate.</returns>
    /// <remarks>The caller observes this task and drains its outstanding calls before disposing borrowed window services.</remarks>
    public Task<bool> TryShowAsync(Func<CancellationToken, Task<NativeScenePresentation?>> prepare,
        BrowserSnapshot? snapshot, bool preserveCamera = false, float? eyeHeight = null,
        CancellationToken cancellationToken = default)
    {
        return TryShowAsync(prepare, snapshot, preserveCamera, eyeHeight, null, cancellationToken);
    }

    /// <summary>Adopts an exact scene with an optional camera captured before the previous request was canceled.</summary>
    /// <param name="prepare">Adapter admission and normalization performed under the existing request owner.</param>
    /// <param name="snapshot">The exact borrowed browser snapshot, or null for an independent prepared input.</param>
    /// <param name="preserveCamera">
    ///     True restores the explicit captured state, falling back to current input when none is
    ///     supplied.
    /// </param>
    /// <param name="eyeHeight">Optional positive walk eye height in the replacement scene's world units.</param>
    /// <param name="retainedCamera">Optional earlier camera and mode; ignored when preservation is false.</param>
    /// <param name="cancellationToken">The replacement source and selection lifetime.</param>
    /// <returns>Whether native preparation and binding succeeded.</returns>
    /// <remarks>
    ///     The adapter supplies captured states only for the same world/source. Binding recreates collision
    ///     authority and resets held input and velocity rather than carrying old-source motion into the replacement.
    /// </remarks>
    public Task<bool> TryShowAsync(Func<CancellationToken, Task<NativeScenePresentation?>> prepare,
        BrowserSnapshot? snapshot, bool preserveCamera, float? eyeHeight, NativeSceneCameraState? retainedCamera,
        CancellationToken cancellationToken)
    {
        return TryShowSourceAsync(prepare, snapshot, preserveCamera, eyeHeight, retainedCamera,
            (cancellationToken, null));
    }

    /// <summary>Adopts an exact scene while retaining its admitted workflow status authority for deferred diagnostics.</summary>
    /// <param name="prepare">Adapter admission and normalization under the existing request owner.</param>
    /// <param name="snapshot">The exact borrowed browser snapshot, or null for an independent prepared input.</param>
    /// <param name="preserveCamera">Whether to restore a captured or currently valid camera for the same source.</param>
    /// <param name="eyeHeight">Optional positive walk eye height in the replacement scene's world units.</param>
    /// <param name="retainedCamera">Optional earlier camera and mode; ignored when preservation is false.</param>
    /// <param name="requestServices">Immutable source/request status captured by the adapter before preparation starts.</param>
    /// <param name="cancellationToken">The replacement source and selection lifetime.</param>
    /// <returns>Whether native preparation and binding succeeded.</returns>
    /// <exception cref="ArgumentNullException">Preparation or the captured workflow services are null.</exception>
    /// <remarks>
    ///     Constructor services continue to own localization and pickers. Scene-choice and inspection failures use
    ///     the captured status scope; expired requests still report diagnostics without replacing the active status.
    /// </remarks>
    public Task<bool> TryShowAsync(Func<CancellationToken, Task<NativeScenePresentation?>> prepare,
        BrowserSnapshot? snapshot, bool preserveCamera, float? eyeHeight, NativeSceneCameraState? retainedCamera,
        ScopedWindowWorkflowServices requestServices, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requestServices);
        return TryShowSourceAsync(prepare, snapshot, preserveCamera, eyeHeight, retainedCamera,
            (cancellationToken, requestServices));
    }

    /// <summary>Captures one source admission before adapter callbacks can replace or retire it.</summary>
    /// <param name="prepare">Preparation under the presenter's existing native request authority.</param>
    /// <param name="snapshot">The exact borrowed browser source, if any.</param>
    /// <param name="preserveCamera">Whether to retain a same-source camera.</param>
    /// <param name="eyeHeight">Optional world-space walk height.</param>
    /// <param name="retainedCamera">Optional camera captured before replacement.</param>
    /// <param name="request">The source lifetime and optional immutable status; null status preserves legacy reporting.</param>
    /// <returns>The existing preparation and adoption task.</returns>
    private Task<bool> TryShowSourceAsync(Func<CancellationToken, Task<NativeScenePresentation?>> prepare,
        BrowserSnapshot? snapshot, bool preserveCamera, float? eyeHeight, NativeSceneCameraState? retainedCamera,
        (CancellationToken Token, ScopedWindowWorkflowServices? Status) request)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(prepare);
        ResetSceneSelection();
        _sceneSource = snapshot;
        _sceneSourceCancellation = request.Token;
        _sceneEyeHeight = eyeHeight;
        ScopedWindowWorkflowServices? sourceStatus = null;
        sourceStatus = request.Status?.WithStatusAuthority(() => !_disposed &&
                                                                 ReferenceEquals(_sceneStatus, sourceStatus) &&
                                                                 !request.Token.IsCancellationRequested &&
                                                                 snapshot?.CancellationToken.IsCancellationRequested !=
                                                                 true, CancellationToken.None);
        _sceneStatus = sourceStatus;
        return TryShowCoreAsync(prepare, snapshot, preserveCamera, eyeHeight, retainedCamera, false,
            (request.Token, sourceStatus));
    }

    /// <summary>Adopts either a new source or admitted alternate roots through the same native owner.</summary>
    /// <param name="prepare">Preparation under this presenter's existing operation authority.</param>
    /// <param name="snapshot">The borrowed source snapshot.</param>
    /// <param name="preserveCamera">Whether to preserve a same-world camera.</param>
    /// <param name="eyeHeight">Optional world-space walk height.</param>
    /// <param name="retainedCamera">Optional camera captured before replacement.</param>
    /// <param name="selectingScene">Keeps source-scene choices available if native adoption fails.</param>
    /// <param name="request">The native lifetime and captured source status for this preparation.</param>
    /// <param name="committing">Promotes a selected-scene lifetime only after CPU admission and framing succeed.</param>
    /// <returns>True after the exact scene index and controls are adopted.</returns>
    private async Task<bool> TryShowCoreAsync(Func<CancellationToken, Task<NativeScenePresentation?>> prepare,
        BrowserSnapshot? snapshot, bool preserveCamera, float? eyeHeight, NativeSceneCameraState? retainedCamera,
        bool selectingScene, (CancellationToken Token, ScopedWindowWorkflowServices? Status) request,
        Action? committing = null)
    {
        // The view's adoption timing starts here, so it includes this presenter's own admission work.
        var requested = Stopwatch.GetTimestamp();
        var cancellationToken = request.Token;
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(prepare);
        if (eyeHeight is { } supplied && (!float.IsFinite(supplied) || supplied <= 0 || supplied / 112f <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(eyeHeight));
        }

        // Alternate-scene preparation must leave the adopted scene and controls authoritative until admission succeeds.
        var operation = selectingScene ? _operation : ++_operation;
        _layoutCompletion?.TrySetCanceled(CancellationToken.None);
        var retained = preserveCamera ? retainedCamera ?? CaptureCameraState() : null;
        var admitted = await prepare(cancellationToken);
        RequireCurrent(operation, cancellationToken);
        if (admitted is null)
        {
            return false;
        }

        var sceneDocument = admitted.Document;
        // Counted off the UI thread for the statistics strip; a scene choice counts its own roots.
        SceneDrawStatistics? statistics = null;
        if (_overlay is not null)
        {
            statistics = await Task.Run(() => SceneDrawStatistics.Measure(sceneDocument, admitted.SceneIndex,
                cancellationToken), cancellationToken);
            RequireCurrent(operation, cancellationToken);
        }

        var candidate = await _view.PrepareReplacementAsync(
            token => AcquireAsync(sceneDocument, admitted.SceneIndex, snapshot, admitted.DrawRouteFactory,
                admitted.ColorDomain, admitted.DrawSchedule, admitted.DepthFormat, admitted.ApplicationTextures,
                admitted.DisplayBlends, admitted.LayerVisibility, admitted.SurfaceAnimation, token),
            new NativeScenePreparationOptions(256L * 1024 * 1024, 16 * 1024 * 1024, 256L * 1024 * 1024),
            cancellationToken, requested);
        var committed = false;
        var previousVisibility = _view.Visibility;
        try
        {
            RequireCurrent(operation, cancellationToken);
            if (candidate is null)
            {
                return false;
            }

            var bounds = admitted.Bounds ?? candidate.MeasurePreviewBounds(cancellationToken) ??
                throw new NativeSceneCapabilityException("The selected scene has no finite native framing bounds.");
            // Adoption clears the host's message before the view takes the viewport's place, so the message never
            // moves below a picture that is about to be measured.
            _message?.Clear();
            var aspect = await WaitForAspectAsync(operation, cancellationToken);
            var camera = retained?.Camera ?? admitted.FrameCamera(bounds, aspect);
            RequireCurrent(operation, cancellationToken);
            if (camera is null)
            {
                throw new InvalidOperationException("The scene framing policy returned no camera.");
            }

            // Leave headroom for the directional term so white lit geometry retains visible surface shape.
            // Explicitly unlit materials bypass this preview illumination in the shader.
            var appearance = new NativeSceneAppearance(camera.Pose, camera.Lens, new Vector3(0.04f),
                admitted.InitialLightDirection ?? new Vector3(-0.4f, 0.8f, -0.6f), 0.75f, new Vector3(0.2f),
                _renderControls?.Wireframe == true);

            if (selectingScene)
            {
                operation = ++_operation;
            }

            ResetFailureObservation();
            _diagnosticControls?.ClearBinding();
            _overlay?.ClearStatistics();
            _mapCoordinator?.ClearBinding();
            _inspectionControls?.ClearBinding();
            _cameraControls.ClearBinding();
            _renderControls?.ClearBinding();
            _animationControls.ClearBinding();
            _animationControls.Visibility = Visibility.Collapsed;
            _expectedDocument = admitted.Document;
            committing?.Invoke();
            RequireCurrent(operation, cancellationToken);
            committed = await _view.CommitPreparedAsync(candidate, appearance,
                new NativeSceneLimits(256UL * 1024 * 1024, 512UL * 1024 * 1024, 256UL * 1024 * 1024));
            RequireCurrent(operation, cancellationToken);
            if (!committed)
            {
                _trace?.Invoke("native-preparation-rejected", new { failure = _view.Snapshot.Failure?.ToString() });
                RequireCurrent(operation, cancellationToken);
                if (selectingScene)
                {
                    _input.ClearBinding();
                    _expectedDocument = null;
                    _view.Visibility = Visibility.Collapsed;
                    await _view.ClearAsync();
                }
                else
                {
                    await ClearAsync();
                }

                return false;
            }

            var radius = (float)Math.Max(bounds.Radius, 0.01);
            var height = eyeHeight ?? radius * 0.034f;
            var unitScale = height / 112f;
            var walkSpeed = height * 3.5f;
            var motion = new CameraMotionOptions(Vector3.UnitY, unitScale,
                radius * 0.6f / unitScale, walkSpeed / unitScale,
                Math.Min(radius * 0.002f, walkSpeed) / unitScale, radius * 10f / unitScale,
                Math.Max(radius * 2f, walkSpeed) / unitScale);
            var collision = admitted.ResolveVisualWalls
                ? _view.CreateGeometryCollisionProvider(new SceneWalkBody(motion.EyeHeight, height * 0.35f,
                        24f * unitScale, motion.CeilingHeadroom, 0.05f * unitScale),
                    radius * 4f, 2_000_000, cancellationToken)
                : _view.CreateGeometryCollisionProvider(height, height * 0.35f,
                    radius * 4f, 2_000_000, cancellationToken);
            if (retained is null)
            {
                _input.Bind(camera, motion, collision, cancellationToken);
            }
            else
            {
                _input.BindPreserved(camera, motion, collision, retained.Mode, cancellationToken);
            }

            RequireCurrent(operation, cancellationToken);
            _cameraControls.Bind(_input, cancellationToken);
            RequireCurrent(operation, cancellationToken);
            _renderControls?.Bind(_view, admitted.CreateCaptureCommand, cancellationToken);
            RequireCurrent(operation, cancellationToken);
            var adoptedIdentity = admitted.Identity;
            var adoptedRequest = _view.Snapshot.RequestIdentity;
            _adoptedIdentity = adoptedIdentity;
            _adoptedSource = snapshot;
            _adoptedRequest = adoptedRequest;
            _adoptedOperation = operation;
            _adoptedCancellation = cancellationToken;
            _adoptedStatus = request.Status?.WithStatusAuthority(
                () => IsCurrent(adoptedIdentity, snapshot, adoptedRequest), CancellationToken.None);
            _mapCoordinator?.Bind(admitted.MapCoordinates, cancellationToken);
            BindAnimations(admitted, operation, cancellationToken);
            _inspectionControls?.Bind(_view, _navigateSource, _input, cancellationToken);
            RequireCurrent(operation, cancellationToken);
            _diagnosticControls?.Bind(sceneDocument, cancellationToken);
            RequireCurrent(operation, cancellationToken);
            if (_overlay is { } overlay && statistics is { } drawn)
            {
                overlay.BindStatistics(sceneDocument.Name, drawn);
            }

            _presentation = admitted;
            _sceneControls?.Bind(admitted);
            RequireCurrent(operation, cancellationToken);
            RefreshLegacyInspection();
            try
            {
                RecordState("native-adopted");
            }
            finally
            {
                ObservePresentationFailure();
            }

            return true;
        }
        catch (Exception failure)
        {
            if (!committed && candidate is not null)
            {
                var rejected = candidate;
                candidate = null;
                try
                {
                    await _view.AbortPreparedAsync(rejected);
                }
                catch (Exception retirementFailure)
                {
                    throw new AggregateException("Native scene admission and candidate retirement failed.",
                        failure, retirementFailure);
                }
            }

            throw;
        }
        finally
        {
            if (!committed && !_disposed && operation == _operation)
            {
                _view.Visibility = previousVisibility;
            }

            if (!committed && candidate is not null)
            {
                await _view.AbortPreparedAsync(candidate);
            }
        }
    }

    /// <summary>Starts one bounded scene choice while the source and current presentation remain retained.</summary>
    /// <param name="sceneIndex">The ordinal selected in the native control, independent of its label.</param>
    private void OnSceneSelectionRequested(int sceneIndex)
    {
        if (_disposed || _pendingScene is not null ||
            _presentation is not { PrepareSceneAsync: not null } presentation ||
            (_view.Snapshot.IsSourceCurrent && _view.Snapshot.State != NativeSceneViewState.Faulted &&
             sceneIndex == _view.Snapshot.SceneIndex) || _sceneSourceCancellation.IsCancellationRequested ||
            _sceneSource?.CancellationToken.IsCancellationRequested == true)
        {
            return;
        }

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_sceneSourceCancellation,
            _sceneSource?.CancellationToken ?? CancellationToken.None);
        _pendingScene = cancellation;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _latestSceneAttempt = completion.Task;
        _sceneTasks.Add(completion.Task);
        _ = SelectSceneObservedAsync(presentation, sceneIndex, _operation, _sceneSource, _sceneEyeHeight,
            cancellation, completion, (cancellation.Token, _sceneStatus));
    }

    /// <summary>Admits alternate roots before replacing the old view, rejecting stale or unrelated adapter results.</summary>
    /// <param name="previous">The retained source presentation and scene-admission callback.</param>
    /// <param name="sceneIndex">The requested scene ordinal.</param>
    /// <param name="operation">The presenter authority captured before admission.</param>
    /// <param name="snapshot">The original borrowed source snapshot.</param>
    /// <param name="eyeHeight">The original walk-height policy.</param>
    /// <param name="cancellation">The preparation owner, promoted to the selected scene's lifetime on adoption.</param>
    /// <param name="completion">The tracked completion drained before window services retire.</param>
    /// <param name="request">The token and source status captured before callbacks can replace or dispose the source.</param>
    /// <returns>Observed admission and adoption, including diagnostics and selector restoration.</returns>
    private async Task SelectSceneObservedAsync(NativeScenePresentation previous, int sceneIndex, long operation,
        BrowserSnapshot? snapshot, float? eyeHeight, CancellationTokenSource cancellation,
        TaskCompletionSource completion,
        (CancellationToken Token, ScopedWindowWorkflowServices? Status) request)
    {
        var token = request.Token;
        // Terminal failures remain attributable after pending-scene cleanup and the native operation advances.
        var status = request.Status?.WithStatusAuthority(
            () => !_disposed && ReferenceEquals(_latestSceneAttempt, completion.Task), CancellationToken.None);
        var promoted = false;
        Exception? reportingFailure = null;
        try
        {
            _sceneControls!.SetBusy(true);
            _sceneControls.SetFailure(null);
            var admitted = await previous.PrepareSceneAsync!(sceneIndex, token);
            RequireCurrent(operation, token);
            if (admitted is null || !ReferenceEquals(admitted.Document, previous.Document) ||
                !ReferenceEquals(admitted.Identity, previous.Identity) || admitted.SceneIndex != sceneIndex)
            {
                throw new InvalidOperationException(
                    "Scene selection must retain the source document and requested scene identity.");
            }

            var shown = await TryShowCoreAsync(_ => Task.FromResult<NativeScenePresentation?>(admitted), snapshot,
                false, eyeHeight, null, true, request, () =>
                {
                    var priorLifetime = _selectedSceneLifetime;
                    _selectedSceneLifetime = cancellation;
                    promoted = true;
                    List<Exception> retirementFailures = [];
                    RetireSceneCancellation(priorLifetime, retirementFailures);
                    if (retirementFailures.Count != 0)
                    {
                        throw new AggregateException("Previous scene cancellation failed.", retirementFailures);
                    }
                });
            token.ThrowIfCancellationRequested();
            if (!shown)
            {
                throw new InvalidOperationException(
                    "The selected scene could not be prepared for native presentation.");
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || _disposed ||
                                                 !ReferenceEquals(_pendingScene, cancellation))
        {
        }
        catch (Exception failure)
        {
            try
            {
                var current = !_disposed && ReferenceEquals(_pendingScene, cancellation);
                if (current)
                {
                    _sceneControls!.SetFailure(failure.Message);
                }

                if (status is not null)
                {
                    status.ReportFailure(nameof(NativeScenePresenter), failure);
                }
                else if (current)
                {
                    _window.ReportFailure(nameof(NativeScenePresenter), failure);
                }
            }
            catch (Exception diagnosticFailure)
            {
                reportingFailure = new AggregateException(failure, diagnosticFailure);
            }
        }
        finally
        {
            try
            {
                if (ReferenceEquals(_pendingScene, cancellation))
                {
                    _pendingScene = null;
                    if (!_disposed)
                    {
                        _sceneControls!.SetSelectedIndex(_view.Snapshot.IsSourceCurrent
                            ? _view.Snapshot.SceneIndex ?? -1
                            : -1);
                        _sceneControls.SetBusy(false);
                    }
                }

                if (!promoted)
                {
                    cancellation.Dispose();
                }
            }
            catch (Exception cleanupFailure)
            {
                reportingFailure = reportingFailure is null
                    ? cleanupFailure
                    : new AggregateException(reportingFailure, cleanupFailure);
            }

            if (reportingFailure is not null)
            {
                completion.TrySetException(reportingFailure);
            }
            else
            {
                _sceneTasks.Remove(completion.Task);
                completion.TrySetResult();
            }
        }
    }

    /// <summary>Revokes scene callbacks on source replacement without releasing native inputs ahead of their controller.</summary>
    private void ResetSceneSelection()
    {
        var pending = _pendingScene;
        var selected = _selectedSceneLifetime;
        _pendingScene = null;
        _latestSceneAttempt = null;
        _selectedSceneLifetime = null;
        _presentation = null;
        _sceneStatus = null;
        _sceneSource = null;
        _sceneSourceCancellation = default;
        _sceneEyeHeight = null;
        List<Exception> failures = [];
        try
        {
            _sceneControls?.ClearBinding();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        RetireSceneCancellation(pending, failures);
        if (!ReferenceEquals(pending, selected))
        {
            RetireSceneCancellation(selected, failures);
        }

        if (failures.Count != 0)
        {
            throw new AggregateException("Scene selection retirement failed.", failures);
        }
    }

    /// <summary>Attempts both cancellation and disposal even if an adapter's cancellation observer throws.</summary>
    /// <param name="cancellation">The detached scene lifetime, or null when none was allocated.</param>
    /// <param name="failures">The existing cleanup result collecting each failure for its caller.</param>
    private static void RetireSceneCancellation(CancellationTokenSource? cancellation, List<Exception> failures)
    {
        if (cancellation is null)
        {
            return;
        }

        try
        {
            cancellation.Cancel();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        try
        {
            cancellation.Dispose();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }
    }

    /// <summary>Offers exact source clips through shared controls, selecting the first paused without starting playback.</summary>
    /// <param name="presentation">The exact adopted scene and its optional independent clip policy.</param>
    /// <param name="operation">The current presenter request, rechecked after native sample and binding callbacks.</param>
    /// <param name="cancellationToken">The admitted source and selection lifetime.</param>
    /// <exception cref="InvalidOperationException">The initial clip cannot produce a complete native sample.</exception>
    private void BindAnimations(NativeScenePresentation presentation, long operation,
        CancellationToken cancellationToken)
    {
        if (presentation.AnimationTimeline is { } timeline)
        {
            if (!_view.SeekTimeline(timeline, 0, cancellationToken))
            {
                throw _view.Snapshot.Failure ??
                      new InvalidOperationException("The initial timeline sample is unavailable.");
            }

            RequireCurrent(operation, cancellationToken);
            if (!NativeSceneAnimationPresence.OffersControls(presentation.Document, timeline))
            {
                return;
            }

            _animationControls.BindTimeline(_view, timeline, cancellationToken);
            RequireCurrent(operation, cancellationToken);
            _animationControls.Visibility = Visibility.Visible;
            return;
        }

        var document = presentation.Document;
        if (document.Animations.Count == 0)
        {
            return;
        }

        var clips = document.Animations.Select((clip, index) =>
            new NativeSceneAnimationClip(index, clip.DurationSeconds)).ToArray();
        var first = clips[0];
        var sampled = first.IntervalEndSeconds is > 0
            ? _view.SeekPlayback(first.ClipIndex, 0, first.IntervalEndSeconds.Value, presentation.InitialAnimationLoop,
                cancellationToken)
            : _view.Seek(first.ClipIndex, 0, cancellationToken);
        if (!sampled)
        {
            throw _view.Snapshot.Failure ??
                  new InvalidOperationException("The initial animation sample is unavailable.");
        }

        RequireCurrent(operation, cancellationToken);
        _animationControls.Bind(_view, clips, presentation.AnimationLabels, cancellationToken);
        RequireCurrent(operation, cancellationToken);
        _animationControls.Visibility = Visibility.Visible;
    }

    /// <summary>Acquires source retention only after shared preparation actually invokes this factory.</summary>
    /// <param name="document">The exact admitted normalized document.</param>
    /// <param name="sceneIndex">The admitted scene's root ordinal, also used for capture and inspection.</param>
    /// <param name="snapshot">The borrowed current source, or null for prepared independent arrays.</param>
    /// <param name="drawRouteFactory">Optional resource-free application route factory retained by the exact input.</param>
    /// <param name="colorDomain">Immutable whole-scene color arithmetic admitted by the application.</param>
    /// <param name="drawSchedule">Immutable placement schedule for this exact replacement generation.</param>
    /// <param name="depthFormat">Exact depth representation of this replacement generation.</param>
    /// <param name="applicationTextures">Exact source texture uses for this replacement generation.</param>
    /// <param name="displayBlends">Exact stock display-blend materials for this replacement generation.</param>
    /// <param name="layerVisibility">Initial layer-set states of this replacement generation, or null for defaults.</param>
    /// <param name="surfaceAnimation">Surface sampler retained by the selected source.</param>
    /// <param name="token">Cancellation checked before acquiring the source.</param>
    /// <returns>An owned input whose lease retires after preparation and native dependents finish.</returns>
    private Task<NativeSceneInput> AcquireAsync(ModelDocument document, int sceneIndex, BrowserSnapshot? snapshot,
        Func<INativeSceneDrawRoute>? drawRouteFactory, NativeSceneColorDomain colorDomain,
        NativeSceneDrawSchedule? drawSchedule, NativeSceneDepthFormat depthFormat,
        NativeSceneTextureDeclarations? applicationTextures, NativeSceneDisplayBlends? displayBlends,
        IReadOnlyDictionary<string, bool>? layerVisibility, NativeSceneSurfaceAnimation? surfaceAnimation,
        CancellationToken token)
    {
        return NativeSceneInput.AcquireAsync(document, sceneIndex, snapshot, _failedAcquisitionCleanup, _trace, token,
            drawRouteFactory, colorDomain, drawSchedule, depthFormat, applicationTextures, displayBlends,
            layerVisibility, surfaceAnimation);
    }

    /// <summary>Awaits normal WinUI measurement without forcing native layout during renderer transitions.</summary>
    /// <param name="operation">The exact current presenter attempt.</param>
    /// <param name="token">Current selection/source cancellation; cancellation also removes pending layout handlers.</param>
    /// <returns>The measured positive aspect of this still-current mounted viewport.</returns>
    private async Task<float> WaitForAspectAsync(long operation, CancellationToken token)
    {
        var completion = new TaskCompletionSource<float>(TaskCreationOptions.RunContinuationsAsynchronously);
        _layoutCompletion = completion;
        // Collapsed controls can retain their previous positive ActualWidth/Height. Only an already
        // mounted visible view may reuse those values without observing layout after this reveal.
        var layoutReady = _view.IsLoaded && _view.Visibility == Visibility.Visible;

        // <summary>Checks the captured aspect wait only after the viewport's layout readiness has been established.</summary>
        // <remarks>Delegates stale-attempt, cancellation and positive-size checks to ObserveAspect without forcing layout.</remarks>
        void Observe()
        {
            if (layoutReady)
            {
                ObserveAspect(completion, operation, token);
            }
        }

        RoutedEventHandler loaded = (_, _) => Observe();
        SizeChangedEventHandler resized = (_, _) => Observe();
        EventHandler<object> layoutUpdated = (_, _) =>
        {
            if (!_view.IsLoaded || _view.Visibility != Visibility.Visible)
            {
                return;
            }

            layoutReady = true;
            Observe();
        };
        _view.Loaded += loaded;
        _view.SizeChanged += resized;
        _view.LayoutUpdated += layoutUpdated;
        using var registration = token.Register(() => completion.TrySetCanceled(token));
        try
        {
            RequireCurrent(operation, token);
            _view.Visibility = Visibility.Visible;
            Observe();
            var aspect = await completion.Task;
            token.ThrowIfCancellationRequested();
            RequireCurrent(operation, token);
            return aspect;
        }
        finally
        {
            _view.Loaded -= loaded;
            _view.SizeChanged -= resized;
            _view.LayoutUpdated -= layoutUpdated;
            if (ReferenceEquals(_layoutCompletion, completion))
            {
                _layoutCompletion = null;
            }
        }
    }

    /// <summary>Observes only a current normal layout result; no renderer or layout operation is invoked.</summary>
    /// <param name="completion">The pending measured-aspect result.</param>
    /// <param name="operation">The attempt that registered the layout observers.</param>
    /// <param name="token">The caller's source and selection cancellation.</param>
    private void ObserveAspect(TaskCompletionSource<float> completion, long operation, CancellationToken token)
    {
        if (_disposed || operation != _operation || token.IsCancellationRequested)
        {
            completion.TrySetCanceled(token);
            return;
        }

        if (_view.IsLoaded && _view.ActualWidth > 0 && _view.ActualHeight > 0)
        {
            completion.TrySetResult((float)(_view.ActualWidth / _view.ActualHeight));
        }
    }

    /// <summary>Rejects a stale continuation before it can publish a camera, document, or native adoption.</summary>
    /// <param name="operation">The attempt captured before asynchronous work or callbacks.</param>
    /// <param name="token">Cancellation checked before presentation authority.</param>
    private void RequireCurrent(long operation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_disposed || operation != _operation)
        {
            throw new OperationCanceledException("The native scene presentation was replaced.", token);
        }
    }

    /// <summary>Captures one still-current input camera before the adapter cancels its old selection.</summary>
    /// <returns>The exact immutable camera and mode, or null when input is unbound, canceled or retired.</returns>
    /// <remarks>
    ///     Call on the owning UI thread. A canceled binding is rechecked before publication; capture does not
    ///     acquire a source lease or preserve held keys, velocity or the old collision provider.
    /// </remarks>
    public NativeSceneCameraState? CaptureCameraState()
    {
        if (_disposed)
        {
            return null;
        }

        var binding = _input.BindingIdentity;
        var camera = _input.State;
        if (camera is null)
        {
            return null;
        }

        var mode = _input.Mode;
        return binding == _input.BindingIdentity && ReferenceEquals(camera, _input.State)
            ? new NativeSceneCameraState(camera, mode)
            : null;
    }

    /// <summary>Applies a camera in the current scene's coordinate frame while retaining its movement mode.</summary>
    /// <param name="camera">The requested free camera and lens.</param>
    /// <returns>True if accepted by the current binding; false when navigation is unavailable or refused.</returns>
    /// <remarks>Call on the owning UI thread. Walk mode seats the eye using the scene's current collision provider.</remarks>
    /// <exception cref="ArgumentNullException">The camera is null.</exception>
    public bool TryApplyCamera(CameraNavigationState camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        return !_disposed && _input.TryApplyCamera(camera);
    }

    /// <summary>Frames the current native selection in the current animation pose.</summary>
    /// <returns>True if the framing camera was accepted; false if selection or navigation is unavailable.</returns>
    /// <remarks>Call on the owning UI thread. The current source, selected placement and playback remain bound.</remarks>
    public bool TryFrameSelection() => !_disposed && _input.TryFrameSelection();

    /// <summary>Stops playback on navigation while retaining the native camera and prepared source.</summary>
    /// <param name="active">Whether the existing preview is presented by its owning pane.</param>
    public void SetPresentationActive(bool active)
    {
        if (_disposed)
        {
            return;
        }

        if (!active)
        {
            _renderControls?.CancelCapture();
        }

        if (_mapCoordinator is null)
        {
            _cameraControls.SetPresentationActive(active);
            _view.SetPresentationActive(active);
        }
        else
        {
            _mapCoordinator.SetPresentationActive(active);
        }

        _trace?.Invoke("presentation-active", new { active, cameraBound = _input.IsBound, _view.Snapshot.IsPlaying });
    }

    /// <summary>Invalidates camera/click authority before draining the old prepared source.</summary>
    /// <returns>The native clear operation; a newer attempt suppresses the obsolete clear observation.</returns>
    public async Task ClearAsync()
    {
        if (_disposed)
        {
            return;
        }

        ResetSceneSelection();
        var operation = ++_operation;
        ResetFailureObservation();
        _layoutCompletion?.TrySetCanceled();
        _diagnosticControls?.ClearBinding();
        _overlay?.ClearStatistics();
        _mapCoordinator?.ClearBinding();
        _input.ClearBinding();
        _inspectionControls?.ClearBinding();
        _cameraControls.ClearBinding();
        _renderControls?.ClearBinding();
        _animationControls.ClearBinding();
        _animationControls.Visibility = Visibility.Collapsed;
        _expectedDocument = null;
        _view.Visibility = Visibility.Collapsed;
        _legacyInspection = null;
        _legacyFollowsAuthoredCamera = false;
        if (_inspectionControls is null)
        {
            BindInspection("SceneInspection.Prompt");
        }

        await _view.ClearAsync();
        if (_disposed || operation != _operation)
        {
            return;
        }

        RecordState("native-cleared");
    }

    /// <summary>Records the shared controller's actual camera state without issuing an application camera command.</summary>
    /// <param name="sender">The borrowed input controller.</param>
    /// <param name="args">The completed state notification.</param>
    private void OnCameraChanged(object? sender, EventArgs args)
    {
        _trace?.Invoke("camera-input", new
        {
            bound = _input.IsBound, mode = _input.Mode.ToString(), camera = _input.State,
            failure = _input.Failure?.ToString(), _view.Snapshot.SampleRevision,
            _view.Snapshot.RequestIdentity, _view.Snapshot.AuthoredCameraNodeIndex
        });
    }

    /// <summary>Uses shared stationary-click authority to inspect surviving raster coverage with source-bound identities.</summary>
    /// <param name="sender">The exact shared input owner.</param>
    /// <param name="click">The stationary click and its captured native camera/source authority.</param>
    private void OnClick(object? sender, NativeSceneCameraClickEventArgs click)
    {
        var status = _adoptedStatus is { } adoptedStatus ? adoptedStatus : _window;
        try
        {
            var accepted =
                _view.TryInspect(click, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection);
            var result = _view.Inspection;
            _trace?.Invoke("inspection", new
            {
                accepted, click.Position, click.Snapshot.RequestIdentity,
                click.Snapshot.SampleRevision, click.Snapshot.PresentedRevision,
                camera = click.Snapshot.PresentedCamera,
                sourceGeneration = result.Domain?.SourceGeneration,
                occurrence = result.SelectedTarget?.OccurrenceIndex, result.SelectedNodeIndex,
                kind = result.CurrentResult?.Kind.ToString(), result.CurrentResult?.Distance,
                hitPosition = result.CurrentResult?.Position, result.CurrentResult?.PrimitiveIndex,
                result.CurrentResult?.TriangleIndex, result.HistoryCount,
                visibilityPolicy = "geometric-both-faces; no material-visibility or pixel-parity assertion"
            });
            RefreshLegacyInspection();
        }
        catch (Exception exception)
        {
            try
            {
                _trace?.Invoke("inspection-failure", new { failure = exception.ToString() });
            }
            catch (Exception traceFailure)
            {
                status.ReportFailure(nameof(NativeScenePresenter),
                    new AggregateException("Inspection failure reporting failed.", exception, traceFailure));
                return;
            }

            status.ReportFailure(nameof(NativeScenePresenter), exception);
        }
    }

    /// <summary>Observes dispatcher-published presentation state and signals a current late failure even if tracing fails.</summary>
    /// <param name="sender">The retained shared viewport.</param>
    /// <param name="args">The committed native state notification.</param>
    private void OnStateChanged(object? sender, EventArgs args)
    {
        if (!_disposed && !_view.Snapshot.IsSourceCurrent)
        {
            _diagnosticControls?.ClearBinding();
            _overlay?.ClearStatistics();
        }

        try
        {
            RefreshLegacyInspection();
            RecordState("native-state");
        }
        finally
        {
            ObservePresentationFailure();
        }
    }

    /// <summary>Checks exact adopted model, source, attempt and renderer authority before deferred fallback starts.</summary>
    /// <param name="identity">The exact borrowed adapter identity supplied by the preparation result.</param>
    /// <param name="snapshot">The exact Explore snapshot, or null for this independently prepared file selection.</param>
    /// <param name="requestIdentity">The shared renderer request captured after native adoption.</param>
    /// <returns>Whether this uncanceled attempt still owns the matching native document on the UI thread.</returns>
    public bool IsCurrent(object identity, BrowserSnapshot? snapshot, long requestIdentity)
    {
        if (_disposed || _adoptedOperation != _operation || _adoptedCancellation.IsCancellationRequested ||
            snapshot?.CancellationToken.IsCancellationRequested == true ||
            !ReferenceEquals(identity, _adoptedIdentity) ||
            !ReferenceEquals(snapshot, _adoptedSource) || requestIdentity != _adoptedRequest)
        {
            return false;
        }

        var state = _view.Snapshot;
        return state.IsSourceCurrent && state.RequestIdentity == requestIdentity &&
               ReferenceEquals(state.Document, _expectedDocument);
    }

    /// <summary>Signals at most once for a failed adopted request; normal cancellation and retired scenes have no authority.</summary>
    private void ObservePresentationFailure()
    {
        if (_failureReported || _adoptedIdentity is not { } identity ||
            !IsCurrent(identity, _adoptedSource, _adoptedRequest))
        {
            return;
        }

        var state = _view.Snapshot;
        if (state.State != NativeSceneViewState.Faulted || state.Failure is not { } failure)
        {
            return;
        }

        _failureReported = true;
        PresentationFailed?.Invoke(identity, _adoptedSource, _adoptedRequest, failure);
    }

    /// <summary>Revokes the prior event's borrowed identities before a new attempt or retirement can invoke callbacks.</summary>
    private void ResetFailureObservation()
    {
        _adoptedIdentity = null;
        _adoptedSource = null;
        _adoptedStatus = null;
        _adoptedRequest = 0;
        _adoptedOperation = 0;
        _adoptedCancellation = default;
        _failureReported = false;
    }

    /// <summary>Maintains the legacy text-only API from fresh source-bound state, including Back and evidence invalidation.</summary>
    private void RefreshLegacyInspection()
    {
        if (_disposed || _inspectionControls is not null)
        {
            return;
        }

        var result = _view.Inspection;
        var state = _view.Snapshot;
        var followsAuthoredCamera = state.IsSourceCurrent && state.AuthoredCameraNodeIndex.HasValue;
        if (Equals(result, _legacyInspection) && followsAuthoredCamera == _legacyFollowsAuthoredCamera)
        {
            return;
        }

        _legacyInspection = result;
        _legacyFollowsAuthoredCamera = followsAuthoredCamera;
        if (state.IsSourceCurrent && result.SelectedNodeIndex is { } node && state.Document is { } document &&
            (uint)node < (uint)document.Nodes.Count && ReferenceEquals(result.Domain?.CatalogIdentity, document))
        {
            if (result.CurrentResult is { } evidence && evidence.Target.Equals(result.SelectedTarget))
            {
                BindInspection("SceneInspection.Result", document.Nodes[node].Name, node,
                    evidence.PrimitiveIndex, evidence.TriangleIndex);
            }
            else
            {
                BindInspection("SceneInspection.Selected", document.Nodes[node].Name, node);
            }
        }
        else
        {
            BindInspection(followsAuthoredCamera ? "SceneInspection.AuthoredCameraPrompt" : "SceneInspection.Prompt");
        }
    }

    /// <summary>Binds shared inspection vocabulary through the same window language owner, independent of domain catalogs.</summary>
    /// <param name="key">The shared invariant resource key.</param>
    /// <param name="arguments">Captured source values retained through label-only language updates.</param>
    private void BindInspection(string key, params object?[] arguments)
    {
        _window.Localization.Bind(_details, TextBlock.TextProperty, _ =>
        {
            var language = _window.Localization.Language;
            var strings = SharedStrings.Create(language.Culture, language.IsPseudoLocalized);
            return arguments.Length == 0 ? strings.GetString(key) : strings.Format(key, arguments);
        });
    }

    /// <summary>
    ///     Copies scalar state and exact document-reference equality without serializing geometry or pretending it was
    ///     validated visually.
    /// </summary>
    /// <param name="kind">The invariant existing native trace event identifier.</param>
    private void RecordState(string kind)
    {
        if (_trace is null)
        {
            return;
        }

        var state = _view.Snapshot;
        _trace.Invoke(kind, new
        {
            state = state.State.ToString(), state.RequestIdentity, state.SceneIndex, state.SampleRevision,
            state.PresentedRevision, state.PresentationGeneration, state.PresentedCamera,
            state.IsSourceCurrent, state.IsPlaying, state.Wireframe, state.RetainedCleanupFailures,
            state.ClipIndex, state.Position, state.PresentationTimeSeconds, state.PlaybackIntervalEndSeconds,
            state.PlaybackLoop, state.AuthoredCameraNodeIndex,
            exactNormalizedDocument =
                _expectedDocument is not null && ReferenceEquals(state.Document, _expectedDocument),
            failure = state.Failure?.ToString()
        });
    }

    /// <summary>Observes one view-retirement attempt after the actual control and scene-worker drain.</summary>
    /// <param name="completion">The already published shared retirement task.</param>
    /// <param name="retryAcquisitionCleanup">
    ///     Whether a previous disposal failed and this explicit call may retry rejected
    ///     inputs.
    /// </param>
    private async Task DisposeObservedAsync(TaskCompletionSource completion, bool retryAcquisitionCleanup)
    {
        try
        {
            List<Exception> failures = [];
            if (!_controlRetirementStarted)
            {
                await RetireControlsAsync(failures);
            }

            var viewDrained = false;
            try
            {
                // Obtaining the task distinguishes actual controller shutdown from an invocation failure.
                var shutdown = _view.DisposeAsync();
                try
                {
                    await shutdown;
                }
                finally
                {
                    viewDrained = true;
                }

                if (!_nativeDisposalRecorded)
                {
                    _nativeDisposalRecorded = true;
                    ObserveControlRetirement(() => RecordState("native-disposed"));
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            if (retryAcquisitionCleanup && viewDrained)
            {
                try
                {
                    await _failedAcquisitionCleanup.RetryFailedAsync();
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }

            if (_failedAcquisitionCleanup.HasPending)
            {
                // This is an attempt-local blocker, not a permanent control failure. Initial shutdown
                // never retries a fresh acquisition failure; a later explicit disposal may release it.
                failures.Add(
                    new InvalidOperationException("Rejected native scene inputs still retain source cleanup."));
            }

            failures.AddRange(_controlRetirementFailures);
            if (failures.Count != 0)
            {
                throw new AggregateException("Native scene retirement failed.", failures);
            }

            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }

    /// <summary>Closes control admission once and waits for every captured scene worker before retiring input bindings.</summary>
    /// <param name="failures">First-attempt worker failures, reported after their actual combined drain settles.</param>
    /// <returns>Completion after all control retirement actions and the captured workers have been observed.</returns>
    private async Task RetireControlsAsync(List<Exception> failures)
    {
        _controlRetirementStarted = true;
        _disposed = true;
        ++_operation;
        ObserveControlRetirement(ResetFailureObservation);
        ObserveControlRetirement(() => _layoutCompletion?.TrySetCanceled());
        ObserveControlRetirement(() => _input.ClickRequested -= OnClick);
        ObserveControlRetirement(() => _input.StateChanged -= OnCameraChanged);
        ObserveControlRetirement(() => _view.StateChanged -= OnStateChanged);
        ObserveControlRetirement(ResetSceneSelection);
        ObserveControlRetirement(() => _sceneControls?.Dispose());

        var sceneDrain = Task.WhenAll(_sceneTasks.ToArray());
        try
        {
            await sceneDrain;
        }
        catch (Exception exception)
        {
            failures.Add(sceneDrain.Exception ?? exception);
        }
        finally
        {
            // Admission is closed and WhenAll has settled every captured worker, including failures.
            // Preserve original caller tasks without retaining their exception/source graphs here.
            _sceneTasks.Clear();
        }

        ObserveControlRetirement(() => _diagnosticControls?.Dispose());
        ObserveControlRetirement(() => _overlay?.Retire());
        ObserveControlRetirement(() => _message?.Retire());
        ObserveControlRetirement(() => _mapCoordinator?.Dispose());
        ObserveControlRetirement(() => _inspectionControls?.Dispose());
        ObserveControlRetirement(_cameraControls.Dispose);
        try
        {
            if (_renderControls is not null)
            {
                await _renderControls.DisposeAsync();
            }
        }
        catch (Exception exception)
        {
            _controlRetirementFailures.Add(exception);
        }

        ObserveControlRetirement(_animationControls.Dispose);
        ObserveControlRetirement(_input.Dispose);
    }

    /// <summary>Attempts one independent control action and preserves its failure on every later view-retirement retry.</summary>
    /// <param name="retirement">The lifecycle, binding or diagnostic action invoked exactly once by its owning stage.</param>
    private void ObserveControlRetirement(Action retirement)
    {
        try
        {
            retirement();
        }
        catch (Exception exception)
        {
            _controlRetirementFailures.Add(exception);
        }
    }
}
