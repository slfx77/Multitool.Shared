using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Qualifies thin transmission with actual production GPU frames, literal pixels and public offscreen parity.</summary>
internal sealed class SceneTransmissionProbe : IAsyncDisposable
{
    private const int Megabyte = 1024 * 1024;
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly Direct3D12Graphics _graphics;
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly JsonArray _checks = [];
    private readonly JsonArray _captures = [];
    private readonly Dictionary<string, byte[]> _pixels = new(StringComparer.Ordinal);
    private NativeSceneCapture? _offscreen;
    private Task? _run;
    private Task? _disposal;
    private int _frames;
    private int _acquisitions;
    private int _releases;
    private bool _finished;
    private bool _disposed;

    /// <summary>Owns managed evidence and graphics prerequisites before mounting or allocating a device.</summary>
    internal SceneTransmissionProbe(NativeViewportProbeTrace trace, string output)
    {
        _trace = trace;
        _output = output;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _cleanup.Add(_graphics, "transmission probe graphics", 3);
    }

    /// <summary>Reports actual native progress, assertions and source retirement.</summary>
    internal JsonObject State => new()
    {
        ["frames"] = _frames, ["captures"] = _captures.Count, ["checks"] = _checks.DeepClone(),
        ["passed"] = _finished && _checks.All(check => check!["passed"]!.GetValue<bool>()),
        ["disposed"] = _disposed, ["leases"] = _graphics.LeaseCount,
        ["device"] = _graphics.Device?.Identity ?? 0,
        ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
        ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0,
        ["sourceAcquisitions"] = _acquisitions, ["sourceReleases"] = _releases
    };

    /// <summary>Publishes the complete one-shot operation before native work can yield.</summary>
    internal Task RunAsync(SwapChainPanel panel)
    {
        if (_run is not null || _disposal is not null) throw new InvalidOperationException("The transmission probe is one-shot.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        _ = RunObservedAsync(panel, completion);
        return _run;
    }

    /// <summary>Captures every authored case and retains a receipt even when preparation or assertions fail.</summary>
    private async Task RunObservedAsync(SwapChainPanel panel, TaskCompletionSource completion)
    {
        Exception? failure = null;
        try
        {
            var token = _cancellation.Token;
            var cases = SceneTransmissionProbeInputs.Create();
            var primary = cases.Single(item => item.Id == "full");
            var graph = SceneGltfBuilder.Build(primary.Document, GltfExportIntent.Interchange, token);
            var glb = GltfExporter.Save(graph, _output, "transmission-primary", cancellationToken: token);
            _trace.Write("fixture-written", new JsonObject { ["path"] = glb, ["caseId"] = primary.Id });
            var lease = (Direct3D12GraphicsLease)_graphics.ForPanel(panel, "transmission-probe").Acquire();
            _cleanup.Add(lease, "transmission probe lease", 2);
            var surface = (Direct3D12Surface)lease.CreateSurface(SceneTransmissionProbeInputs.Width, SceneTransmissionProbeInputs.Height);
            _cleanup.Add(surface, "transmission probe surface", 1);
            foreach (var fixture in cases)
            {
                token.ThrowIfCancellationRequested();
                // Four-sample snapshot alignment plus the resolved mip chain needs more than the old resolved-only allowance.
                var renderer = await PrepareRendererAsync(fixture.Document, lease, 8UL * Megabyte, token);
                var frame = new NativeViewportFrame(_frames + 1, Stopwatch.GetTimestamp(), 0);
                Require(renderer.Render(surface, in frame), fixture.Id + ": production frame presented");
                _frames++;
                var pixels = surface.CapturePresentedFrame(Megabyte, token);
                Require(renderer.PresentedFrames == 1 && renderer.PresentedGeneration == frame.Generation,
                    fixture.Id + ": native renderer acknowledges the requested frame");
                SavePixels(fixture.Id, pixels);
                foreach (var expected in fixture.Pixels) CheckPixel(fixture.Id, pixels, expected);
            }
            await CheckAnimatedMapsAsync(lease, surface, token);
            var overlap = new SceneFrameOverlapProbe(lease, _trace, _output);
            _cleanup.Add(overlap, "stock animated frame overlap probe");
            await overlap.RunAsync(token);
            Require(true, "actual stock scene pose and selection banks retain overlapping submissions");
            CheckComparisons();
            await CheckNativeBudgetAsync(primary.Document, lease, surface, token);
            await CheckMultisampleBudgetAsync(primary.Document, lease, surface, token);
            await CheckOffscreenAsync(primary.Document, token);
            await CheckTransparentBackgroundAsync(token);
            Require(_checks.All(check => check!["passed"]!.GetValue<bool>()), "all transmission pixel and lifetime checks passed");
            _finished = true;
            _trace.Write("suite-passed", State);
        }
        catch (Exception error) { failure = error; }
        try
        {
            WriteJson("transmission.json", new JsonObject
            {
                ["state"] = State, ["captures"] = _captures.DeepClone(), ["failure"] = failure?.ToString(),
                ["width"] = SceneTransmissionProbeInputs.Width, ["height"] = SceneTransmissionProbeInputs.Height,
                ["pixelFormat"] = "BGRA8 sRGB, tightly packed, top-left origin",
                ["oracle"] = "Literal rear geometry colors, independent sRGB constants and separate control scenes; no shader formula replication.",
                ["limitations"] = new JsonArray("Single thin surfaces sample opaque scene color; no volume, thickness or recursive transparent layers.",
                    "Synthetic normalized scenes do not exercise an application's source parser or physical pointer input.")
            });
        }
        catch (Exception error) { failure = failure is null ? error : new AggregateException(failure, error); }
        if (failure is null) completion.TrySetResult();
        else completion.TrySetException(failure);
    }

    /// <summary>Uses the production sample evaluator, image preparation, upload and renderer without alternate drawing logic.</summary>
    private async Task<SceneRenderer> PrepareRendererAsync(ModelDocument document, Direct3D12GraphicsLease lease,
        ulong transmissionBytes, CancellationToken token)
    {
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, Megabyte, token);
        evaluator.EvaluateRest(samples, token);
        return await PrepareRendererAsync(samples, lease, transmissionBytes, token);
    }

