using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Native WinUI scene presentation sharing source ownership, camera, animation and Direct3D rendering.</summary>
/// <remarks>
///     Configure once with the owning window's shared graphics provider. Keep this outer control
///     through navigation/language changes and publish retained-pane activity explicitly. The window must
///     await DisposeAsync before destroying its handle, then retire its shared graphics provider. Failed
///     cleanup retains owners in this control and must be reported instead of claiming successful shutdown.
/// </remarks>
public sealed class NativeSceneView : ContentControl, IAsyncDisposable
{
    /// <summary>Creates a stable native presentation host without acquiring graphics or a source.</summary>
    public NativeSceneView()
    {
        IsTabStop = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        CameraController = new NativeSceneController(this);
        CameraController.StateChanged += OnControllerStateChanged;
    }

    /// <summary>Gets a copy of current source/sample state and exact successful-frame proof.</summary>
    public NativeSceneViewSnapshot Snapshot => CameraController.Snapshot;

    /// <summary>Gets current source-bound inspection selection without exposing borrowed pose memory.</summary>
    /// <remarks>Reading expires stale hit evidence once and queues a notification only if state changed.</remarks>
    public NativeSceneInspectionSnapshot Inspection => CameraController.Inspection;

    /// <summary>Gets the exclusively owned controller for same-assembly registered camera input.</summary>
    internal NativeSceneController CameraController { get; }

    /// <summary>
    ///     Gets the screen background frame counter this view hands to its scenes, or null until a host sets one; a scene
    ///     with a screen background then draws its source's <see cref="IScreenBackgroundSource.FirstFrame" />.
    /// </summary>
    public long? BackgroundFrame => CameraController.BackgroundFrame;

    /// <summary>Gets the always-on timing of the frames this view presents, kept across scene replacements.</summary>
    /// <remarks>
    ///     The view's own camera input records pointer drags, wheel steps and movement keys that change the view; a host
    ///     that moves the camera itself calls RecordInput before or as it does. Reading, resetting and recording input
    ///     are safe from any thread; only the view's UI thread records frames.
    /// </remarks>
    public NativeViewportFrameStatistics FrameStatistics => CameraController.FrameStatistics;

    /// <summary>Drains owned source/native work before the owning window destroys its native handle.</summary>
    /// <returns>The shared active or successful shutdown, or an explicit attempt to release retained inputs after failure.</returns>
    /// <remarks>Failure does not authorize releasing graphics prerequisites.</remarks>
    public ValueTask DisposeAsync()
    {
        return CameraController.DisposeAsync();
    }

    /// <summary>Identifies historical source-cleanup errors resolved by successful release of every exact claimed input.</summary>
    /// <param name="failure">The original typed cleanup error or aggregate containing only those errors.</param>
    /// <returns>True only after actual input release; unrelated, canceled or mixed errors remain unresolved.</returns>
    /// <exception cref="ArgumentNullException">The failure is null.</exception>
    /// <remarks>
    ///     This does not authorize disposal or establish native retirement. Adapters must separately drain preparation
    ///     and retire their native owners before releasing dependent sources. Original failures and tasks stay observable.
    /// </remarks>
    public static bool IsResolvedSourceCleanupFailure(Exception failure)
    {
        return NativeSceneInputRetirement.IsResolvedFailure(failure);
    }

