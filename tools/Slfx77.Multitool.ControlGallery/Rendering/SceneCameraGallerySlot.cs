using System.Numerics;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Owns one real camera gallery view, input and source operations while borrowing window graphics.</summary>
internal sealed class SceneCameraGallerySlot : IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneCameraGalleryObservation _observations;
    private readonly Action<Exception> _report;
    private readonly Action _changed;
    private readonly RetiredResourceDisposal _nativeObservers = new();
    private readonly List<SceneCameraGallerySource> _sources = [];
    private readonly List<CancellationTokenSource> _tokens = [];
    private readonly List<Task> _operations = [];
    private readonly Exception _captureSentinel = new InvalidOperationException("Deliberate native camera capture-loss observer failure.");
    private SceneCameraGallerySource? _source;
    private CancellationTokenSource? _sourceToken;
    private CancellationTokenSource? _bindingToken;
    private CameraNavigationState? _bindState;
    private string? _captureAction;
    private long _generation;
    private long _pointerSequence;
    private int _clicks;
    private bool _closing;
    private bool _active = true;
    private bool _mounted = true;
    private bool _wide;
    private Task? _shutdown;
    private SceneDocument? _inspectionDocument;
    private NativeSceneAppearance? _inspectionAppearance;

    /// <summary>Registers actual public control/input ownership before any source factory or native surface starts.</summary>
    /// <param name="name">Fixed A/B view identifier.</param>
    /// <param name="perspective">The explicit test lens for this view.</param>
    /// <param name="graphics">Borrowed shared-window graphics owner.</param>
    /// <param name="trace">Borrowed single-thread evidence writer.</param>
    /// <param name="observations">Window-owned exact reference labels and observation mapper.</param>
    /// <param name="report">Retained failure ledger, independent of swallowed event assertions.</param>
    /// <param name="changed">Post-event invariant observation callback.</param>
    internal SceneCameraGallerySlot(string name, bool perspective, Direct3D12Graphics graphics,
        NativeViewportProbeTrace trace, SceneCameraGalleryObservation observations, Action<Exception> report, Action changed)
    {
        Name = name; Perspective = perspective; _trace = trace; _observations = observations; _report = report; _changed = changed;
        View = new NativeSceneView();
        View.Configure(graphics);
        Input = new NativeSceneCameraInput(View, new NativeSceneCameraInputOptions(Vector3.UnitY,
            Math.PI / 12, 11 * Math.PI / 12, 2 * Math.PI, .5, 4, true));
        Host = new Border { Child = View, Width = 384, Height = 256, HorizontalAlignment = HorizontalAlignment.Center };
        Input.StateChanged += OnInputChanged;
        Input.ClickRequested += OnClick;
        View.StateChanged += OnViewChanged;
    }

    /// <summary>Gets the fixed addressed-view identifier.</summary>
    internal string Name { get; }
    /// <summary>Gets the explicit initial projection profile.</summary>
    internal bool Perspective { get; }
    /// <summary>Gets the actual public scene view.</summary>
    internal NativeSceneView View { get; }
    /// <summary>Gets the real input owner whose public state is observed.</summary>
    internal NativeSceneCameraInput Input { get; private set; }
    /// <summary>Gets the actual ancestor used for layout, hide and unmount commands.</summary>
    internal Border Host { get; }
    /// <summary>Gets whether the actual public view's shutdown completed successfully.</summary>
    internal bool ViewRetired { get; private set; }
    /// <summary>Gets actual unfinished source/worker operations.</summary>
    internal int PendingOperations => _operations.Count(operation => !operation.IsCompleted);
    /// <summary>Gets whether every locally acquired source retired.</summary>
    internal bool AllSourcesReleased => _sources.All(source => source.Released);
    /// <summary>Gets the current borrowed development source, whose ownership remains in this slot's ledger.</summary>
    internal SceneCameraGallerySource? CurrentSource => _source;
    /// <summary>Observes an actual native capture-loss callback without manufacturing an input event.</summary>
    internal event EventHandler? CaptureLostObserved;

    /// <summary>Sets the explicit shared immutable source/appearance for the separate inspection route before opening.</summary>
    /// <param name="document">One document deliberately reused by both first requests.</param>
    /// <param name="appearance">One appearance deliberately reused by both first requests.</param>
    internal void ConfigureInspectionSource(SceneDocument document, NativeSceneAppearance appearance)
    {
        if (Perspective || _sources.Count != 0 || _inspectionDocument is not null)
            throw new InvalidOperationException("Inspection source policy must be configured once before opening orthographic slots.");
        _inspectionDocument = document;
        _inspectionAppearance = appearance;
    }

    /// <summary>Creates the explicit base navigation profile without moving any camera.</summary>
    /// <returns>The same finite profile specified before native output.</returns>
    private CameraNavigationState BaseState() => new(new Vector3(0, 0, 2), Vector3.Zero, Vector3.UnitY,
        Perspective ? CameraLens.Perspective(MathF.PI / 2, .25f, 8) : CameraLens.Orthographic(2, .25f, 8),
        new CameraNavigationLimits(1, 8, .5f, 4));

    /// <summary>Starts a real replacement after retaining its exact source, token and operation completion.</summary>
    internal void Replace() => _ = StartReplacement(false);

    /// <summary>Returns the existing tracked replacement completion for an explicitly configured inspection source.</summary>
    /// <param name="holdRelease">Whether this new managed source has a held normal-release diagnostic.</param>
    /// <returns>The exact registered slot operation, separate from actual native presentation acknowledgement.</returns>
    internal Task ReplaceForInspection(bool holdRelease = false)
    {
        if (_inspectionDocument is null) throw new InvalidOperationException("The inspection source profile is not configured.");
        return StartReplacement(holdRelease);
    }

    /// <summary>Registers one source/token/completion before starting either ordinary or inspection source work.</summary>
    /// <param name="holdRelease">The optional held-release profile; false in the ordinary camera route.</param>
    /// <returns>The exact registered source operation.</returns>
    private Task StartReplacement(bool holdRelease)
    {
        ObjectDisposedException.ThrowIf(_closing, this);
        var generation = ++_generation;
        var name = Name + "-source-" + (_sources.Count + 1);
        var source = _inspectionDocument is null ? new SceneCameraGallerySource(name) :
            new SceneCameraGallerySource(name, _inspectionDocument, holdRelease);
        var token = new CancellationTokenSource();
        _sources.Add(source); _tokens.Add(token);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _operations.Add(completion.Task);
        _ = ReplaceCoreAsync(source, token, generation, completion);
        return completion.Task;
    }

    /// <summary>Awaits actual source retirement/preparation and binds only the still-current adopted camera.</summary>
    /// <param name="source">Already retained exact source owner.</param>
    /// <param name="token">Already retained caller source lifetime.</param>
    /// <param name="generation">Slot operation generation reserved before callbacks.</param>
    /// <param name="completion">Published operation drained by normal close.</param>
    private async Task ReplaceCoreAsync(SceneCameraGallerySource source, CancellationTokenSource token, long generation,
        TaskCompletionSource completion)
    {
        try
        {
            try { _nativeObservers.Dispose(); } catch (Exception failure) { _report(failure); }
            _sourceToken?.Cancel();
            if (_closing || generation != _generation) return;
            _source = source; _sourceToken = token;
            var state = BaseState();
            var adopted = await View.ReplaceAsync(source.AcquireAsync,
                new NativeScenePreparationOptions(64 * 1024 * 1024, 1024 * 1024, 0),
                _inspectionAppearance ?? new NativeSceneAppearance(state.Pose, state.Lens, Vector3.Zero, Vector3.UnitX, .5f, new Vector3(.25f)),
                new NativeSceneLimits(64 * 1024 * 1024, 1024 * 1024, 16 * 1024 * 1024), token.Token);
            if (!adopted || _closing || generation != _generation || token.IsCancellationRequested) return;
            AttachNativeObservers(SceneViewProbeCapture.Viewport(View), generation);
            _bindState = state;
            Bind();
            Write("source-adopted", State());
        }
        catch (OperationCanceledException) when (_closing || token.IsCancellationRequested || generation != _generation) { }
        catch (Exception failure) { _report(failure); }
        finally
        {
            try
            {
                if (!source.Transferred && !source.Released) await source.DisposeAsync();
                Write("source-operation-completed", new JsonObject { ["sourceTag"] = _observations.Tag(source),
                    ["source"] = source.Name, ["generation"] = generation, ["released"] = source.Released });
                completion.TrySetResult();
                if (!_closing) _changed();
            }
            catch (Exception failure) { completion.TrySetException(failure); _report(failure); }
        }
    }

    /// <summary>Explicitly rebinds the recorded desired camera with a new independent binding token, without sampling.</summary>
    internal void Bind()
    {
        var state = Input.State ?? _bindState ?? throw new InvalidOperationException("The fixture has no explicit camera to bind.");
        var token = new CancellationTokenSource();
        _tokens.Add(token);
        var before = View.Snapshot;
        Input.Bind(state, token.Token);
        _bindingToken = token; _bindState = state;
        var after = View.Snapshot;
        if (before.RequestIdentity != after.RequestIdentity || !ReferenceEquals(before.Document, after.Document) ||
            before.SampleRevision != after.SampleRevision || before.ClipIndex != after.ClipIndex ||
            before.Position != after.Position || before.IsPlaying != after.IsPlaying)
            throw new InvalidOperationException("Binding camera input changed the actual source/sample/play state.");
        Write("input-bound", new JsonObject { ["tokenTag"] = _observations.Tag(token),
            ["requestBefore"] = before.RequestIdentity, ["requestAfter"] = after.RequestIdentity,
            ["revisionBefore"] = before.SampleRevision, ["revisionAfter"] = after.SampleRevision,
            ["binding"] = SceneBufferProbeReadback.Field<long>(Input, "_binding"), ["noSampleChange"] = true });
    }

    /// <summary>Replaces the actual registered input while preserving the existing source/native owners.</summary>
    /// <remarks>The fixture removes its own early/late observers before calling and reinstalls them afterward.</remarks>
    internal void ReplaceInputForInspection()
    {
        if (_inspectionDocument is null) throw new InvalidOperationException("This command belongs to the inspection route.");
        _bindState = Input.State ?? _bindState ?? throw new InvalidOperationException("No recorded camera exists.");
        Input.StateChanged -= OnInputChanged;
        Input.ClickRequested -= OnClick;
        Input.Dispose();
        Input = new NativeSceneCameraInput(View, new NativeSceneCameraInputOptions(Vector3.UnitY,
            Math.PI / 12, 11 * Math.PI / 12, 2 * Math.PI, .5, 4, true));
        Input.StateChanged += OnInputChanged;
        Input.ClickRequested += OnClick;
        Bind();
    }

    /// <summary>Cancels the real current source synchronously so inspection can test before queued retirement dispatch.</summary>
    internal void CancelSourceForInspection()
    {
        if (_inspectionDocument is null) throw new InvalidOperationException("This command belongs to the inspection route.");
        (_sourceToken ?? throw new InvalidOperationException("No source token exists.")).Cancel();
    }

    /// <summary>Releases optional fixture latches before the slot's unchanged source/native shutdown drain.</summary>
    internal void AllowHeldReleases()
    {
        foreach (var source in _sources) source.AllowRelease();
    }

    /// <summary>Resets only the explicit camera, preserving the source's actual sample and playback state.</summary>
    internal void ResetCamera()
    {
        var state = BaseState();
        var appearance = SceneViewProbeCapture.Playback(View).Appearance;
        View.SetAppearance(appearance.WithCamera(state.Pose, state.Lens));
        _bindState = state;
        Bind();
    }

    /// <summary>Applies a separate finite appearance command and deliberately leaves input unbound until explicit Bind.</summary>
    internal void ExternalCamera()
    {
        var initial = BaseState();
        var state = new CameraNavigationState(new Vector3(.5f, 0, 2), Vector3.Zero, Vector3.UnitY, initial.Lens, initial.Limits);
        var before = View.Snapshot;
        View.SetAppearance(SceneViewProbeCapture.Playback(View).Appearance.WithCamera(state.Pose, state.Lens));
        _bindState = state;
        Write("external-appearance-completed", new JsonObject { ["request"] = before.RequestIdentity,
            ["revisionBefore"] = before.SampleRevision, ["revisionAfter"] = View.Snapshot.SampleRevision,
            ["inputBound"] = Input.IsBound, ["appearance"] = SceneCameraGalleryObservation.Appearance(SceneViewProbeCapture.Playback(View).Appearance) });
    }

    /// <summary>Cancels the actual source from a worker; production owns subsequent dispatched request retirement.</summary>
    internal void CancelSource()
    {
        var token = _sourceToken ?? throw new InvalidOperationException("No actual source token exists.");
        var source = _source;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _operations.Add(completion.Task);
        _ = CancelSourceAsync(token, source, completion);
    }

    /// <summary>Observes worker cancellation completion separately from the later actual view retirement.</summary>
    /// <param name="token">Exact current source token retained through close.</param>
    /// <param name="source">Exact source label/reference captured before the worker.</param>
    /// <param name="completion">Already registered operation completion.</param>
    private async Task CancelSourceAsync(CancellationTokenSource token, SceneCameraGallerySource? source, TaskCompletionSource completion)
    {
        try
        {
            await Task.Run(token.Cancel);
            Write("source-token-worker-completed", new JsonObject { ["sourceTag"] = _observations.Tag(source),
                ["tokenTag"] = _observations.Tag(token), ["canceled"] = token.IsCancellationRequested });
            completion.TrySetResult();
        }
        catch (Exception failure) { completion.TrySetException(failure); _report(failure); }
    }

    /// <summary>Queues an actual old binding-token callback before same-source rebinding, without invoking it privately.</summary>
    internal void RebindAfterQueuedCancellation()
    {
        var token = _bindingToken ?? throw new InvalidOperationException("No binding token exists.");
        _bindState = Input.State ?? throw new InvalidOperationException("The old binding is not current.");
        var request = View.Snapshot.RequestIdentity;
        var oldBinding = SceneBufferProbeReadback.Field<long>(Input, "_binding");
        // This bounded worker only queues the real token callback. It never waits for a UI continuation.
        Task.Run(token.Cancel).GetAwaiter().GetResult();
        Bind();
        var newToken = _bindingToken;
        var newBinding = SceneBufferProbeReadback.Field<long>(Input, "_binding");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _operations.Add(completion.Task);
        try
        {
            if (!View.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    Write("binding-cancellation-barrier", new JsonObject { ["oldTokenTag"] = _observations.Tag(token),
                        ["newTokenTag"] = _observations.Tag(newToken), ["oldBinding"] = oldBinding, ["newBinding"] = newBinding,
                        ["requestBefore"] = request, ["requestAfter"] = View.Snapshot.RequestIdentity,
                        ["actualCurrentBinding"] = SceneBufferProbeReadback.Field<long>(Input, "_binding"), ["bound"] = Input.IsBound,
                        ["qualification"] = "A dispatcher barrier queued after the real old cancellation callback; not source replacement." });
                    _changed();
                }
                catch (Exception failure) { _report(failure); }
                finally { completion.TrySetResult(); }
            })) throw new InvalidOperationException("The actual UI dispatcher declined the binding cancellation barrier.");
        }
        catch (Exception failure) { completion.TrySetException(failure); throw; }
    }

    /// <summary>Changes actual presentation activity, including departure while already stopped at zero.</summary>
    internal void ToggleActivity() { _active = !_active; View.SetPresentationActive(_active); }
    /// <summary>Changes actual ancestor visibility without simulating a lifecycle event.</summary>
    internal void ToggleVisibility() => Host.Visibility = Host.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    /// <summary>Changes only the actual panel allocation through ancestor layout.</summary>
    internal void ToggleSize() { _wide = !_wide; Host.Width = _wide ? 432 : 384; }
    /// <summary>Unmounts/remounts the same retained public view through the actual native visual tree.</summary>
    internal void ToggleMount() { _mounted = !_mounted; Host.Child = _mounted ? View : null; }

    /// <summary>Releases actual panel captures through the native API, exercising genuine capture cancellation.</summary>
    internal void ReleaseCapture()
    {
        var panel = SceneViewProbeCapture.Viewport(View).Panel;
        if (panel.PointerCaptures is { } captures)
            foreach (var pointer in captures.ToArray()) panel.ReleasePointerCapture(pointer);
    }

    /// <summary>Arms one real native capture-loss observer; callbacks only execute after a real native event.</summary>
    /// <param name="action">Appearance, replacement or deliberate projected exception.</param>
    internal void ArmCaptureAction(string action)
    {
        if (action is not ("appearance" or "replace" or "throw")) throw new ArgumentOutOfRangeException(nameof(action));
        _captureAction = action;
        Write("capture-observer-armed", new JsonObject { ["action"] = action, ["sentinelTag"] = _observations.Tag(_captureSentinel) });
    }

    /// <summary>Registers observation/removal before binding input, retaining exact panel/source identity in every callback.</summary>
    /// <param name="viewport">Actual newly adopted native host.</param>
    /// <param name="generation">Exact slot source operation generation.</param>
    private void AttachNativeObservers(NativeViewport viewport, long generation)
    {
        var panel = viewport.Panel;
        PointerEventHandler pressed = (sender, args) => ObservePointer("pressed", viewport, generation, args);
        PointerEventHandler moved = (sender, args) => ObservePointer("moved", viewport, generation, args);
        PointerEventHandler released = (sender, args) => ObservePointer("released", viewport, generation, args);
        PointerEventHandler wheel = (sender, args) => ObservePointer("wheel", viewport, generation, args);
        PointerEventHandler canceled = (sender, args) => ObservePointer("canceled", viewport, generation, args);
        PointerEventHandler lost = (sender, args) => OnCaptureLost(viewport, generation, args);
        TappedEventHandler tapped = (sender, args) =>
        {
            if (!Current(viewport, generation)) return;
            Write("raw-tapped", new JsonObject { ["handled"] = args.Handled, ["clicks"] = _clicks,
                ["qualification"] = "Observed only; raw tap never feeds inspection." });
        };
        AddObserver(panel, UIElement.PointerPressedEvent, pressed);
        AddObserver(panel, UIElement.PointerMovedEvent, moved);
        AddObserver(panel, UIElement.PointerReleasedEvent, released);
        AddObserver(panel, UIElement.PointerWheelChangedEvent, wheel);
        AddObserver(panel, UIElement.PointerCanceledEvent, canceled);
        AddObserver(panel, UIElement.PointerCaptureLostEvent, lost);
        AddObserver(panel, UIElement.TappedEvent, tapped);
    }

    /// <summary>Retains a native routed observer's exact removal before installation.</summary>
    /// <param name="panel">Actual owned panel.</param>
    /// <param name="routedEvent">Actual routed event identifier.</param>
    /// <param name="handler">Exact owned delegate instance.</param>
    private void AddObserver(SwapChainPanel panel, RoutedEvent routedEvent, object handler)
    {
        _nativeObservers.Add(() => panel.RemoveHandler(routedEvent, handler), "camera gallery native observer");
        panel.AddHandler(routedEvent, handler, handledEventsToo: true);
    }

    /// <summary>Records actual mouse measurements and queues post-dispatch observation without altering input or drawing.</summary>
    /// <param name="kind">Actual native event kind.</param>
    /// <param name="viewport">Original observed host.</param>
    /// <param name="generation">Original source generation.</param>
    /// <param name="args">Actual pointer event.</param>
    private void ObservePointer(string kind, NativeViewport viewport, long generation, PointerRoutedEventArgs args)
    {
        if (!Current(viewport, generation)) return;
        TaskCompletionSource? queued = null;
        try
        {
            var point = args.GetCurrentPoint(viewport.Panel);
            var sequence = ++_pointerSequence;
            var properties = point.Properties;
            var snapshot = View.Snapshot;
            Write("pointer", new JsonObject { ["pointerSequence"] = sequence, ["kind"] = kind,
                ["pointer"] = args.Pointer.PointerId, ["device"] = args.Pointer.PointerDeviceType.ToString(),
                ["nativeTimestamp"] = point.Timestamp,
                ["x"] = point.Position.X, ["y"] = point.Position.Y, ["left"] = properties.IsLeftButtonPressed,
                ["right"] = properties.IsRightButtonPressed, ["middle"] = properties.IsMiddleButtonPressed,
                ["modifiers"] = args.KeyModifiers.ToString(), ["wheelDelta"] = properties.MouseWheelDelta,
                ["horizontalWheel"] = properties.IsHorizontalMouseWheel, ["handled"] = args.Handled,
                ["captures"] = viewport.Panel.PointerCaptures?.Count ?? 0, ["dipWidth"] = viewport.Panel.ActualWidth,
                ["dipHeight"] = viewport.Panel.ActualHeight, ["pixelWidth"] = viewport.Session?.Surface?.PixelWidth,
                ["pixelHeight"] = viewport.Session?.Surface?.PixelHeight, ["viewportTag"] = _observations.Tag(viewport),
                ["surfaceTag"] = _observations.Tag(viewport.Session?.Surface), ["request"] = snapshot.RequestIdentity,
                ["stateAtEvent"] = snapshot.State.ToString(), ["sampleRevisionAtEvent"] = snapshot.SampleRevision,
                ["presentedRevisionAtEvent"] = snapshot.PresentedRevision,
                ["cameraAcknowledgedAtEvent"] = snapshot.PresentedCamera is not null,
                ["bindingAtEvent"] = SceneBufferProbeReadback.Field<long>(Input, "_binding") });
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            queued = completion;
            _operations.Add(completion.Task);
            if (!View.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    Write("pointer-processed", new JsonObject { ["pointerSequence"] = sequence,
                        ["originalDomainCurrent"] = Current(viewport, generation), ["observed"] = State() });
                    if (!_closing) _changed();
                }
                catch (Exception failure) { _report(failure); }
                finally { completion.TrySetResult(); }
            }))
            {
                var failure = new InvalidOperationException("The actual dispatcher declined pointer completion observation.");
                completion.TrySetException(failure);
                throw failure;
            }
        }
        catch (Exception failure) { queued?.TrySetException(failure); _report(failure); }
    }

    /// <summary>Executes a one-shot observer through the actual native projection, preserving exact exceptions and reentry outcomes.</summary>
    /// <param name="viewport">Original native host.</param>
    /// <param name="generation">Original source generation.</param>
    /// <param name="args">Actual capture-loss event.</param>
    private void OnCaptureLost(NativeViewport viewport, long generation, PointerRoutedEventArgs args)
    {
        ObservePointer("capture-lost", viewport, generation, args);
        if (Current(viewport, generation)) CaptureLostObserved?.Invoke(this, EventArgs.Empty);
        if (!Current(viewport, generation) || _captureAction is not { } action) return;
        _captureAction = null;
        Write("capture-observer-entered", new JsonObject { ["action"] = action,
            ["request"] = View.Snapshot.RequestIdentity, ["sentinelTag"] = _observations.Tag(_captureSentinel) });
        if (action == "throw") throw _captureSentinel;
        try
        {
            if (action == "appearance") ExternalCamera();
            else Replace();
            Write("capture-observer-returned", new JsonObject { ["action"] = action, ["observed"] = State() });
        }
        catch (Exception failure)
        {
            Write("capture-observer-command-failed", new JsonObject { ["action"] = action, ["exception"] = failure.ToString() });
            _report(failure);
        }
    }

    /// <summary>Copies each accepted public click and its real Core ray without calculating expected results.</summary>
    /// <param name="sender">Actual registered input.</param>
    /// <param name="args">Actual presented source/camera packet.</param>
    private void OnClick(object? sender, NativeSceneCameraClickEventArgs args)
    {
        try
        {
            _clicks++;
            var camera = args.Snapshot.PresentedCamera ?? throw new InvalidOperationException("An accepted click lacks its actual camera.");
            Write("click", new JsonObject { ["click"] = _clicks, ["x"] = (double)args.Position.X, ["y"] = (double)args.Position.Y,
                ["request"] = args.Snapshot.RequestIdentity, ["documentTag"] = _observations.Tag(args.Snapshot.Document),
                ["revision"] = args.Snapshot.SampleRevision, ["presentedRevision"] = args.Snapshot.PresentedRevision,
                ["presentationGeneration"] = args.Snapshot.PresentationGeneration, ["cameraTag"] = _observations.Tag(camera),
                ["camera"] = SceneCameraGalleryObservation.Frame(camera),
                ["ray"] = SceneCameraGalleryObservation.Ray(camera.CreateRay(args.Position)) });
        }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Observes actual desired camera changes and preserves callback assertion failures outside production containment.</summary>
    /// <param name="sender">Actual input.</param>
    /// <param name="args">Queued production state notification.</param>
    private void OnInputChanged(object? sender, EventArgs args)
    {
        try { if (_closing) return; _bindState = Input.State ?? _bindState; Write("input-state", State()); _changed(); }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Observes real native acknowledgement and natural playback progression without a fixture clock.</summary>
    /// <param name="sender">Actual public view.</param>
    /// <param name="args">Queued production state notification.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        try { if (_closing) return; Write("view-state", State()); _changed(); }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Rejects stale native observation callbacks by actual view/host and source operation identity.</summary>
    /// <param name="viewport">Captured original native host.</param>
    /// <param name="generation">Captured original source operation generation.</param>
    /// <returns>Whether the callback still belongs to the adopted view.</returns>
    private bool Current(NativeViewport viewport, long generation) => !_closing && generation == _generation && ReferenceEquals(View.Content, viewport);

    /// <summary>Builds a current observation and exact source-release ledger, without claiming command completion.</summary>
    /// <returns>Owned JSON state for the actual selected slot.</returns>
    internal JsonObject State()
    {
        var state = _observations.View(View, Input);
        state["slot"] = Name; state["clicks"] = _clicks; state["pendingOperations"] = PendingOperations;
        state["sourceTag"] = _observations.Tag(_source); state["sourceTokenTag"] = _observations.Tag(_sourceToken);
        state["bindingTokenTag"] = _observations.Tag(_bindingToken); state["generation"] = _generation;
        state["allSourcesReleased"] = AllSourcesReleased; state["viewRetired"] = ViewRetired;
        state["captureSentinelInInputFailure"] = ContainsCaptureSentinel(Input.Failure);
        state["captureSentinelInViewFailure"] = ContainsCaptureSentinel(View.Snapshot.Failure);
        var sources = new JsonArray();
        foreach (var source in _sources) sources.Add(new JsonObject { ["name"] = source.Name,
            ["ownerTag"] = _observations.Tag(source), ["documentTag"] = _observations.Tag(source.Document),
            ["acquisitions"] = source.Acquisitions, ["transferred"] = source.Transferred,
            ["released"] = source.Released, ["disposeCalls"] = source.DisposeCalls });
        state["sources"] = sources;
        return state;
    }

    /// <summary>Checks actual exception reference identity without inferring it from serialized text or labels.</summary>
    /// <param name="failure">An actual input/view error graph.</param>
    /// <returns>Whether it retains the exact deliberately thrown native callback sentinel.</returns>
    private bool ContainsCaptureSentinel(Exception? failure)
    {
        if (failure is null) return false;
        var pending = new Stack<Exception>();
        var seen = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        pending.Push(failure);
        while (pending.TryPop(out var current))
        {
            if (!seen.Add(current)) continue;
            if (ReferenceEquals(current, _captureSentinel)) return true;
            if (current is AggregateException aggregate)
                foreach (var inner in aggregate.InnerExceptions) pending.Push(inner);
            else if (current.InnerException is { } inner) pending.Push(inner);
        }
        return false;
    }

    /// <summary>Appends a slot-qualified event through the existing failure-counted writer.</summary>
    /// <param name="name">Event name.</param>
    /// <param name="details">Owned event fields.</param>
    private void Write(string name, JsonObject details) { details["slot"] = Name; _trace.Write(name, details); }

    /// <summary>Publishes shutdown before callbacks and starts every actual source/native drain despite input cleanup failures.</summary>
    /// <returns>The same retained shutdown operation on repeated calls.</returns>
    public ValueTask DisposeAsync()
    {
        if (_shutdown is not null) return new ValueTask(_shutdown);
        _closing = true; _generation++;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _shutdown = completion.Task;
        _ = ShutdownAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Drains input first and the native/source graph even after a failure, retaining incomplete prerequisites.</summary>
    /// <param name="completion">Published shutdown completion.</param>
    private async Task ShutdownAsync(TaskCompletionSource completion)
    {
        var failures = new List<Exception>();
        try
        {
            try { Write("slot-shutdown-begin", State()); } catch (Exception failure) { failures.Add(failure); }
            try { Input.Dispose(); } catch (Exception failure) { failures.Add(failure); }
            try { Write("after-input-dispose", State()); } catch (Exception failure) { failures.Add(failure); }
            Task retirement;
            try { retirement = View.DisposeAsync().AsTask(); }
            catch (Exception failure) { retirement = Task.FromException(failure); }
            foreach (var token in _tokens) try { token.Cancel(); } catch (Exception failure) { failures.Add(failure); }
            foreach (var operation in _operations) try { await operation; } catch (Exception failure) { failures.Add(failure); }
            try { await retirement; ViewRetired = true; } catch (Exception failure) { failures.Add(failure); }
            try { _nativeObservers.Dispose(); } catch (Exception failure) { failures.Add(failure); }
            Input.StateChanged -= OnInputChanged; Input.ClickRequested -= OnClick; View.StateChanged -= OnViewChanged;
            foreach (var token in _tokens) try { token.Dispose(); } catch (Exception failure) { failures.Add(failure); }
            try { Write("slot-shutdown-drained", State()); } catch (Exception failure) { failures.Add(failure); }
            if (failures.Count != 0) throw new AggregateException("Camera slot cleanup failed.", failures);
            completion.TrySetResult();
        }
        catch (Exception failure) { completion.TrySetException(failure); }
    }
}