    /// <summary>Retains a coherent caller-owned sample pair so later seeks exercise the existing native upload path.</summary>
    /// <param name="samples">The exact source, pose and normal pair updated only between frames.</param>
    /// <param name="lease">The graphics owner retained until every frame and capture finishes.</param>
    /// <param name="transmissionBytes">Combined aligned snapshot allocation allowance.</param>
    /// <param name="token">Cancellation during image preparation.</param>
    /// <returns>A production renderer registered for ordered retirement before initialization.</returns>
    private async Task<SceneRenderer> PrepareRendererAsync(SceneSampleWorkspace samples, Direct3D12GraphicsLease lease,
        ulong transmissionBytes, CancellationToken token)
    {
        var textures = await SceneTexturePixels.PrepareAsync(samples.Pose, Megabyte, Megabyte, token);
        var appearance = SceneTransmissionProbeInputs.Appearance();
        var renderer = new SceneRenderer(samples, textures,
            new SceneRenderBudget(32UL * Megabyte, 4UL * Megabyte, 4UL * Megabyte, TransmissionBytes: transmissionBytes),
            appearance.CreateParameters(appearance.CreateFrame(SceneTransmissionProbeInputs.Width / (float)SceneTransmissionProbeInputs.Height)),
            sampleCount: 4);
        _cleanup.Add(renderer, samples.Pose.Document.Name + " renderer");
        renderer.Initialize(lease);
        return renderer;
    }

    /// <summary>Compares independently animated equal-binding maps with static UV controls and literal rear colors.</summary>
    /// <param name="lease">Retained live graphics domain.</param>
    /// <param name="surface">The ordinary production target used by the static transmission suite.</param>
    /// <param name="token">Cancellation between seeks, frames, serialization and captures.</param>
    private async Task CheckAnimatedMapsAsync(Direct3D12GraphicsLease lease, Direct3D12Surface surface, CancellationToken token)
    {
        var document = SceneTransmissionAnimationInputs.Create();
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = writer.Plan(document, environment, new(), token);
        var exported = await writer.WriteAsync(new(plan, Path.Combine(_output, "animated-transmission.glb")), token);
        Require(exported.Outcome == ModelItemOutcome.Converted, "animated transmission fixture exports through the shared writer");
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, Megabyte, token);
        evaluator.EvaluateRest(samples, token);
        var renderer = await PrepareRendererAsync(samples, lease, 8UL * Megabyte, token);
        CaptureAnimatedFrame("animated-rest", renderer, surface, samples.Revision, token);
        evaluator.EvaluateClip(samples, 0, 1, token);
        CaptureAnimatedFrame("animated-transmission-shift", renderer, surface, samples.Revision, token);
        evaluator.EvaluateClip(samples, 1, 1, token);
        CaptureAnimatedFrame("animated-base-shift", renderer, surface, samples.Revision, token);
        evaluator.EvaluateClip(samples, 0, 0, token);
        CaptureAnimatedFrame("animated-seek-zero", renderer, surface, samples.Revision, token);
        evaluator.EvaluateRest(samples, token);
        CaptureAnimatedFrame("animated-rest-return", renderer, surface, samples.Revision, token);