    /// <summary>Exposes the retained viewport as an accessible group while preserving native descendant peers.</summary>
    /// <returns>A peer associated with this view and its application-provided automation properties.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NativeSceneViewAutomationPeer(this);
    }

    /// <summary>Captures the exact current native presentation, including camera, pose, wireframe and selection outlines.</summary>
    /// <param name="cancellationToken">Cancellation checked around the mandatory GPU completion and pixel conversion.</param>
    /// <returns>An owned opaque RGBA8 image at the current physical viewport dimensions.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The view is inactive, hidden, stale, busy, unpresented or off its owning UI thread,
    ///     or native retirement remains uncertain; failed readback owners stay retained with the viewport.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The captured size exceeds the 256 MiB combined readback and image budget.</exception>
    /// <exception cref="OperationCanceledException">The source ended or capture was canceled before image publication.</exception>
    /// <remarks>
    ///     Runs on the existing native owner thread and copies the last successfully presented buffer.
    ///     It creates no device, window, renderer or source, and preserves playback intent and its current sampled time.
    /// </remarks>
    public DecodedImage CaptureFrame(CancellationToken cancellationToken = default)
    {
        return CameraController.CaptureFrame(cancellationToken);
    }

    /// <summary>
    ///     Copies the exact acknowledged camera, appearance, source indices and sampled times for a reproducible scene
    ///     command.
    /// </summary>
    /// <returns>An immutable portable state using the current physical viewport dimensions.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The view is hidden, inactive, stale, unpresented, busy or off its owning
    ///     thread.
    /// </exception>
    /// <exception cref="OperationCanceledException">The source ended before state publication.</exception>
    /// <remarks>
    ///     No readback, rendering or clock change occurs. The caller must identify the source separately.
    ///     Inspector overlays are excluded from scene reproduction; <see cref="CaptureFrame" /> saves their actual displayed
    ///     pixels.
    /// </remarks>
    public SceneCaptureState CaptureState()
    {
        return CameraController.CaptureState();
    }

    /// <summary>Creates source-bound visual ground and ceiling queries for an already adopted scene.</summary>
    /// <param name="eyeHeight">Positive adapter-selected eye height in document units.</param>
    /// <param name="maximumStepHeight">Height above the feet from which the downward floor ray begins.</param>
    /// <param name="maximumRayDistance">Positive finite query length in document units.</param>
    /// <param name="maximumTriangles">Explicit complete-scene scan budget; geometry is never truncated.</param>
    /// <param name="cancellationToken">Cancellation during provider preparation.</param>
    /// <returns>A borrowed provider that rejects queries after source replacement or retirement.</returns>
    /// <remarks>
    ///     Visual geometry is an explicit application policy. This does not provide authored collision,
    ///     material transparency tests, horizontal wall collision or an independent source lifetime.
    /// </remarks>
    public ICameraCollisionProvider CreateGeometryCollisionProvider(float eyeHeight, float maximumStepHeight,
        float maximumRayDistance, int maximumTriangles, CancellationToken cancellationToken = default)
    {
        return CameraController.CreateGeometryCollisionProvider(eyeHeight, maximumStepHeight, maximumRayDistance,
            maximumTriangles, cancellationToken);
    }

    /// <summary>Creates source-bound floor, ceiling and swept-wall queries from the adopted visual scene.</summary>
    /// <param name="body">Explicit body dimensions, step interval and contact offset in document units.</param>
    /// <param name="maximumRayDistance">Positive finite ground and ceiling query length.</param>
    /// <param name="maximumTriangles">Complete selected-geometry scan budget; excess geometry is rejected.</param>
    /// <param name="cancellationToken">Cancellation during preflight.</param>
    /// <returns>A borrowed provider invalidated by source replacement or retirement.</returns>
    /// <remarks>
    ///     Visual triangles are not authored physics. Sky, billboards and flipbooks are excluded;
    ///     material transparency is not collision geometry. The supplied body enables continuous wall sliding
    ///     and the floor/wall slope partition; callers needing game collision supply their own provider.
    /// </remarks>
    public ICameraCollisionProvider CreateGeometryCollisionProvider(SceneWalkBody body,
        float maximumRayDistance, int maximumTriangles, CancellationToken cancellationToken = default)
    {
        return CameraController.CreateGeometryCollisionProvider(body, maximumRayDistance, maximumTriangles,
            cancellationToken);
    }

    /// <summary>Creates source-bound floor, ceiling and swept-wall queries over the adopted visual scene's admitted nodes.</summary>
    /// <param name="body">Explicit body dimensions, step interval and contact offset in document units.</param>
    /// <param name="maximumRayDistance">Positive finite ground and ceiling query length.</param>
    /// <param name="maximumTriangles">
    ///     Complete selected-geometry scan budget, counted over every node whether or not the policy admits it; excess
    ///     geometry is rejected.
    /// </param>
    /// <param name="includeNode">
    ///     Optional node policy: it sees node indices of the presented scene (the document this view adopted, in its
    ///     source coordinates), is evaluated once per drawn primitive instance while the provider is created, and a node
    ///     it refuses is neither floor, ceiling nor wall. Null admits every node, exactly as the overload without it.
    ///     Sky, billboards and flipbooks stay excluded whatever it returns. Callback failures propagate.
    /// </param>
    /// <param name="cancellationToken">Cancellation during preflight.</param>
    /// <returns>A borrowed provider invalidated by source replacement or retirement.</returns>
    /// <remarks>
    ///     A host that walks part of its scene through another provider leaves that part out here (the world presenter
    ///     leaves out the terrain its document's ground collision walks as a floor) and composes the two itself.
    /// </remarks>
    public ICameraCollisionProvider CreateGeometryCollisionProvider(SceneWalkBody body,
        float maximumRayDistance, int maximumTriangles, Func<int, bool>? includeNode,
        CancellationToken cancellationToken = default)
    {
        return CameraController.CreateGeometryCollisionProvider(body, maximumRayDistance, maximumTriangles,
            includeNode, cancellationToken);
    }

    /// <summary>Raised on the owning UI thread after state changes; inspect Snapshot for the current request.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised on the owning UI thread once per adopted scene, after its first presented frame.</summary>
    /// <remarks>
    ///     Reports run in completion order with a 1-based ordinal that counts this view's adoptions only. Compiled
    ///     shaders are shared by the process and pipelines by the window's device, so ordinal 1 is cold only for the
    ///     first view to adopt on its device in a fresh process; the report's shader compilations and created pipelines
    ///     tell a cold adoption from a warm one. A scene replaced or cleared before it presents is not reported.
    ///     Observer failures are contained.
    /// </remarks>
    public event EventHandler<NativeSceneAdoptionTiming>? AdoptionTimed
    {
        add => CameraController.AdoptionTimed += value;
        remove => CameraController.AdoptionTimed -= value;
    }

    /// <summary>Borrows one owning-window graphics provider for every source opened in this view.</summary>
    /// <param name="graphics">Shared provider whose lifetime encloses this view and its retained failed owners.</param>
    public void Configure(Direct3D12Graphics graphics)
    {
        CameraController.Configure(graphics);
    }

    /// <summary>Opts this view into bounded raster inspection once, without sampling or acquiring a source.</summary>
    /// <param name="limits">Exact source-mapping and result limits; zero-result policy remains enforced.</param>
    /// <param name="historyCapacity">Nonnegative maximum retained previous targets.</param>
    /// <exception cref="InvalidOperationException">Inspection was already configured or the thread is wrong.</exception>
    /// <exception cref="ArgumentNullException">The limits are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">History capacity is negative.</exception>
    public void ConfigureInspection(SceneTriangleInspectionLimits limits, int historyCapacity)
    {
        CameraController.ConfigureInspection(limits, historyCapacity);
    }

    /// <summary>Queries an actual current click against the acknowledged active pose and publishes selection.</summary>
    /// <param name="click">Actual packet minted by this view's current registered camera input.</param>
    /// <param name="faces">Additional ordered world-triangle winding policy; material culling still applies.</param>
    /// <param name="missBehavior">Selection policy for an accepted empty raster result.</param>
    /// <param name="cancellationToken">Additional synchronous query/publication cancellation.</param>
    /// <returns>True for a complete accepted batch, including a miss; false for foreign, stale or consumed authority.</returns>
    /// <remarks>
    ///     Queries the acknowledged device pixel with the same prepared geometry, texture sampling, alpha and
    ///     rasterization as the visible scene. Results identify the nearest surviving triangle per source node; other
    ///     nodes do not occlude repeated-click candidates. Terrain-specific occlusion remains an adapter policy.
    ///     Failure leaves target/history and click consumption unchanged; cancellation after BeginQuery may clear
    ///     CurrentResult under the existing Core contract. No visible presentation or playback tick occurs.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Inspection is unconfigured, busy, exceeds a budget or is off-thread.</exception>
    /// <exception cref="ArgumentException">A required input or face/miss policy is invalid.</exception>
    /// <exception cref="ArithmeticException">Raster depth cannot be represented as a world position.</exception>
    /// <exception cref="OperationCanceledException">The admitted query was canceled before publication.</exception>
    public bool TryInspect(NativeSceneCameraClickEventArgs click, InspectionTriangleFaces faces,
        InspectionMissBehavior missBehavior, CancellationToken cancellationToken = default)
    {
        return CameraController.TryInspect(click, faces, missBehavior, cancellationToken);
    }

    /// <summary>Copies an owned bounded overview from the current coherent pose and exact native inspection mapping.</summary>
    /// <param name="coordinates">The adapter's explicit world identity, units and plane axes.</param>
    /// <param name="cancellationToken">Cancellation throughout projection and final source validation.</param>
    /// <returns>Owned projected bounds and targets; no pose, provider, source lease or native resource escapes.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Inspection is unconfigured or busy, or the native source/surface is
    ///     unavailable.
    /// </exception>
    /// <exception cref="OperationCanceledException">The source, pose or camera changes before publication.</exception>
    /// <remarks>
    ///     Runs synchronously on the owning UI thread. The caller controls playback before capture;
    ///     current sky, billboard and flipbook presentation corrections are applied using the actual camera.
    /// </remarks>
    public ScenePlanMapPresentation CreatePlanMap(MapCoordinateSpace coordinates,
        CancellationToken cancellationToken = default)
    {
        return CameraController.CreatePlanMap(coordinates, cancellationToken);
    }

    /// <summary>Restores a map selection to this exact live inspection domain, retaining bounded native selection history.</summary>
    /// <param name="domain">The exact domain returned by this source's map projection.</param>
    /// <param name="target">The selected occurrence, or null to select nothing while retaining history.</param>
    /// <returns>False without mutation for canceled, replaced or foreign source mappings.</returns>
    /// <exception cref="InvalidOperationException">Inspection is unconfigured, busy or off the owning UI thread.</exception>
    public bool TryRestoreInspection(InspectionDomain domain, InspectionTarget? target)
    {
        return CameraController.TryRestoreInspection(domain, target);
    }

    /// <summary>Restores the latest previous target in the same exact source domain without resampling.</summary>
    /// <returns>Whether a previous target was restored.</returns>
    /// <exception cref="InvalidOperationException">Inspection is unconfigured, busy or off-thread.</exception>
    public bool BackInspection()
    {
        return CameraController.BackInspection();
    }

    /// <summary>Clears inspection target, evidence and history without changing source, camera or playback.</summary>
    /// <exception cref="InvalidOperationException">Inspection is unconfigured, busy or off-thread.</exception>
    public void ClearInspection()
    {
        CameraController.ClearInspection();
    }

    /// <summary>Opens one normalized source using the shared CPU preparation and native renderer implementation.</summary>
    /// <param name="acquire">
    ///     Acquires and transfers a fresh NativeSceneInput inside its invocation; do not capture untracked
    ///     leases.
    /// </param>
    /// <param name="preparation">Independent sample, encoded-image and pixel budgets.</param>
    /// <param name="appearance">Explicit source-coordinate camera and lighting settings.</param>
    /// <param name="limits">Independent aligned GPU allocation limits.</param>
    /// <param name="sourceCancellation">Source lifetime, observed during preparation and after adoption.</param>
    /// <returns>True after preparation and host attachment; Snapshot separately reports actual presentation.</returns>
    public Task<bool> ReplaceAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions preparation, NativeSceneAppearance appearance, NativeSceneLimits limits,
        CancellationToken sourceCancellation = default)
    {
        return CameraController.ReplaceAsync(acquire, preparation, appearance, limits, sourceCancellation);
    }

    /// <summary>Prepares a controller-owned candidate while the current viewport and its source remain usable.</summary>
    /// <param name="acquire">Transfers a fresh input only when preparation invokes the factory.</param>
    /// <param name="preparation">Independent sample and image allocation limits.</param>
    /// <param name="sourceCancellation">The candidate's source and selection lifetime.</param>
    /// <param name="requestedTimestamp">The presenter's Stopwatch timestamp for the host's request, or zero.</param>
    /// <returns>The borrowed pending request, or null after cancellation or supersession.</returns>
    internal Task<NativeSceneRequest?> PrepareReplacementAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions preparation, CancellationToken sourceCancellation = default,
        long requestedTimestamp = 0)
    {
        return CameraController.PrepareReplacementAsync(acquire, preparation, sourceCancellation, requestedTimestamp);
    }

    /// <summary>Promotes the exact prepared candidate and retires the previous viewport before native attachment.</summary>
    /// <param name="request">The candidate borrowed from this control's preparation task.</param>
    /// <param name="appearance">Framing and lighting resolved before promotion.</param>
    /// <param name="limits">Independent native allocation limits.</param>
    /// <returns>Whether the candidate remained current through native attachment.</returns>
    internal Task<bool> CommitPreparedAsync(NativeSceneRequest request, NativeSceneAppearance appearance,
        NativeSceneLimits limits)
    {
        return CameraController.CommitPreparedAsync(request, appearance, limits);
    }

    /// <summary>Drains an uncommitted candidate without clearing the current viewport.</summary>
    /// <param name="request">The borrowed candidate retained by the existing controller.</param>
    /// <returns>Complete source retirement, including any retained cleanup failure.</returns>
    internal Task AbortPreparedAsync(NativeSceneRequest request)
    {
        return CameraController.AbortPreparedAsync(request);
    }

    /// <summary>Clears the source and waits for native dependents and source retention to retire.</summary>
    /// <returns>The tracked clear operation, including any retained cleanup error.</returns>
    public Task ClearAsync()
    {
        return CameraController.ClearAsync();
    }

    /// <summary>Changes camera and lighting without replacing the source, sample or native resource graph.</summary>
    /// <param name="appearance">Complete immutable settings for the actual surface aspect.</param>
    public void SetAppearance(NativeSceneAppearance appearance)
    {
        CameraController.SetAppearance(appearance);
    }

    /// <summary>Changes surface fill while retaining the source, camera input, animation and inspection selection.</summary>
    /// <param name="wireframe">True renders triangle edges; false restores filled surfaces.</param>
    /// <exception cref="InvalidOperationException">There is no usable prepared scene.</exception>
    public void SetWireframe(bool wireframe)
    {
        CameraController.SetWireframe(wireframe);
    }

    /// <summary>
    ///     Requests another frame after a live draw-route setting changes. Retains the camera, sample, selection and
    ///     playback clock. The current frame and its inspection evidence expire until the next presentation.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no usable prepared scene.</exception>
    public void RequestRedraw()
    {
        CameraController.RequestRedraw();
    }

    /// <summary>Gets the state of every layer set of the shown scene by identity, or an empty table; a snapshot.</summary>
    public IReadOnlyDictionary<string, bool> LayerSetStates => CameraController.LayerSetStates;

    /// <summary>Gets whether the shown source supplied an optional collision wireframe.</summary>
    public bool HasCollisionOverlay => CameraController.HasCollisionOverlay;

    /// <summary>Shows or hides the collision wireframe without reloading or moving the camera.</summary>
    /// <param name="visible">Whether the wireframe should appear in the current view and frame captures.</param>
    /// <returns>Whether the view changed.</returns>
    /// <exception cref="InvalidOperationException">There is no prepared scene or the call is off the owning thread.</exception>
    public bool SetCollisionOverlayVisible(bool visible) => CameraController.SetCollisionOverlayVisible(visible);

    /// <summary>Shows or hides one layer set of the shown scene with one redraw: no reload, resample or camera change.</summary>
    /// <param name="id">The layer set's exact identity; showing it hides the other sets of its exclusive group.</param>
    /// <param name="shown">True to show the set, false to hide it.</param>
    /// <returns>True when any set's state changed.</returns>
    /// <exception cref="ArgumentException">The shown scene declares no layer set with this identity.</exception>
    /// <exception cref="InvalidOperationException">There is no usable prepared scene, or it declares no layer set.</exception>
    public bool SetLayerSetVisible(string id, bool shown)
    {
        return CameraController.SetLayerSetVisible(id, shown);
    }

    /// <summary>Sets the screen background frame counter of the shown scene and of every scene this view shows later.</summary>
    /// <param name="frame">The nonnegative counter, for example advanced at the source's frame rate while shown.</param>
    /// <exception cref="ArgumentOutOfRangeException">The counter is negative.</exception>
    /// <exception cref="ObjectDisposedException">The view is disposed.</exception>
    /// <exception cref="InvalidOperationException">The call is off the view's thread or overlaps a frame capture.</exception>
    /// <remarks>
    ///     A change draws one more frame of a scene with a screen background
    ///     (<see cref="NativeSceneAppearance.ScreenBackground" />); it changes neither the camera nor the inspection
    ///     selection, and asks for no continuous frames. A scene without one is unaffected.
    /// </remarks>
    public void SetBackgroundFrame(long frame)
    {
        CameraController.SetBackgroundFrame(frame);
    }

    /// <summary>Samples rest state and stops the previous animation.</summary>
    /// <param name="cancellationToken">Optional additional synchronous sample cancellation.</param>
    /// <returns>True after both positions and normals publish successfully.</returns>
    public bool SampleRest(CancellationToken cancellationToken = default)
    {
        return CameraController.SampleRest(cancellationToken);
    }

    /// <summary>Seeks an exact original clip index using absolute sample time and pauses playback.</summary>
    /// <param name="clipIndex">Original document index, independent of duplicate clip names.</param>
    /// <param name="seconds">Finite nonnegative time with no implicit looping.</param>
    /// <param name="cancellationToken">Optional additional synchronous sample cancellation.</param>
    /// <returns>True after the complete sample publishes; failures retain the previous complete frame.</returns>
    public bool Seek(int clipIndex, float seconds, CancellationToken cancellationToken = default)
    {
        return CameraController.Seek(clipIndex, seconds, cancellationToken);
    }

    /// <summary>Seeks a bounded interval while preserving prior play intent only for the same selected clip.</summary>
    /// <param name="clipIndex">Original document clip index.</param>
    /// <param name="seconds">Finite time from zero through the explicit endpoint, inclusive.</param>
    /// <param name="durationSeconds">Positive finite explicit interval end.</param>
    /// <param name="loop">Next-frame loop policy for this interval.</param>
    /// <param name="cancellationToken">Additional synchronous sample cancellation.</param>
    /// <returns>True after the complete sample publishes; failure retains the previous complete frame and pauses.</returns>
    /// <remarks>
    ///     An advancing endpoint is sampled exactly, then ends or wraps on the next native frame.
    ///     Unlike explicit Play, this operation never replays an endpoint from zero.
    /// </remarks>
    public bool SeekPlayback(int clipIndex, float seconds, float durationSeconds, bool loop,
        CancellationToken cancellationToken = default)
    {
        return CameraController.SeekPlayback(clipIndex, seconds, durationSeconds, loop, cancellationToken);
    }

    /// <summary>Plays a verified explicit clip interval while the presentation is active.</summary>
    /// <param name="clipIndex">Original document clip index.</param>
    /// <param name="durationSeconds">
    ///     Positive finite interval end, supplied from authored timing or an explicit adapter
    ///     policy.
    /// </param>
    /// <param name="loop">Whether that interval repeats.</param>
    /// <returns>False for an inactive/hidden view or a failed starting sample.</returns>
    public bool Play(int clipIndex, float durationSeconds, bool loop = false)
    {
        return CameraController.Play(clipIndex, durationSeconds, loop);
    }

    /// <summary>Samples independently timed clips together using the existing native source and paired pose workspace.</summary>
    /// <param name="timeline">The exact adopted document's immutable clip selection.</param>
    /// <param name="seconds">Finite nonnegative global time before independent wrapping or clamping.</param>
    /// <param name="cancellationToken">Additional synchronous sample cancellation.</param>
    /// <returns>True after the complete sample publishes; only the same timeline retains prior play intent.</returns>
    public bool SeekTimeline(SceneAnimationTimeline timeline, double seconds,
        CancellationToken cancellationToken = default)
    {
        return CameraController.SeekTimeline(timeline, seconds, cancellationToken);
    }

    /// <summary>Starts or resumes one native presentation clock without imposing an aggregate clip loop period.</summary>
    /// <param name="timeline">The exact adopted document's immutable simultaneous selection.</param>
    /// <returns>False when inactive, hidden, canceled or unable to prepare a complete starting sample.</returns>
    public bool PlayTimeline(SceneAnimationTimeline timeline)
    {
        return CameraController.PlayTimeline(timeline);
    }

    /// <summary>Pauses at the last complete sample without restarting on navigation or remount.</summary>
    public void Pause()
    {
        CameraController.Pause();
    }

    /// <summary>Stops animation and resets the selected clip to its start, or samples rest.</summary>
    /// <returns>Whether the complete reset sample succeeds.</returns>
    public bool Stop()
    {
        return CameraController.Stop();
    }

    /// <summary>Publishes retained-pane navigation activity and stops/resets playback when leaving.</summary>
    /// <param name="active">Whether this view's containing pane is selected.</param>
    public void SetPresentationActive(bool active)
    {
        CameraController.SetPresentationActive(active);
    }

    /// <summary>Forwards stable outer-control identity while containing independent observer failures.</summary>
    /// <param name="sender">The exclusively owned controller.</param>
    /// <param name="args">Queued state notification after native work completes.</param>
    private void OnControllerStateChanged(object? sender, EventArgs args)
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
                /* State observers do not own the source or native renderer. */
            }
        }
    }
}
