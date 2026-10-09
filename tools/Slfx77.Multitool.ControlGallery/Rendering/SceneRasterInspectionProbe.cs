using System.Diagnostics;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Checks actual fenced native inspection samples and mounted source retirement without synthesizing click authority.</summary>
internal sealed class SceneRasterInspectionProbe : IAsyncDisposable
{
    private const int Megabyte = 1024 * 1024;
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly Direct3D12Graphics _graphics;
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly JsonArray _checks = [];
    private readonly JsonArray _queries = [];
    private readonly JsonArray _lighting = [];
    private readonly JsonArray _frustum = [];
    private readonly JsonArray _drawOrder = [];
    private readonly JsonArray _viewDepth = [];
    private readonly JsonArray _restVisibility = [];
    private readonly List<SceneRasterInspectionSource> _sources = [];
    private readonly List<PreparedScene> _preparedSources = [];
    private NativeSceneView? _view;
    private Task? _run;
    private Task? _disposal;
    private int _cases;
    private int _frames;
    private bool _disposed;

    /// <summary>Creates managed evidence and graphics owners before any native allocation.</summary>
    /// <param name="trace">Borrowed bounded trace sink.</param><param name="output">Fresh evidence directory.</param>
    internal SceneRasterInspectionProbe(NativeViewportProbeTrace trace, string output)
    {
        _trace = trace;
        _output = output;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _cleanup.Add(_graphics, "raster probe graphics", 3);
    }

    /// <summary>Gets independently owned progress and cleanup evidence.</summary>
    internal JsonObject State => new()
    {
        ["cases"] = _cases, ["frames"] = _frames, ["queries"] = _queries.Count,
        ["lightingCaptures"] = _lighting.Count,
        ["frustumCaptures"] = _frustum.Count,
        ["drawOrderCaptures"] = _drawOrder.Count,
        ["viewDepthCaptures"] = _viewDepth.Count,
        ["restVisibilityCaptures"] = _restVisibility.Count,
        ["assertions"] = _checks.Count, ["checks"] = _checks.DeepClone(), ["disposed"] = _disposed,
        ["leases"] = _graphics.LeaseCount, ["device"] = _graphics.Device?.Identity ?? 0,
        ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
        ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0,
        ["sourceAcquisitions"] = _sources.Sum(source => source.Acquisitions),
        ["sourceReleases"] = _sources.Sum(source => source.Releases),
        ["physicalClickDragAcceptance"] = "not exercised; no synthetic click authority"
    };

