using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Coordinates fixed absolute samples through actual NativeViewport controls, with no playback or alternate rendering policy.</summary>
internal sealed class SceneAtomicProbe : IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly Direct3D12Graphics _graphics;
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly JsonArray _captures = [];
    private readonly JsonArray _checks = [];
    private NativeViewport? _host;
    private SceneAtomicProbeRenderer? _renderer;
    private SceneSampleEvaluator? _evaluator;
    private SceneSampleWorkspace? _samples;
    private Direct3D12Surface? _sibling;
    private Task? _run;
    private Task? _disposal;
    private bool _disposed;
    private int _nativeFailures;

    /// <summary>Registers the graphics owner before any actual device acquisition.</summary>
    /// <param name="trace">Contained evidence sink retained through mounted cleanup.</param>
    /// <param name="output">Fresh probe evidence directory.</param>
    internal SceneAtomicProbe(NativeViewportProbeTrace trace, string output)
    {
        _trace = trace; _output = output;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _cleanup.Add(_graphics, "graphics owner", 3);
    }

    /// <summary>Gets only actual progress; pixel/attribute validation remains external.</summary>
    internal JsonObject State => new()
    {
        ["device"] = _graphics.Device?.Identity ?? 0, ["adapter"] = _graphics.Device?.Adapter,
        ["leases"] = _graphics.LeaseCount, ["captures"] = _captures.Count, ["disposed"] = _disposed,
        ["revision"] = _samples?.Revision ?? 0, ["checks"] = _checks.DeepClone(),
        ["nativeFailures"] = _nativeFailures,
        ["hostMounted"] = _host?.IsMounted == true, ["generation"] = _host?.Session?.Generation ?? 0,
        ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
        ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0
    };

    /// <summary>Publishes the sole run task before any asynchronous preparation can yield.</summary>
    /// <param name="holder">Mounted container used for real visual unmount/remount.</param>
    /// <param name="siblingPanel">Mounted independent native copy surface panel.</param>
    /// <returns>The retained operation including native presentation and observer drainage.</returns>
    internal Task RunAsync(Border holder, SwapChainPanel siblingPanel)
    {
        if (_run is not null || _disposal is not null) throw new InvalidOperationException("Atomic probe is one-shot.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        _ = RunObservedAsync(holder, siblingPanel, completion);
        return _run;
    }

    /// <summary>Settles the published run task after the full operation returns or fails.</summary>
    /// <param name="holder">Actual host container.</param>
    /// <param name="siblingPanel">Actual copy panel.</param>
    /// <param name="completion">Already retained completion marker.</param>
    private async Task RunObservedAsync(Border holder, SwapChainPanel siblingPanel, TaskCompletionSource completion)
    {
        try { await RunCoreAsync(holder, siblingPanel); completion.SetResult(); }
        catch (Exception error) { completion.SetException(error); }
    }

    /// <summary>Runs fixed source-indexed cases and actual mounted transitions without any expected pixel computation.</summary>
    /// <param name="holder">NativeViewport's mounted container.</param>
    /// <param name="siblingPanel">Independent mounted copy panel.</param>
    private async Task RunCoreAsync(Border holder, SwapChainPanel siblingPanel)
    {
        var token = _lifetime.Token;
        var copyLease = _graphics.ForPanel(siblingPanel, "atomic-copy").Acquire();
        _cleanup.Add(copyLease, "copy lease", 2);
        _sibling = (Direct3D12Surface)copyLease.CreateSurface(128, 128);
        _cleanup.Add(_sibling, "copy surface", 1);
        await PrepareAsync(holder, large: false, token);
        await CaptureAsync("small-a", token);
        var firstPose = _samples!.Pose;
        Require(_samples.Revision == 1 && firstPose.Version == 1, "A1 begins with first EvaluateClip on fresh workspace");
        _evaluator!.EvaluateClip(_samples, 0, 1, token);
        Require(_samples.Revision == 2 && _samples.Pose.Version == 1 && !ReferenceEquals(firstPose, _samples.Pose),
            "B1 has new global revision while both pair-local pose versions are one");
        await CaptureAsync("small-b", token);
        _evaluator.EvaluateRest(_samples, token);
        Require(_samples.Revision == 3 && ReferenceEquals(firstPose, _samples.Pose) && _samples.Pose.Version == 2,
            "rest returns through first pair with revision3 and local version2");
        await CaptureAsync("small-rest", token);
        var retainedPose = _samples.Pose;
        var retainedNormals = _samples.Normals;
        var overflow = false;
        try { _evaluator.EvaluateClip(_samples, 1, 1, token); }
        catch (ArithmeticException) { overflow = true; }
        Require(overflow && _samples.Revision == 3 && ReferenceEquals(retainedPose, _samples.Pose) &&
            ReferenceEquals(retainedNormals, _samples.Normals), "actual finite-authored deformation failure retains complete sample");
        await CaptureAsync("small-failure", token);
        _renderer!.SetCamera(256, .25f);
        await CaptureAsync("small-eye", token);
        await ResizeAsync(512, .25f, token);
        await CaptureAsync("small-wide", token);
        await ResizeAsync(256, 0, token);
        await CaptureAsync("small-restored", token);
        var session = _host!.Session!;
        var graphics = session.Graphics;
        var surface = session.Surface;
        var generation = session.Generation;
        holder.Child = null;
        await WaitAsync(() => !_host.IsMounted && session.Surface is null, "real unmount surface release", token);
        Require(!session.HasPresentedFrame && ReferenceEquals(session.Graphics, graphics) && session.IsInitialized &&
            session.Generation > generation, "actual unmount resets generation and retains renderer/device lease");
        var remount = _renderer.Arm("small-remount");
        holder.Child = _host;
        var remountedCapture = await remount.WaitAsync(TimeSpan.FromSeconds(20), token);
        VerifyCapture(remountedCapture);
        _captures.Add(remountedCapture);
        Require(_host.IsMounted && ReferenceEquals(session, _host.Session) && ReferenceEquals(graphics, session.Graphics) &&
            !ReferenceEquals(surface, session.Surface) && session.HasPresentedFrame && _samples.Revision == 3,
            "same native host remount presents current sample on a newly owned surface");
        _host.Dispose();
        holder.Child = null;
        Require(_graphics.LeaseCount == 1, "first scene host retires while copy lease/device remain owned");
        await PrepareAsync(holder, large: true, token);
        await CaptureAsync("large-a", token);
        var phase = await SceneAtomicProbeCancellation.ObserveAsync(_evaluator!, _samples!, token);
        _trace.Write("cancellation-phase", phase);
        WriteJson("cancellation-phase.json", phase);
        Require(phase["phasePassed"]!.GetValue<bool>(), "actual postpose/prenormal cancellation phase observed; scheduler miss is unexercised failure");
        await CaptureAsync("large-cancel", token);
        _evaluator!.EvaluateClip(_samples!, 0, 1, token);
        Require(_samples!.Revision == 2 && _samples.Pose.Version == 2 && _samples.Normals.Version == 1 &&
            _samples.Normals.PoseVersion == 2, "fresh sample recovers after canceled inactive pose without revision alias");
        await CaptureAsync("large-b", token);
        Require(_captures.Count == 11, "all eleven actual target and vertex snapshots retained for external validation");
        Require(_graphics.Device!.Device.DeviceRemovedReason.Success &&
            _graphics.Device.LastCompletedFence >= _graphics.Device.LastSignaledFence,
            "actual device remains healthy after submitted copy fence completion");
        WriteJson("captures.json", new JsonObject { ["casesSha256"] = SceneAtomicProbeInputs.CasesSha256,
            ["expectationsSha256"] = SceneAtomicProbeInputs.ExpectationsSha256,
            ["attributesSha256"] = SceneAtomicProbeInputs.AttributesSha256, ["captures"] = _captures.DeepClone() });
        _trace.Write("suite-passed", State);
    }

    /// <summary>Creates one exact owner domain and the first complete clip sample before actual host configuration.</summary>
    /// <param name="holder">Mounted container for a newly owned NativeViewport.</param>
    /// <param name="large">Whether this is the separate fresh cancellation source.</param>
    /// <param name="token">Probe lifetime cancellation.</param>
    private async Task PrepareAsync(Border holder, bool large, CancellationToken token)
    {
        var document = SceneAtomicProbeInputs.Create(large);
        _evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        _samples = _evaluator.CreateWorkspace(0, 64 * 1024 * 1024, token);
        _evaluator.EvaluateClip(_samples, 0, 0, token);
        var pixels = await SceneTexturePixels.PrepareAsync(_samples.Pose, 1024 * 1024, 0, token);
        token.ThrowIfCancellationRequested();
        // Geometry admits both vertex banks of the large input at SceneGpuVertex.Stride above the original 64 MiB, which
        // refused them once the stride grew to 152 bytes (79.7 MB of vertices).
        const ulong geometryBytes = 64UL * 1024 * 1024 + 2UL * SceneAtomicProbeInputs.LargeVertexCount * SceneGpuVertex.Stride;
        var actual = new SceneRenderer(_samples, pixels, new SceneRenderBudget(geometryBytes,
            1024 * 1024, 16 * 1024 * 1024), SceneAtomicProbeInputs.Parameters(256, 0));
        _renderer = new SceneAtomicProbeRenderer(actual, _samples, _sibling!, _trace, _output);
        _host = new NativeViewport { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Width = 256, Height = 128 };
        _cleanup.Add(_host, "actual scene host");
        _host.Failed += OnHostFailed;
        // The host owns its renderer before any native initialization; inactive presentation avoids unobserved startup frames.
        _host.SetPresentationActive(false);
        _host.Configure(_graphics.ForPanel(_host.Panel, large ? "atomic-large" : "atomic-small"), _renderer);
        holder.Child = _host;
        await WaitAsync(() => _host.IsMounted, "native host mounted", token);
        await ResizeAsync(256, 0, token);
    }

    /// <summary>Arms a snapshot before waking the real static host and verifies its exact acknowledged sample/generation.</summary>
    /// <param name="identifier">Unique frozen phase.</param>
    /// <param name="token">Probe lifetime cancellation while waiting for the native frame.</param>
    private async Task CaptureAsync(string identifier, CancellationToken token)
    {
        if (_nativeFailures != 0) throw new InvalidOperationException("A real native host failure prevents capture admission.");
        var pending = _renderer!.Arm(identifier);
        _host!.SetPresentationActive(true);
        _host.Invalidate();
        var capture = await pending.WaitAsync(TimeSpan.FromSeconds(20), token);
        VerifyCapture(capture);
        _captures.Add(capture);
    }

    /// <summary>Rejects a completed copy unless the real host still acknowledges the exact current sample and generation.</summary>
    /// <param name="capture">Actual immutable target/attribute metadata from the completed renderer callback.</param>
    private void VerifyCapture(JsonObject capture)
    {
        if (_nativeFailures != 0 || _host?.HasPresentedFrame != true)
            throw new InvalidOperationException("Actual current host presentation was not acknowledged.");
        if (capture["revision"]!.GetValue<long>() != _samples!.Revision ||
            capture["presentedRevision"]!.GetValue<long>() != _samples.Revision ||
            capture["geometryRevision"]!.GetValue<long>() != _samples.Revision ||
            capture["generation"]!.GetValue<long>() != _host.Session!.Generation ||
            capture["presentedGeneration"]!.GetValue<long>() != _host.Session.Generation)
            throw new InvalidOperationException("Actual presentation does not acknowledge this exact complete sample/generation.");
    }

    /// <summary>Retains current native failure detail and settles any admitted capture without throwing out of an event.</summary>
    /// <param name="sender">Exact failing viewport.</param>
    /// <param name="args">Observed real native operation and error.</param>
    private void OnHostFailed(object? sender, NativeViewportFailureEventArgs args)
    {
        if (!ReferenceEquals(sender, _host)) return;
        _nativeFailures++;
        _trace.Write("host-failure", new JsonObject { ["operation"] = args.Operation, ["error"] = args.Exception.ToString() });
        _renderer?.FailPending(args.Exception);
    }

    /// <summary>Uses actual panel composition scale to allocate exact physical dimensions before changing the shared camera aspect.</summary>
    /// <param name="width">Frozen physical width.</param>
    /// <param name="eyeX">Frozen world-space eye offset.</param>
    /// <param name="token">Lifetime cancellation while native layout settles.</param>
    private async Task ResizeAsync(uint width, float eyeX, CancellationToken token)
    {
        _host!.SetPresentationActive(false);
        var panel = _host.Panel;
        _host.Width = width / panel.CompositionScaleX;
        _host.Height = 128 / panel.CompositionScaleY;
        await WaitAsync(() => Math.Round(panel.ActualWidth * panel.CompositionScaleX) == width &&
            Math.Round(panel.ActualHeight * panel.CompositionScaleY) == 128, "exact physical host allocation", token);
        _renderer!.SetCamera(width, eyeX);
        _trace.Write("layout", new JsonObject { ["width"] = width, ["height"] = 128,
            ["scaleX"] = panel.CompositionScaleX, ["scaleY"] = panel.CompositionScaleY, ["eyeX"] = eyeX });
    }

    /// <summary>Awaits actual UI state with a bounded timeout, allowing normal native layout callbacks to run.</summary>
    /// <param name="condition">Owner-thread observation without native mutations.</param>
    /// <param name="label">Failure boundary.</param>
    /// <param name="token">Probe lifetime cancellation.</param>
    private static async Task WaitAsync(Func<bool> condition, string label, CancellationToken token)
    {
        var start = Stopwatch.GetTimestamp();
        while (!condition())
        {
            token.ThrowIfCancellationRequested();
            if (Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(10)) throw new TimeoutException(label);
            await Task.Delay(20, token);
        }
    }

    /// <summary>Records only structural facts; external readers determine pixel and attribute acceptance.</summary>
    /// <param name="condition">Actual observed condition.</param>
    /// <param name="name">Stable boundary label.</param>
    private void Require(bool condition, string name)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = condition });
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Writes immutable structured evidence under the fresh owned output directory.</summary>
    /// <param name="name">Unique artifact name.</param>
    /// <param name="value">Owned actual metadata.</param>
    private void WriteJson(string name, JsonObject value)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(value.ToJsonString());
    }

    /// <summary>Publishes cleanup before canceling and draining the run, including the CPU phase observer.</summary>
    /// <returns>The one retained mounted owner-disposal task.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = DisposeObservedAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Retains all prerequisites unless actual retirement is proven, then attempts staged mounted cleanup.</summary>
    /// <param name="completion">Already published disposal marker.</param>
    private async Task DisposeObservedAsync(TaskCompletionSource completion)
    {
        try
        {
            Exception? cancellationFailure = null;
            try { await _lifetime.CancelAsync(); }
            catch (Exception error) { cancellationFailure = error; }
            if (_run is not null)
            {
                try { await _run; }
                catch (Exception error) { _trace.Write("run-drain-failure", new JsonObject { ["error"] = error.ToString() }); }
            }
            if (_graphics.Device is { } device && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("Atomic probe native owners remain retained pending GPU proof.", failure);
            _cleanup.Dispose();
            _lifetime.Dispose(); _disposed = true;
            if (cancellationFailure is not null) throw new AggregateException(cancellationFailure);
            completion.SetResult();
        }
        catch (Exception error) { completion.SetException(error); }
    }
}
