using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Mathematics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Records actual scene-pipeline frames from frozen inputs and saves fenced bytes for an external oracle.</summary>
internal sealed class ScenePipelineProbe : IAsyncDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly Direct3D12Graphics _graphics;
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly JsonArray _captures = [];
    private readonly JsonArray _addonCaptures = [];
    private readonly JsonArray _checks = [];
    private readonly HashSet<nint> _usedPipelines = [];
    private ScenePipelineProbeInputs? _inputs;
    private Direct3D12Surface? _left;
    private Direct3D12Surface? _right;
    private Direct3D12GraphicsLease? _lease;
    private SceneGeometryBuffers? _geometry;
    private SceneTextureResources? _textures;
    private ScenePipelineResources? _pipeline;
    private SceneFrameTargets? _targets;
    private Task? _run;
    private Task? _disposal;
    private long _frames;
    private bool _disposed;

    /// <summary>Publishes the graphics owner and evidence scope before any device or scene allocation.</summary>
    /// <param name="trace">Borrowed contained trace writer retained through cleanup.</param>
    /// <param name="output">Fresh owned evidence directory.</param>
    internal ScenePipelineProbe(NativeViewportProbeTrace trace, string output)
    {
        _trace = trace;
        _output = output;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _cleanup.Add(_graphics, "graphics owner", 3);
    }

    /// <summary>Gets an owned snapshot of actual progress, identities, and separate structural assertions.</summary>
    internal JsonObject State => new()
    {
        ["device"] = _graphics.Device?.Identity ?? 0, ["adapter"] = _graphics.Device?.Adapter,
        ["leases"] = _graphics.LeaseCount, ["frames"] = _frames, ["captures"] = _captures.Count,
        ["addonCaptures"] = _addonCaptures.Count,
        ["pipelines"] = _usedPipelines.Count, ["checks"] = _checks.DeepClone(), ["disposed"] = _disposed,
        ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
        ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0,
        ["casesSha256"] = ScenePipelineProbeInputs.CasesSha256,
        ["expectationsSha256"] = ScenePipelineProbeInputs.ExpectationsSha256
    };

    /// <summary>Publishes the drain task before invoking any preparation that can asynchronously yield or reenter.</summary>
    /// <param name="left">Actual mounted panel for analytic frames.</param>
    /// <param name="right">Actual mounted sibling panel for independent submitted copies.</param>
    /// <returns>The one retained complete preparation and native recording task.</returns>
    internal Task RunAsync(SwapChainPanel left, SwapChainPanel right)
    {
        if (_run is not null || _disposal is not null) throw new InvalidOperationException("The scene pipeline probe is one-shot.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        _ = RunObservedAsync(left, right, completion);
        return _run;
    }

    /// <summary>Settles the already-published task after the complete operation leaves all partial owners reachable.</summary>
    /// <param name="left">Mounted analytic panel.</param>
    /// <param name="right">Mounted sibling panel.</param>
    /// <param name="completion">Already retained completion marker.</param>
    private async Task RunObservedAsync(SwapChainPanel left, SwapChainPanel right, TaskCompletionSource completion)
    {
        try { await RunCoreAsync(left, right); completion.SetResult(); }
        catch (Exception error) { completion.SetException(error); }
    }

    /// <summary>Prepares exact source geometry/images and draws every frozen case through the production native resources.</summary>
    /// <param name="left">Mounted analytic panel.</param>
    /// <param name="right">Mounted sibling panel.</param>
    private async Task RunCoreAsync(SwapChainPanel left, SwapChainPanel right)
    {
        var token = _cancellation.Token;
        _inputs = new ScenePipelineProbeInputs();
        var evaluator = new ScenePoseEvaluator(_inputs.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Require(pose.Instances.Count == _inputs.Draws.Count && pose.Instances.Select((identity, index) =>
            identity.MeshIndex == 0 && identity.PrimitiveIndex == index).All(static exact => exact),
            "frozen flattened draws preserve exact source instance indices");
        var pixels = await SceneTexturePixels.PrepareAsync(pose, 1024 * 1024, 1024 * 1024, token);
        token.ThrowIfCancellationRequested();
        _left = CreateSurface(left, "pipeline-left", out var lease);
        _lease = lease;
        _right = CreateSurface(right, "pipeline-right", out _);
        var device = _graphics.Device!;
        _geometry = new SceneGeometryBuffers(device, pose);
        _cleanup.Add(_geometry, "scene geometry");
        _geometry.Initialize(64 * 1024 * 1024, token);
        _geometry.BeginPose(pose.Version, token);
        for (var index = 0; index < pose.Instances.Count; index++)
        {
            var normal = ScenePipelineProbeInputs.Vector3(_inputs.Draws[index]["normal"]!);
            _geometry.StageInstance(index, pose.GetWorldPositions(index).Span, [normal, normal, normal]);
        }
        _geometry.CommitPose();
        _textures = new SceneTextureResources(device, pixels);
        _cleanup.Add(_textures, "scene textures");
        _textures.Initialize(16 * 1024 * 1024, token);
        _pipeline = new ScenePipelineResources(device);
        _cleanup.Add(_pipeline, "scene pipelines");
        _pipeline.Initialize();
        _targets = new SceneFrameTargets(device);
        _cleanup.Add(_targets, "scene depth and target descriptors");
        VerifyTextureIdentities();
        foreach (var definition in _inputs.Cases)
        {
            token.ThrowIfCancellationRequested();
            CaptureCase(definition!.AsObject());
        }
        Require(_usedPipelines.Count == 12, "all twelve actual PSO identities used by draws");
        Require(_captures.Count == 50, "all frozen analytic frames copied after real submitted fences");
        WriteJson("captures.json", new JsonObject
        {
            ["casesSha256"] = ScenePipelineProbeInputs.CasesSha256,
            ["expectationsSha256"] = ScenePipelineProbeInputs.ExpectationsSha256,
            ["captures"] = _captures.DeepClone()
        });
        await CaptureRendererAsync(token);
        Require(_addonCaptures.Count == 2, "separate fractional-alpha and actual renderer frames captured");
        WriteJson("addon-captures.json", new JsonObject
        {
            ["casesSha256"] = ScenePipelineProbeInputs.AddonCasesSha256,
            ["expectationsSha256"] = ScenePipelineProbeInputs.AddonExpectationsSha256,
            ["captures"] = _addonCaptures.DeepClone()
        });
        Require(device.Device.DeviceRemovedReason.Success && device.LastCompletedFence >= device.LastSignaledFence &&
            device.CompletedFenceValue != ulong.MaxValue, "healthy actual device after pipeline and renderer readbacks");
        _trace.Write("suite-passed", State);
    }

    /// <summary>Owns the lease before creating its native surface and retains both through staged cleanup.</summary>
    /// <param name="panel">Exact mounted panel.</param>
    /// <param name="label">Stable host evidence label.</param>
    /// <param name="nativeLease">Borrowed concrete lease also held by the cleanup owner.</param>
    /// <returns>The exact owned native surface.</returns>
    private Direct3D12Surface CreateSurface(SwapChainPanel panel, string label, out Direct3D12GraphicsLease nativeLease)
    {
        var lease = _graphics.ForPanel(panel, label).Acquire();
        _cleanup.Add(lease, label + " lease", 2);
        nativeLease = (Direct3D12GraphicsLease)lease;
        var surface = (Direct3D12Surface)lease.CreateSurface(257, 129);
        _cleanup.Add(surface, label + " surface", 1);
        return surface;
    }

    /// <summary>Drains actual submitted users before changing the exact physical render target size.</summary>
    /// <param name="width">Approved frozen physical width.</param>
    /// <param name="height">Approved frozen physical height.</param>
    private void Resize(uint width, uint height)
    {
        if (_left!.PixelWidth == width && _left.PixelHeight == height) return;
        _graphics.Device!.PrepareResourceUpdates();
        _left.Resize(width, height);
        Require(_left.PixelWidth == width && _left.PixelHeight == height, "exact physical target resize " + width + "x" + height);
    }

    /// <summary>Records actual source-order geometry, depth, textures and constants, then copies the current target before Present.</summary>
    /// <param name="definition">One exact frozen case; no expected pixel values are read.</param>
    private void CaptureCase(JsonObject definition)
    {
        var width = definition["size"]![0]!.GetValue<uint>();
        var height = definition["size"]![1]!.GetValue<uint>();
        Resize(width, height);
        var device = _graphics.Device!;
        _targets!.Prepare(_left!, 16 * 1024 * 1024);
        var source = _left!.CurrentTarget().Buffer;
        var readback = OwnReadback(source);
        var commands = device.BeginFrame(_left);
        _textures!.RecordUploads(commands);
        commands.SetGraphicsRootSignature(_pipeline!.RootSignature);
        _textures.Bind(commands);
        commands.RSSetViewport(new Viewport(0, 0, width, height, 0, 1));
        commands.RSSetScissorRect(checked((int)width), checked((int)height));
        commands.OMSetRenderTargets(_targets.ColorTarget, _targets.DepthTarget);
        var clear = ScenePipelineProbeInputs.Vector4(definition["clearRgba"]!);
        commands.ClearRenderTargetView(_targets.ColorTarget, new Color4(clear.X, clear.Y, clear.Z, clear.W));
        commands.ClearDepthStencilView(_targets.DepthTarget, ClearFlags.Depth, 1, 0);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        var first = _inputs!.FirstDraw(definition);
        var draws = definition["draws"]!.AsArray();
        for (var index = 0; index < draws.Count; index++) Draw(commands, first + index, draws[index]!.AsObject());
        readback.Record(commands, source, ResourceStates.RenderTarget);
        device.Present(_left);
        _frames++;
        _textures.CompleteUploads();
        var identifier = definition["id"]!.GetValue<string>();
        var capture = SaveReadback(identifier, readback);
        if (identifier == "sampled-alpha128-times-half") _addonCaptures.Add(capture);
        else _captures.Add(capture);
    }

    /// <summary>Records one explicit test draw using the shared production ABI, PSO and texture bindings.</summary>
    /// <param name="commands">Borrowed active native recorder.</param>
    /// <param name="instance">Exact flattened source primitive/placement index.</param>
    /// <param name="draw">Frozen input constants and policy.</param>
    private unsafe void Draw(ID3D12GraphicsCommandList commands, int instance, JsonObject draw)
    {
        var alpha = ScenePipelineProbeInputs.Alpha(draw);
        var pipeline = _pipeline!.GetPipeline(alpha, draw["doubleSided"]!.GetValue<bool>(), draw["flipWinding"]!.GetValue<bool>());
        _usedPipelines.Add(pipeline.NativePointer);
        commands.SetPipelineState(pipeline);
        var ambient = ScenePipelineProbeInputs.Vector3(draw["ambient"]!);
        var constants = new SceneShaderConstants(ScenePipelineProbeInputs.Matrix(draw["viewProjection"]!),
            ScenePipelineProbeInputs.Vector4(draw["materialRgba"]!), ScenePipelineProbeInputs.Vector4(draw["light"]!),
            new Vector4(ambient, 0), new Vector4((float)alpha, draw["cutoff"]!.GetValue<float>(),
                draw["unlit"]!.GetValue<bool>() ? 1 : 0, draw["undefinedNormal"]!.GetValue<bool>() ? 1 : 0));
        commands.SetGraphicsRoot32BitConstants(ScenePipelineResources.ConstantsRootParameter, SceneShaderConstants.DwordCount, &constants, 0);
        var binding = _textures!.GetBinding(_inputs!.Binding(draw));
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.TextureRootParameter, binding.Texture);
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.SamplerRootParameter, binding.Sampler);
        var vertices = _geometry!.GetVertexView(instance);
        if (vertices.StrideInBytes != 48) throw new InvalidOperationException("Native vertex ABI changed.");
        commands.IASetVertexBuffers(0, 1, &vertices);
        commands.IASetIndexBuffer(_geometry.GetIndexView(instance));
        commands.DrawIndexedInstanced(3, 1, 0, 0, 0);
        _trace.Write("pipeline-draw", new JsonObject { ["instance"] = instance, ["pso"] = pipeline.NativePointer.ToInt64(),
            ["alpha"] = alpha.ToString(), ["doubleSided"] = draw["doubleSided"]!.GetValue<bool>(),
            ["flipWinding"] = draw["flipWinding"]!.GetValue<bool>(), ["texture"] = binding.Texture.Ptr, ["sampler"] = binding.Sampler.Ptr });
    }

    /// <summary>Checks actual distinct descriptor/resource identities and queries real padded three-by-two native footprints.</summary>
    private unsafe void VerifyTextureIdentities()
    {
        var a = _textures!.GetBinding(new SceneTextureBinding(2, 0));
        var b = _textures.GetBinding(new SceneTextureBinding(3, 0));
        var samplerB = _textures.GetBinding(new SceneTextureBinding(2, 1));
        Require(a.Texture.Ptr != b.Texture.Ptr && a.Sampler.Ptr == b.Sampler.Ptr &&
            a.Texture.Ptr == samplerB.Texture.Ptr && a.Sampler.Ptr != samplerB.Sampler.Ptr,
            "equal-content images and equal-valued samplers retain separate exact source descriptors");
        var textures = SceneBufferProbeReadback.Field<SceneTextureResource[]>(_textures, "_textures");
        Require(textures.Length == 6 && textures.Select(static item => item.Resource.NativePointer).Distinct().Count() == 6,
            "five source image resources plus private white fallback remain distinct");
        foreach (var texture in textures.Where(static item => item.ImageIndex is 2 or 3))
        {
            PlacedSubresourceFootPrint footprint = default;
            uint rows = 0;
            ulong rowBytes = 0;
            _graphics.Device!.Device.GetCopyableFootprints(texture.Resource.Description, 0, 1, 0, &footprint, &rows, &rowBytes, out var total);
            Require(rows == 2 && rowBytes == 12 && footprint.Footprint.Width == 3 && footprint.Footprint.RowPitch >= 256,
                "actual padded texture footprint source " + texture.ImageIndex);
            _trace.Write("texture-footprint", new JsonObject { ["image"] = texture.ImageIndex, ["rowBytes"] = rowBytes,
                ["rows"] = rows, ["rowPitch"] = footprint.Footprint.RowPitch, ["bytes"] = total });
        }
    }

    /// <summary>Retains a native readback owner before its first allocation and any eventual fallible Map.</summary>
    /// <param name="source">Borrowed retained swap buffer.</param>
    /// <returns>The owned unsubmitted copy destination.</returns>
    private ScenePipelineProbeReadback OwnReadback(ID3D12Resource source)
    {
        var readback = new ScenePipelineProbeReadback(_graphics.Device!);
        _cleanup.Add(readback, "native target readback");
        readback.Initialize(source);
        return readback;
    }

    /// <summary>Maps only after real fence proof and saves exact raw bytes without any managed expected-color generation.</summary>
    /// <param name="identifier">Stable immutable case/file identity.</param>
    /// <param name="readback">Owned copy destination submitted by the immediately preceding real frame.</param>
    /// <returns>Owned capture metadata for the independent external oracle.</returns>
    private JsonObject SaveReadback(string identifier, ScenePipelineProbeReadback readback)
    {
        var bytes = readback.Read();
        var path = identifier + ".bgra";
        using (var stream = new FileStream(Path.Combine(_output, path), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            stream.Write(bytes);
        var result = new JsonObject { ["caseId"] = identifier, ["path"] = path,
            ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            ["rowPitch"] = readback.RowPitch, ["offset"] = readback.Offset,
            ["size"] = new JsonArray(JsonValue.Create(readback.Width), JsonValue.Create(readback.Height)),
            ["resourceFormat"] = "B8G8R8A8_UNorm", ["viewFormat"] = "B8G8R8A8_UNorm_SRgb",
            ["fenceTarget"] = _graphics.Device!.LastSignaledFence, ["fenceCompleted"] = _graphics.Device.LastCompletedFence };
        _trace.Write("target-readback", result);
        return result;
    }

    /// <summary>Exercises the actual whole SceneRenderer on one selected gray-textured primitive, with a separately scoped capture.</summary>
    /// <param name="token">Probe lifetime cancellation, checked before native publication.</param>
    private async Task CaptureRendererAsync(CancellationToken token)
    {
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var sourceIndex = _inputs.FirstDraw(definition);
        var original = _inputs.Document;
        var document = new SceneDocument("native-renderer-probe", "gray128", [new SceneDefinition("one", [0])],
            [new SceneNode("one", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("one", [original.Meshes[0].Primitives[sourceIndex]])], original.Materials, original.Images, original.Samplers);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var normalEvaluator = new SceneNormalEvaluator(document, cancellationToken: token);
        var normals = normalEvaluator.CreateWorkspace(pose, token);
        normalEvaluator.Evaluate(pose, normals, token);
        var pixels = await SceneTexturePixels.PrepareAsync(pose, 1024 * 1024, 1024 * 1024, token);
        token.ThrowIfCancellationRequested();
        Resize(257, 129);
        var renderer = new SceneRenderer(pose, normals, pixels, new SceneRenderBudget(1024 * 1024, 1024 * 1024, 1024 * 1024),
            new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, Vector3.UnitZ, Vector3.Zero, Vector3.UnitZ, 0.5f,
                new Vector3(0.125f, 0.25f, 0.375f)));
        _cleanup.Add(renderer, "actual scene renderer");
        renderer.Initialize(_lease!);
        var source = _left!.CurrentTarget().Buffer;
        var readback = OwnReadback(source);
        var frame = new NativeViewportFrame(7, System.Diagnostics.Stopwatch.GetTimestamp(), 0);
        if (!renderer.Render(_left, in frame)) throw new InvalidOperationException("The actual scene renderer did not present.");
        _frames++;
        var device = _graphics.Device!;
        var commands = device.BeginFrame(_right!);
        readback.Record(commands, source, ResourceStates.Present);
        commands.ClearRenderTargetView(_right!.CurrentTarget().Target, new Color4(0.05f, 0.1f, 0.3f, 1));
        device.Present(_right);
        _frames++;
        var capture = SaveReadback("renderer-gray128-clear-opaque", readback);
        _addonCaptures.Add(capture);
        Require(renderer.PresentedFrames == 1 && renderer.PresentedPoseVersion == pose.Version && renderer.PresentedGeneration == 7,
            "actual SceneRenderer frame retains exact pose and generation");
    }

    /// <summary>Records a structural assertion; it never turns raw colors into a managed pixel pass.</summary>
    /// <param name="condition">Actual native state condition.</param>
    /// <param name="name">Stable assertion description.</param>
    private void Require(bool condition, string name)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = condition });
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Creates one immutable structured evidence artifact under the fresh probe directory.</summary>
    /// <param name="name">Unique filename.</param>
    /// <param name="value">Owned serializable evidence.</param>
    private void WriteJson(string name, JsonObject value)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(value.ToJsonString());
    }

    /// <summary>Publishes one cleanup task before cancellation, drains preparation, then proves native users retired.</summary>
    /// <returns>The retained cleanup task, including any uncertain or failed native retirement.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = DisposeObservedAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Attempts complete mounted cleanup and retains every prerequisite if GPU proof or a child release fails.</summary>
    /// <param name="completion">Already-published disposal completion marker.</param>
    private async Task DisposeObservedAsync(TaskCompletionSource completion)
    {
        try
        {
            Exception? cancellationFailure = null;
            try { await _cancellation.CancelAsync(); }
            catch (Exception error) { cancellationFailure = error; }
            if (_run is not null)
            {
                try { await _run; }
                catch (Exception error) { _trace.Write("run-drain-failure", new JsonObject { ["error"] = error.ToString() }); }
            }
            if (_graphics.Device is { } device && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("Native scene probe retirement is uncertain; all owners remain retained.", failure);
            _cleanup.Dispose();
            _cancellation.Dispose();
            _disposed = true;
            if (cancellationFailure is not null) throw new AggregateException("Probe cancellation failed after all owners retired.", cancellationFailure);
            completion.SetResult();
        }
        catch (Exception error) { completion.SetException(error); }
    }
}