    /// <summary>Publishes the one-shot operation before native preparation or source acquisition can yield.</summary>
    /// <param name="panel">Actual mounted host for fixed-size GPU samples.</param>
    /// <param name="view">Actual mounted control for source replacement and disposal.</param>
    /// <returns>The complete retained operation.</returns>
    internal Task RunAsync(SwapChainPanel panel, NativeSceneView view)
    {
        if (_run is not null || _disposal is not null) throw new InvalidOperationException("The raster probe is one-shot.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        _view = view;
        _ = RunObservedAsync(panel, view, completion);
        return _run;
    }

    /// <summary>Contains the complete operation outcome while keeping partial native owners retained.</summary>
    /// <param name="panel">Mounted fixed-size surface host.</param><param name="view">Mounted retained view.</param>
    /// <param name="completion">Already published operation marker.</param>
    private async Task RunObservedAsync(SwapChainPanel panel, NativeSceneView view, TaskCompletionSource completion)
    {
        try
        {
            var lease = (Direct3D12GraphicsLease)_graphics.ForPanel(panel, "raster-inspection").Acquire();
            _cleanup.Add(lease, "raster probe lease", 2);
            var surface = (Direct3D12Surface)lease.CreateSurface(257, 129);
            _cleanup.Add(surface, "raster probe surface", 1);
            var cases = SceneRasterInspectionInputs.Create();
            foreach (var fixture in cases) await RunCaseAsync(fixture, lease, surface, _cancellation.Token);
            var orderedCases = SceneDrawOrderProbeInputs.Create();
            foreach (var fixture in orderedCases) await RunDrawOrderAsync(fixture, lease, surface, _cancellation.Token);
            var depthCases = SceneViewDepthOffsetProbeInputs.Create();
            foreach (var fixture in depthCases)
            {
                await RunViewDepthAsync(fixture, lease, surface, _cancellation.Token);
            }
            await RunFrustumAsync(lease, surface, _cancellation.Token);
            await RunMountedAsync(view, cases[0].Document, cases[6].Document, _cancellation.Token);
            Require(_cases == cases.Length + orderedCases.Length + depthCases.Length + 2,
                "all GPU cases, authored ordering, view-depth offsets, frustum comparison and mounted ownership completed");
            WriteJson("raster-inspection.json", new JsonObject
            {
                ["state"] = State, ["queries"] = _queries.DeepClone(), ["lighting"] = _lighting.DeepClone(),
                ["frustum"] = _frustum.DeepClone(), ["drawOrder"] = _drawOrder.DeepClone(),
                ["viewDepth"] = _viewDepth.DeepClone(), ["restVisibility"] = _restVisibility.DeepClone()
            });
            _trace.Write("suite-passed", State);
            completion.SetResult();
        }
        catch (Exception error) { completion.SetException(error); }
    }

    /// <summary>Qualifies actual color/depth execution while retaining original geometry and independently owned source inputs.</summary>
    /// <param name="fixture">Fixed plane geometry, original identities, camera and literal winners.</param>
    /// <param name="lease">Retained native device lease.</param><param name="surface">The existing bounded swap-chain target.</param>
    /// <param name="token">Probe lifetime cancellation.</param><returns>Completion after fenced color and inspection readbacks.</returns>
    private async Task RunViewDepthAsync(SceneViewDepthOffsetProbeInputs fixture, Direct3D12GraphicsLease lease,
        Direct3D12Surface surface, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var source = new SceneRasterInspectionSource(fixture.Document);
        _sources.Add(source);
        var prepared = await PreparedScene.CreateAsync(source.AcquireAsync,
            new NativeScenePreparationOptions(Megabyte, Megabyte, Megabyte), true, token);
        _preparedSources.Add(prepared);
        var samples = prepared.Samples;
        Require(ReferenceEquals(prepared.Document, fixture.Document) && source.Acquisitions == 1 && source.Releases == 0 &&
            ReferenceEquals(samples.Pose.Document.Materials[0], fixture.Document.Materials[0]),
            fixture.Id + ": original view-depth declaration and source lease retained");
        var camera = fixture.Appearance.CreateFrame(257f / 129);
        var renderer = new SceneRenderer(samples, prepared.Pixels,
            new SceneRenderBudget(2UL * Megabyte, Megabyte, 4UL * Megabyte, Megabyte,
                PresentedNormalBytes: Megabyte, DrawOrderBytes: Megabyte,
                TransmissionBytes: Megabyte, MultisampleColorBytes: 8UL * Megabyte),
            fixture.Appearance.CreateParameters(camera), fixture.Samples);
        _cleanup.Add(renderer, fixture.Id + " renderer");
        renderer.Initialize(lease);
        Require(renderer.SampleCount == fixture.Samples, fixture.Id + ": exact requested native sample count");
        var frame = new NativeViewportFrame(31, Stopwatch.GetTimestamp(), 0);
        Require(renderer.Render(surface, in frame), fixture.Id + ": view-depth source frame presented");
        _frames++;
        Require(renderer.UsesRasterInspectionDepth && renderer.LastDrawCount == fixture.Document.Materials.Count,
            fixture.Id + ": all original draws execute the admitted test-depth policy");
        var pixels = surface.CapturePresentedFrame(Megabyte, token);
        Require(pixels.Length == 257 * 129 * 4, fixture.Id + ": complete bounded color readback");
        var rgba = (byte[])pixels.Clone();
        for (var offset = 0; offset < rgba.Length; offset += 4)
        {
            (rgba[offset], rgba[offset + 2]) = (rgba[offset + 2], rgba[offset]);
        }
        var png = PngExporter.WritePngToMemory(257, 129, rgba);
        using (var stream = new FileStream(Path.Combine(_output, fixture.Id + ".png"), FileMode.CreateNew, FileAccess.Write))
        {
            await stream.WriteAsync(png, token);
        }
        var evidence = new JsonObject
        {
            ["case"] = fixture.Id, ["png"] = fixture.Id + ".png", ["samples"] = renderer.SampleCount,
            ["perspective"] = camera.Lens.IsPerspective, ["crossNode"] = fixture.CrossNode,
            ["foreground"] = fixture.Foreground, ["bgraSha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)),
            ["pngSha256"] = Convert.ToHexStringLower(SHA256.HashData(png))
        };
        var queries = new JsonArray();
        evidence["queries"] = queries;
        _viewDepth.Add(evidence);
        if (fixture.Crossing)
        {
            evidence["crossingSamples"] = CheckViewDepthCrossing(fixture, pixels, camera);
        }
        var mapping = new SceneTriangleInspectionProvider(new object(), 1, samples.Pose,
            new SceneTriangleInspectionLimits(3, 3, 3, 3), token);
        for (var index = 0; index < fixture.Locations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            queries.Add(RunViewDepthQuery(fixture, index, pixels, renderer, mapping, samples.Pose, camera, token));
        }
        CheckFrustumPixel(fixture.Id, pixels, new Vector2(.05f, .05f), 0);
        _trace.Write("view-depth-capture", (JsonObject)evidence.DeepClone());
        _cases++;
        _trace.Write("case-passed", new JsonObject { ["id"] = fixture.Id, ["cases"] = _cases });
    }

    /// <summary>Requires a half-red/half-green resolve where the four standard sample positions straddle a depth crossing.</summary>
    /// <param name="fixture">Exactly authored red slope and unadjusted green-plane control.</param>
    /// <param name="colors">Actual fenced four-sample resolved BGRA frame.</param><param name="camera">The actual displayed camera.</param>
    /// <returns>Independent per-sample geometry and fixed mixed-color evidence.</returns>
    private JsonObject CheckViewDepthCrossing(SceneViewDepthOffsetProbeInputs fixture, byte[] colors, CameraFrame camera)
    {
        var location = new SceneInspectionLocation(new Vector2(.5f, .55f), 257, 129);
        // Direct3D's standard four-sample pattern in pixel units, relative to the pixel center.
        ReadOnlySpan<Vector2> offsets = [new(-.125f, -.375f), new(.375f, -.125f),
            new(-.375f, .125f), new(.125f, .375f)];
        ReadOnlySpan<int> expectedWinners = [1, 0, 1, 0];
        var samples = new JsonArray();
        for (var sample = 0; sample < offsets.Length; sample++)
        {
            var position = location.Center + new Vector2(offsets[sample].X / 257, offsets[sample].Y / 129);
            var redPoint = fixture.OriginalPoint(camera, position, 0);
            var greenPoint = fixture.OriginalPoint(camera, position, 1);
            var redDepth = fixture.RasterDepth(camera, redPoint, 0);
            var greenDepth = fixture.RasterDepth(camera, greenPoint, 1);
            Require((redDepth < greenDepth ? 0 : 1) == expectedWinners[sample] &&
                Math.Abs(redDepth - greenDepth) > .00001,
                fixture.Id + ": independent sample geometry has the fixed depth winner " + sample);
            samples.Add(new JsonObject
            {
                ["sample"] = sample, ["pixelOffsetX"] = offsets[sample].X, ["pixelOffsetY"] = offsets[sample].Y,
                ["expectedOriginalInstance"] = expectedWinners[sample],
                ["redRasterDepth"] = redDepth, ["greenRasterDepth"] = greenDepth
            });
        }
        var offset = (location.PixelY * 257 + location.PixelX) * 4;
        var evidence = new JsonObject
        {
            ["case"] = fixture.Id, ["x"] = location.PixelX, ["y"] = location.PixelY,
            ["samples"] = samples, ["expectedBgra"] = new JsonArray(0, 188, 188, 255),
            ["actualBgra"] = new JsonArray(colors[offset], colors[offset + 1], colors[offset + 2], colors[offset + 3])
        };
        _trace.Write("view-depth-crossing", (JsonObject)evidence.DeepClone());
        Require(colors[offset] == 0 && colors[offset + 1] == 188 && colors[offset + 2] == 188 && colors[offset + 3] == 255,
            fixture.Id + ": fixed two-green/two-red sample resolve proves per-sample adjusted depth");
        return evidence;
    }

    /// <summary>Checks literal color/identity winners and the separate posed and test-depth protocols at an actual pixel.</summary>
    /// <param name="fixture">Independent source planes and fixed winner oracle.</param><param name="index">Fixed interior query index.</param>
    /// <param name="colors">Fenced native BGRA frame.</param><param name="renderer">Acknowledged renderer for that same frame.</param>
    /// <param name="mapping">Exact original node domain.</param><param name="pose">Unmodified published source pose.</param>
    /// <param name="camera">The actual viewport camera.</param><param name="token">Probe lifetime cancellation.</param>
    /// <returns>Owned bounded pixel, geometry and ordering evidence.</returns>
    private JsonObject RunViewDepthQuery(SceneViewDepthOffsetProbeInputs fixture, int index, byte[] colors,
        SceneRenderer renderer, SceneTriangleInspectionProvider mapping, ScenePoseWorkspace pose, CameraFrame camera,
        CancellationToken token)
    {
        var location = new SceneInspectionLocation(fixture.Locations[index], 257, 129);
        var winner = fixture.Winner(index);
        var colorOffset = (location.PixelY * 257 + location.PixelX) * 4;
        var evidence = new JsonObject
        {
            ["case"] = fixture.Id,
            ["x"] = location.PixelX, ["y"] = location.PixelY, ["expectedOriginalInstance"] = winner,
            ["actualBgra"] = new JsonArray(colors[colorOffset], colors[colorOffset + 1],
                colors[colorOffset + 2], colors[colorOffset + 3])
        };
        _trace.Write("view-depth-color", (JsonObject)evidence.DeepClone());
        Require(colors[colorOffset] == (winner == 2 ? 255 : 0) &&
            colors[colorOffset + 1] == (winner == 1 ? 255 : 0) &&
            colors[colorOffset + 2] == (winner == 0 ? 255 : 0) && colors[colorOffset + 3] == 255,
            fixture.Id + ": literal color winner at query " + index);
        var candidates = SceneInspectionCandidates.Create(mapping, pose, null, camera, location, token);
        Require(candidates.Count == fixture.Document.Nodes.Count,
            fixture.Id + ": all original plane candidates retained at query " + index);
        var device = _graphics.Device!;
        var fence = device.LastSignaledFence;
        var version = pose.Version;
        var frames = renderer.PresentedFrames;
        var pixels = renderer.Inspect(candidates, location, InspectionTriangleFaces.Both, token);
        Require(pixels.Length == candidates.Count && pose.Version == version && renderer.PresentedFrames == frames &&
            device.LastSignaledFence > fence && device.LastCompletedFence >= device.LastSignaledFence &&
            device.CompletedFenceValue != ulong.MaxValue && device.Device.DeviceRemovedReason.Success,
            fixture.Id + ": healthy completed inspection preserves the original displayed sample");
        var observed = new JsonArray();
        for (var candidate = 0; candidate < candidates.Count; candidate++)
        {
            var instance = fixture.CrossNode ? candidate : winner;
            Require(candidates[candidate].NodeIndex == candidate && candidates[candidate].FirstInstance == candidate &&
                candidates[candidate].InstanceCount == (fixture.CrossNode ? 1 : fixture.Document.Materials.Count),
                fixture.Id + ": exact original node range " + candidate);
            var pixel = pixels[candidate];
            Require(pixel.InstancePlusOne == instance + 1 && pixel.TrianglePlusOne == 1,
                fixture.Id + ": literal original raster identity " + candidate);
            observed.Add(CheckViewDepthPixel(fixture, camera, location, instance, pixel));
        }
        var results = SceneRasterInspectionResults.Resolve(mapping, pose, candidates, pixels, camera, location, 3,
            renderer.UsesRasterInspectionDepth, renderer.GetInspectionDrawOrder(), token);
        int[] expectedOrder = [0];
        if (fixture.CrossNode)
        {
            expectedOrder = fixture.Foreground ? [2, 0, 1] : [winner, 1 - winner];
        }
        Require(results.Select(result => result.Target.OccurrenceIndex).SequenceEqual(expectedOrder),
            fixture.Id + ": rendered winner and independent original occurrence ordering agree at query " + index);
        foreach (var result in results)
        {
            var candidate = result.Target.OccurrenceIndex;
            var instance = fixture.CrossNode ? candidate : winner;
            Require(ReferenceEquals(result.Target.Domain, mapping.Domain) && result.Kind == InspectionHitKind.RasterizedTriangle &&
                result.PrimitiveIndex == (fixture.CrossNode ? 0 : instance) && result.TriangleIndex == 0 &&
                result.Position == camera.Unproject(location.Center, pixels[candidate].Depth),
                fixture.Id + ": resolver retains original geometry evidence and source identity " + candidate);
        }
        evidence["pixels"] = observed;
        evidence["orderedOccurrences"] = new JsonArray(expectedOrder.Select(value => JsonValue.Create(value)).ToArray());
        evidence["fenceSubmitted"] = device.LastSignaledFence;
        evidence["fenceCompleted"] = device.LastCompletedFence;
        return evidence;
    }

    /// <summary>Separately checks authored plane intersection, projected original depth and analytic adjusted test depth.</summary>
    /// <param name="fixture">Independent original plane equations.</param><param name="camera">Actual native camera coefficients.</param>
    /// <param name="location">Actual sampled pixel center.</param><param name="instance">Original source plane identity.</param>
    /// <param name="pixel">Validated GPU depth pair.</param><returns>Copied numeric evidence with its explicit Float32 tolerance.</returns>
    private JsonObject CheckViewDepthPixel(SceneViewDepthOffsetProbeInputs fixture, CameraFrame camera,
        SceneInspectionLocation location, int instance, SceneInspectionPixel pixel)
    {
        var expectedPoint = fixture.OriginalPoint(camera, location.Center, instance);
        var clip = Vector4.Transform(new Vector4(expectedPoint, 1), camera.ViewProjection);
        var expectedDepth = clip.Z / clip.W;
        var depthTolerance = 4 * (MathF.BitIncrement(expectedDepth) - expectedDepth);
        var originalPoint = camera.Unproject(location.Center, pixel.Depth);
        var lower = camera.Unproject(location.Center, expectedDepth - depthTolerance);
        var upper = camera.Unproject(location.Center, expectedDepth + depthTolerance);
        var positionTolerance = Math.Max(Vector3.Distance(lower, expectedPoint), Vector3.Distance(upper, expectedPoint)) + .00001f;
        var expectedRaster = fixture.RasterDepth(camera, expectedPoint, instance);
        var evidence = new JsonObject
        {
            ["case"] = fixture.Id, ["originalInstance"] = instance,
            ["depth"] = pixel.Depth, ["rasterDepth"] = pixel.RasterDepth,
            ["expectedDepth"] = expectedDepth, ["expectedRasterDepth"] = expectedRaster,
            ["depthTolerance"] = depthTolerance, ["positionTolerance"] = positionTolerance,
            ["expectedPoint"] = new JsonArray(expectedPoint.X, expectedPoint.Y, expectedPoint.Z),
            ["originalPoint"] = new JsonArray(originalPoint.X, originalPoint.Y, originalPoint.Z)
        };
        _trace.Write("view-depth-pixel", (JsonObject)evidence.DeepClone());
        Require(Math.Abs(pixel.Depth - expectedDepth) <= depthTolerance &&
            Vector3.Distance(originalPoint, expectedPoint) <= positionTolerance,
            fixture.Id + ": original hit unprojects onto the independently authored plane " + instance);
        Require(Math.Abs(pixel.RasterDepth - expectedRaster) <= depthTolerance,
            fixture.Id + ": independent affine view-depth or normalized orthographic offset " + instance);
        Require(fixture.UsesOffset(instance) ? pixel.RasterDepth < pixel.Depth - depthTolerance :
            BitConverter.SingleToUInt32Bits(pixel.Depth) == BitConverter.SingleToUInt32Bits(pixel.RasterDepth),
            fixture.Id + ": original and tested depth channels remain independent " + instance);
        return evidence;
    }

    /// <summary>Checks literal coplanar ordering through production preparation, color readback and original-node picking.</summary>
    /// <param name="fixture">Fixed source priorities, colors and original winning instance.</param>
    /// <param name="lease">Retained native device lease.</param><param name="surface">Bounded real swap-chain target.</param>
    /// <param name="token">Probe lifetime cancellation.</param><returns>Completion after actual raster and inspection evidence.</returns>
    private async Task RunDrawOrderAsync(
        (string Id, ModelDocument Document, byte Red, byte Green, uint InstancePlusOne) fixture,
        Direct3D12GraphicsLease lease, Direct3D12Surface surface, CancellationToken token)
    {
        var source = new SceneRasterInspectionSource(fixture.Document);
        _sources.Add(source);
        var prepared = await PreparedScene.CreateAsync(source.AcquireAsync,
            new NativeScenePreparationOptions(Megabyte, Megabyte, Megabyte), true, token);
        _preparedSources.Add(prepared);
        var samples = prepared.Samples;
        Require(ReferenceEquals(prepared.Document, fixture.Document) &&
            ReferenceEquals(samples.Pose.Document.Materials[0], fixture.Document.Materials[0]) &&
            ReferenceEquals(samples.Pose.Document.Materials[1], fixture.Document.Materials[1]) &&
            fixture.Document.Animations.Count == 0 && source.Acquisitions == 1 && source.Releases == 0,
            fixture.Id + ": native preparation retains static source material identities and source lease");
        var bounds = prepared.GetPreviewBounds();
        Require(bounds is not null && bounds.Minimum == new Vector3(-.9f, -.9f, 0) &&
            bounds.Maximum == new Vector3(.9f, .9f, 0), fixture.Id + ": staged presentation retains exact geometry bounds");
        var appearance = SceneRasterInspectionInputs.Appearance();
        var camera = appearance.CreateFrame(257f / 129);
        var renderer = new SceneRenderer(samples, prepared.Pixels,
            new SceneRenderBudget(Megabyte, Megabyte, Megabyte, Megabyte), appearance.CreateParameters(camera));
        _cleanup.Add(renderer, fixture.Id + " renderer");
        renderer.Initialize(lease);
        var frame = new NativeViewportFrame(31, Stopwatch.GetTimestamp(), 0);
        Require(renderer.Render(surface, in frame), fixture.Id + ": coplanar source frame presented");
        _frames++;
        Require(renderer.LastDrawCount == 2 && samples.Pose.Instances.Count == 2,
            fixture.Id + ": both original primitives submitted");
        var pixels = surface.CapturePresentedFrame(Megabyte, token);
        Require(pixels.Length == 257 * 129 * 4, fixture.Id + ": complete bounded BGRA readback");
        var location = new SceneInspectionLocation(new Vector2(.5f, .53f), 257, 129);
        RecordDrawOrderPixels(fixture.Id, pixels, location, fixture.Red, fixture.Green);
        var mapping = new SceneTriangleInspectionProvider(new object(), 1, samples.Pose,
            new SceneTriangleInspectionLimits(4, 4, 4, 4), token);
        var candidates = SceneInspectionCandidates.Create(mapping, samples.Pose, null, camera, location, token);
        if (fixture.Document.Nodes.Count == 2)
        {
            Require(candidates.Count == 2, fixture.Id + ": both original node candidates retained");
            for (var index = 0; index < candidates.Count; index++)
            {
                Require(candidates[index].NodeIndex == index && candidates[index].FirstInstance == index &&
                    candidates[index].InstanceCount == 1, fixture.Id + ": unchanged original node/primitive identity " + index);
            }
            var results = RunQuery(fixture.Id,
                new SceneRasterInspectionQuery("coplanar-cross-node", location.Center, [1, 2], [1, 1], [0, 0]),
                renderer, mapping, samples.Pose, candidates, camera, location, token);
            Require(results.Count == 2 && results[0].Target.OccurrenceIndex == fixture.InstancePlusOne - 1 &&
                results[1].Target.OccurrenceIndex == 2 - fixture.InstancePlusOne,
                fixture.Id + ": visible authored-order winner is first while both original node hits remain");
        }
        else
        {
            Require(candidates.Count == 1 && candidates[0].NodeIndex == 0 && candidates[0].FirstInstance == 0 &&
                candidates[0].InstanceCount == 2, fixture.Id + ": same-node candidate retains both original primitive identities");
            var results = RunQuery(fixture.Id,
                new SceneRasterInspectionQuery("coplanar-winner", location.Center, [fixture.InstancePlusOne], [1], [0]),
                renderer, mapping, samples.Pose, candidates, camera, location, token);
            Require(results.Count == 1 && results[0].Target.OccurrenceIndex == 0,
                fixture.Id + ": actual raster winner resolves to the original node");
        }
        _cases++;
        _trace.Write("case-passed", new JsonObject { ["id"] = fixture.Id, ["cases"] = _cases });
    }

    /// <summary>Saves a bounded actual GPU PNG and checks literal red/green winner and black background pixels.</summary>
    /// <param name="id">Fresh fixture filename stem.</param><param name="pixels">Exactly 257-by-129 tight BGRA pixels.</param>
    /// <param name="location">Interior physical pixel shared with candidate picking.</param>
    /// <param name="red">Independent expected red byte.</param><param name="green">Independent expected green byte.</param>
    private void RecordDrawOrderPixels(string id, byte[] pixels, SceneInspectionLocation location, byte red, byte green)
    {
        var rgba = (byte[])pixels.Clone();
        for (var offset = 0; offset < rgba.Length; offset += 4)
            (rgba[offset], rgba[offset + 2]) = (rgba[offset + 2], rgba[offset]);
        var png = PngExporter.WritePngToMemory(257, 129, rgba);
        using (var stream = new FileStream(Path.Combine(_output, id + ".png"), FileMode.CreateNew, FileAccess.Write))
            stream.Write(png);
        var pixel = (location.PixelY * 257 + location.PixelX) * 4;
        var evidence = new JsonObject
        {
            ["case"] = id, ["png"] = id + ".png", ["width"] = 257, ["height"] = 129,
            ["expectedBgra"] = new JsonArray(0, green, red, 255),
            ["actualBgra"] = new JsonArray(pixels[pixel], pixels[pixel + 1], pixels[pixel + 2], pixels[pixel + 3]),
            ["bgraSha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)),
            ["pngSha256"] = Convert.ToHexStringLower(SHA256.HashData(png)),
            ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
            ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0
        };
        _drawOrder.Add(evidence);
        _trace.Write("draw-order-capture", (JsonObject)evidence.DeepClone());
        Require(pixels[pixel] == 0 && pixels[pixel + 1] == green && pixels[pixel + 2] == red && pixels[pixel + 3] == 255,
            id + ": independently expected coplanar winner color");
        CheckFrustumPixel(id, pixels, new Vector2(.05f, .05f), 0);
    }

    /// <summary>Compares complete raster output against a separately authored visible-only scene while counting submitted draws.</summary>
    /// <param name="lease">The retained native device lease.</param><param name="surface">The fixed real swap-chain target.</param>
    /// <param name="token">The probe lifetime checked during preparation, readback and inspection.</param>
    /// <returns>Completion after exact pixel comparison, draw-count reduction and original occurrence picking.</returns>
    private async Task RunFrustumAsync(Direct3D12GraphicsLease lease, Direct3D12Surface surface, CancellationToken token)
    {
        var appearance = SceneRasterInspectionInputs.Appearance();
        var camera = appearance.CreateFrame(257f / 129);
        byte[]? referencePixels = null;
        foreach (var document in new[] { SceneFrustumProbeInputs.VisibleOnly(), SceneFrustumProbeInputs.Full() })
        {
            token.ThrowIfCancellationRequested();
            var full = document.Name == "frustum-full";
            var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
            var samples = evaluator.CreateWorkspace(0, Megabyte, token);
            evaluator.EvaluateRest(samples, token);
            var textures = await SceneTexturePixels.PrepareAsync(samples.Pose, Megabyte, Megabyte, token);
            // Twenty-six double-buffered placement resources each require native 64 KiB alignment.
            var renderer = new SceneRenderer(samples, textures,
                new SceneRenderBudget(4 * Megabyte, Megabyte, Megabyte, Megabyte), appearance.CreateParameters(camera));
            _cleanup.Add(renderer, document.Name + " renderer");
            renderer.Initialize(lease);
            var frame = new NativeViewportFrame(31, Stopwatch.GetTimestamp(), 0);
            Require(renderer.Render(surface, in frame), document.Name + ": frame presented");
            _frames++;
            var pixels = surface.CapturePresentedFrame(Megabyte, token);
            Require(pixels.Length == 257 * 129 * 4, document.Name + ": complete bounded BGRA readback");
            Require(renderer.LastDrawCount == 2, document.Name + ": exactly two submitted visible draws");
            Require(samples.Pose.Instances.Count == (full ? 26 : 2), document.Name + ": original instances retained");
            CheckFrustumPixel(document.Name, pixels, new Vector2(0.5f, 0.53f), 255);
            CheckFrustumPixel(document.Name, pixels, new Vector2(0.94f, 0.7f), 255);
            CheckFrustumPixel(document.Name, pixels, new Vector2(0.05f, 0.05f), 0);
            if (!full) referencePixels = pixels;
            else
            {
                Require(referencePixels is not null && pixels.AsSpan().SequenceEqual(referencePixels),
                    "frustum: full scene pixels exactly match independently authored visible-only scene");
                Require(renderer.LastDrawCount < samples.Pose.Instances.Count,
                    "frustum: offscreen placements reduce submitted draws without deleting source instances");
                var mapping = new SceneTriangleInspectionProvider(new object(), 1, samples.Pose,
                    new SceneTriangleInspectionLimits(32, 32, 32, 16), token);
                var location = new SceneInspectionLocation(new Vector2(0.5f, 0.53f), 257, 129);
                var candidates = SceneInspectionCandidates.Create(mapping, samples.Pose, null, camera, location, token);
                int[] originalNodes = [4, 5, 10, 11, 16, 17, 22, 23, 24];
                Require(candidates.Select(static candidate => candidate.NodeIndex).SequenceEqual(originalNodes),
                    "frustum: center candidates retain original nodes including conservative near/far candidates");
                var results = RunQuery("frustum-full", new SceneRasterInspectionQuery("center-original-identity", location.Center,
                    [0, 0, 0, 0, 0, 0, 0, 0, 25], [0, 0, 0, 0, 0, 0, 0, 0, 1], [0, 0, 0, 0, 0, 0, 0, 0, 0]),
                    renderer, mapping, samples.Pose, candidates, camera, location, token);
                Require(results.Count == 1 && results[0].Target.OccurrenceIndex == 24,
                    "frustum: center raster hit remains original occurrence twenty-four");
            }
            _frustum.Add(new JsonObject
            {
                ["case"] = document.Name, ["sourceInstances"] = samples.Pose.Instances.Count,
                ["submittedDraws"] = renderer.LastDrawCount, ["expectedDraws"] = 2,
                ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)),
                ["matchesVisibleOnly"] = full,
                ["scope"] = "ordinary posed placements; camera-dependent geometry remains outside this qualification"
            });
        }
        _cases++;
        _trace.Write("case-passed", new JsonObject { ["id"] = "frustum-visible-equivalence", ["cases"] = _cases });
    }

    /// <summary>Checks independently selected foreground, clipping-edge and background pixels in actual raster output.</summary>
    /// <param name="id">The source fixture identity.</param><param name="pixels">The complete tight BGRA readback.</param>
    /// <param name="position">The independently selected normalized pixel location.</param><param name="gray">Expected opaque grayscale byte.</param>
    private void CheckFrustumPixel(string id, byte[] pixels, Vector2 position, byte gray)
    {
        var location = new SceneInspectionLocation(position, 257, 129);
        var offset = (location.PixelY * 257 + location.PixelX) * 4;
        Require(pixels[offset] == gray && pixels[offset + 1] == gray && pixels[offset + 2] == gray && pixels[offset + 3] == 255,
            id + ": literal raster color at " + position);
    }

    /// <summary>Stages one exact scene, then submits bounded identity queries through the production native renderer.</summary>
    /// <param name="fixture">Original geometry and independent literal expectations.</param>
    /// <param name="lease">Retained window graphics lease.</param><param name="surface">Fixed physical visible surface.</param>
    /// <param name="token">Probe lifetime cancellation.</param>
    private async Task RunCaseAsync(SceneRasterInspectionCase fixture, Direct3D12GraphicsLease lease,
        Direct3D12Surface surface, CancellationToken token)
    {
        var evaluator = new SceneSampleEvaluator(fixture.Document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, Megabyte, token);
        evaluator.EvaluateRest(samples, token);
        var textures = await SceneTexturePixels.PrepareAsync(samples.Pose, Megabyte, Megabyte, token);
        var appearance = SceneRasterInspectionInputs.Appearance(fixture.Wireframe);
        var camera = appearance.CreateFrame(257f / 129);
        var parameters = fixture.Id == "rest-hidden-parent"
            ? new SceneRenderParameters(camera.ViewProjection, camera.Pose.Position, camera.Pose.Forward,
                Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero, perspective: false)
            : appearance.CreateParameters(camera);
        if (fixture.Id == "rest-hidden-parent")
        {
            Require(parameters.Camera is null, fixture.Id + ": static visibility uses matrix-only render parameters");
        }
        var renderer = new SceneRenderer(samples, textures,
            new SceneRenderBudget(Megabyte, Megabyte, Megabyte, Megabyte), parameters);
        _cleanup.Add(renderer, fixture.Id + " renderer");
        renderer.Initialize(lease);
        var frame = new NativeViewportFrame(31, Stopwatch.GetTimestamp(), 0);
        Require(renderer.Render(surface, in frame), fixture.Id + ": visible source frame presented");
        _frames++;
        var restVisibility = fixture.Id is "rest-hidden-mesh" or "rest-hidden-parent";
        if (restVisibility)
        {
            CheckRestVisibility(fixture, renderer, samples.Pose, surface, token);
        }
        var mapping = new SceneTriangleInspectionProvider(new object(), 1, samples.Pose,
            new SceneTriangleInspectionLimits(16, 16, 64, 16), token);
        ScenePresentationWorkspace? presentation = null;
        // Keep hidden geometry in these candidates: the renderer, not the probe's broad phase, must reject it.
        if (!restVisibility && ScenePresentationWorkspace.HasEffects(fixture.Document))
        {
            presentation = new ScenePresentationWorkspace(fixture.Document, samples.Pose.SceneIndex, token);
            presentation.Update(samples.Pose, camera, token);
        }
        foreach (var query in fixture.Queries)
        {
            var location = new SceneInspectionLocation(query.Position, 257, 129);
            var candidates = SceneInspectionCandidates.Create(mapping, samples.Pose, presentation, camera, location, token);
            Require(candidates.Count == query.Instances.Length, fixture.Id + ": complete candidate batch " + query.Id);
            var results = RunQuery(fixture.Id, query, renderer, mapping, samples.Pose, candidates, camera, location, token);
            if (fixture.Cycle)
            {
                CheckCycling(mapping, results);
                using var canceled = new CancellationTokenSource();
                canceled.Cancel();
                var fence = _graphics.Device!.LastSignaledFence;
                var rejected = false;
                try { _ = renderer.Inspect(candidates, location, query.Faces, canceled.Token); }
                catch (OperationCanceledException) { rejected = true; }
                Require(rejected && _graphics.Device.LastSignaledFence == fence,
                    "canceled inspection performs no GPU submission");
                _ = RunQuery(fixture.Id + "-after-cancellation", query, renderer, mapping, samples.Pose,
                    candidates, camera, location, token);
                _ = RunQuery(fixture.Id + "-repeat", query, renderer, mapping, samples.Pose,
                    candidates, camera, location, token);
            }
        }
        if (fixture.Id == "facing-joint-skin")
            RunFacingSkinCameraSequence(renderer, surface, evaluator, samples, mapping, camera, token);
        if (fixture.Id.StartsWith("two-sided-skin-", StringComparison.Ordinal))
            await RunTwoSidedSkinSequenceAsync(fixture, renderer, samples, mapping, lease, surface, token);
        _cases++;
        _trace.Write("case-passed", new JsonObject { ["id"] = fixture.Id, ["cases"] = _cases });
    }

    /// <summary>Checks static inherited visibility through actual color draws without pruning the source topology.</summary>
    /// <param name="fixture">Direct-hidden or hidden-parent scene with a visible sibling.</param>
    /// <param name="renderer">The acknowledged production renderer.</param><param name="pose">Its complete original pose.</param>
    /// <param name="surface">The existing bounded native target.</param><param name="token">Probe lifetime cancellation.</param>
    private void CheckRestVisibility(SceneRasterInspectionCase fixture, SceneRenderer renderer, ScenePoseWorkspace pose,
        Direct3D12Surface surface, CancellationToken token)
    {
        var document = fixture.Document;
        var hiddenParent = fixture.Id == "rest-hidden-parent";
        Require(ReferenceEquals(pose.Document, document) && document.Nodes.Count == (hiddenParent ? 3 : 2) &&
            document.Meshes.Count == 1 && pose.Instances.Count == 2 &&
            pose.Instances[0].NodeIndex == (hiddenParent ? 1 : 0) &&
            pose.Instances[1].NodeIndex == document.Nodes.Count - 1 &&
            pose.Instances.All(static instance => instance.MeshIndex == 0 && instance.PrimitiveIndex == 0),
            fixture.Id + ": original topology, shared mesh and instance identities retained");
        Require(document.Animations.Count == 0 && document.Nodes.All(static node =>
                node.Presentation is null && node.Billboard is null) && !document.Nodes[0].Visible &&
            document.Nodes[^1].Visible && (!hiddenParent ||
                (document.Nodes[0].Children.Count == 1 && document.Nodes[0].Children[0] == 1 && document.Nodes[1].Visible)),
            fixture.Id + ": authored rest visibility is the only presentation effect");
        Require(renderer.LastDrawCount == 1, fixture.Id + ": only the visible sibling is submitted");
        var pixels = surface.CapturePresentedFrame(Megabyte, token);
        Require(pixels.Length == 257 * 129 * 4, fixture.Id + ": complete bounded color readback");
        CheckFrustumPixel(fixture.Id, pixels, fixture.Queries[0].Position, 0);
        CheckFrustumPixel(fixture.Id, pixels, fixture.Queries[1].Position, 255);
        var rgba = (byte[])pixels.Clone();
        for (var offset = 0; offset < rgba.Length; offset += 4)
        {
            (rgba[offset], rgba[offset + 2]) = (rgba[offset + 2], rgba[offset]);
        }
        var png = PngExporter.WritePngToMemory(257, 129, rgba);
        using (var stream = new FileStream(Path.Combine(_output, fixture.Id + ".png"), FileMode.CreateNew, FileAccess.Write))
        {
            stream.Write(png);
        }
        _restVisibility.Add(new JsonObject
        {
            ["case"] = fixture.Id, ["hiddenParent"] = hiddenParent,
            ["originalNodes"] = document.Nodes.Count, ["originalInstances"] = pose.Instances.Count,
            ["submittedDraws"] = renderer.LastDrawCount,
            ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)),
            ["png"] = fixture.Id + ".png", ["pngSha256"] = Convert.ToHexStringLower(SHA256.HashData(png))
        });
    }

    /// <summary>Qualifies two-sided reflected skin visibility and existing lighting independently of a single-sided source declaration.</summary>
    /// <param name="fixture">The explicit AuthoredFront fixture with independently specified geometry and normals.</param>
    /// <param name="renderer">Its initialized production renderer.</param><param name="samples">Its original sampled geometry.</param>
    /// <param name="mapping">The original-node inspection identity domain.</param><param name="lease">Current native device lease.</param>
    /// <param name="surface">The bounded real swap-chain target.</param><param name="token">Probe cancellation.</param>
    /// <returns>Completion after both camera sides pass geometric queries and actual color readback.</returns>
    /// <remarks>The source declaration governs single-sided visibility only. This fixture qualifies Shared's existing
    /// two-sided shader: inverse-transpose authored normals survive X reflection, then SV_IsFrontFace reverses the
    /// normal on the geometric back. It does not claim any game's two-sided lighting or deformation convention.</remarks>
    private async Task RunTwoSidedSkinSequenceAsync(SceneRasterInspectionCase fixture, SceneRenderer renderer,
        SceneSampleWorkspace samples, SceneTriangleInspectionProvider mapping, Direct3D12GraphicsLease lease,
        Direct3D12Surface surface, CancellationToken token)
    {
        var source = fixture.Document;
        var ordinary = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            source.Materials, source.Images, source.Samplers, source.Animations, source.DefaultSceneIndex,
            source.SourceIdentity, source.ExtrasJson, source.Skins);
        var ordinaryEvaluator = new SceneSampleEvaluator(ordinary, cancellationToken: token);
        var ordinarySamples = ordinaryEvaluator.CreateWorkspace(0, Megabyte, token);
        ordinaryEvaluator.EvaluateRest(ordinarySamples, token);
        var textures = await SceneTexturePixels.PrepareAsync(ordinarySamples.Pose, Megabyte, Megabyte, token);
        var appearance = SceneRasterInspectionInputs.Appearance();
        var ordinaryRenderer = new SceneRenderer(ordinarySamples, textures,
            new SceneRenderBudget(Megabyte, Megabyte, Megabyte, Megabyte),
            appearance.CreateParameters(appearance.CreateFrame(257f / 129)));
        _cleanup.Add(ordinaryRenderer, fixture.Id + " undeclared renderer");
        ordinaryRenderer.Initialize(lease);

        var positions = samples.Pose.GetWorldPositions(0).Span;
        Require(positions[0] == new Vector3(0.9f, -0.9f, 0) && positions[1] == new Vector3(-0.9f, -0.9f, 0) &&
            positions[2] == new Vector3(0, 0.9f, 0), fixture.Id + ": skin reflection excludes mesh-node translation");
        var material = source.Materials[0];
        if (!material.Unlit)
            Require(samples.Normals.GetWorldNormals(0).ToArray().All(static normal => normal == Vector3.UnitZ),
                fixture.Id + ": reflected skin keeps the independently authored +Z normal");
        foreach (var cameraSide in new[] { 1, -1 })
        {
            token.ThrowIfCancellationRequested();
            var current = appearance.WithCamera(new CameraPose(new Vector3(0, 0, 2 * cameraSide),
                new Vector3(0, 0, -cameraSide), Vector3.UnitY), appearance.Lens);
            var camera = current.CreateFrame(257f / 129);
            var parameters = current.CreateParameters(camera);
            var frame = new NativeViewportFrame(31, Stopwatch.GetTimestamp(), 0);
            ordinaryRenderer.SetParameters(parameters);
            Require(ordinaryRenderer.Render(surface, in frame), fixture.Id + ": undeclared camera side " + cameraSide);
            _frames++;
            var ordinaryPixels = surface.CapturePresentedFrame(Megabyte, token);
            renderer.SetParameters(parameters);
            Require(renderer.Render(surface, in frame), fixture.Id + ": declared camera side " + cameraSide);
            _frames++;
            var pixels = surface.CapturePresentedFrame(Megabyte, token);
            Require(pixels.AsSpan().SequenceEqual(ordinaryPixels),
                fixture.Id + ": full rendered frame matches undeclared two-sided skin at camera side " + cameraSide);
            // Light is +Z, ambient is zero. The reflected triangle is back-facing from +Z, so lit output is black.
            // From -Z the +Z authored normal receives unit Lambert light. Gray128 normal data has equal positive
            // XYZ, giving exactly 1/sqrt(3) diffuse light and approximately sRGB byte 200 after normalization.
            var expected = material.Unlit ? 255 : cameraSide > 0 ? 0 : material.NormalTexture is null ? 255 : 200;
            var location = new SceneInspectionLocation(new Vector2(0.5f, 0.53f), 257, 129);
            CheckSkinLighting(fixture.Id, pixels, location, expected, cameraSide);
            var candidates = SceneInspectionCandidates.Create(mapping, samples.Pose, null, camera, location, token);
            Require(candidates.Count == 1, fixture.Id + ": one exact skin candidate from either side");
            foreach (var faces in new[] { InspectionTriangleFaces.Both, InspectionTriangleFaces.Front, InspectionTriangleFaces.Back })
            {
                var hit = faces == InspectionTriangleFaces.Both ||
                    (cameraSide < 0 ? faces == InspectionTriangleFaces.Front : faces == InspectionTriangleFaces.Back);
                uint expectedIdentity = hit ? 1u : 0u;
                _ = RunQuery(fixture.Id + "-camera-" + cameraSide,
                    new SceneRasterInspectionQuery("geometric-" + faces, location.Center,
                        [expectedIdentity], [expectedIdentity], [0], faces),
                    renderer, mapping, samples.Pose, candidates, camera, location, token);
            }
        }
    }

    /// <summary>Checks literal interior lighting and records a digest of the complete fenced BGRA readback.</summary>
    /// <param name="id">The material fixture identity.</param><param name="pixels">Tightly packed 257-by-129 BGRA bytes.</param>
    /// <param name="location">An independently selected interior pixel.</param><param name="expected">Expected sRGB gray byte.</param>
    /// <param name="cameraSide">Positive or negative source-Z camera side.</param>
    private void CheckSkinLighting(string id, byte[] pixels, SceneInspectionLocation location, int expected, int cameraSide)
    {
        Require(pixels.Length == 257 * 129 * 4, id + ": exact bounded color readback size");
        var offset = checked((location.PixelY * 257 + location.PixelX) * 4);
        Require(Math.Abs(pixels[offset] - expected) <= 2 && Math.Abs(pixels[offset + 1] - expected) <= 2 &&
            Math.Abs(pixels[offset + 2] - expected) <= 2 && pixels[offset + 3] == 255,
            id + ": literal lit color from camera side " + cameraSide);
        _lighting.Add(new JsonObject
        {
            ["case"] = id, ["cameraSideZ"] = cameraSide, ["expectedSrgbGray"] = expected,
            ["actualBgra"] = new JsonArray(pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]),
            ["fullFrameMatchesUndeclared"] = true, ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)),
            ["scope"] = "Shared two-sided shader behavior; no game-specific lighting parity claim"
        });
    }

    /// <summary>Restages facing-joint geometry on camera-only changes and after the sample pair switches.</summary>
    /// <param name="renderer">Current production renderer.</param><param name="surface">Retained target.</param>
    /// <param name="evaluator">The scene's absolute sample evaluator.</param><param name="samples">Its fixed pair owner.</param>
    /// <param name="mapping">Original mesh identity.</param><param name="camera">The initial exact camera.</param>
    /// <param name="token">Probe lifetime cancellation.</param>
    private void RunFacingSkinCameraSequence(SceneRenderer renderer, Direct3D12Surface surface,
        SceneSampleEvaluator evaluator, SceneSampleWorkspace samples, SceneTriangleInspectionProvider mapping,
        CameraFrame camera, CancellationToken token)
    {
        var revision = samples.Revision;
        var location = new SceneInspectionLocation(new Vector2(0.60f, 0.53f), 257, 129);
        SceneInspectionCandidate[] candidates = [new(0, 0, 0, 1, false)];
        var rolled = new CameraFrame(new CameraPose(camera.Pose.Position, camera.Pose.Forward, -camera.Pose.Up),
            camera.Lens, camera.AspectRatio);
        var appearance = SceneRasterInspectionInputs.Appearance();
        var frame = new NativeViewportFrame(31, Stopwatch.GetTimestamp(), 0);
        renderer.SetParameters(appearance.CreateParameters(rolled));
        Require(renderer.Render(surface, in frame), "facing skin: camera-only roll rendered");
        _frames++;
        Require(samples.Revision == revision, "facing skin: camera roll leaves the animation clock unchanged");
        _ = RunQuery("facing-skin-rolled", new("shrunken-blend-miss", location.Center, [0], [0], [0]),
            renderer, mapping, samples.Pose, candidates, rolled, location, token);
        renderer.SetParameters(appearance.CreateParameters(camera));
        Require(renderer.Render(surface, in frame), "facing skin: original camera restored");
        _frames++;
        _ = RunQuery("facing-skin-restored", new("exact-reseek", location.Center, [1], [1], [0]),
            renderer, mapping, samples.Pose, candidates, camera, location, token);
        evaluator.EvaluateRest(samples, token);
        Require(renderer.Render(surface, in frame), "facing skin: alternate complete pose pair rendered");
        _frames++;
        _ = RunQuery("facing-skin-pair", new("same-geometry-new-pair", location.Center, [1], [1], [0]),
            renderer, mapping, samples.Pose, candidates, camera, location, token);
    }

    /// <summary>Validates actual copied device identities, depth and source-bound result construction without a CPU hit oracle.</summary>
    /// <param name="id">Case identity.</param><param name="query">Independent literal expected hits.</param>
    /// <param name="renderer">Already staged native renderer.</param><param name="mapping">Exact original source mapping.</param>
    /// <param name="pose">The renderer's acknowledged pose.</param><param name="candidates">Complete conservative original-node ranges.</param>
    /// <param name="camera">The exact displayed frame.</param><param name="location">Fixed physical pixel location.</param>
    /// <param name="token">Probe lifetime cancellation.</param><returns>Owned results from actual native samples.</returns>
    private IReadOnlyList<InspectionResult> RunQuery(string id, SceneRasterInspectionQuery query, SceneRenderer renderer,
        SceneTriangleInspectionProvider mapping, ScenePoseWorkspace pose, IReadOnlyList<SceneInspectionCandidate> candidates,
        CameraFrame camera, SceneInspectionLocation location, CancellationToken token)
    {
        var device = _graphics.Device!;
        var fenceBefore = device.LastSignaledFence;
        var frames = renderer.PresentedFrames;
        var version = pose.Version;
        var pixels = renderer.Inspect(candidates, location, query.Faces, token);
        Require(pixels.Length == candidates.Count, id + ": one copied pixel per original node");
        Require(device.LastSignaledFence > fenceBefore && device.LastCompletedFence >= device.LastSignaledFence &&
            device.CompletedFenceValue != ulong.MaxValue && device.Device.DeviceRemovedReason.Success,
            id + ": completed healthy inspection fence");
        Require(renderer.PresentedFrames == frames && pose.Version == version,
            id + ": inspection preserves displayed frame and sample");
        var observed = new JsonArray();
        for (var index = 0; index < pixels.Length; index++)
        {
            var pixel = pixels[index];
            Require(pixel.InstancePlusOne == query.Instances[index] && pixel.TrianglePlusOne == query.Triangles[index],
                id + "/" + query.Id + ": literal source identities for candidate " + index);
            if (pixel.InstancePlusOne != 0)
                Require(Math.Abs(camera.Unproject(location.Center, pixel.Depth).Z - query.WorldZ[index]) < 0.0001f,
                    id + "/" + query.Id + ": independently authored plane depth for candidate " + index);
            observed.Add(new JsonObject { ["node"] = candidates[index].NodeIndex,
                ["instancePlusOne"] = pixel.InstancePlusOne, ["trianglePlusOne"] = pixel.TrianglePlusOne,
                ["depth"] = pixel.Depth, ["rasterDepth"] = pixel.RasterDepth });
        }
        var results = SceneRasterInspectionResults.Resolve(mapping, pose, candidates, pixels, camera, location, 16,
            renderer.UsesRasterInspectionDepth, renderer.GetInspectionDrawOrder(), token);
        Require(results.Count == query.Instances.Count(value => value != 0) &&
            results.All(result => result.Kind == InspectionHitKind.RasterizedTriangle &&
                ReferenceEquals(result.Target.Domain, mapping.Domain)), id + ": exact raster result provenance");
        var orderedOccurrences = new JsonArray();
        foreach (var result in results) orderedOccurrences.Add(result.Target.OccurrenceIndex);
        _queries.Add(new JsonObject { ["case"] = id, ["query"] = query.Id, ["x"] = location.PixelX,
            ["y"] = location.PixelY, ["faces"] = query.Faces.ToString(), ["pixels"] = observed,
            ["orderedOccurrences"] = orderedOccurrences,
            ["fenceBefore"] = fenceBefore, ["fenceSubmitted"] = device.LastSignaledFence,
            ["fenceCompleted"] = device.LastCompletedFence, ["rasterInspectionPassed"] = true });
        return results;
    }

    /// <summary>Cycles actual GPU-derived opaque placements and retains bounded previous selection.</summary>
    /// <param name="mapping">Current exact original-node domain.</param>
    /// <param name="results">Both independently rasterized opaque placements, nearest first.</param>
    private void CheckCycling(SceneTriangleInspectionProvider mapping, IReadOnlyList<InspectionResult> results)
    {
        Require(results.Count == 2 && results[0].Target.OccurrenceIndex == 0 && results[1].Target.OccurrenceIndex == 1,
            "opaque placements retain near-to-far order for repeated clicks");
        var selection = new InspectionSelection(4, 16);
        selection.Bind(mapping.Domain);
        foreach (var occurrence in new[] { 0, 1, 0 })
            Require(selection.TryApply(selection.BeginQuery(), results, InspectionMissBehavior.RetainSelection) &&
                selection.SelectedTarget?.OccurrenceIndex == occurrence &&
                selection.CurrentResult?.Kind == InspectionHitKind.RasterizedTriangle,
                "GPU-derived repeated-click selection " + occurrence);
        Require(selection.Back() && selection.SelectedTarget?.OccurrenceIndex == 1, "GPU-derived selection history");
    }

    /// <summary>Replaces actually presented sources, rejects stale domains and retires source leases before unmounting.</summary>
    /// <param name="view">Retained mounted production view.</param><param name="first">First exact fixture scene.</param>
    /// <param name="second">Different replacement scene.</param><param name="token">Probe lifetime cancellation.</param>
    private async Task RunMountedAsync(NativeSceneView view, ModelDocument first, ModelDocument second, CancellationToken token)
    {
        view.Configure(_graphics);
        view.ConfigureInspection(new SceneTriangleInspectionLimits(16, 16, 64, 16), 4);
        var preparation = new NativeScenePreparationOptions(Megabyte, Megabyte, Megabyte);
        var limits = new NativeSceneLimits(Megabyte, Megabyte, 8 * Megabyte, Megabyte);
        var firstSource = new SceneRasterInspectionSource(first);
        var secondSource = new SceneRasterInspectionSource(second);
        _sources.Add(firstSource);
        _sources.Add(secondSource);
        Require(await view.ReplaceAsync(firstSource.AcquireAsync, preparation, SceneRasterInspectionInputs.Appearance(), limits, token),
            "mounted first source adopted");
        await WaitPresentedAsync(view, token);
        var firstRequest = view.Snapshot.RequestIdentity;
        var map = view.CreatePlanMap(new MapCoordinateSpace("raster-fixture", null, "units",
            Vector3.Zero, Vector3.UnitX, Vector3.UnitY), token);
        var target = new InspectionTarget(map.Domain, 0);
        Require(view.TryRestoreInspection(map.Domain, target) && view.Inspection.SelectedTarget?.Equals(target) == true,
            "mounted exact source target restored");
        Require(await view.ReplaceAsync(secondSource.AcquireAsync, preparation, SceneRasterInspectionInputs.Appearance(), limits, token),
            "mounted replacement source adopted");
        await WaitPresentedAsync(view, token);
        Require(view.Snapshot.RequestIdentity != firstRequest && ReferenceEquals(view.Snapshot.Document, second) &&
            firstSource.Acquisitions == 1 && firstSource.Releases == 1 && secondSource.Releases == 0,
            "mounted source replacement retires only obsolete ownership");
        Require(!view.TryRestoreInspection(map.Domain, target) && view.Inspection.SelectedTarget is null,
            "mounted replaced inspection domain rejected");
        Require(view.XamlRoot is not null, "native view remains mounted before retirement");
        await view.DisposeAsync();
        Require(view.XamlRoot is not null && view.Snapshot.State == NativeSceneViewState.Disposed &&
            secondSource.Acquisitions == 1 && secondSource.Releases == 1 && view.Snapshot.RetainedCleanupFailures == 0,
            "mounted native view drains and releases current source before unmounting");
        _cases++;
        _trace.Write("case-passed", new JsonObject { ["id"] = "mounted-replacement-disposal", ["cases"] = _cases });
    }

    /// <summary>Awaits actual composition frames until current native presentation is acknowledged.</summary>
    /// <param name="view">Mounted current source.</param><param name="token">Probe lifetime cancellation.</param>
    private static async Task WaitPresentedAsync(NativeSceneView view, CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        while (view.Snapshot.State != NativeSceneViewState.Presented)
        {
            token.ThrowIfCancellationRequested();
            if (view.Snapshot.Failure is { } failure) throw new InvalidOperationException("Mounted native presentation failed.", failure);
            if (timer.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException("Mounted native presentation was not acknowledged.");
            var frame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<object> rendered = (_, _) => frame.TrySetResult();
            CompositionTarget.Rendering += rendered;
            try { await frame.Task.WaitAsync(TimeSpan.FromSeconds(5), token); }
            finally { CompositionTarget.Rendering -= rendered; }
            view.UpdateLayout();
        }
    }

    /// <summary>Records one observed assertion before raising a concrete failure.</summary>
    /// <param name="condition">Actual source, device or controller state.</param><param name="name">Evidence description.</param>
    private void Require(bool condition, string name)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = condition });
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Writes one fresh bounded evidence artifact without overwriting prior runs.</summary>
    /// <param name="name">Filename beneath the probe directory.</param><param name="value">Owned evidence.</param>
    private void WriteJson(string name, JsonObject value)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(value.ToJsonString());
    }

    /// <summary>Publishes one retained mounted-cleanup operation before canceling source work.</summary>
    /// <returns>The complete cleanup task, retaining prerequisites when native retirement is uncertain.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = DisposeObservedAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Drains mounted input owners and proves all GPU users retired before releasing prerequisites.</summary>
    /// <param name="completion">Already published cleanup marker.</param>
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
            if (_view is not null) await _view.DisposeAsync();
            if (_graphics.Device is { } device && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("Raster probe native users are not proven retired; owners remain retained.", failure);
            _cleanup.Dispose();
            foreach (var prepared in _preparedSources) await prepared.DisposeAsync();
            _cancellation.Dispose();
            Require(_graphics.LeaseCount == 0 && _graphics.Device is null &&
                _sources.All(source => source.Acquisitions == source.Releases), "final device, leases and sources released");
            _disposed = true;
            WriteJson("cleanup.json", State);
            completion.SetResult();
        }
        catch (Exception error) { completion.SetException(error); }
    }
}