        foreach (var (id, baseOffset, transmissionOffset) in new[]
        {
            ("animated-control-rest", 0f, 0f),
            ("animated-control-transmission", 0f, .5f),
            ("animated-control-base", .5f, 0f)
        })
        {
            var control = await PrepareRendererAsync(SceneTransmissionProbeInputs.MappedSheet(baseOffset, transmissionOffset),
                lease, 8UL * Megabyte, token);
            CaptureAnimatedFrame(id, control, surface, null, token);
        }
        Equivalent("animated-rest", "animated-control-rest", "source transmission rest equals independent static UV control");
        Equivalent("animated-transmission-shift", "animated-control-transmission", "transmission UV animation leaves equal-binding base map unchanged");
        Equivalent("animated-base-shift", "animated-control-base", "base UV animation leaves equal-binding transmission map unchanged");
        Equivalent("animated-seek-zero", "animated-rest", "backward seek restores initial transmitting appearance");
        Equivalent("animated-rest-return", "animated-rest", "restoration does not accumulate animated texture deformation");
        CheckPixel("animated-rest", _pixels["animated-rest"], new(64, 64, 255, 255, 255));
        CheckPixel("animated-transmission-shift", _pixels["animated-transmission-shift"], new(64, 64, 0, 0, 0));
        CheckPixel("animated-base-shift", _pixels["animated-base-shift"], new(64, 64, 0, 255, 255));
        Require(document.Materials[0].TransmissionFactor == 1 &&
            document.Materials[0].Layers.All(static layer => layer.Binding.Transform?.Offset == System.Numerics.Vector2.Zero),
            "animated transmission preserves source factor and exact rest bindings");

    }

    /// <summary>Presents one completed sample through its existing renderer and captures actual fenced output.</summary>
    /// <param name="id">Unique capture identity in the receipt.</param>
    /// <param name="active">The renderer retaining the current coherent sample.</param>
    /// <param name="surface">The live production target.</param>
    /// <param name="expectedRevision">The expected seek revision, or null for an independent static control.</param>
    /// <param name="token">Cancellation before submission and readback.</param>
    private void CaptureAnimatedFrame(string id, SceneRenderer active, Direct3D12Surface surface,
        long? expectedRevision, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var frame = new NativeViewportFrame(_frames + 1, Stopwatch.GetTimestamp(), 0);
        Require(active.Render(surface, in frame), id + ": production frame presented");
        _frames++;
        if (expectedRevision is { } revision)
            Require(active.PresentedSampleRevision == revision, id + ": current sample pair acknowledged");
        SavePixels(id, surface.CapturePresentedFrame(Megabyte, token));
    }

    /// <summary>Proves zero snapshot allowance rejects a live frame before command submission or presentation.</summary>
    private async Task CheckNativeBudgetAsync(ModelDocument document, Direct3D12GraphicsLease lease,
        Direct3D12Surface surface, CancellationToken token)
    {
        var renderer = await PrepareRendererAsync(document, lease, 0, token);
        var fence = _graphics.Device!.LastSubmittedFence;
        var frame = new NativeViewportFrame(101, Stopwatch.GetTimestamp(), 0);
        ArgumentOutOfRangeException? rejected = null;
        try { renderer.Render(surface, in frame); }
        catch (ArgumentOutOfRangeException error) { rejected = error; }
        Require(rejected?.ParamName == "maximumBytes" && renderer.PresentedFrames == 0 &&
            _graphics.Device.LastSubmittedFence == fence, "zero transmission budget rejects live frame without submission");
    }

    /// <summary>Measures both aligned snapshot allocations and rejects a resolved-only allowance before proving exact-sum admission.</summary>
    /// <param name="document">The same full-clear fixture used by the unrestricted production capture.</param>
    /// <param name="lease">The retained graphics owner enclosing every temporary renderer.</param>
    /// <param name="surface">The existing live target with fixed physical dimensions.</param>
    /// <param name="token">Cancellation retained through preparation, rendering and readback.</param>
    private async Task CheckMultisampleBudgetAsync(ModelDocument document, Direct3D12GraphicsLease lease,
        Direct3D12Surface surface, CancellationToken token)
    {
        var device = _graphics.Device!;
        var width = checked((uint)SceneTransmissionProbeInputs.Width);
        var height = checked((uint)SceneTransmissionProbeInputs.Height);
        var mips = checked((ushort)(1 + System.Numerics.BitOperations.Log2(Math.Max(width, height))));
        var resolvedDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, width, height,
            1, mips, 1, 0, ResourceFlags.AllowRenderTarget);
        var multisampleDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, width, height,
            1, 1, 4, 0, ResourceFlags.AllowRenderTarget);
        var resolvedBytes = device.Device.GetResourceAllocationInfo(0, resolvedDescription).SizeInBytes;
        var multisampleBytes = device.Device.GetResourceAllocationInfo(0, multisampleDescription).SizeInBytes;
        Require(resolvedBytes is > 0 and < ulong.MaxValue && multisampleBytes is > 0 and < ulong.MaxValue,
            "adapter reports positive aligned mip-chain and four-sample snapshot allocations");
        var totalBytes = checked(resolvedBytes + multisampleBytes);
        var rejectedRenderer = await PrepareRendererAsync(document, lease, resolvedBytes, token);
        var rejectedFence = device.LastSubmittedFence;
        var rejectedFrame = new NativeViewportFrame(102, Stopwatch.GetTimestamp(), 0);
        ArgumentOutOfRangeException? rejected = null;
        try { rejectedRenderer.Render(surface, in rejectedFrame); }
        catch (ArgumentOutOfRangeException error) { rejected = error; }
        Check(rejected?.ParamName == "maximumBytes" && rejectedRenderer.PresentedFrames == 0 &&
            device.LastSubmittedFence == rejectedFence,
            "resolved-only transmission allowance rejects the additional multisample snapshot before submission", new JsonObject
            {
                ["resolvedMipBytes"] = resolvedBytes, ["multisampleSnapshotBytes"] = multisampleBytes,
                ["requiredBytes"] = totalBytes, ["allowanceBytes"] = resolvedBytes,
                ["samples"] = 4, ["mipLevels"] = mips, ["presentedFrames"] = rejectedRenderer.PresentedFrames,
                ["fenceBefore"] = rejectedFence, ["fenceAfter"] = device.LastSubmittedFence,
                ["fenceMeaning"] = "Command submission only; retirement signals do not submit a frame.",
                ["exceptionParameter"] = rejected?.ParamName
            });
        var acceptedRenderer = await PrepareRendererAsync(document, lease, totalBytes, token);
        var acceptedFrame = new NativeViewportFrame(103, Stopwatch.GetTimestamp(), 0);
        Require(acceptedRenderer.Render(surface, in acceptedFrame),
            "exact combined snapshot allowance presents successfully after resolved-only rejection");
        _frames++;
        Require(acceptedRenderer.PresentedFrames == 1 && acceptedRenderer.PresentedGeneration == acceptedFrame.Generation,
            "exact combined snapshot allowance acknowledges its requested production frame");
        SavePixels("combined-budget-full", surface.CapturePresentedFrame(Megabyte, token));
        Equivalent("combined-budget-full", "full", "exact combined snapshot allowance preserves full transmission pixels");
    }

    /// <summary>Exercises public offscreen cancellation, explicit zero transmission allowance and successful post-failure parity.</summary>
    private async Task CheckOffscreenAsync(ModelDocument document, CancellationToken token)
    {
        _offscreen = new NativeSceneCapture();
        // <summary>Creates the bounded offscreen request with the supplied transmission allowance and unchanged preparation, target and readback budgets.</summary>
        NativeSceneCaptureRequest Request(ulong transmissionBytes) =>
            new(SceneTransmissionProbeInputs.Width, SceneTransmissionProbeInputs.Height, SceneTransmissionProbeInputs.Appearance())
            {
                Preparation = new NativeScenePreparationOptions(Megabyte, Megabyte, Megabyte),
                Limits = new NativeSceneLimits(32UL * Megabyte, 4UL * Megabyte, 4UL * Megabyte, transmissionBytes: transmissionBytes),
                MaximumTargetBytes = Megabyte, MaximumReadbackBytes = Megabyte, IgnoreOutputAlpha = true
            };
        // <summary>Checks cancellation before counting source acquisition and returns the captured document with a release-counting owner.</summary>
        Task<NativeSceneInput> Acquire(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref _acquisitions);
            return Task.FromResult(new NativeSceneInput(document, 0, new SourceOwner(() => Interlocked.Increment(ref _releases))));
        }
        using (var canceled = new CancellationTokenSource())
        {
            canceled.Cancel();
            var rejected = false;
            try { await _offscreen.CaptureAsync(Acquire, Request(8UL * Megabyte), canceled.Token); }
            catch (OperationCanceledException) { rejected = true; }
            Require(rejected && _acquisitions == 0, "pre-canceled public capture does not acquire source input");
        }
        ArgumentOutOfRangeException? budgetFailure = null;
        try { await _offscreen.CaptureAsync(Acquire, Request(0), token); }
        catch (ArgumentOutOfRangeException error) { budgetFailure = error; }
        Require(budgetFailure?.ParamName == "maximumBytes" && _acquisitions == 1 && _releases == 1,
            "public zero transmission budget rejects and releases its source");
        var capture = await _offscreen.CaptureAsync(Acquire, Request(8UL * Megabyte), token);
        var bgra = capture.Pixels.ToArray();
        for (var offset = 0; offset < bgra.Length; offset += 4)
            (bgra[offset], bgra[offset + 2]) = (bgra[offset + 2], bgra[offset]);
        SavePixels("offscreen-full", bgra, offscreen: true);
        var comparison = ComparePixels(_pixels["full"], bgra, 0, 0, SceneTransmissionProbeInputs.Width, SceneTransmissionProbeInputs.Height, 1);
        Check(comparison.Different == 0 && comparison.AlphaDifferent == 0,
            "public offscreen capture matches live production frame after budget failure", new JsonObject
            {
                ["differentPixels"] = comparison.Different, ["maximumRgbDifference"] = comparison.Maximum,
                ["alphaDifferentPixels"] = comparison.AlphaDifferent, ["rgbTolerance"] = 1
            });
        Require(_acquisitions == 2 && _releases == 2, "public captures release each acquired source exactly once");
    }

    /// <summary>Stores immutable packed GPU pixels and a viewable PNG without overwriting prior evidence.</summary>
    private void SavePixels(string id, byte[] bgra, bool offscreen = false)
    {
        Require(bgra.Length == SceneTransmissionProbeInputs.Width * SceneTransmissionProbeInputs.Height * 4,
            id + ": complete bounded frame readback");
        _pixels.Add(id, bgra);
        using (var stream = new FileStream(Path.Combine(_output, id + ".bgra"), FileMode.CreateNew, FileAccess.Write)) stream.Write(bgra);
        var rgba = (byte[])bgra.Clone();
        for (var offset = 0; offset < rgba.Length; offset += 4)
            (rgba[offset], rgba[offset + 2]) = (rgba[offset + 2], rgba[offset]);
        var png = PngExporter.WritePngToMemory(SceneTransmissionProbeInputs.Width, SceneTransmissionProbeInputs.Height, rgba);
        using (var stream = new FileStream(Path.Combine(_output, id + ".png"), FileMode.CreateNew, FileAccess.Write)) stream.Write(png);
        var evidence = new JsonObject
        {
            ["id"] = id, ["bgra"] = id + ".bgra", ["png"] = id + ".png", ["bytes"] = bgra.Length,
            ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(bgra)),
            ["captureSource"] = offscreen ? "public NativeSceneCapture" : "live production SceneRenderer",
            ["fenceTarget"] = offscreen ? null : JsonValue.Create(_graphics.Device?.LastSignaledFence ?? 0),
            ["fenceCompleted"] = offscreen ? null : JsonValue.Create(_graphics.Device?.LastCompletedFence ?? 0)
        };
        _captures.Add(evidence);
        _trace.Write("capture", (JsonObject)evidence.DeepClone());
    }

    /// <summary>Records an assertion that must pass before further native work.</summary>
    private void Require(bool condition, string name)
    {
        Check(condition, name);
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Retains every independently measured pixel comparison so one mismatch does not hide subsequent evidence.</summary>
    private void Check(bool condition, string name, JsonObject? details = null)
    {
        details ??= new JsonObject();
        details["name"] = name;
        details["passed"] = condition;
        _checks.Add(details);
        _trace.Write("check", (JsonObject)details.DeepClone());
    }

    /// <summary>Publishes one fresh JSON receipt beneath the caller's evidence directory.</summary>
    private void WriteJson(string name, JsonObject value)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(value.ToJsonString());
    }

    /// <summary>Publishes one cleanup marker before cancellation and drains all owners while the native host remains mounted.</summary>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = DisposeObservedAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Proves GPU retirement before releasing dependent native resources and their shared device lease.</summary>
    private async Task DisposeObservedAsync(TaskCompletionSource completion)
    {
        try
        {
            await _cancellation.CancelAsync();
            if (_run is not null)
            {
                try { await _run; }
                catch (Exception error) { _trace.Write("run-drained-failure", new JsonObject { ["error"] = error.ToString() }); }
            }
            if (_offscreen is not null) await _offscreen.DisposeAsync();
            if (_graphics.Device is { } device && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("Transmission probe cannot prove GPU retirement; prerequisites remain retained.", failure);
            _cleanup.Dispose();
            _cancellation.Dispose();
            Require(_graphics.LeaseCount == 0 && _graphics.Device is null && _acquisitions == _releases,
                "native device, leases and capture sources released");
            _disposed = true;
            WriteJson("transmission-cleanup.json", State);
            completion.TrySetResult();
        }
        catch (Exception error) { completion.TrySetException(error); }
    }

    /// <summary>Counts real public capture source disposal without owning scene data or a native resource.</summary>
    private sealed class SourceOwner(Action release) : IAsyncDisposable
    {
        private int _released;
        /// <summary>Invokes the release callback once and rejects a second disposal attempt instead of silently hiding double release.</summary>
        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) != 0) throw new InvalidOperationException("Capture released its source twice.");
            release();
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Checks a three-by-three interior patch against a literal opaque sRGB color.</summary>
    private void CheckPixel(string id, byte[] pixels, SceneTransmissionProbePixel expected)
    {
        var maximum = 0;
        var alphaMismatches = 0;
        for (var y = expected.Y - 1; y <= expected.Y + 1; y++)
        for (var x = expected.X - 1; x <= expected.X + 1; x++)
        {
            var offset = (y * SceneTransmissionProbeInputs.Width + x) * 4;
            maximum = Math.Max(maximum, Math.Abs(pixels[offset] - expected.Blue));
            maximum = Math.Max(maximum, Math.Abs(pixels[offset + 1] - expected.Green));
            maximum = Math.Max(maximum, Math.Abs(pixels[offset + 2] - expected.Red));
            if (pixels[offset + 3] != 255) alphaMismatches++;
        }
        var center = (expected.Y * SceneTransmissionProbeInputs.Width + expected.X) * 4;
        Check(maximum <= 2 && alphaMismatches == 0, id + ": literal opaque pixel patch", new JsonObject
        {
            ["caseId"] = id, ["center"] = new JsonArray(expected.X, expected.Y), ["patchRadius"] = 1,
            ["expectedRgba"] = new JsonArray(expected.Red, expected.Green, expected.Blue, 255),
            ["actualCenterRgba"] = new JsonArray(pixels[center + 2], pixels[center + 1], pixels[center], pixels[center + 3]),
            ["rgbTolerance"] = 2, ["maximumRgbDifference"] = maximum, ["alphaMismatchPixels"] = alphaMismatches
        });
    }

    /// <summary>Compares literal control scenes and independently measured stripe contrast.</summary>
    private void CheckComparisons()
    {
        Equivalent("full", "rear-bands", "full IOR-one transmission reveals actual opaque rear geometry");
        Equivalent("full-alpha-zero", "full", "opaque alpha zero does not replace transmission with alpha coverage");
        Equivalent("half-alpha-low", "half", "partial transmission is independent of opaque material alpha");
        Equivalent("stripes-ior-one", "stripes-rear", "IOR one remains sharp even at authored roughness one", interior: true);
        CheckOverlapSnapshot();
        foreach (var (id, pixels) in _pixels)
        {
            var nonOpaque = 0;
            for (var index = 3; index < pixels.Length; index += 4)
                if (pixels[index] != 255) nonOpaque++;
            Check(nonOpaque == 0, id + ": transmission preserves opaque framebuffer coverage",
                new JsonObject { ["nonOpaquePixels"] = nonOpaque });
        }
        var sharp = StripeContrast(_pixels["stripes-sharp"]);
        var rough = StripeContrast(_pixels["stripes-rough"]);
        var unitIor = StripeContrast(_pixels["stripes-ior-one"]);
        Check(sharp > 20 && unitIor > 20 && rough < sharp * 0.65,
            "rough dielectric transmission blurs real rear geometry while IOR one stays sharp", new JsonObject
            {
                ["region"] = new JsonArray(64, 48, 192, 80),
                ["metric"] = "Mean absolute adjacent horizontal red-byte difference; no shader blur kernel assumed.",
                ["sharpContrast"] = sharp, ["roughContrast"] = rough, ["iorOneContrast"] = unitIor,
                ["maximumRoughToSharpRatio"] = 0.65, ["minimumSharpContrast"] = 20
            });
    }

    /// <summary>Compares the overlap against a separate tinted control while retaining literal white-rear pixel assertions.</summary>
    private void CheckOverlapSnapshot()
    {
        var overlap = _pixels["overlap-tint-clear"];
        var tint = _pixels["tint"];
        var left = ComparePixels(overlap, tint, 48, 32, 112, 96, 2);
        Check(left.Different == 0 && left.AlphaDifferent == 0,
            "farther transmission tint remains visible outside the nearer clear sheet", new JsonObject
            {
                ["actual"] = "overlap-tint-clear", ["reference"] = "tint", ["region"] = new JsonArray(48, 32, 112, 96),
                ["differentPixels"] = left.Different, ["maximumRgbDifference"] = left.Maximum,
                ["alphaDifferentPixels"] = left.AlphaDifferent, ["rgbTolerance"] = 2
            });
        var right = ComparePixels(overlap, tint, 144, 32, 208, 96, 2);
        Check(right.Different == 64 * 64 && right.AlphaDifferent == 0,
            "nearer clear transmission samples the fixed opaque rear instead of the earlier tint", new JsonObject
            {
                ["actual"] = "overlap-tint-clear", ["reference"] = "tint", ["region"] = new JsonArray(144, 32, 208, 96),
                ["differentPixels"] = right.Different, ["expectedDifferentPixels"] = 64 * 64,
                ["alphaDifferentPixels"] = right.AlphaDifferent, ["rgbTolerance"] = 2,
                ["literalWhiteReference"] = "overlap-tint-clear pixel patch at (192, 64)"
            });
    }

    /// <summary>Checks pixel-equivalent scene variants, including exact alpha independently from RGB tolerance.</summary>
    private void Equivalent(string actual, string expected, string description, bool interior = false)
    {
        var left = interior ? 48 : 0;
        var top = interior ? 32 : 0;
        var right = interior ? 208 : SceneTransmissionProbeInputs.Width;
        var bottom = interior ? 96 : SceneTransmissionProbeInputs.Height;
        var comparison = ComparePixels(_pixels[actual], _pixels[expected], left, top, right, bottom, 2);
        Check(comparison.Different == 0 && comparison.AlphaDifferent == 0, description, new JsonObject
        {
            ["actual"] = actual, ["reference"] = expected, ["region"] = new JsonArray(left, top, right, bottom),
            ["rgbTolerance"] = 2, ["differentPixels"] = comparison.Different,
            ["maximumRgbDifference"] = comparison.Maximum, ["alphaDifferentPixels"] = comparison.AlphaDifferent
        });
    }

    /// <summary>Measures horizontal high-frequency detail within a fixed interior screen region.</summary>
    private static double StripeContrast(byte[] pixels)
    {
        long sum = 0;
        var count = 0;
        for (var y = 48; y < 80; y++)
        for (var x = 64; x < 192; x++)
        {
            var offset = (y * SceneTransmissionProbeInputs.Width + x) * 4 + 2;
            sum += Math.Abs(pixels[offset + 4] - pixels[offset]);
            count++;
        }
        return sum / (double)count;
    }

    /// <summary>Compares packed native images inside explicit physical screen bounds.</summary>
    private static (int Different, int Maximum, int AlphaDifferent) ComparePixels(byte[] actual, byte[] expected,
        int left, int top, int right, int bottom, int tolerance)
    {
        if (actual.Length != expected.Length) throw new InvalidOperationException("Compared captures have different pixel dimensions.");
        var different = 0;
        var maximum = 0;
        var alphaDifferent = 0;
        for (var y = top; y < bottom; y++)
        for (var x = left; x < right; x++)
        {
            var offset = (y * SceneTransmissionProbeInputs.Width + x) * 4;
            var pixelMaximum = 0;
            for (var channel = 0; channel < 3; channel++)
                pixelMaximum = Math.Max(pixelMaximum, Math.Abs(actual[offset + channel] - expected[offset + channel]));
            maximum = Math.Max(maximum, pixelMaximum);
            if (pixelMaximum > tolerance) different++;
            if (actual[offset + 3] != expected[offset + 3]) alphaDifferent++;
        }
        return (different, maximum, alphaDifferent);
    }

    /// <summary>Requires clear glass to reproduce a separately rendered background, including half-coverage blending.</summary>
    private async Task CheckTransparentBackgroundAsync(CancellationToken token)
    {
        foreach (var alpha in new[] { 0f, 0.5f })
        {
            var suffix = alpha == 0 ? "zero" : "half";
            byte[]? reference = null;
            foreach (var mode in new[] { "clear", "opaque", "blend-half" })
            {
                var id = "transparent-" + suffix + "-" + mode;
                var document = SceneTransmissionProbeInputs.Transparent(id, mode != "clear", mode == "blend-half");
                var request = new NativeSceneCaptureRequest(SceneTransmissionProbeInputs.Width, SceneTransmissionProbeInputs.Height,
                    SceneTransmissionProbeInputs.TransparentAppearance())
                {
                    BackgroundAlpha = alpha,
                    Preparation = new NativeScenePreparationOptions(Megabyte, Megabyte, Megabyte),
                    Limits = new NativeSceneLimits(4UL * Megabyte, 4UL * Megabyte, 4UL * Megabyte, transmissionBytes: 8UL * Megabyte),
                    MaximumTargetBytes = Megabyte, MaximumReadbackBytes = Megabyte
                };
                var capture = await _offscreen!.CaptureAsync(cancellationToken =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Interlocked.Increment(ref _acquisitions);
                    return Task.FromResult(new NativeSceneInput(document, 0,
                        new SourceOwner(() => Interlocked.Increment(ref _releases))));
                }, request, token);
                var bgra = capture.Pixels.ToArray();
                for (var offset = 0; offset < bgra.Length; offset += 4)
                    (bgra[offset], bgra[offset + 2]) = (bgra[offset + 2], bgra[offset]);
                SavePixels(id, bgra, offscreen: true);
                if (reference is null)
                {
                    reference = bgra;
                    var expected = alpha == 0 ? new[] { 0, 0, 0, 0 } : new[] { 137, 188, 255, 128 };
                    var center = (64 * SceneTransmissionProbeInputs.Width + 96) * 4;
                    Check(Math.Abs(bgra[center + 2] - expected[0]) <= 2 && Math.Abs(bgra[center + 1] - expected[1]) <= 2 &&
                        Math.Abs(bgra[center] - expected[2]) <= 2 && Math.Abs(bgra[center + 3] - expected[3]) <= (alpha == 0 ? 0 : 1),
                        id + ": independent straight-alpha background reference", new JsonObject
                        {
                            ["expectedRgba"] = new JsonArray(expected[0], expected[1], expected[2], expected[3]),
                            ["actualRgba"] = new JsonArray(bgra[center + 2], bgra[center + 1], bgra[center], bgra[center + 3]),
                            ["alphaTolerance"] = alpha == 0 ? 0 : 1,
                            ["rgbTolerance"] = 2
                        });
                }
                else
                {
                    var comparison = ComparePixels(bgra, reference, 0, 0,
                        SceneTransmissionProbeInputs.Width, SceneTransmissionProbeInputs.Height, 2);
                    Check(comparison.Different == 0 && comparison.AlphaDifferent == 0,
                        id + ": full white IOR-one glass preserves background RGB and alpha", new JsonObject
                        {
                            ["backgroundAlpha"] = alpha, ["materialAlpha"] = mode == "blend-half" ? 0.5f : 1,
                            ["differentPixels"] = comparison.Different, ["maximumRgbDifference"] = comparison.Maximum,
                            ["alphaDifferentPixels"] = comparison.AlphaDifferent, ["rgbTolerance"] = 2
                        });
                }
            }
        }
        Require(_acquisitions == _releases, "transparent-background captures release every acquired source");
    }
}
