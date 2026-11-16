using System.Diagnostics;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Checks actual one- and four-sample GPU coverage, linear resolve, compositing and retirement.</summary>
internal sealed class SceneMultisampleProbe : IAsyncDisposable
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
    private NativeSceneCapture? _publicCapture;
    private Task? _run;
    private Task? _disposal;
    private int _frames;
    private bool _finished;
    private bool _disposed;

    /// <summary>Registers graphics prerequisites before device creation or native allocations.</summary>
    /// <param name="trace">The window-owned bounded trace.</param><param name="output">The fresh evidence directory.</param>
    internal SceneMultisampleProbe(NativeViewportProbeTrace trace, string output)
    {
        _trace = trace;
        _output = output;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _cleanup.Add(_graphics, "multisample graphics", 3);
    }

    /// <summary>Reports completed frames, original assertions and remaining graphics ownership.</summary>
    internal JsonObject State => new()
    {
        ["frames"] = _frames, ["captures"] = _captures.Count, ["checks"] = _checks.DeepClone(),
        ["passed"] = _finished && _checks.All(check => check!["passed"]!.GetValue<bool>()),
        ["disposed"] = _disposed, ["leases"] = _graphics.LeaseCount,
        ["device"] = _graphics.Device?.Identity ?? 0,
        ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
        ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0
    };

    /// <summary>Publishes the one-shot operation before acquiring the mounted native surface.</summary>
    /// <param name="panel">The actual mounted panel whose graphics lease supplies the device.</param>
    /// <returns>The complete capture and assertion operation.</returns>
    internal Task RunAsync(SwapChainPanel panel)
    {
        if (_run is not null || _disposal is not null) throw new InvalidOperationException("The multisample probe is one-shot.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        _ = RunObservedAsync(panel, completion);
        return _run;
    }

    /// <summary>Retains independent evidence from every actual frame, including a receipt after failure.</summary>
    private async Task RunObservedAsync(SwapChainPanel panel, TaskCompletionSource completion)
    {
        Exception? failure = null;
        try
        {
            var token = _cancellation.Token;
            var lease = (Direct3D12GraphicsLease)_graphics.ForPanel(panel, "multisample-probe").Acquire();
            _cleanup.Add(lease, "multisample lease", 2);
            var fixtures = SceneMultisampleProbeInputs.Create().ToArray();
            foreach (var fixture in fixtures)
            foreach (var samples in new uint[] { 1, 4 })
            {
                token.ThrowIfCancellationRequested();
                var renderer = await PrepareAsync(fixture.Document, fixture.Background, fixture.Alpha, samples, lease,
                    16UL * Megabyte, token);
                var id = fixture.Id + "-" + samples;
                var verifyUploads = fixture.Id == "mask-filtered" && samples == 4;
                var pixels = Capture(renderer, verifyUploads, token);
                Save(id, pixels, SceneMultisampleProbeInputs.Size, SceneMultisampleProbeInputs.Size,
                    "production offscreen BGRA: premultiplied linear coverage encoded as sRGB", renderer.SampleCount);
                if (fixture.Id is "opaque-diagonal" or "mask-filtered") CheckCoverage(id, pixels, samples);
                else if (fixture.Id == "blend-transparent") CheckPixel(id, pixels, 32, 32, 188, 128);
                else if (fixture.Id == "blend-quarter") CheckPixel(id, pixels, 32, 32, 207, 255);
                else if (fixture.Id == "additive-quarter") CheckPixel(id, pixels, 32, 32, 188, 255);
                if (verifyUploads)
                {
                    var repeated = Capture(renderer, false, token);
                    Save(id + "-retired-uploads", repeated, SceneMultisampleProbeInputs.Size, SceneMultisampleProbeInputs.Size,
                        "same texture and renderer after upload staging retirement", renderer.SampleCount);
                    Require(pixels.AsSpan().SequenceEqual(repeated) && renderer.TextureUploadAllocationBytes == 0,
                        "retiring texture staging preserves every rendered pixel on a later frame");
                }
            }
            foreach (var samples in new uint[] { 1, 4 })
                Equivalent("transmission-diagonal-" + samples, "opaque-diagonal-" + samples,
                    "IOR-one transmission snapshots retain resolved opaque coverage and gamma");
            foreach (var id in new[] { "blend-transparent", "blend-quarter", "additive-quarter" })
                Equivalent(id + "-4", id + "-1", "full-pixel Blend/Add controls do not acquire mask coverage weighting");
            var diagonal = fixtures.Single(fixture => fixture.Id == "opaque-diagonal");
            await CheckLiveResizeAsync(diagonal.Document, lease, token);
            await CheckBudgetAsync(diagonal.Document, lease, token);
            foreach (var fixture in fixtures.Where(fixture => fixture.Id is "opaque-diagonal" or "mask-filtered"))
                await CheckStraightCaptureAsync(fixture.Id, fixture.Document, token);
            await CheckContainedCaptureAsync(diagonal.Document, token);
            Require(_checks.All(check => check!["passed"]!.GetValue<bool>()), "all multisample checks passed");
            _finished = true;
            _trace.Write("suite-passed", State);
        }
        catch (Exception error) { failure = error; }
        try
        {
            WriteJson("multisample.json", new JsonObject
            {
                ["state"] = State, ["captures"] = _captures.DeepClone(), ["failure"] = failure?.ToString(),
                ["oracle"] = "Literal diagonal geometry; two white alpha-ramp texels; white half coverage is linear 0.5, sRGB 188, alpha 128. Straight output must retain white RGB at partial coverage.",
                ["limitations"] = new JsonArray("Synthetic normalized scenes exercise the real GPU, not application decoders or mouse input.",
                    "Four-sample capability is required explicitly; a one-sample fallback fails this probe rather than claiming four-sample evidence.")
            });
        }
        catch (Exception error) { failure = failure is null ? error : new AggregateException(failure, error); }
        if (failure is null) completion.TrySetResult();
        else completion.TrySetException(failure);
    }

    /// <summary>Uses actual shared sample evaluation, texture preparation and GPU renderer construction.</summary>
    private async Task<SceneRenderer> PrepareAsync(ModelDocument document, Vector3 background, float alpha, uint samples,
        Direct3D12GraphicsLease lease, ulong colorBudget, CancellationToken token)
    {
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var workspace = evaluator.CreateWorkspace(0, Megabyte, token);
        evaluator.EvaluateRest(workspace, token);
        var textures = await SceneTexturePixels.PrepareAsync(workspace.Pose, Megabyte, Megabyte, token);
        var appearance = SceneMultisampleProbeInputs.Appearance(background);
        var renderer = new SceneRenderer(workspace, textures,
            new SceneRenderBudget(8UL * Megabyte, 4UL * Megabyte, 16UL * Megabyte,
                TransmissionBytes: 16UL * Megabyte, MultisampleColorBytes: colorBudget),
            appearance.CreateParameters(appearance.CreateFrame(1), alpha), sampleCount: samples);
        _cleanup.Add(renderer, document.Name + "-" + samples + " renderer");
        renderer.Initialize(lease);
        Require(renderer.SampleCount == samples, $"{document.Name}: requested {samples} samples, admitted {renderer.SampleCount}");
        return renderer;
    }

    /// <summary>Records an actual resolved target copy and waits for a healthy completed native fence before mapping.</summary>
    /// <param name="renderer">The production renderer with its explicitly admitted sample count.</param>
    /// <param name="verifyUploadRetirement">Whether to observe staging ownership on either side of actual GPU completion.</param>
    /// <param name="token">Cancellation that cannot replace mandatory GPU retirement.</param>
    /// <returns>Owned tightly packed premultiplied BGRA bytes from the actual target.</returns>
    private byte[] Capture(SceneRenderer renderer, bool verifyUploadRetirement, CancellationToken token)
    {
        var device = _graphics.Device!;
        var target = new Direct3D12OffscreenTarget(device);
        _cleanup.Add(target, "multisample offscreen target", 1);
        target.Initialize(SceneMultisampleProbeInputs.Size, SceneMultisampleProbeInputs.Size, Megabyte);
        var readback = new Direct3D12TargetReadback(device);
        _cleanup.Add(readback, "multisample readback");
        readback.Initialize(target.CurrentTarget().Buffer, Megabyte);
        var uploadBytes = renderer.TextureUploadAllocationBytes;
        var residentBytes = renderer.ResidentTextureAllocationBytes;
        if (verifyUploadRetirement)
            Require(uploadBytes > 0 && residentBytes > uploadBytes, "texture staging and default allocations are present before the first recording");
        renderer.RenderOffscreen(target, readback, token);
        if (verifyUploadRetirement)
            Require(renderer.TextureUploadAllocationBytes == uploadBytes && device.PendingSubmissionResources == 1,
                "submitted texture staging remains owned until real GPU completion");
        var pixels = readback.Read(token);
        if (verifyUploadRetirement)
            Check(renderer.TextureUploadAllocationBytes == 0 && device.PendingSubmissionResources == 0 &&
                renderer.ResidentTextureAllocationBytes == residentBytes - uploadBytes,
                "healthy fence completion releases staging while retaining the default textures", new JsonObject
                {
                    ["releasedAlignedUploadBytes"] = uploadBytes, ["initialResidentBytes"] = residentBytes,
                    ["remainingResidentBytes"] = renderer.ResidentTextureAllocationBytes,
                    ["completedFence"] = device.LastCompletedFence
                });
        _frames++;
        return pixels;
    }

    /// <summary>Checks resolved white coverage without deriving sample locations or duplicating the mask shader.</summary>
    private void CheckCoverage(string id, byte[] pixels, uint samples)
    {
        var partial = 0;
        var half = 0;
        var mismatches = 0;
        var maximum = 0;
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            var alpha = pixels[offset + 3];
            if (alpha is > 0 and < 255) partial++;
            if (alpha is >= 126 and <= 129) half++;
            var expected = EncodeSrgb(alpha / 255d);
            for (var lane = 0; lane < 3; lane++)
            {
                var difference = Math.Abs(pixels[offset + lane] - expected);
                maximum = Math.Max(maximum, difference);
                if (difference > 2) mismatches++;
            }
        }
        Check(mismatches == 0, id + ": RGB resolves in linear light and alpha is not squared",
            new JsonObject { ["partialPixels"] = partial, ["halfCoveragePixels"] = half, ["maximumRgbError"] = maximum,
                ["mismatchedChannels"] = mismatches, ["rgbTolerance"] = 2 });
        Check(samples == 1 ? partial == 0 : partial >= 24 && half >= 16,
            id + ": coverage distinguishes the actual sample count",
            new JsonObject { ["samples"] = samples, ["partialPixels"] = partial, ["halfCoveragePixels"] = half });
        var mask = id.StartsWith("mask", StringComparison.Ordinal);
        if (samples == 4) CheckPixel(id, pixels, mask ? 32 : 31, 32, 188, 128);
        CheckPixel(id, pixels, 16, 16, mask ? 0 : 255, mask ? 0 : 255);
        CheckPixel(id, pixels, 48, 48, mask ? 255 : 0, mask ? 255 : 0);
    }

    /// <summary>Applies the standard sRGB transfer independently to a measured linear coverage fraction.</summary>
    /// <param name="linear">A normalized linear color.</param><returns>The nearest encoded byte.</returns>
    private static int EncodeSrgb(double linear)
        => (int)Math.Round(255 * (linear <= .0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - .055));

    /// <summary>Compares one known interior or exact diagonal pixel with independent gray and coverage bytes.</summary>
    private void CheckPixel(string id, byte[] pixels, int x, int y, int gray, int alpha)
    {
        var offset = (y * (int)SceneMultisampleProbeInputs.Size + x) * 4;
        var maximum = Enumerable.Range(0, 3).Max(lane => Math.Abs(pixels[offset + lane] - gray));
        Check(maximum <= 2 && Math.Abs(pixels[offset + 3] - alpha) <= 1, id + $": literal pixel ({x},{y})",
            new JsonObject { ["expectedRgba"] = new JsonArray(gray, gray, gray, alpha),
                ["actualRgba"] = new JsonArray(pixels[offset + 2], pixels[offset + 1], pixels[offset], pixels[offset + 3]),
                ["rgbTolerance"] = 2, ["alphaTolerance"] = 1 });
    }

    /// <summary>Compares separately rendered controls without reimplementing the transmission shader.</summary>
    private void Equivalent(string actual, string expected, string description)
    {
        var left = _pixels[actual];
        var right = _pixels[expected];
        var differences = 0;
        var maximum = 0;
        for (var index = 0; index < left.Length; index++)
        {
            var error = Math.Abs(left[index] - right[index]);
            maximum = Math.Max(maximum, error);
            if (error > (index % 4 == 3 ? 1 : 2)) differences++;
        }
        Check(differences == 0, description, new JsonObject { ["actual"] = actual, ["reference"] = expected,
            ["mismatchedChannels"] = differences, ["maximumError"] = maximum });
    }

    /// <summary>Exercises live Present and target recreation twice using the same four-sample renderer.</summary>
    private async Task CheckLiveResizeAsync(ModelDocument document, Direct3D12GraphicsLease lease, CancellationToken token)
    {
        var renderer = await PrepareAsync(document, Vector3.Zero, 0, 4, lease, 16UL * Megabyte, token);
        var surface = (Direct3D12Surface)lease.CreateSurface(SceneMultisampleProbeInputs.Size, SceneMultisampleProbeInputs.Size);
        _cleanup.Add(surface, "multisample live surface", 1);
        foreach (var width in new uint[] { 64, 96, 64 })
        {
            if (surface.PixelWidth != width) surface.Resize(width, 64);
            var appearance = SceneMultisampleProbeInputs.Appearance(Vector3.Zero);
            renderer.SetParameters(appearance.CreateParameters(appearance.CreateFrame(width / 64f), 0));
            var frame = new NativeViewportFrame(_frames + 1, Stopwatch.GetTimestamp(), 0);
            Require(renderer.Render(surface, in frame), "four-sample live frame presented after resize");
            _frames++;
            var pixels = surface.CapturePresentedFrame(Megabyte, token);
            Require(pixels.Length == width * 64 * 4, "resized readback has the exact physical extent");
            var id = "live-" + width + "-" + renderer.PresentedFrames;
            Save(id, pixels, width, 64, "live production BGRA before compositor AlphaMode.Ignore", renderer.SampleCount);
            if (width == 64) Equivalent(id, "opaque-diagonal-4", "live and offscreen resolve agree before and after resize");
        }
        Require(renderer.PresentedFrames == 3, "the retained renderer presented all three resize frames");
    }

    /// <summary>Rejects an explicit zero multisample budget before submitting a frame or publishing a target.</summary>
    private async Task CheckBudgetAsync(ModelDocument document, Direct3D12GraphicsLease lease, CancellationToken token)
    {
        var renderer = await PrepareAsync(document, Vector3.Zero, 0, 4, lease, 0, token);
        var target = new Direct3D12OffscreenTarget(_graphics.Device!);
        _cleanup.Add(target, "budget control target", 1);
        target.Initialize(64, 64, Megabyte);
        var readback = new Direct3D12TargetReadback(_graphics.Device!);
        _cleanup.Add(readback, "budget control readback");
        readback.Initialize(target.CurrentTarget().Buffer, Megabyte);
        var fence = _graphics.Device!.LastSubmittedFence;
        ArgumentOutOfRangeException? rejected = null;
        try { renderer.RenderOffscreen(target, readback, token); }
        catch (ArgumentOutOfRangeException error) { rejected = error; }
        Check(rejected is not null && renderer.PresentedFrames == 0 && _graphics.Device.LastSubmittedFence == fence,
            "zero multisample budget rejects without GPU submission", new JsonObject { ["exception"] = rejected?.ToString(),
                ["fenceBefore"] = fence, ["fenceAfter"] = _graphics.Device.LastSubmittedFence });
    }

    /// <summary>Uses the public production capture and its real straight-alpha conversion to detect dark edge halos.</summary>
    private async Task CheckStraightCaptureAsync(string id, ModelDocument document, CancellationToken token)
    {
        _publicCapture ??= new NativeSceneCapture();
        var request = new NativeSceneCaptureRequest(64, 64, SceneMultisampleProbeInputs.Appearance(Vector3.Zero))
        {
            BackgroundAlpha = 0, Preparation = new NativeScenePreparationOptions(Megabyte, Megabyte, Megabyte),
            Limits = new NativeSceneLimits(8UL * Megabyte, 4UL * Megabyte, 16UL * Megabyte,
                transmissionBytes: 16UL * Megabyte), MaximumTargetBytes = Megabyte, MaximumReadbackBytes = Megabyte
        };
        var result = await _publicCapture.CaptureAsync(cancellationToken =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new NativeSceneInput(document, 0));
        }, request, token);
        var pixels = result.Pixels.ToArray();
        var partial = 0;
        var halos = 0;
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            if (pixels[offset + 3] is > 0 and < 255)
            {
                partial++;
                if (pixels[offset] < 253 || pixels[offset + 1] < 253 || pixels[offset + 2] < 253) halos++;
            }
            (pixels[offset], pixels[offset + 2]) = (pixels[offset + 2], pixels[offset]);
        }
        Save(id + "-straight", pixels, 64, 64, "public NativeSceneCapture straight-alpha output", 4, separateDevice: true);
        Check(partial >= 24 && halos == 0, id + ": public capture keeps white RGB at partially covered transparent edges",
            new JsonObject { ["partialPixels"] = partial, ["darkEdgePixels"] = halos, ["minimumWhiteByte"] = 253 });
        CheckPixel(id + "-straight", pixels, id.StartsWith("mask", StringComparison.Ordinal) ? 32 : 31, 32, 255, 128);
    }

    /// <summary>Checks actual renderer clears, geometry/background clipping and portable-state replay at an odd inset.</summary>
    /// <param name="document">The existing literal white diagonal in a fixed square orthographic view.</param>
    /// <param name="token">The probe's bounded operation and retirement cancellation.</param>
    private async Task CheckContainedCaptureAsync(ModelDocument document, CancellationToken token)
    {
        const int width = 70;
        const int height = 64;
        var appearance = SceneMultisampleProbeInputs.Appearance(Vector3.UnitZ).WithPreferredAspectRatio(1);
        var state = new SceneCaptureState(0, width, height, appearance.Camera, appearance.Lens,
            appearance.Background, appearance.LightDirection, appearance.Ambient, appearance.LightIntensity,
            false, null, 0, 0, preferredAspectRatio: 1);
        var json = SceneCaptureStateJson.ToJson(state);
        var replay = SceneCaptureStateJson.FromJson(json);
        Require(replay.PreferredAspectRatio == 1 && replay.Width == width && replay.Height == height,
            "contained capture state retains source aspect and full output dimensions through JSON");
        var requests = new[]
        {
            NativeSceneCaptureRequest.FromState(state), NativeSceneCaptureRequest.FromState(replay),
            new NativeSceneCaptureRequest(width, height,
                // Red clear distinguishes an omitted background from the expected opaque blue source.
                SceneMultisampleProbeInputs.Appearance(Vector3.UnitX).WithPreferredAspectRatio(1)
                    .WithScreenBackground(new SceneFramingProbeBackground()))
            {
                Preparation = new NativeScenePreparationOptions(Megabyte, Megabyte, Megabyte),
                Limits = new NativeSceneLimits(8UL * Megabyte, 4UL * Megabyte, 16UL * Megabyte),
                MaximumTargetBytes = Megabyte, MaximumReadbackBytes = Megabyte
            }
        };
        string[] ids = ["contained-clear", "contained-state-replay", "contained-screen-background"];
        _publicCapture ??= new NativeSceneCapture();
        for (var sample = 0; sample < requests.Length; sample++)
        {
            token.ThrowIfCancellationRequested();
            var result = await _publicCapture.CaptureAsync(cancellationToken =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(new NativeSceneInput(document, 0));
            }, requests[sample], token);
            Require(result.Width == width && result.Height == height, ids[sample] + ": full target readback dimensions");
            var pixels = result.Pixels.ToArray(); // Public capture returns straight RGBA.
            var badBars = 0;
            var badContent = 0;
            var whitePixels = 0;
            var bluePixels = 0;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var offset = (y * width + x) * 4;
                    var red = pixels[offset];
                    var green = pixels[offset + 1];
                    var blue = pixels[offset + 2];
                    var alpha = pixels[offset + 3];
                    // Literal independent oracle: square 64-pixel content, with three black columns on either side.
                    if (x < 3 || x >= 67)
                    {
                        if (red != 0 || green != 0 || blue != 0 || alpha != 255)
                        {
                            badBars++;
                        }
                    }
                    else
                    {
                        if (blue != 255 || alpha != 255 || red != green)
                        {
                            badContent++;
                        }
                        if (red == 255 && green == 255 && blue == 255)
                        {
                            whitePixels++;
                        }
                        if (red == 0 && green == 0 && blue == 255)
                        {
                            bluePixels++;
                        }
                    }
                    (pixels[offset], pixels[offset + 2]) = (pixels[offset + 2], pixels[offset]);
                }
            }
            Save(ids[sample], pixels, width, height, "contained public capture: white geometry, blue content, opaque black bars",
                4, separateDevice: true);
            Check(badBars == 0 && badContent == 0 && whitePixels > 1000 && bluePixels > 1000,
                ids[sample] + ": literal geometry and background stay inside odd-inset opaque black bars",
                new JsonObject
                {
                    ["badBarPixels"] = badBars,
                    ["badContentPixels"] = badContent,
                    ["whitePixels"] = whitePixels,
                    ["bluePixels"] = bluePixels,
                    ["captureState"] = sample == 1 ? JsonNode.Parse(json) : null
                });
        }
        Check(_pixels[ids[0]].AsSpan().SequenceEqual(_pixels[ids[1]]),
            "serialized contained capture replays every output byte");
        Check(_pixels[ids[0]].AsSpan().SequenceEqual(_pixels[ids[2]]),
            "contained screen background matches the same literal blue clear without painting bars");
    }

    /// <summary>Saves actual tight native bytes and a viewable PNG, never replacing an earlier capture.</summary>
    private void Save(string id, byte[] pixels, uint width, uint height, string meaning, uint samples, bool separateDevice = false)
    {
        Require(pixels.Length == checked((int)(width * height * 4)), id + ": complete bounded GPU pixels");
        _pixels.Add(id, pixels);
        using (var stream = new FileStream(Path.Combine(_output, id + ".bgra"), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            stream.Write(pixels);
        var rgba = (byte[])pixels.Clone();
        for (var offset = 0; offset < rgba.Length; offset += 4)
            (rgba[offset], rgba[offset + 2]) = (rgba[offset + 2], rgba[offset]);
        using (var stream = new FileStream(Path.Combine(_output, id + ".png"), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            stream.Write(PngExporter.WritePngToMemory((int)width, (int)height, rgba));
        var capture = new JsonObject { ["id"] = id, ["width"] = width, ["height"] = height, ["samples"] = samples,
            ["meaning"] = meaning, ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)),
            ["fenceTarget"] = separateDevice ? null : JsonValue.Create(_graphics.Device?.LastSignaledFence ?? 0),
            ["fenceCompleted"] = separateDevice ? null : JsonValue.Create(_graphics.Device?.LastCompletedFence ?? 0) };
        _captures.Add(capture);
        _trace.Write("capture", (JsonObject)capture.DeepClone());
    }

    /// <summary>Records a prerequisite failure before preventing further native operations.</summary>
    private void Require(bool condition, string name)
    {
        Check(condition, name);
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Retains original numeric evidence even if later checks also fail.</summary>
    private void Check(bool condition, string name, JsonObject? evidence = null)
    {
        evidence ??= new JsonObject();
        evidence["name"] = name;
        evidence["passed"] = condition;
        _checks.Add(evidence);
        _trace.Write("check", (JsonObject)evidence.DeepClone());
    }

    /// <summary>Writes one fresh evidence receipt beneath the caller's selected output directory.</summary>
    private void WriteJson(string name, JsonObject data)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(data.ToJsonString());
    }

    /// <summary>Publishes one retirement task before cancellation or native release can reenter.</summary>
    /// <returns>The same complete ordered retirement for every caller.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = DisposeObservedAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Drains original work and proves GPU retirement before releasing resources, targets, lease and device.</summary>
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
            if (_publicCapture is not null) await _publicCapture.DisposeAsync();
            if (_graphics.Device is { } device && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("GPU retirement is uncertain; multisample prerequisites remain retained.", failure);
            _cleanup.Dispose();
            _cancellation.Dispose();
            Require(_graphics.LeaseCount == 0 && _graphics.Device is null, "all multisample graphics owners retired");
            _disposed = true;
            WriteJson("multisample-cleanup.json", State);
            completion.TrySetResult();
        }
        catch (Exception error) { completion.TrySetException(error); }
    }
}
