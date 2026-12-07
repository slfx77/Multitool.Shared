using System.Diagnostics;
using System.Numerics;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Runs actual public native scene controls with owned source latches and independently checked GPU captures.</summary>
internal sealed class SceneViewProbe : IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly string _mode;
    private readonly Direct3D12Graphics _graphics;
    private readonly RetiredResourceDisposal _native = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly List<NativeSceneView> _views = [];
    private readonly List<NativeViewportSession> _sessions = [];
    private readonly List<(NativeSceneView View, long Token)> _tracking = [];
    private readonly List<SceneViewProbeSource> _sources = [];
    private readonly List<CancellationTokenSource> _tokens = [];
    private readonly List<Task> _operations = [];
    private readonly HashSet<Exception> _expected = new(ReferenceEqualityComparer.Instance);
    private readonly JsonArray _checks = [];
    private readonly JsonArray _captures = [];
    private SceneViewProbeCapture? _capture;
    private SceneViewProbePreparation? _preparation;
    private NativeSceneView? _main;
    private Task? _run;
    private Task? _disposal;
    private bool _stopping;
    private bool _disposed;
    private int _observedExpected;
    private int _stateNotifications;

    /// <summary>Whether every native prerequisite and source retirement check has completed.</summary>
    internal bool IsDisposed => _disposed;

    /// <summary>Publishes the shared native owner before allocating any device or scene.</summary>
    /// <param name="trace">Window-owned trace retained through cleanup.</param>
    /// <param name="output">Fresh evidence directory.</param>
    /// <param name="mode">Presentation, ownership, callbacks, preparation or adoption; each mode runs in a distinct process.</param>
    internal SceneViewProbe(NativeViewportProbeTrace trace, string output, string mode)
    {
        if (mode is not ("presentation" or "ownership" or "callbacks" or "preparation" or "adoption")) throw new ArgumentException("Unknown scene-view probe mode.", nameof(mode));
        _trace = trace; _output = output; _mode = mode;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _native.Add(_graphics, "window native graphics", 3);
    }

    /// <summary>Gets the exact main view already retained by this owner.</summary>
    internal NativeSceneView Main => _main ?? throw new InvalidOperationException("Main view is not initialized.");
    /// <summary>Gets the window-owned trace for synchronous fixture callbacks.</summary>
    internal NativeViewportProbeTrace Trace => _trace;
    /// <summary>Gets the actual window device identity for failed-preparation allocation comparisons.</summary>
    internal long NativeDeviceIdentity => _graphics.Device?.Identity ?? 0;
    /// <summary>Gets actual retained shared-device lease count.</summary>
    internal int NativeLeaseCount => _graphics.LeaseCount;
    /// <summary>Gets the window device's pipeline-library counts, or zeros before the device exists.</summary>
    internal ShaderPipelineLibraryStatistics PipelineLibraryStatistics => _graphics.Device?.PipelineLibrary?.Statistics ?? default;
    /// <summary>Gets all scene sessions observed at native mounting, including subsequently retired ones.</summary>
    internal int NativeSessionCount => _sessions.Count;
    /// <summary>Retains an already started actual source/control operation for the final drain.</summary>
    /// <param name="operation">Complete production operation.</param>
    internal void Track(Task operation) => _operations.Add(operation);
    /// <summary>Registers an exact deliberately thrown callback object before invoking native code.</summary>
    /// <param name="failure">Exact fixture failure identity.</param>
    internal void Expect(Exception failure) => _expected.Add(failure);

    /// <summary>Gets actual source/native ownership observations without claiming external byte acceptance.</summary>
    internal JsonObject State
    {
        get
        {
            var sources = new JsonArray();
            foreach (var source in _sources) sources.Add(new JsonObject
            { ["name"] = source.Name, ["acquisitions"] = source.Acquisitions, ["releases"] = source.Releases,
                ["released"] = source.Released, ["expectedRetainedFailure"] = source.ExpectedFailure is not null });
            return new JsonObject { ["mode"] = _mode, ["device"] = _graphics.Device?.Identity ?? 0,
                ["leases"] = _graphics.LeaseCount, ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
                ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0, ["checks"] = _checks.DeepClone(),
                ["captures"] = _captures.Count, ["sources"] = sources, ["expectedErrorsObserved"] = _observedExpected,
                ["stateNotifications"] = _stateNotifications, ["disposed"] = _disposed,
                ["preparationSources"] = _preparation?.Sources };
        }
    }

    /// <summary>Publishes the entire run before invoking any source factory or native callback.</summary>
    /// <param name="main">Mounted main view holder.</param>
    /// <param name="secondary">Mounted independent source/callback holder.</param>
    /// <param name="copy">Actual native copy-submission panel.</param>
    /// <returns>The same bounded run for repeated button invocations.</returns>
    internal Task RunAsync(Border main, Border secondary, SwapChainPanel copy)
    {
        if (_run is not null) return _run;
        ObjectDisposedException.ThrowIf(_stopping, this);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        _ = RunObservedAsync(main, secondary, copy, completion);
        return completion.Task;
    }

    /// <summary>Runs one isolated mode and preserves every assertion/output before completing its published marker.</summary>
    /// <param name="main">Main retained control holder.</param>
    /// <param name="secondary">Separate source test holder.</param>
    /// <param name="copy">Mounted copy panel.</param>
    /// <param name="completion">Already published completion.</param>
    private async Task RunObservedAsync(Border main, Border secondary, SwapChainPanel copy, TaskCompletionSource completion)
    {
        try
        {
            var lease = _graphics.ForPanel(copy, "scene-view-copy").Acquire();
            _native.Add(lease, "copy graphics lease", 2);
            var surface = (Direct3D12Surface)lease.CreateSurface(64, 64);
            _native.Add(surface, "copy surface", 1);
            _capture = new SceneViewProbeCapture(surface, _trace, _output);
            _native.Add(_capture, "control readbacks");
            _main = NewView(main);
            var source = NewSource("main");
            Require(await OpenAsync(_main, source), "main source attached");
            await SizeAsync(_main, 256);
            await PresentedAsync(_main, source);
            Capture(_main, "initial", "small-a");
            if (_mode == "presentation")
            {
                await new SceneViewProbePresentation(this).RunAsync(main, source);
                await new SceneViewProbeTimeline(this).RunAsync(secondary);
            }
            else if (_mode == "ownership") await new SceneViewProbeOwnership(this).RunAsync(secondary);
            else if (_mode == "callbacks") await new SceneViewProbeCallbacks(this).RunAsync(secondary);
            else if (_mode == "adoption") await new SceneViewProbeAdoption(this).RunAsync(secondary);
            else
            {
                _preparation = new SceneViewProbePreparation(this);
                await _preparation.RunAsync(secondary);
            }
            Require(_stateNotifications > 0, "actual queued public state notifications observed");
            WriteJson("captures.json", new JsonObject { ["mode"] = _mode,
                ["casesSha256"] = SceneAtomicProbeInputs.CasesSha256,
                ["expectationsSha256"] = SceneAtomicProbeInputs.ExpectationsSha256,
                ["attributesSha256"] = SceneAtomicProbeInputs.AttributesSha256, ["captures"] = _captures.DeepClone() });
            WriteJson("checks.json", new JsonObject { ["mode"] = _mode, ["checks"] = _checks.DeepClone() });
            _trace.Write("suite-passed", State);
            completion.SetResult();
        }
        catch (Exception failure)
        {
            try { WriteJson("failed-checks.json", new JsonObject { ["mode"] = _mode, ["checks"] = _checks.DeepClone(), ["error"] = failure.ToString() }); }
            catch (Exception evidenceFailure) { failure = new AggregateException(failure, evidenceFailure); }
            completion.SetException(failure);
        }
    }

    /// <summary>Creates and registers a retained public control before configuring or mounting it.</summary>
    /// <param name="holder">Actual window-owned visual slot.</param>
    /// <returns>The new public native scene control.</returns>
    internal NativeSceneView NewView(Border holder)
    {
        _lifetime.Token.ThrowIfCancellationRequested();
        var view = new NativeSceneView { Width = 256, Height = 128,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        _views.Add(view);
        view.StateChanged += OnViewStateChanged;
        var token = view.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (sender, _) =>
        {
            if (((NativeSceneView)sender).Content is NativeViewport { Session: { } session } && !_sessions.Contains(session))
                _sessions.Add(session);
        });
        _tracking.Add((view, token));
        view.Configure(_graphics);
        holder.Child = view;
        return view;
    }

    /// <summary>Registers a pure fixture source description before any factory invocation acquires its logical lease.</summary>
    /// <param name="name">Unique actual fixture identity.</param>
    /// <param name="holdAcquisition">Whether acquisition waits for an explicit release.</param>
    /// <param name="holdRelease">Whether source cleanup waits for an explicit release.</param>
    /// <param name="failure">Exact expected cleanup failure.</param>
    /// <param name="documentFactory">Optional fresh document producer for a separately bounded source fixture.</param>
    /// <returns>The tracked source owner.</returns>
    internal SceneViewProbeSource NewSource(string name, bool holdAcquisition = false, bool holdRelease = false,
        Exception? failure = null, Func<ModelDocument>? documentFactory = null)
    {
        _lifetime.Token.ThrowIfCancellationRequested();
        var source = new SceneViewProbeSource(name, holdAcquisition, holdRelease, failure, documentFactory);
        _sources.Add(source);
        return source;
    }

    /// <summary>Owns a source-lifetime token until every real request has retired.</summary>
    /// <returns>A fresh caller-owned token source.</returns>
    internal CancellationTokenSource NewToken()
    { var token = new CancellationTokenSource(); _tokens.Add(token); return token; }

    /// <summary>Invokes the actual public factory/preparation route and remembers its complete operation for shutdown.</summary>
    /// <param name="view">Actual public scene view.</param>
    /// <param name="source">Tracked input factory/source owner.</param>
    /// <param name="token">Actual request lifetime.</param>
    /// <returns>The production ReplaceAsync task.</returns>
    internal Task<bool> OpenAsync(NativeSceneView view, SceneViewProbeSource source, CancellationToken token = default)
    {
        var operation = view.ReplaceAsync(source.AcquireAsync, new NativeScenePreparationOptions(64 * 1024 * 1024, 1024 * 1024, 0),
            Appearance(), new NativeSceneLimits(64 * 1024 * 1024, 1024 * 1024, 16 * 1024 * 1024), token);
        _operations.Add(operation);
        return operation;
    }

    /// <summary>Creates the explicit dyadic camera and constant-axis lighting profile used by the frozen oracle.</summary>
    /// <param name="eyeX">Eye translation, zero or one quarter.</param>
    /// <returns>Actual public appearance options; expected pixels are calculated separately.</returns>
    internal static NativeSceneAppearance Appearance(float eyeX = 0) => new(
        new CameraPose(new Vector3(eyeX, 0, 2), -Vector3.UnitZ, Vector3.UnitY), CameraLens.Orthographic(2, 1, 3),
        Vector3.Zero, Vector3.UnitX, .5f, new Vector3(.25f));

    /// <summary>Waits for real physical layout without hiding or pausing the scene.</summary>
    /// <param name="view">The actual control whose size changes.</param>
    /// <param name="width">Frozen desired physical width.</param>
    internal async Task SizeAsync(NativeSceneView view, uint width)
    {
        var viewport = SceneViewProbeCapture.Viewport(view);
        await WaitAsync(() => viewport.IsMounted, "actual viewport mounted");
        view.Width = width / viewport.Panel.CompositionScaleX;
        view.Height = 128 / viewport.Panel.CompositionScaleY;
        await WaitAsync(() => viewport.Session?.Surface is { } surface && surface.PixelWidth == width && surface.PixelHeight == 128,
            "actual exact physical surface");
    }

    /// <summary>Requires automatic composition presentation matching this exact source, not merely a successful attachment task.</summary>
    /// <param name="view">Actual current view.</param>
    /// <param name="source">Exact expected fixture source.</param>
    internal async Task PresentedAsync(NativeSceneView view, SceneViewProbeSource source)
    {
        await WaitAsync(() => view.Snapshot.State == NativeSceneViewState.Presented, "natural current Present");
        var snapshot = view.Snapshot;
        Require(ReferenceEquals(snapshot.Document, source.Document) && snapshot.SceneIndex == 0 &&
            snapshot.SampleRevision > 0 && snapshot.PresentedRevision == snapshot.SampleRevision && snapshot.PresentedCamera is not null,
            source.Name + " exact document and natural presented revision");
    }

    /// <summary>Runs an actual synchronous target/attribute copy and registers its immutable metadata.</summary>
    /// <param name="view">Actual public view.</param>
    /// <param name="phase">Unique output identity.</param>
    /// <param name="oracle">Pre-existing frozen case.</param>
    /// <param name="timestamp">Optional real-clock deterministic boundary.</param>
    internal void Capture(NativeSceneView view, string phase, string oracle, long? timestamp = null) =>
        _captures.Add(_capture!.Capture(view, phase, oracle, timestamp, timestamp.HasValue));

    /// <summary>Polls only actual UI state with a bounded failure deadline; elapsed time is never a success condition.</summary>
    /// <param name="condition">Read-only owner-thread condition.</param>
    /// <param name="name">Diagnostic timeout boundary.</param>
    internal async Task WaitAsync(Func<bool> condition, string name)
    {
        var started = Stopwatch.GetTimestamp();
        while (!condition())
        {
            _lifetime.Token.ThrowIfCancellationRequested();
            if (Stopwatch.GetElapsedTime(started) > TimeSpan.FromSeconds(15)) throw new TimeoutException(name);
            await Task.Delay(10, _lifetime.Token);
        }
    }

    /// <summary>Counts delivery only; assertions thrown inside contained production observers would not fail the gate.</summary>
    /// <param name="sender">Exact observed public view.</param>
    /// <param name="args">Actual queued state notification.</param>
    private void OnViewStateChanged(object? sender, EventArgs args) => _stateNotifications++;

    /// <summary>Records a decisive assertion outside exception-contained production callbacks.</summary>
    /// <param name="condition">Actual observed result.</param>
    /// <param name="name">Stable assertion identity.</param>
    internal void Require(bool condition, string name)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = condition });
        _trace.Write("check", new JsonObject { ["name"] = name, ["passed"] = condition });
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Writes a fresh immutable structured artifact without overwriting prior observations.</summary>
    /// <param name="name">Unique file name.</param>
    /// <param name="value">Owned metadata.</param>
    private void WriteJson(string name, JsonObject value)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(value.ToJsonString());
    }

    /// <summary>Matches only exact predeclared fixture leaves, retaining typed source-owner identity.</summary>
    /// <param name="failure">Actual observed exception graph.</param>
    /// <returns>True only when every leaf is an exact known fixture error.</returns>
    private bool IsExpected(Exception failure)
    {
        if (_expected.Contains(failure)) return true;
        if (_preparation?.IsExpected(failure) == true) return true;
        if (failure is NativeSceneCleanupException cleanup)
            return cleanup.PreparationFailure is null && _sources.Any(source => ReferenceEquals(source, cleanup.SourceOwner) &&
                source.ExpectedFailure is not null && ReferenceEquals(source.ExpectedFailure, cleanup.CleanupFailure));
        return failure is AggregateException { InnerExceptions.Count: > 0 } aggregate && aggregate.InnerExceptions.All(IsExpected);
    }

    /// <summary>Requires a real expected failure without allowing absence or unrelated errors to pass.</summary>
    /// <param name="operation">Already registered complete operation.</param>
    /// <param name="name">Expected-failure boundary.</param>
    internal async Task ExpectFailureAsync(Task operation, string name)
    {
        Exception? observed = null;
        try { await operation; }
        catch (Exception failure) { observed = failure; }
        Require(observed is not null && IsExpected(observed), name);
        _observedExpected++;
        _trace.Write("expected-failure", new JsonObject { ["name"] = name, ["error"] = observed!.ToString() });
    }

    /// <summary>Publishes mounted retirement before canceling waits or invoking source callbacks.</summary>
    /// <returns>The same owned cleanup operation.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _stopping = true;
        _ = DisposeObservedAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Drains every actual source/view task, proves native retirement, and distinguishes deliberately retained managed failures.</summary>
    /// <param name="completion">Already published final owner marker.</param>
    private async Task DisposeObservedAsync(TaskCompletionSource completion)
    {
        var failures = new List<Exception>();
        try
        {
            try { _lifetime.Cancel(); }
            catch (Exception failure) { failures.Add(failure); }
            foreach (var source in _sources) { source.ReleaseAcquisition(); source.ReleaseDisposal(); }
            _preparation?.ReleaseAll();
            var retiring = _views.Select(view => view.DisposeAsync().AsTask()).ToArray();
            if (_run is not null) { try { await _run; } catch (Exception failure) { _trace.Write("run-drained", new JsonObject { ["error"] = failure.ToString() }); } }
            foreach (var operation in retiring.Concat(_operations))
            {
                try { await operation; }
                catch (Exception failure) { if (!IsExpected(failure)) failures.Add(failure); else _observedExpected++; }
            }
            foreach (var session in _sessions)
                if (!session.IsRetired || session.IsOperating || session.CleanupPending || session.RetirementPending || session.Surface is not null || session.Graphics is not null)
                    throw new InvalidOperationException("A native view graph remains retained; graphics prerequisites cannot retire.");
            if (_graphics.Device is { } device && device.EstablishRetirement(out var error) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("Readback/copy resources lack GPU retirement proof.", error);
            foreach (var (view, token) in _tracking)
            {
                view.StateChanged -= OnViewStateChanged;
                try { view.UnregisterPropertyChangedCallback(ContentControl.ContentProperty, token); }
                catch (Exception failure) { failures.Add(failure); }
            }
            _native.Dispose();
            foreach (var token in _tokens) token.Dispose();
            _lifetime.Dispose();
            Require(_graphics.LeaseCount == 0 && _graphics.Device is null, "final native leases and window device released");
            Require(_sources.All(source => source.Acquisitions == 0 || source.Releases == 1 &&
                (source.ExpectedFailure is null ? source.Released : !source.Released)), "successful sources released once and exact failed sources retained");
            _preparation?.VerifyShutdown();
            _disposed = true;
            WriteJson("cleanup.json", State);
            if (failures.Count != 0) throw new AggregateException("Unexpected source/view cleanup failure.", failures);
            completion.SetResult();
        }
        catch (Exception failure) { completion.SetException(failure); }
    }
}
