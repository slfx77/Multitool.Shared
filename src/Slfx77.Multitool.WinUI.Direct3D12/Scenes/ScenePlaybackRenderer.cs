using System.Diagnostics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Shares absolute animation sampling and camera state around the existing native scene renderer.</summary>
/// <remarks>
///     The viewport session owns this adapter and proves GPU retirement before disposal.
///     Its prepared source stays borrowed until the controller retires the entire session. All methods
///     and property reads are serialized on the creating UI thread; no render thread is introduced.
/// </remarks>
internal sealed class ScenePlaybackRenderer : INativeViewportRenderer, INativeViewportFrameDiagnostics
{
    private readonly ScenePlaybackClock _clock = new(Stopwatch.Frequency);
    private readonly PreparedScene _prepared;
    private readonly SceneRenderer _renderer;
    private readonly CancellationToken _sourceCancellation;
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private CameraFrame _camera;
    private float _cameraAspect = 1;
    private bool _cameraDirty;
    private long _cameraRevision;
    private Direct3D12Device? _device;
    private bool _disposed;
    private bool _operating;
    private SceneAnimationLayer[] _timelineLayers = [];

    /// <summary>Retains one complete initial source and constructs its exclusively owned native renderer.</summary>
    /// <param name="prepared">Borrowed complete rest sample and images, retained through native retirement.</param>
    /// <param name="appearance">Immutable explicit camera and lighting settings.</param>
    /// <param name="limits">Independent aligned GPU allocation limits.</param>
    /// <param name="sourceCancellation">The source request lifetime, including cancellation after preparation.</param>
    internal ScenePlaybackRenderer(PreparedScene prepared, NativeSceneAppearance appearance,
        NativeSceneLimits limits, CancellationToken sourceCancellation)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(limits);
        _prepared = prepared;
        Appearance = appearance;
        _sourceCancellation = sourceCancellation;
        AuthoredCameras = SceneAuthoredCamera.EnumeratePlacements(prepared.Samples.Pose, sourceCancellation);
        _camera = appearance.CreateFrame(1);
        _renderer = new SceneRenderer(prepared.Samples, prepared.Pixels, limits.Budget,
            appearance.CreateParameters(_camera), 4, prepared.DrawRouteFactory,
            prepared.ColorDomain, prepared.DrawSchedule, prepared.DepthFormat, prepared.DisplayBlends,
            prepared.Layers, prepared.CollisionOverlay, prepared.SurfaceAnimation);
        _renderer.StateChanged += OnRendererStateChanged;
    }

    /// <summary>Gets the selected exact clip index, or null for the rest sample.</summary>
    internal int? ClipIndex { get; private set; }

    /// <summary>Gets the exact immutable simultaneous-clip policy, or null in the legacy single-clip/rest mode.</summary>
    internal SceneAnimationTimeline? Timeline { get; private set; }

    /// <summary>Gets the last completely sampled time, independent of a failed proposed frame.</summary>
    internal float Position => _clock.Position;

    /// <summary>Gets the successfully sampled scene time, independent of automatic clip wrapping.</summary>
    internal double PresentationTimeSeconds => _clock.PresentationTimeSeconds;

    /// <summary>Gets explicit play intent.</summary>
    internal bool IsPlaying => _clock.IsPlaying;

    /// <summary>Gets the actual configured clock interval, or null after an unrestricted paused seek.</summary>
    internal float? PlaybackIntervalEndSeconds => _clock.IntervalEndSeconds;

    /// <summary>Gets the actual clock loop policy, or null when no interval is configured.</summary>
    internal bool? PlaybackLoop => _clock.Loop;

    /// <summary>Gets the latest CPU sampling failure; a subsequent successful sample clears it.</summary>
    internal Exception? SamplingFailure { get; private set; }

    /// <summary>Gets a recoverable authored-camera failure; a valid selection or sampled pose clears it.</summary>
    internal Exception? CameraFailure { get; private set; }

    /// <summary>Gets original camera-placement node indices in the exact retained scene.</summary>
    internal IReadOnlyList<int> AuthoredCameras { get; }

    /// <summary>Gets the selected authored placement, or null while using the retained free camera.</summary>
    internal int? AuthoredCameraNodeIndex { get; private set; }

    /// <summary>Gets the exact camera from the last successful native Present.</summary>
    internal CameraFrame? PresentedCamera { get; private set; }

    /// <summary>Gets the retained free camera and current lighting, including while an authored camera is selected.</summary>
    internal NativeSceneAppearance Appearance { get; private set; }

    /// <summary>Gets the complete sample revision acknowledged by the last real Present.</summary>
    internal long PresentedSampleRevision => _renderer.PresentedSampleRevision;

    /// <summary>Gets the viewport generation acknowledged by the last real Present.</summary>
    internal long PresentedGeneration => _renderer.PresentedGeneration;

    /// <summary>Gets the number of completed actual native Present calls.</summary>
    internal long PresentedFrames => _renderer.PresentedFrames;

    /// <summary>Gets the Stopwatch timestamp at which native initialization began, or zero before it.</summary>
    internal long InitializationStartedTimestamp { get; private set; }

    /// <summary>Gets the Stopwatch timestamp at which native initialization succeeded, or zero before it.</summary>
    /// <remarks>The span covers shader compilation, pipeline states, buffers and texture uploads.</remarks>
    internal long InitializationCompletedTimestamp { get; private set; }

    /// <summary>Gets the shader compilations and cache hits and the pipelines created and reused by initialization.</summary>
    internal NativeSceneResourceCounts InitializationCounts { get; private set; }

    /// <summary>Gets the duration of the last native present call on this renderer's device, or NaN before initialization.</summary>
    public double LastPresentMilliseconds => _device?.LastPresentMilliseconds ?? double.NaN;

    /// <summary>Gets the last recording's frame-slot wait on this renderer's device, or NaN before initialization.</summary>
    public double LastFenceWaitMilliseconds => _device?.LastFrameFenceWaitMilliseconds ?? double.NaN;

    /// <summary>Gets the scene draws submitted by the last render.</summary>
    public int LastDrawCount => _renderer.LastDrawCount;

    /// <summary>Whether the acknowledged native scene requires tested-depth ordering while retaining posed hit coordinates.</summary>
    internal bool UsesRasterInspectionDepth
    {
        get
        {
            VerifyIdle();
            _sourceCancellation.ThrowIfCancellationRequested();
            return _renderer.UsesRasterInspectionDepth;
        }
    }

    /// <summary>Gets the existing native renderer's actual readiness.</summary>
    public NativeViewportRenderState State => _renderer.State;

    /// <summary>Gets whether explicit playback still needs composition frames.</summary>
    public bool RequiresContinuousFrames => !_disposed && !_sourceCancellation.IsCancellationRequested &&
                                            _clock.IsPlaying && State == NativeViewportRenderState.Ready;

    /// <summary>Reports state changes to the actual native viewport; subscriber failures are contained.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Initializes the existing native resource implementation under the containing session's lease.</summary>
    /// <param name="graphics">Borrowed exact native graphics lease.</param>
    public void Initialize(INativeViewportGraphicsLease graphics)
    {
        VerifyIdle();
        _sourceCancellation.ThrowIfCancellationRequested();
        var device = (graphics as Direct3D12GraphicsLease)?.Device;
        var counts = NativeSceneResourceCounts.Read(device?.PipelineLibrary);
        _operating = true;
        InitializationStartedTimestamp = Stopwatch.GetTimestamp();
        try
        {
            _renderer.Initialize(graphics);
            InitializationCompletedTimestamp = Stopwatch.GetTimestamp();
            _device = device;
            InitializationCounts = NativeSceneResourceCounts.Read(device?.PipelineLibrary).Since(counts);
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Calculates one absolute animation sample and draws through the actual shared native renderer.</summary>
    /// <param name="surface">Current native surface borrowed through the session.</param>
    /// <param name="frame">Exact session generation and absolute Stopwatch timestamp.</param>
    /// <returns>True only after the native renderer actually presents.</returns>
    /// <remarks>
    ///     CPU sampling failure stops playback and leaves the preceding complete pair drawable.
    ///     An invalid authored camera pauses and suppresses drawing until a valid pose or camera is selected.
    ///     Native failures still propagate to the viewport's terminal failure/retirement path.
    /// </remarks>
    public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
    {
        VerifyIdle();
        if (_sourceCancellation.IsCancellationRequested)
        {
            _clock.Pause();
            return false;
        }

        _operating = true;
        try
        {
            if (_clock.IsPlaying && Timeline is { } timeline)
            {
                try
                {
                    var proposed = _clock.ProposeTimeline(frame.Timestamp);
                    if (TrySample(null, 0, proposed, timeline, _timelineLayers))
                    {
                        _clock.CommitTimeline(proposed);
                    }
                }
                catch (Exception failure)
                {
                    SamplingFailure = failure;
                    _clock.Pause();
                }
            }
            else if (_clock.IsPlaying && ClipIndex is { } clip)
            {
                try
                {
                    var proposed = _clock.Propose(frame.Timestamp);
                    if (TrySample(clip, proposed.Seconds, proposed.PresentationSeconds))
                    {
                        _clock.Commit(proposed.Seconds, proposed.Ended, proposed.PresentationSeconds);
                    }
                }
                catch (Exception failure)
                {
                    SamplingFailure = failure;
                    _clock.Pause();
                }
            }

            if (_sourceCancellation.IsCancellationRequested)
            {
                return false;
            }

            var aspect = SceneViewportFraming.Resolve(surface.PixelWidth, surface.PixelHeight,
                Appearance.PreferredAspectRatio).AspectRatio;
            if (_cameraDirty || aspect != _cameraAspect ||
                (AuthoredCameraNodeIndex.HasValue && _cameraRevision != _prepared.Samples.Revision))
            {
                CameraFrame camera;
                SceneRenderParameters parameters;
                _cameraAspect = aspect;
                _cameraRevision = _prepared.Samples.Revision;
                _cameraDirty = false;
                if (AuthoredCameraNodeIndex is { } cameraNode)
                {
                    try
                    {
                        camera = SceneAuthoredCamera.ResolveFrame(_prepared.Samples.Pose, cameraNode, aspect,
                            _sourceCancellation);
                        parameters = Appearance.CreateParameters(camera);
                    }
                    catch (Exception failure)
                    {
                        CameraFailure = failure;
                        _clock.Pause();
                        NotifyState();
                        return false;
                    }
                }
                else
                {
                    camera = Appearance.CreateFrame(aspect);
                    parameters = Appearance.CreateParameters(camera);
                }

                CameraFailure = null;
                _renderer.SetParameters(parameters);
                _camera = camera;
            }

            // A failed pose must never be presented with the preceding pose's authored camera.
            if (CameraFailure is not null)
            {
                return false;
            }

            var presented = _renderer.Render(surface, frame);
            if (presented)
            {
                PresentedCamera = _camera;
            }

            return presented;
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Stops playback and releases only already-retired GPU children; the source remains controller-owned.</summary>
    /// <remarks>Failed native release retains the renderer and may be retried after the session's retirement proof.</remarks>
    public void Dispose()
    {
        if (Environment.CurrentManagedThreadId != _thread || _operating)
        {
            throw new InvalidOperationException("Scene playback retirement requires its idle owning UI thread.");
        }

        _disposed = true;
        _clock.Pause();
        _renderer.StateChanged -= OnRendererStateChanged;
        _renderer.Dispose();
    }

    /// <summary>Changes the existing camera and lighting without replacing the source or native owners.</summary>
    /// <param name="appearance">Complete immutable settings for the next actual surface aspect.</param>
    /// <param name="preserveAuthoredCamera">True only for camera-independent appearance changes such as wireframe.</param>
    internal void SetAppearance(NativeSceneAppearance appearance, bool preserveAuthoredCamera = false)
    {
        VerifyIdle();
        ArgumentNullException.ThrowIfNull(appearance);
        Appearance = appearance;
        if (!preserveAuthoredCamera)
        {
            AuthoredCameraNodeIndex = null;
        }

        CameraFailure = null;
        _cameraDirty = true;
        NotifyState();
    }

    /// <summary>Selects a source placement without modifying the free camera or advancing the scene clock.</summary>
    /// <param name="nodeIndex">Original selected-scene camera node, or null to restore the free camera.</param>
    /// <exception cref="ArgumentException">The node is not a camera placement in this retained scene.</exception>
    /// <exception cref="OperationCanceledException">The retained source is no longer current.</exception>
    internal void SetAuthoredCamera(int? nodeIndex)
    {
        VerifyIdle();
        _sourceCancellation.ThrowIfCancellationRequested();
        if (nodeIndex.HasValue && !AuthoredCameras.Contains(nodeIndex.Value))
        {
            throw new ArgumentException("The selected node is not an authored camera in this scene.",
                nameof(nodeIndex));
        }

        AuthoredCameraNodeIndex = nodeIndex;
        CameraFailure = null;
        _cameraDirty = true;
        NotifyState();
    }

    /// <summary>Whether the retained source's collision lines are displayed.</summary>
    internal bool CollisionOverlayVisible => _renderer.CollisionOverlayVisible;

    /// <summary>Redraws the overlay for the current source while retaining playback and camera.</summary>
    internal bool SetCollisionOverlayVisible(bool visible)
    {
        VerifyIdle();
        return !_sourceCancellation.IsCancellationRequested && _renderer.SetCollisionOverlayVisible(visible);
    }

    /// <summary>Forwards the existing inspection selection without changing pose, camera or playback position.</summary>
    /// <param name="nodeIndex">Original node in the exact retained source, or null to clear its outline.</param>
    internal void SetSelection(int? nodeIndex)
    {
        VerifyIdle();
        if (!_sourceCancellation.IsCancellationRequested)
        {
            _renderer.SetSelection(nodeIndex);
        }
    }

    /// <summary>Shows or hides one layer set of the prepared input and asks for one redraw when anything changed.</summary>
    /// <param name="id">The layer set's exact identity.</param>
    /// <param name="shown">True to show the set; showing it hides the other sets of its exclusive group.</param>
    /// <returns>True when any set's state changed.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The scene declares no layer set, or the call is off the owning thread or reentrant.
    /// </exception>
    /// <exception cref="ArgumentException">The document declares no layer set with this identity.</exception>
    /// <remarks>
    ///     The state belongs to the prepared input and is shared with inspection, collision and capture. No pose is
    ///     sampled and the playback position is unchanged. A renderer that is faulted, retiring or serving a canceled
    ///     source records the change and draws no further frame.
    /// </remarks>
    internal bool SetLayerSetVisible(string id, bool shown)
    {
        VerifyIdle();
        var layers = _prepared.Layers ?? throw new InvalidOperationException("The scene declares no layer set.");
        if (!layers.SetShown(id, shown))
        {
            return false;
        }

        if (!_sourceCancellation.IsCancellationRequested &&
            _renderer.State is NativeViewportRenderState.Preparing or NativeViewportRenderState.Ready)
        {
            _renderer.InvalidateVisibility();
        }

        return true;
    }

    /// <summary>Forwards the screen background frame counter without changing pose, camera or playback position.</summary>
    /// <param name="frame">The nonnegative counter.</param>
    /// <remarks>
    ///     A renderer that is faulted, retiring or serving a canceled source keeps its counter: it draws no further frame,
    ///     and its owner hands the counter to the next renderer it creates.
    /// </remarks>
    internal void SetBackgroundFrame(long frame)
    {
        VerifyIdle();
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        if (_sourceCancellation.IsCancellationRequested ||
            _renderer.State is not (NativeViewportRenderState.Preparing or NativeViewportRenderState.Ready))
        {
            return;
        }

        _renderer.SetBackgroundFrame(frame);
    }

    /// <summary>Reads raster coverage from the retained current frame without advancing animation or presenting another frame.</summary>
    /// <param name="candidates">Original node and contiguous primitive ranges from the current source mapping.</param>
    /// <param name="location">Exact current physical viewport and device pixel.</param>
    /// <param name="faces">Additional posed-world face restriction.</param>
    /// <param name="cancellationToken">Combined caller/source cancellation from the containing controller.</param>
    /// <returns>Privately owned integer/depth observations in candidate order.</returns>
    internal SceneInspectionPixel[] Inspect(IReadOnlyList<SceneInspectionCandidate> candidates,
        SceneInspectionLocation location, InspectionTriangleFaces faces, CancellationToken cancellationToken)
    {
        VerifyIdle();
        _sourceCancellation.ThrowIfCancellationRequested();
        _operating = true;
        try
        {
            return _renderer.Inspect(candidates, location, faces, cancellationToken);
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Borrows the current renderer's authored ordering after synchronous raster inspection.</summary>
    /// <returns>The existing original-instance comparer, or null for ordinary ordering.</returns>
    /// <remarks>The containing controller keeps sampling, rendering and source retirement serialized until resolution ends.</remarks>
    internal IComparer<int>? GetInspectionDrawOrder()
    {
        VerifyIdle();
        _sourceCancellation.ThrowIfCancellationRequested();
        return _renderer.GetInspectionDrawOrder();
    }

    /// <summary>Samples rest and stops playback while preserving the old complete pair on failure.</summary>
    /// <param name="cancellationToken">Additional cancellation for this synchronous UI-thread sample.</param>
    /// <returns>True only after both position and normal preparation publish successfully.</returns>
    internal bool SampleRest(CancellationToken cancellationToken)
    {
        VerifyIdle();
        _clock.Pause();
        var succeeded = TrySample(null, 0, 0, cancellationToken: cancellationToken);
        if (succeeded)
        {
            ClipIndex = null;
            ClearTimeline();
            _clock.Seek(0);
        }

        NotifyState();
        return succeeded;
    }

    /// <summary>Samples an exact clip at absolute time and stops the previous play intent.</summary>
    /// <param name="clipIndex">Original document clip index; duplicate names remain independent.</param>
    /// <param name="seconds">Finite nonnegative absolute sampler time, without implicit looping.</param>
    /// <param name="cancellationToken">Additional cancellation for this synchronous sample.</param>
    /// <returns>True only after the complete sample and its displayed position publish together.</returns>
    internal bool Seek(int clipIndex, float seconds, CancellationToken cancellationToken)
    {
        VerifyIdle();
        ValidateClip(clipIndex, seconds);
        _clock.Pause();
        var succeeded = TrySample(clipIndex, seconds, seconds, cancellationToken: cancellationToken);
        if (succeeded)
        {
            ClipIndex = clipIndex;
            ClearTimeline();
            _clock.Seek(seconds);
        }

        NotifyState();
        return succeeded;
    }

    /// <summary>Samples a bounded time while retaining only the same clip's prior play intent.</summary>
    /// <param name="clipIndex">Original document clip index.</param>
    /// <param name="seconds">Finite time in the inclusive explicit interval.</param>
    /// <param name="durationSeconds">Positive finite explicit interval end.</param>
    /// <param name="loop">Explicit next-frame loop policy.</param>
    /// <param name="cancellationToken">Additional synchronous sample cancellation.</param>
    /// <returns>Whether the complete pair and clock position published; failure stops intent and retains the old pair.</returns>
    internal bool SeekPlayback(int clipIndex, float seconds, float durationSeconds, bool loop,
        CancellationToken cancellationToken)
    {
        VerifyIdle();
        ValidateClip(clipIndex, seconds);
        if (!float.IsFinite(durationSeconds) || durationSeconds <= 0 || seconds > durationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        }

        cancellationToken.ThrowIfCancellationRequested();
        _sourceCancellation.ThrowIfCancellationRequested();
        var playing = ClipIndex == clipIndex && _clock.IsPlaying;
        var succeeded = TrySample(clipIndex, seconds, seconds, cancellationToken: cancellationToken);
        if (succeeded)
        {
            ClipIndex = clipIndex;
            ClearTimeline();
            _clock.SeekPlayback(seconds, durationSeconds, loop, playing, Stopwatch.GetTimestamp());
        }

        NotifyState();
        return succeeded;
    }

    /// <summary>Plays one explicitly bounded clip interval from its current position or a newly sampled start.</summary>
    /// <param name="clipIndex">Original document clip index.</param>
    /// <param name="durationSeconds">
    ///     Positive finite explicit interval end, chosen from verified authored timing or an adapter
    ///     policy.
    /// </param>
    /// <param name="loop">Whether that explicit interval repeats.</param>
    /// <returns>False when source cancellation or a required starting sample fails.</returns>
    /// <remarks>
    ///     Changing clips or playing from at/beyond the interval end first samples zero.
    ///     A missing authored duration is never inferred from a display name or substituted silently.
    /// </remarks>
    internal bool Play(int clipIndex, float durationSeconds, bool loop)
    {
        VerifyIdle();
        ValidateClip(clipIndex, 0);
        if (!float.IsFinite(durationSeconds) || durationSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        }

        if (_sourceCancellation.IsCancellationRequested)
        {
            _clock.Pause();
            return false;
        }

        if (ClipIndex != clipIndex || Position >= durationSeconds)
        {
            _clock.Pause();
            if (!TrySample(clipIndex, 0, 0))
            {
                NotifyState();
                return false;
            }

            ClipIndex = clipIndex;
            ClearTimeline();
            _clock.Seek(0);
        }

        _clock.Play(durationSeconds, loop, Stopwatch.GetTimestamp());
        NotifyState();
        return true;
    }

    /// <summary>Samples every selected clip at one absolute time while preserving only this same timeline's play intent.</summary>
    /// <param name="timeline">An immutable policy bound to the exact prepared document.</param>
    /// <param name="seconds">Finite nonnegative absolute time before individual clip wrapping or clamping.</param>
    /// <param name="cancellationToken">Additional cancellation during the complete paired sample.</param>
    /// <returns>Whether layers, pose, normals and timeline identity publish together; failure pauses the old selection.</returns>
    internal bool SeekTimeline(SceneAnimationTimeline timeline, double seconds, CancellationToken cancellationToken)
    {
        VerifyIdle();
        ValidateTimeline(timeline, seconds);
        cancellationToken.ThrowIfCancellationRequested();
        _sourceCancellation.ThrowIfCancellationRequested();
        var same = ReferenceEquals(Timeline, timeline);
        var playing = same && _clock.IsPlaying;
        var layers = same ? _timelineLayers : new SceneAnimationLayer[timeline.Clips.Count];
        var succeeded = TrySample(null, 0, seconds, timeline, layers, cancellationToken);
        if (succeeded)
        {
            Timeline = timeline;
            _timelineLayers = layers;
            ClipIndex = null;
            _clock.SeekTimeline(seconds, playing, Stopwatch.GetTimestamp());
        }

        NotifyState();
        return succeeded;
    }

    /// <summary>Starts or resumes one continuous native clock with independent clip intervals.</summary>
    /// <param name="timeline">The exact prepared document's immutable selection.</param>
    /// <returns>False when cancellation or the initial complete sample prevents playback.</returns>
    /// <remarks>There is no aggregate loop period. Navigation and Stop reset the shared absolute time.</remarks>
    internal bool PlayTimeline(SceneAnimationTimeline timeline)
    {
        VerifyIdle();
        ValidateTimeline(timeline, 0);
        if (_sourceCancellation.IsCancellationRequested)
        {
            _clock.Pause();
            return false;
        }

        if (!ReferenceEquals(Timeline, timeline))
        {
            _clock.Pause();
            var layers = new SceneAnimationLayer[timeline.Clips.Count];
            if (!TrySample(null, 0, 0, timeline, layers))
            {
                NotifyState();
                return false;
            }

            Timeline = timeline;
            _timelineLayers = layers;
            ClipIndex = null;
            _clock.SeekTimeline(0, false, Stopwatch.GetTimestamp());
        }

        _clock.PlayTimeline(Stopwatch.GetTimestamp());
        NotifyState();
        return true;
    }

    /// <summary>Rejects foreign source policies and invalid global time before altering the previous play intent.</summary>
    /// <param name="timeline">The exact source-document policy.</param>
    /// <param name="seconds">Finite nonnegative presentation time.</param>
    private void ValidateTimeline(SceneAnimationTimeline timeline, double seconds)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        if (!ReferenceEquals(timeline.Document, _prepared.Document))
        {
            throw new ArgumentException("The animation timeline belongs to another prepared document.",
                nameof(timeline));
        }

        if (!double.IsFinite(seconds) || seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }
    }

    /// <summary>Releases only the prior layer scratch array after a successful switch to single-clip or rest sampling.</summary>
    private void ClearTimeline()
    {
        Timeline = null;
        _timelineLayers = [];
    }

    /// <summary>Stops play intent at the last complete sample without restarting on remount.</summary>
    internal void Pause()
    {
        VerifyIdle();
        _clock.Pause();
        NotifyState();
    }

    /// <summary>Stops playback and samples the selected clip's start, or rest when no clip was selected.</summary>
    /// <returns>Whether the reset sample succeeded; cancellation preserves the prior complete sample.</returns>
    internal bool Stop()
    {
        VerifyIdle();
        _clock.Pause();
        return Timeline is { } timeline ? SeekTimeline(timeline, 0, CancellationToken.None) :
            ClipIndex is { } clip ? Seek(clip, 0, CancellationToken.None) : SampleRest(CancellationToken.None);
    }

    /// <summary>Attempts a complete CPU sample without disturbing the active pair on cancellation or invalid input.</summary>
    /// <param name="clipIndex">Exact clip index, or null for rest.</param>
    /// <param name="seconds">Clip-local time for a pose sample.</param>
    /// <param name="presentationSeconds">Continuous scene time for effects, reset only by explicit repositioning.</param>
    /// <param name="cancellationToken">Additional sample cancellation.</param>
    /// <param name="timeline">Optional simultaneous-clip policy; null retains ordinary clip/rest sampling.</param>
    /// <param name="layers">Private reusable scratch slots for that exact policy, never published through a snapshot.</param>
    /// <returns>Whether the paired sample was successfully published.</returns>
    private bool TrySample(int? clipIndex, float seconds, double presentationSeconds,
        SceneAnimationTimeline? timeline = null, SceneAnimationLayer[]? layers = null,
        CancellationToken cancellationToken = default)
    {
        CancellationTokenSource? linked = null;
        try
        {
            var token = _sourceCancellation;
            if (cancellationToken.CanBeCanceled)
            {
                linked = CancellationTokenSource.CreateLinkedTokenSource(_sourceCancellation, cancellationToken);
                token = linked.Token;
            }

            if (timeline is not null)
            {
                timeline.Sample(presentationSeconds, layers, token);
                _prepared.Evaluator.EvaluateLayers(_prepared.Samples, layers!, presentationSeconds, token);
            }
            else if (clipIndex is { } clip)
            {
                _prepared.Evaluator.EvaluateClip(_prepared.Samples, clip, seconds, presentationSeconds, token);
            }
            else
            {
                _prepared.Evaluator.EvaluateRest(_prepared.Samples, token);
            }

            SamplingFailure = null;
            return true;
        }
        catch (Exception failure)
        {
            SamplingFailure = failure;
            _clock.Pause();
            return false;
        }
        finally
        {
            linked?.Dispose();
        }
    }

    /// <summary>Rejects invalid clip identities and sampler times before changing the previous playback intent.</summary>
    /// <param name="clipIndex">Exact original clip index.</param>
    /// <param name="seconds">Finite nonnegative absolute time.</param>
    private void ValidateClip(int clipIndex, float seconds)
    {
        if ((uint)clipIndex >= (uint)_prepared.Document.Animations.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(clipIndex));
        }

        if (!float.IsFinite(seconds) || seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }
    }

    /// <summary>Forwards the owned native renderer's state under this adapter's exact identity.</summary>
    /// <param name="sender">The exclusively owned native renderer.</param>
    /// <param name="args">Native readiness notification.</param>
    private void OnRendererStateChanged(object? sender, EventArgs args)
    {
        NotifyState();
    }

    /// <summary>Contains observer exceptions so they cannot poison native resource or CPU sample state.</summary>
    private void NotifyState()
    {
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
                /* Observers do not control native ownership. */
            }
        }
    }

    /// <summary>Rejects cross-thread, reentrant and retired public operations.</summary>
    private void VerifyIdle()
    {
        if (Environment.CurrentManagedThreadId != _thread || _operating)
        {
            throw new InvalidOperationException("Scene playback requires its idle owning UI thread.");
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
