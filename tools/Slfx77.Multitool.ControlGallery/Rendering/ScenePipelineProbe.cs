using System.Numerics;
using System.Buffers.Binary;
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
    private readonly bool _additiveOnly;
    private readonly bool _textureCoordinatesOnly;
    private readonly bool _mipmapsOnly;
    private readonly bool _specularOnly;
    private readonly bool _iorOnly;
    private readonly bool _authoredMipmapsOnly;
    private readonly bool _emissiveOnly;
    private readonly bool _derivativeOnly;
    private readonly bool _flatNormalsOnly;
    private readonly bool _textureTransformsOnly;
    private readonly bool _png16Only;
    private readonly Direct3D12Graphics _graphics;
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly JsonArray _captures = [];
    private readonly JsonArray _addonCaptures = [];
    private readonly JsonArray _materialCaptures = [];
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
    /// <param name="additiveOnly">Runs the bounded additive and wireframe cases; existing frozen suites are unchanged.</param>
    /// <param name="textureCoordinatesOnly">Runs the focused six-slot coordinate suite without replaying the frozen suites.</param>
    /// <param name="mipmapsOnly">Runs the focused native mip-filter and color/data chain suite.</param>
    /// <param name="specularOnly">Runs the focused specular-color factors and independent binding suite.</param>
    /// <param name="authoredMipmapsOnly">Runs retained authored levels through actual native sampling.</param>
    /// <param name="emissiveOnly">Runs linear emissive-strength cases through the production renderer.</param>
    /// <param name="derivativeOnly">Runs missing-tangent normal-map cases through actual native sampling.</param>
    /// <param name="flatNormalsOnly">Runs analytic face-normal cases through actual posed native geometry.</param>
    /// <param name="textureTransformsOnly">Runs independent per-occurrence UV transforms against baked native controls.</param>
    /// <param name="iorOnly">Runs the bounded dielectric-index profile through the existing analytic material capture.</param>
    /// <param name="png16Only">Runs actual sixteen-bit Windows decoding and precision-sensitive native texture sampling.</param>
    internal ScenePipelineProbe(NativeViewportProbeTrace trace, string output, bool additiveOnly = false,
        bool textureCoordinatesOnly = false, bool mipmapsOnly = false, bool specularOnly = false,
        bool authoredMipmapsOnly = false, bool emissiveOnly = false, bool derivativeOnly = false,
        bool flatNormalsOnly = false, bool textureTransformsOnly = false, bool iorOnly = false, bool png16Only = false)
    {
        _trace = trace;
        _output = output;
        _additiveOnly = additiveOnly;
        _textureCoordinatesOnly = textureCoordinatesOnly;
        _mipmapsOnly = mipmapsOnly;
        _specularOnly = specularOnly;
        _iorOnly = iorOnly;
        _authoredMipmapsOnly = authoredMipmapsOnly;
        _emissiveOnly = emissiveOnly;
        _derivativeOnly = derivativeOnly;
        _flatNormalsOnly = flatNormalsOnly;
        _textureTransformsOnly = textureTransformsOnly;
        _png16Only = png16Only;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _cleanup.Add(_graphics, "graphics owner", 3);
    }

    /// <summary>Gets an owned snapshot of actual progress, identities, and separate structural assertions.</summary>
    internal JsonObject State => new()
    {
        ["device"] = _graphics.Device?.Identity ?? 0, ["adapter"] = _graphics.Device?.Adapter, ["additiveOnly"] = _additiveOnly,
        ["textureCoordinatesOnly"] = _textureCoordinatesOnly,
        ["mipmapsOnly"] = _mipmapsOnly,
        ["specularOnly"] = _specularOnly,
        ["iorOnly"] = _iorOnly,
        ["authoredMipmapsOnly"] = _authoredMipmapsOnly,
        ["emissiveOnly"] = _emissiveOnly,
        ["derivativeOnly"] = _derivativeOnly,
        ["flatNormalsOnly"] = _flatNormalsOnly,
        ["textureTransformsOnly"] = _textureTransformsOnly,
        ["png16Only"] = _png16Only,
        ["leases"] = _graphics.LeaseCount, ["frames"] = _frames, ["captures"] = _captures.Count,
        ["addonCaptures"] = _addonCaptures.Count, ["materialCaptures"] = _materialCaptures.Count,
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
        if (_textureTransformsOnly)
        {
            _left = CreateSurface(left, "texture-transform-left", out var transformLease);
            _lease = transformLease;
            _right = CreateSurface(right, "texture-transform-right", out _);
            await CaptureTextureTransformsAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var transformDevice = _graphics.Device!;
            Require(transformDevice.Device.DeviceRemovedReason.Success &&
                transformDevice.LastCompletedFence >= transformDevice.LastSignaledFence &&
                transformDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after texture-transform readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_flatNormalsOnly)
        {
            _left = CreateSurface(left, "flat-normal-left", out var flatNormalLease);
            _lease = flatNormalLease;
            _right = CreateSurface(right, "flat-normal-right", out _);
            await CaptureFlatNormalsAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var flatNormalDevice = _graphics.Device!;
            Require(flatNormalDevice.Device.DeviceRemovedReason.Success &&
                flatNormalDevice.LastCompletedFence >= flatNormalDevice.LastSignaledFence &&
                flatNormalDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after flat-normal readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_derivativeOnly)
        {
            _left = CreateSurface(left, "derivative-left", out var derivativeLease);
            _lease = derivativeLease;
            _right = CreateSurface(right, "derivative-right", out _);
            await CaptureDerivativeMaterialsAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var derivativeDevice = _graphics.Device!;
            Require(derivativeDevice.Device.DeviceRemovedReason.Success &&
                derivativeDevice.LastCompletedFence >= derivativeDevice.LastSignaledFence &&
                derivativeDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after derivative-normal readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_additiveOnly)
        {
            _left = CreateSurface(left, "additive-left", out var additiveLease);
            _lease = additiveLease;
            _right = CreateSurface(right, "additive-right", out _);
            await CaptureAdditiveAsync(token);
            await CaptureWireframeAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var additiveDevice = _graphics.Device!;
            Require(additiveDevice.Device.DeviceRemovedReason.Success &&
                additiveDevice.LastCompletedFence >= additiveDevice.LastSignaledFence &&
                additiveDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after additive readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        _inputs = new ScenePipelineProbeInputs();
        if (_png16Only)
        {
            var definition = _inputs.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
            var primitive = _inputs.Document.Meshes[0].Primitives[_inputs.FirstDraw(definition)];
            var decoded = await ScenePipelineProbePng16Inputs.VerifyPreparationAsync(primitive, token);
            Require(_graphics.Device is null && _graphics.LeaseCount == 0,
                "Windows precision, straight alpha, both mip interpretations and budgets validated before GPU acquisition");
            WriteJson("png16-preparation.json", new JsonObject { ["checks"] = decoded });
            _left = CreateSurface(left, "png16-left", out var png16Lease);
            _lease = png16Lease;
            _right = CreateSurface(right, "png16-right", out _);
            await CapturePng16Async(primitive, token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var png16Device = _graphics.Device!;
            Require(png16Device.Device.DeviceRemovedReason.Success &&
                png16Device.LastCompletedFence >= png16Device.LastSignaledFence &&
                png16Device.CompletedFenceValue != ulong.MaxValue, "healthy device after sixteen-bit texture readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_emissiveOnly)
        {
            _left = CreateSurface(left, "emissive-left", out var emissiveLease);
            _lease = emissiveLease;
            _right = CreateSurface(right, "emissive-right", out _);
            await CaptureEmissiveStrengthAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var emissiveDevice = _graphics.Device!;
            Require(emissiveDevice.Device.DeviceRemovedReason.Success &&
                emissiveDevice.LastCompletedFence >= emissiveDevice.LastSignaledFence &&
                emissiveDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after emissive-strength readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_authoredMipmapsOnly)
        {
            _left = CreateSurface(left, "authored-mip-left", out var authoredMipLease);
            _lease = authoredMipLease;
            _right = CreateSurface(right, "authored-mip-right", out _);
            await CaptureAuthoredMipmapsAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var authoredMipDevice = _graphics.Device!;
            Require(authoredMipDevice.Device.DeviceRemovedReason.Success &&
                authoredMipDevice.LastCompletedFence >= authoredMipDevice.LastSignaledFence &&
                authoredMipDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after authored mip readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_specularOnly || _iorOnly)
        {
            _left = CreateSurface(left, "specular-left", out var specularLease);
            _lease = specularLease;
            _right = CreateSurface(right, "specular-right", out _);
            await CaptureSpecularColorsAsync(_iorOnly, token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var specularDevice = _graphics.Device!;
            Require(specularDevice.Device.DeviceRemovedReason.Success &&
                specularDevice.LastCompletedFence >= specularDevice.LastSignaledFence &&
                specularDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after dielectric material readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_mipmapsOnly)
        {
            await VerifyMipBudgetAsync(token);
            _left = CreateSurface(left, "mip-left", out var mipLease);
            _lease = mipLease;
            _right = CreateSurface(right, "mip-right", out _);
            await CaptureMipmapsAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var mipDevice = _graphics.Device!;
            Require(mipDevice.Device.DeviceRemovedReason.Success &&
                mipDevice.LastCompletedFence >= mipDevice.LastSignaledFence &&
                mipDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after mip readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
        if (_textureCoordinatesOnly)
        {
            _left = CreateSurface(left, "uv-left", out var uvLease);
            _lease = uvLease;
            _right = CreateSurface(right, "uv-right", out _);
            await CaptureTextureCoordinatesAsync(token);
            WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
            var uvDevice = _graphics.Device!;
            Require(uvDevice.Device.DeviceRemovedReason.Success &&
                uvDevice.LastCompletedFence >= uvDevice.LastSignaledFence &&
                uvDevice.CompletedFenceValue != ulong.MaxValue, "healthy device after coordinate readbacks");
            _trace.Write("suite-passed", State);
            return;
        }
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
        await CaptureMaterialsAsync(token);
        await CaptureSpecularColorsAsync(false, token);
        await CaptureTextureCoordinatesAsync(token);
        await CaptureMipmapsAsync(token);
        await CaptureDeformedMaterialsAsync(token);
        await CaptureWireframeAsync(token);
        WriteJson("material-captures.json", new JsonObject { ["captures"] = _materialCaptures.DeepClone() });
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
        var binding = _textures!.GetMaterialBinding(_inputs!.Document.Meshes[0].Primitives[instance].MaterialIndex);
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.MaterialTexturesRootParameter, binding.Texture);
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.MaterialSamplersRootParameter, binding.Sampler);
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.OpaqueTextureRootParameter, _textures.GetOpaqueGpuDescriptor(0));
        var vertices = _geometry!.GetVertexView(instance);
        if (vertices.StrideInBytes != SceneGpuVertex.Stride) throw new InvalidOperationException("Native vertex ABI changed.");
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
    /// <param name="expectedCenter">Optional independent gray-byte expectation for the separately scoped material cases.</param>
    /// <param name="includePixelHash">Whether to hash actual color rows for a paused reseek comparison, excluding native padding.</param>
    /// <param name="inspectPixels">Optional bounded checks of the same fenced pixel copy and capture metadata.</param>
    /// <returns>Owned capture metadata for the independent external oracle and optional material check.</returns>
    private JsonObject SaveReadback(string identifier, ScenePipelineProbeReadback readback, int? expectedCenter = null,
        bool includePixelHash = false, Action<byte[], JsonObject>? inspectPixels = null)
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
        if (includePixelHash) result["pixelSha256"] = HashRenderedPixels(bytes, readback);
        if (expectedCenter is { } expected)
        {
            var samples = new JsonArray();
            var passed = true;
            for (var y = (int)readback.Height / 2 - 1; y <= (int)readback.Height / 2 + 1; y++)
            for (var x = (int)readback.Width / 2 - 1; x <= (int)readback.Width / 2 + 1; x++)
            {
                var offset = checked((int)(readback.Offset + (ulong)y * readback.RowPitch + (ulong)x * 4));
                samples.Add(new JsonArray(JsonValue.Create(bytes[offset]), JsonValue.Create(bytes[offset + 1]),
                    JsonValue.Create(bytes[offset + 2]), JsonValue.Create(bytes[offset + 3])));
                passed &= Math.Abs(bytes[offset] - expected) <= 2 && Math.Abs(bytes[offset + 1] - expected) <= 2 &&
                    Math.Abs(bytes[offset + 2] - expected) <= 2 && bytes[offset + 3] == 255;
            }
            result["center3x3Bgra"] = samples;
            result["expectedGrayByte"] = expected;
            result["rgbTolerance"] = 2;
            result["centerPassed"] = passed;
            _trace.Write("material-pixels", result);
            Require(passed, identifier + " actual 3x3 material pixels");
        }
        inspectPixels?.Invoke(bytes, result);
        _trace.Write("target-readback", result);
        return result;
    }

    /// <summary>Renders solid and wireframe controls through the production renderer and checks fenced interior and edge pixels.</summary>
    /// <param name="token">Existing probe lifetime, checked throughout preparation and before submission.</param>
    private async Task CaptureWireframeAsync(CancellationToken token)
    {
        foreach (var (identifier, document, wireframe, interior, edge) in SceneWireframeProbeInputs.Create())
        {
            var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
            var samples = evaluator.CreateWorkspace(0, 1024 * 1024, token);
            evaluator.EvaluateRest(samples, token);
            var pixels = await SceneTexturePixels.PrepareAsync(samples.Pose, 1024 * 1024, 1024 * 1024, token);
            token.ThrowIfCancellationRequested();
            Resize(257, 129);
            var renderer = new SceneRenderer(samples, pixels,
                new SceneRenderBudget(1024 * 1024, 1024 * 1024, 1024 * 1024),
                new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, Vector3.UnitZ,
                    Vector3.Zero, Vector3.UnitZ, 0, Vector3.Zero, wireframe: wireframe));
            _cleanup.Add(renderer, identifier + " renderer");
            renderer.Initialize(_lease!);
            var source = _left!.CurrentTarget().Buffer;
            var readback = OwnReadback(source);
            var frame = new NativeViewportFrame(11, System.Diagnostics.Stopwatch.GetTimestamp(), 0);
            if (!renderer.Render(_left, in frame)) throw new InvalidOperationException("The wireframe renderer did not present.");
            _frames++;
            var device = _graphics.Device!;
            var commands = device.BeginFrame(_right!);
            readback.Record(commands, source, ResourceStates.Present);
            commands.ClearRenderTargetView(_right!.CurrentTarget().Target, new Color4(0, 0, 0, 1));
            device.Present(_right);
            _frames++;
            Require(renderer.PresentedSampleRevision == samples.Revision && renderer.PresentedGeneration == 11,
                identifier + " exact submitted sample");
            _materialCaptures.Add(SaveReadback(identifier, readback, inspectPixels: (bytes, capture) =>
                VerifyWireframePixels(identifier, readback, bytes, capture, interior, edge)));
        }
    }

    /// <summary>Checks literal regions away from vertices, permitting raster edge coverage to move within a five-row strip.</summary>
    /// <param name="identifier">Stable input identity.</param><param name="readback">Exact native copy footprint.</param>
    /// <param name="bytes">Already fenced pitched BGRA pixels.</param><param name="capture">Owned existing capture metadata.</param>
    /// <param name="interior">Whether all nine center pixels must be green instead of clear black.</param>
    /// <param name="edge">Whether at least one green pixel per sampled edge column must survive rasterization.</param>
    private void VerifyWireframePixels(string identifier, ScenePipelineProbeReadback readback, byte[] bytes,
        JsonObject capture, bool interior, bool edge)
    {
        var interiorPassed = true;
        for (var y = 63; y <= 65; y++)
        for (var x = 127; x <= 129; x++)
        {
            var offset = checked((int)(readback.Offset + (ulong)y * readback.RowPitch + (ulong)x * 4));
            interiorPassed &= bytes[offset] <= 2 && bytes[offset + 2] <= 2 &&
                Math.Abs(bytes[offset + 1] - (interior ? 255 : 0)) <= 2 && bytes[offset + 3] == 255;
        }
        var greenColumns = 0;
        var otherColor = false;
        for (var x = 64; x <= 192; x++)
        {
            var green = false;
            for (var y = 110; y <= 114; y++)
            {
                var offset = checked((int)(readback.Offset + (ulong)y * readback.RowPitch + (ulong)x * 4));
                green |= bytes[offset + 1] >= 128;
                otherColor |= bytes[offset] > 2 || bytes[offset + 2] > 2 || (!edge && bytes[offset + 1] > 2);
            }
            if (green) greenColumns++;
        }
        capture["interiorPassed"] = interiorPassed;
        capture["centerPassed"] = interiorPassed;
        capture["greenEdgeColumns"] = greenColumns;
        capture["expectedGreenEdgeColumns"] = edge ? 129 : 0;
        capture["unexpectedEdgeColor"] = otherColor;
        Require(interiorPassed, identifier + " actual center interior pixels");
        Require(!otherColor && greenColumns == (edge ? 129 : 0), identifier + " actual horizontal edge pixels and depth");
    }

    /// <summary>Exercises the actual whole SceneRenderer on one selected gray-textured primitive, with a separately scoped capture.</summary>
    /// <param name="token">Probe lifetime cancellation, checked before native publication.</param>
    private async Task CaptureRendererAsync(CancellationToken token)
    {
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var sourceIndex = _inputs.FirstDraw(definition);
        var original = _inputs.Document;
        var document = new ModelDocument("native-renderer-probe", "gray128", [new SceneDefinition("one", [0])],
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

    /// <summary>Renders independently specified layered additive cases through the production renderer and fenced readback.</summary>
    /// <param name="token">Existing probe lifetime, checked throughout preparation and before submission.</param>
    private async Task CaptureAdditiveAsync(CancellationToken token)
    {
        foreach (var (identifier, document, expected) in SceneAdditiveProbeInputs.Create())
        {
            var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
            var samples = evaluator.CreateWorkspace(0, 1024 * 1024, token);
            evaluator.EvaluateRest(samples, token);
            var pixels = await SceneTexturePixels.PrepareAsync(samples.Pose, 1024 * 1024, 1024 * 1024, token);
            token.ThrowIfCancellationRequested();
            Resize(257, 129);
            var renderer = new SceneRenderer(samples, pixels,
                new SceneRenderBudget(1024 * 1024, 1024 * 1024, 1024 * 1024),
                new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, Vector3.UnitZ,
                    new Vector3(.25f), Vector3.UnitZ, 0, Vector3.Zero));
            _cleanup.Add(renderer, identifier + " renderer");
            renderer.Initialize(_lease!);
            var source = _left!.CurrentTarget().Buffer;
            var readback = OwnReadback(source);
            var frame = new NativeViewportFrame(10, System.Diagnostics.Stopwatch.GetTimestamp(), 0);
            if (!renderer.Render(_left, in frame)) throw new InvalidOperationException("The additive renderer did not present.");
            _frames++;
            var device = _graphics.Device!;
            var commands = device.BeginFrame(_right!);
            readback.Record(commands, source, ResourceStates.Present);
            commands.ClearRenderTargetView(_right!.CurrentTarget().Target, new Color4(0, 0, 0, 1));
            device.Present(_right);
            _frames++;
            Require(renderer.PresentedSampleRevision == samples.Revision && renderer.PresentedGeneration == 10,
                identifier + " exact submitted sample");
            _materialCaptures.Add(SaveReadback(identifier, readback, expected));
        }
    }

    /// <summary>Uses frozen one-pixel images for six retained Lambert cases and independent analytic PBR cases.</summary>
    /// <param name="token">The existing probe lifetime.</param>
    private async Task CaptureMaterialsAsync(CancellationToken token)
    {
        var normal = new SceneTextureBinding(0, 1);
        var occlusion = new SceneTextureBinding(0, 2);
        // Gray128 interpreted as linear normal data maps to equal positive XYZ. Authored T=+Y,
        // B=-X makes its light-facing component 1/sqrt(3), encoded to sRGB byte 200.
        // AO uses 128/255: ambient-only encodes to 188; base-sRGB times AO encodes to 93.
        (string Id, SceneMaterial Material, bool Back, Vector3 Light, float Direct, float Ambient, int Expected)[] cases =
        [
            ("material-normal-authored", new("normal", Vector4.One, unlit: false) { NormalTexture = normal },
                false, -Vector3.UnitX, 1, 0, 200),
            ("material-normal-scale-zero", new("normal-zero", Vector4.One, unlit: false) { NormalTexture = normal, NormalScale = 0 },
                false, -Vector3.UnitX, 1, 0, 0),
            ("material-normal-back-bitangent", new("normal-back", Vector4.One, doubleSided: true, unlit: false) { NormalTexture = normal },
                true, Vector3.UnitX, 1, 0, 200),
            ("material-occlusion-ambient", new("ambient", Vector4.One, unlit: false) { OcclusionTexture = occlusion },
                false, Vector3.UnitZ, 0, 1, 188),
            ("material-occlusion-direct", new("direct", Vector4.One, unlit: false) { OcclusionTexture = occlusion },
                false, Vector3.UnitZ, 0.5f, 0, 188),
            ("material-shared-color-data", new("shared", Vector4.One, new SceneTextureBinding(0, 0), unlit: false) { OcclusionTexture = occlusion },
                false, Vector3.UnitZ, 0, 1, 93)
        ];
        foreach (var item in cases)
            await CaptureMaterialAsync(item.Id, item.Material, item.Back,
                new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, Vector3.UnitZ,
                    new Vector3(0.05f, 0.01f, 0.1f), item.Light, item.Direct, new Vector3(item.Ambient)), item.Expected, token);
        foreach (var item in ScenePipelineProbePbrInputs.Create())
        {
            token.ThrowIfCancellationRequested();
            var image = _inputs!.Document.Images.Single(image => image.Name == item.Image);
            await CaptureMaterialAsync(item.Id, item.Material, false, item.Parameters, null, token, image, item.ExpectedRgb);
        }
    }

    /// <summary>Checks linear emissive scaling through production material admission, image upload and native rendering.</summary>
    /// <param name="token">The existing probe lifetime, retained through all fenced captures.</param>
    private async Task CaptureEmissiveStrengthAsync(CancellationToken token)
    {
        foreach (var item in ScenePipelineProbeEmissiveInputs.Create())
        {
            token.ThrowIfCancellationRequested();
            var image = _inputs!.Document.Images.Single(image => image.Name == item.Image);
            await CaptureMaterialAsync(item.Id, item.Material, false, item.Parameters, null, token, image, item.ExpectedRgb);
        }
    }

    /// <summary>Checks independent analytic specular-color pixels through the production upload and renderer owners.</summary>
    /// <param name="token">The existing probe lifetime, including encoding, preparation and fenced capture.</param>
    /// <param name="ior">Selects the focused IOR inputs; false preserves the existing specular-color suite.</param>
    private async Task CaptureSpecularColorsAsync(bool ior, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var source = _inputs.Document.Meshes[0].Primitives[_inputs.FirstDraw(definition)];
        var cases = ior ? ScenePipelineProbeIorInputs.Create(source) : ScenePipelineProbeSpecularInputs.Create(source);
        foreach (var item in cases)
        {
            token.ThrowIfCancellationRequested();
            var capture = await CaptureMaterialAsync(item.Id, item.Material, false, item.Parameters, null, token,
                item.Image, item.ExpectedRgb, item.Primitive, item.PixelBytes, item.Samplers);
            if (ior) capture["indexOfRefraction"] = item.Material.IndexOfRefraction;
        }
        if (ior) Require(_materialCaptures.Count == 10, "all ten IOR captures retain independent pixel evidence");
    }

    /// <summary>Compares every transformed map occurrence with independently baked native pixels and unchanged-coordinate negatives.</summary>
    /// <param name="token">The retained probe cancellation covering decoding, GPU preparation and every fenced readback.</param>
    private async Task CaptureTextureTransformsAsync(CancellationToken token)
    {
        Resize(257, 129);
        var comparisons = new JsonArray();
        var normalBasisPixels = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var item in ScenePipelineTextureTransformInputs.Create())
        {
            token.ThrowIfCancellationRequested();
            var primitive = item.Transformed.Meshes[0].Primitives[0];
            var vertices = primitive.Vertices.ToArray();
            var coordinates = primitive.AdditionalTextureCoordinates.Select(set => set.Values.ToArray()).ToArray();
            var transformed = await PrepareTextureTransformRendererAsync(item.Transformed, item.Parameters, token);
            var actual = CaptureTextureTransformFrame(item.Id, transformed.Renderer, transformed.Samples, 1);
            var baked = await PrepareTextureTransformRendererAsync(item.Baked, item.Parameters, token);
            var expected = CaptureTextureTransformFrame(item.Id + "-baked", baked.Renderer, baked.Samples, 1);
            var unchanged = await PrepareTextureTransformRendererAsync(item.Untransformed, item.Parameters, token);
            var negative = CaptureTextureTransformFrame(item.Id + "-unchanged", unchanged.Renderer, unchanged.Samples, 1);
            var equivalent = CompareTextureTransformPixels(actual.Pixels, expected.Pixels);
            var different = CompareTextureTransformPixels(actual.Pixels, negative.Pixels);
            actual.Capture["textureTransformPixelsPassed"] = equivalent.MismatchedPixels == 0;
            actual.Capture["textureTransformPixelRole"] = "transformed-matches-independent-baked-control";
            expected.Capture["textureTransformPixelsPassed"] = equivalent.MismatchedPixels == 0;
            expected.Capture["textureTransformPixelRole"] = "independent-baked-control";
            negative.Capture["textureTransformPixelsPassed"] = different.MismatchedPixels >= 64;
            negative.Capture["textureTransformPixelRole"] = "unchanged-coordinate-negative-differs";
            var comparison = new JsonObject
            {
                ["caseId"] = item.Id, ["actualCapture"] = actual.Capture["caseId"]!.DeepClone(),
                ["bakedCapture"] = expected.Capture["caseId"]!.DeepClone(),
                ["unchangedCapture"] = negative.Capture["caseId"]!.DeepClone(),
                ["rgbTolerance"] = 2, ["comparedPixels"] = actual.Pixels.Length / 4,
                ["bakedMismatchPixels"] = equivalent.MismatchedPixels,
                ["bakedMaximumRgbDifference"] = equivalent.MaximumRgbDifference,
                ["unchangedDifferentPixels"] = different.MismatchedPixels,
                ["authoredTangents"] = primitive.Tangents is not null,
                ["sourceCoordinateSets"] = primitive.AdditionalTextureCoordinates.Count + 1,
                ["sharedImageCount"] = item.Transformed.Images.Count,
                ["passes"] = equivalent.MismatchedPixels == 0 && different.MismatchedPixels >= 64
            };
            comparisons.Add(comparison);
            _trace.Write("texture-transform-comparison", comparison);
            Require(equivalent.MismatchedPixels == 0, item.Id + " matches independently baked UV pixels within two RGB bytes and exact alpha");
            Require(different.MismatchedPixels >= 64, item.Id + " differs from unchanged-coordinate negative across meaningful surface pixels");
            if (item.Repeat)
            {
                var repeat = CaptureTextureTransformFrame(item.Id + "-repeat", transformed.Renderer, transformed.Samples, 2);
                var repeatedExactly = actual.Pixels.AsSpan().SequenceEqual(repeat.Pixels);
                repeat.Capture["textureTransformPixelsPassed"] = repeatedExactly;
                repeat.Capture["textureTransformPixelRole"] = "original-renderer-resubmission-matches-exactly";
                Require(repeatedExactly,
                    item.Id + " retained renderer restores every pixel after other scenes used the same native surface");
                comparison["repeatCapture"] = repeat.Capture["caseId"]!.DeepClone();
                comparison["repeatExactPixels"] = true;
            }
            Require(primitive.Vertices.SequenceEqual(vertices) && primitive.AdditionalTextureCoordinates.Select((set, index) =>
                    set.Values.SequenceEqual(coordinates[index])).All(static same => same),
                item.Id + " native staging leaves original coordinate domains and geometry unchanged");
            if (item.Id.Contains("rotated-mirror", StringComparison.Ordinal)) normalBasisPixels.Add(item.Id, actual.Pixels);
        }
        var basisDifference = CompareTextureTransformPixels(normalBasisPixels["transform-normal-authored-rotated-mirror"],
            normalBasisPixels["transform-normal-derivative-rotated-mirror"]);
        Require(basisDifference.MismatchedPixels >= 64,
            "authored tangents retain their basis while derivative normal mapping follows the transformed coordinate gradients");
        Require(comparisons.Count == 10 && _materialCaptures.Count == 31, "all ten transform cases and thirty-one fenced captures retained");
        WriteJson("texture-transform-comparisons.json", new JsonObject
        {
            ["comparisons"] = comparisons, ["normalBasisDifferentPixels"] = basisDifference.MismatchedPixels,
            ["limitations"] = new JsonArray("Synthetic prepared scenes do not exercise application source leases or source-opening policy.",
                "The retained renderer resubmission checks GPU state continuity; it does not simulate asynchronous BrowserSession replacement.",
                "Picking and alpha-aware occlusion are outside this texture-coordinate pixel suite.")
        });
    }

    /// <summary>Owns one exact prepared scene before native allocation and verifies its shared image remains deduplicated.</summary>
    /// <param name="document">The immutable transformed or independently authored control scene.</param>
    /// <param name="parameters">Identical source/control camera and lighting.</param><param name="token">Existing probe cancellation.</param>
    /// <returns>The retained renderer and its coherent rest sample, both owned through the containing probe's drain.</returns>
    private async Task<(SceneRenderer Renderer, SceneSampleWorkspace Samples)> PrepareTextureTransformRendererAsync(
        ModelDocument document, SceneRenderParameters parameters, CancellationToken token)
    {
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, 1024 * 1024, token);
        evaluator.EvaluateRest(samples, token);
        var pixels = await SceneTexturePixels.PrepareAsync(samples.Pose, 1024 * 1024, 1024 * 1024, token);
        token.ThrowIfCancellationRequested();
        var renderer = new SceneRenderer(samples, pixels,
            new SceneRenderBudget(1024 * 1024, 1024 * 1024, 1024 * 1024), parameters);
        _cleanup.Add(renderer, document.Name + " renderer");
        renderer.Initialize(_lease!);
        var textures = SceneBufferProbeReadback.Field<SceneTextureResources>(renderer, "_textures");
        var resources = SceneBufferProbeReadback.Field<SceneTextureResource[]>(textures, "_textures");
        Require(pixels.Images.Count == 1 && pixels.PixelBytes == 64 && resources.Length == 2 &&
            resources.Count(resource => resource.ImageIndex == 0) == 1,
            document.Name + " map transforms share one decoded image and one native image resource");
        return (renderer, samples);
    }

    /// <summary>Submits one exact retained scene and copies its complete BGRA surface only after a healthy fresh fence.</summary>
    /// <param name="identifier">Unique capture filename and evidence identity.</param><param name="renderer">Already owned production renderer.</param>
    /// <param name="samples">The exact coherent source sample retained by that renderer.</param>
    /// <param name="expectedFrames">The actual per-renderer submission count, including an optional second submission.</param>
    /// <returns>Recorded capture metadata and bounded packed pixels copied from the same fenced readback.</returns>
    private (JsonObject Capture, byte[] Pixels) CaptureTextureTransformFrame(string identifier, SceneRenderer renderer,
        SceneSampleWorkspace samples, int expectedFrames)
    {
        _cancellation.Token.ThrowIfCancellationRequested();
        var source = _left!.CurrentTarget().Buffer;
        var readback = OwnReadback(source);
        var generation = 40 + _materialCaptures.Count;
        var frame = new NativeViewportFrame(generation, System.Diagnostics.Stopwatch.GetTimestamp(), 0);
        if (!renderer.Render(_left, in frame)) throw new InvalidOperationException("The texture-transform renderer did not present.");
        _frames++;
        var device = _graphics.Device!;
        var commands = device.BeginFrame(_right!);
        readback.Record(commands, source, ResourceStates.Present);
        commands.ClearRenderTargetView(_right!.CurrentTarget().Target, new Color4(0, 0, 0, 1));
        device.Present(_right);
        _frames++;
        Require(renderer.PresentedFrames == expectedFrames && renderer.PresentedGeneration == generation &&
            renderer.PresentedSampleRevision == samples.Revision && renderer.PresentedPoseVersion == samples.Pose.Version,
            identifier + " publishes the exact retained sample and requested presentation generation");
        byte[]? packed = null;
        var capture = SaveReadback(identifier, readback, includePixelHash: true, inspectPixels: (bytes, _) =>
        {
            var rowBytes = checked((int)readback.Width * 4);
            packed = new byte[checked(rowBytes * (int)readback.Height)];
            for (var row = 0u; row < readback.Height; row++)
                bytes.AsSpan(checked((int)(readback.Offset + (ulong)row * readback.RowPitch)), rowBytes)
                    .CopyTo(packed.AsSpan(checked((int)row * rowBytes), rowBytes));
        });
        capture["generation"] = generation;
        capture["sampleRevision"] = samples.Revision;
        _materialCaptures.Add(capture);
        return (capture, packed ?? throw new InvalidOperationException("The fenced texture-transform readback did not publish its pixels."));
    }

    /// <summary>Compares all actual pixel rows, allowing only two RGB quantization bytes and no alpha mismatch.</summary>
    /// <param name="actual">Packed bytes from one fenced source capture.</param><param name="expected">Packed bytes from its independently baked or negative control.</param>
    /// <returns>The number of pixels outside tolerance and maximum absolute RGB difference.</returns>
    private static (int MismatchedPixels, int MaximumRgbDifference) CompareTextureTransformPixels(byte[] actual, byte[] expected)
    {
        if (actual.Length != expected.Length || actual.Length % 4 != 0)
            throw new InvalidOperationException("Texture-transform comparisons require identical complete BGRA footprints.");
        var mismatched = 0;
        var maximum = 0;
        for (var index = 0; index < actual.Length; index += 4)
        {
            var difference = Math.Max(Math.Abs(actual[index] - expected[index]), Math.Max(
                Math.Abs(actual[index + 1] - expected[index + 1]), Math.Abs(actual[index + 2] - expected[index + 2])));
            maximum = Math.Max(maximum, difference);
            if (difference > 2 || actual[index + 3] != expected[index + 3]) mismatched++;
        }
        return (mismatched, maximum);
    }

    /// <summary>Checks distinct texels for every map slot and compares selected UV sets with equivalent UV0 renders.</summary>
    /// <param name="token">The existing probe lifetime, including fixture encoding and every fenced capture.</param>
    private async Task CaptureTextureCoordinatesAsync(CancellationToken token)
    {
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var source = _inputs.Document.Meshes[0].Primitives[_inputs.FirstDraw(definition)];
        var comparisons = new JsonArray();
        foreach (var item in ScenePipelineProbeUvInputs.Create())
        {
            token.ThrowIfCancellationRequested();
            var selectedGeometry = ScenePipelineProbeUvInputs.Primitive(source, primaryRight: false, item.Set);
            var referenceGeometry = ScenePipelineProbeUvInputs.Primitive(source, primaryRight: true, item.Set);
            Require(selectedGeometry.AdditionalTextureCoordinates.Count == 3 &&
                selectedGeometry.AdditionalTextureCoordinates[2].Values.SequenceEqual(
                    new Vector2[] { new(0.1f, 0.2f), new(0.3f, 0.4f), new(0.6f, 0.8f) }),
                item.Id + " retains the unreferenced authored UV3");
            var left = await CaptureMaterialAsync(item.Id + "-uv0-left", item.Material(0), false,
                item.Parameters, null, token, item.Image, item.LeftRgb, selectedGeometry, expectedPixelBytes: 8);
            var selected = await CaptureMaterialAsync(item.Id + "-uv" + item.Set + "-right", item.Material(item.Set), false,
                item.Parameters, null, token, item.Image, item.RightRgb, selectedGeometry, expectedPixelBytes: 8);
            var reference = await CaptureMaterialAsync(item.Id + "-uv0-right-reference", item.Material(0), false,
                item.Parameters, null, token, item.Image, item.RightRgb, referenceGeometry, expectedPixelBytes: 8);
            var selectedHash = selected["pixelSha256"]!.GetValue<string>();
            var matchesReference = selectedHash == reference["pixelSha256"]!.GetValue<string>();
            var differsFromLeft = selectedHash != left["pixelSha256"]!.GetValue<string>();
            var comparison = new JsonObject
            {
                ["caseId"] = item.Id, ["selectedSet"] = item.Set,
                ["uv0Left"] = new JsonArray(0.25, 0.5), ["selectedUv"] = new JsonArray(0.75, 0.5),
                ["leftCapture"] = left["caseId"]!.DeepClone(), ["selectedCapture"] = selected["caseId"]!.DeepClone(),
                ["referenceCapture"] = reference["caseId"]!.DeepClone(),
                ["matchesUv0RightReference"] = matchesReference, ["differsFromUv0Left"] = differsFromLeft,
                ["retainedUnreferencedSet"] = 3
            };
            comparisons.Add(comparison);
            _trace.Write("texture-coordinate-comparison", comparison);
            Require(matchesReference && differsFromLeft, item.Id + " selected texel equals UV0 reference and differs from UV0 control");
        }

        var mixed = ScenePipelineProbeUvInputs.Mixed();
        var mixedGeometry = ScenePipelineProbeUvInputs.Primitive(source, primaryRight: false, selectedSet: 2);
        var mixedCapture = await CaptureMaterialAsync("uv-mixed-base0-emissive2", mixed.Material, false,
            mixed.Parameters, null, token, mixed.Image, mixed.Expected, mixedGeometry, expectedPixelBytes: 8);
        var sampler = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
        var document = new ModelDocument("native-material-probe", "uv-mixed-base0-emissive2",
            [new SceneDefinition("one", [0])], [new SceneNode("one", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("one", [mixedGeometry])], [mixed.Material], [mixed.Image], [sampler],
            sourceIdentity: "synthetic-mixed-uv-v1");
        var fixture = GltfExporter.Save(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token),
            _output, "mixed-uv-native", cancellationToken: token);
        using var fixtureStream = File.OpenRead(fixture);
        WriteJson("texture-coordinate-captures.json", new JsonObject
        {
            ["comparisons"] = comparisons, ["mixedCapture"] = mixedCapture["caseId"]!.DeepClone(),
            ["fixture"] = new JsonObject
            {
                ["path"] = fixture, ["sourceIdentity"] = document.SourceIdentity,
                ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(fixtureStream)), ["length"] = fixtureStream.Length,
                ["baseCoordinateSet"] = 0, ["emissiveCoordinateSet"] = 2, ["retainedUnreferencedSet"] = 3,
                ["sampler"] = "nearest-clamp", ["imageSize"] = new JsonArray(2, 1)
            }
        });
    }

    /// <summary>Rejects a complete mip chain exceeding its pixel budget before acquiring any native surface or device.</summary>
    /// <param name="token">The existing probe lifetime.</param>
    private async Task VerifyMipBudgetAsync(CancellationToken token)
    {
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var source = _inputs.Document.Meshes[0].Primitives[_inputs.FirstDraw(definition)];
        var item = ScenePipelineProbeMipInputs.Create(source).Single(item => item.Id == "mip-color-terminal");
        var evaluator = new ScenePoseEvaluator(ScenePipelineProbeMipInputs.Document(item), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var rejected = false;
        try { await SceneTexturePixels.PrepareAsync(pose, 1024 * 1024, 339, token); }
        catch (InvalidDataException) { rejected = true; }
        Require(rejected && _graphics.LeaseCount == 0 && _graphics.Device is null,
            "340-byte native mip preparation rejects a 339-byte budget before device or lease acquisition");
    }

    /// <summary>Captures independent filter and color/data expectations through actual generated-mip uploads and shaders.</summary>
    /// <param name="token">The probe lifetime retained through native capture and fixture export.</param>
    private async Task CaptureMipmapsAsync(CancellationToken token)
    {
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var source = _inputs.Document.Meshes[0].Primitives[_inputs.FirstDraw(definition)];
        var cases = ScenePipelineProbeMipInputs.Create(source);
        var captures = new JsonArray();
        foreach (var item in cases)
        {
            var capture = await CaptureMaterialAsync(item.Id, item.Material, false, item.Parameters, null, token,
                item.Image, item.ExpectedRgb, item.Primitive, item.PixelBytes, item.Samplers, item.Variants, item.Levels);
            captures.Add(capture.DeepClone());
        }
        var color = captures.Single(item => item!["caseId"]!.GetValue<string>() == "mip-color-terminal")!;
        var data = captures.Single(item => item!["caseId"]!.GetValue<string>() == "mip-data-terminal")!;
        var mixed = captures.Single(item => item!["caseId"]!.GetValue<string>() == "mip-shared-color-data-terminal")!;
        Require(color["colorMipLevels"]![3]!["firstRgba"]![0]!.GetValue<int>() == 188 &&
            data["dataMipLevels"]![3]!["firstRgba"]![0]!.GetValue<int>() == 128 &&
            mixed["colorMipLevels"]![3]!["firstRgba"]![0]!.GetValue<int>() == 188 &&
            mixed["dataMipLevels"]![3]!["firstRgba"]![0]!.GetValue<int>() == 128,
            "shared source retains distinct gamma-correct color and linear-data terminal mip bytes");
        foreach (var filter in new[] { SceneTextureFilter.Automatic, SceneTextureFilter.Nearest, SceneTextureFilter.Linear })
        {
            var control = captures.Single(item => item!["caseId"]!.GetValue<string>() == "mip-level-zero-" + filter)!;
            Require(control["pixelSha256"]!.GetValue<string>() != color["pixelSha256"]!.GetValue<string>() &&
                control["colorMipLevels"]!.AsArray().Count == 4,
                filter + " remains at level zero while its image owns an uploaded mip chain");
        }
        var fixtureCase = cases.Single(item => item.Id == "mip-shared-color-data-terminal");
        var document = ScenePipelineProbeMipInputs.Document(fixtureCase);
        var fixture = GltfExporter.Save(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token),
            _output, "mipped-native", cancellationToken: token);
        using var stream = File.OpenRead(fixture);
        WriteJson("mip-captures.json", new JsonObject
        {
            ["captures"] = captures,
            ["fixture"] = new JsonObject
            {
                ["path"] = fixture, ["sourceIdentity"] = document.SourceIdentity,
                ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(stream)), ["length"] = stream.Length,
                ["imageSize"] = new JsonArray(8, 8), ["minFilter"] = "LinearMipmapLinear", ["magFilter"] = "Linear",
                ["sourceImages"] = 1, ["materialRoles"] = new JsonArray("base-color", "occlusion")
            }
        });
    }

    /// <summary>Distinguishes adjacent sixteen-bit alpha samples and validates actual generated/authored float mip sampling.</summary>
    /// <param name="primitive">The frozen frameable source triangle.</param>
    /// <param name="token">The existing probe lifetime through rendering and final fixture publication.</param>
    private async Task CapturePng16Async(ScenePrimitive primitive, CancellationToken token)
    {
        foreach (var item in ScenePipelineProbePng16Inputs.CaptureCases(primitive))
        {
            var capture = await CaptureMaterialAsync(item.Id, item.Material, false, item.Parameters, null, token,
                item.Image, item.ExpectedRgb, item.Primitive, item.PixelBytes, item.Samplers, item.Variants, item.Levels);
            var expectedFormat = item.Id.StartsWith("png8-", StringComparison.Ordinal)
                ? "R8G8B8A8_Typeless" : "R32G32B32A32_Float";
            Require(capture["gpuImages"]!.AsArray().All(image =>
                image!["format"]!.GetValue<string>() == expectedFormat), item.Id + " retained its required GPU storage");
        }
        var lower = _materialCaptures.Single(item => item!["caseId"]!.GetValue<string>() == "png16-alpha-32768")!;
        var higher = _materialCaptures.Single(item => item!["caseId"]!.GetValue<string>() == "png16-alpha-32769")!;
        Require(lower["pixelSha256"]!.GetValue<string>() != higher["pixelSha256"]!.GetValue<string>(),
            "adjacent source alpha low bytes straddle one shader cutoff after actual float GPU upload");
        Require(_materialCaptures.Count == 8, "seven precise PNG captures and one RGBA8 control completed with independent pixel expectations");
        // The ordinary glTF PNG path retains sixteen-bit samples; the separate DDS authored-mip exporter remains RGBA8-only.
        var fixtureImage = ScenePipelineProbePng16Inputs.Image("png16-generated", 2, 2, 6,
            ScenePipelineProbePng16Inputs.GeneratedSamples());
        var document = ScenePipelineProbePng16Inputs.MixedDocument(primitive, fixtureImage, true);
        var fixture = GltfExporter.Save(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token),
            _output, "png16-native", cancellationToken: token);
        using var stream = File.OpenRead(fixture);
        WriteJson("png16-captures.json", new JsonObject
        {
            ["captures"] = _materialCaptures.DeepClone(),
            ["alphaCutoff"] = 32768.5f / 65535f,
            ["sourceAlphaWords"] = new JsonArray(32768, 32769),
            ["fixture"] = new JsonObject { ["path"] = fixture, ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(stream)),
                ["length"] = stream.Length, ["authoredLowerLevels"] = 0, ["generatedLowerLevels"] = 1,
                ["sourceBitDepth"] = 16, ["imageSize"] = new JsonArray(2, 2),
                ["authoredMipExportLimit"] = "The separate DDS authored-mip exporter requires RGBA8 input; native authored PNG16 mip sampling is checked directly." }
        });
    }

    /// <summary>Proves that native resources sample authored lower levels rather than regenerated base averages.</summary>
    /// <param name="token">The owned probe lifetime retained through submitted copies and fixture export.</param>
    private async Task CaptureAuthoredMipmapsAsync(CancellationToken token)
    {
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var source = _inputs.Document.Meshes[0].Primitives[_inputs.FirstDraw(definition)];
        var cases = ScenePipelineProbeAuthoredMipInputs.Create(source);
        var captures = new JsonArray();
        foreach (var item in cases)
        {
            var capture = await CaptureMaterialAsync(item.Id, item.Material, false, item.Parameters, null, token,
                item.Image, item.ExpectedRgb, item.Primitive, item.PixelBytes, item.Samplers, item.Variants, item.Levels);
            captures.Add(capture.DeepClone());
        }
        var shared = captures.Single(item => item!["caseId"]!.GetValue<string>() == "authored-mip-shared-color-data")!;
        Require(shared["colorMipLevels"]![3]!["firstRgba"]!.ToJsonString() == "[128,80,192,255]" &&
            shared["dataMipLevels"]![3]!["firstRgba"]!.ToJsonString() == "[128,80,192,255]" &&
            shared["gpuImages"]!.AsArray().Count == 1 && shared["decodedImageBytes"]!.GetValue<long>() == 340,
            "authored color and data use exact same terminal bytes and one physical image without double charging");
        var fixtureCase = cases.Single(item => item.Id == "authored-mip-square-terminal");
        var document = ScenePipelineProbeAuthoredMipInputs.Document(fixtureCase);
        var fixture = GltfExporter.Save(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token),
            _output, "authored-mips-native", cancellationToken: token);
        using var stream = File.OpenRead(fixture);
        WriteJson("authored-mip-captures.json", new JsonObject
        {
            ["captures"] = captures,
            ["fixture"] = new JsonObject
            {
                ["path"] = fixture, ["sourceIdentity"] = document.SourceIdentity,
                ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(stream)), ["length"] = stream.Length,
                ["imageSize"] = new JsonArray(8, 8), ["authoredLowerLevels"] = 3,
                ["minFilter"] = "NearestMipmapNearest", ["magFilter"] = "Nearest"
            }
        });
    }

    /// <summary>Renders a rigid authored basis through the actual renderer and copies its submitted swap buffer.</summary>
    /// <param name="identifier">The independent material case/file identity.</param>
    /// <param name="material">Explicit map roles, sampler identities and strengths.</param>
    /// <param name="back">Whether source triangle winding is reversed without changing authored normals/tangents.</param>
    /// <param name="parameters">The explicit camera and analytic light.</param>
    /// <param name="expected">The independently specified sRGB gray byte, or null for a colored PBR expectation.</param>
    /// <param name="token">Probe lifetime cancellation.</param>
    /// <param name="image">An explicit bounded image, or null for the original frozen gray128 image.</param>
    /// <param name="expectedRgb">Optional independently calculated RGB bytes for center and orthographic interior checks.</param>
    /// <param name="geometry">Explicit coordinate-set geometry, or null for the original frozen triangle and authored basis.</param>
    /// <param name="expectedPixelBytes">Exact retained pixel bytes, including requested mip chains but excluding fallback.</param>
    /// <param name="sourceSamplers">Explicit mip-test samplers, or null for the retained nearest/clamp defaults.</param>
    /// <param name="expectedImageResources">Source-image GPU variants, excluding the private fallback.</param>
    /// <param name="expectedMipLevels">Exact mip count for every source-image GPU variant.</param>
    /// <returns>The recorded fenced capture, including a hash of actual pixel rows without native padding.</returns>
    private async Task<JsonObject> CaptureMaterialAsync(string identifier, SceneMaterial material, bool back,
        SceneRenderParameters parameters, int? expected, CancellationToken token, SceneImage? image = null,
        Vector3? expectedRgb = null, ScenePrimitive? geometry = null, int expectedPixelBytes = 4,
        IReadOnlyList<SceneSampler>? sourceSamplers = null, int expectedImageResources = 1, int expectedMipLevels = 1)
    {
        var definition = _inputs!.Cases.Single(item => item!["id"]!.GetValue<string>() == "srgb128-roundtrip")!.AsObject();
        var sourcePrimitive = _inputs.Document.Meshes[0].Primitives[_inputs.FirstDraw(definition)];
        var tangent = new Vector4(0, 1, 0, 1);
        var primitive = geometry ?? new ScenePrimitive(identifier, sourcePrimitive.Vertices, back ? [2, 1, 0] : [0, 1, 2], 0,
            tangents: new SceneTangents([tangent, tangent, tangent]));
        var sampler = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
        var document = new ModelDocument("native-material-probe", identifier, [new SceneDefinition("one", [0])],
            [new SceneNode("one", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("one", [primitive])],
            [material], [image ?? _inputs.Document.Images[0]], sourceSamplers ?? [sampler, sampler, sampler]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var normalEvaluator = new SceneNormalEvaluator(document, cancellationToken: token);
        var normals = normalEvaluator.CreateWorkspace(pose, token);
        normalEvaluator.Evaluate(pose, normals, token);
        var pixels = await SceneTexturePixels.PrepareAsync(pose, 1024 * 1024, 1024 * 1024, token);
        token.ThrowIfCancellationRequested();
        Resize(257, 129);
        var renderer = new SceneRenderer(pose, normals, pixels,
            new SceneRenderBudget(1024 * 1024, 1024 * 1024, 1024 * 1024), parameters);
        _cleanup.Add(renderer, identifier + " renderer");
        renderer.Initialize(_lease!);
        var textures = SceneBufferProbeReadback.Field<SceneTextureResources>(renderer, "_textures");
        var resources = SceneBufferProbeReadback.Field<SceneTextureResource[]>(textures, "_textures");
        var map = material.NormalTexture ?? material.OcclusionTexture ?? material.MetallicRoughnessTexture ??
            material.SpecularTexture ?? material.SpecularColorTexture ?? material.EmissiveTexture ?? material.Texture
            ?? throw new InvalidOperationException("A material capture requires an explicit map.");
        var colorView = textures.GetBinding(map);
        var dataView = textures.GetBinding(map, linear: true);
        var source = _left!.CurrentTarget().Buffer;
        var readback = OwnReadback(source);
        var frame = new NativeViewportFrame(8, System.Diagnostics.Stopwatch.GetTimestamp(), 0);
        if (!renderer.Render(_left, in frame)) throw new InvalidOperationException("The material renderer did not present.");
        _frames++;
        var device = _graphics.Device!;
        var commands = device.BeginFrame(_right!);
        readback.Record(commands, source, ResourceStates.Present);
        commands.ClearRenderTargetView(_right!.CurrentTarget().Target, new Color4(0.05f, 0.1f, 0.3f, 1));
        device.Present(_right);
        _frames++;
        Require(pixels.Images.Count == 1 && pixels.PixelBytes == expectedPixelBytes && resources.Length == expectedImageResources + 1 &&
            resources.Count(item => item.ImageIndex == 0) == expectedImageResources && colorView.Texture.Ptr != dataView.Texture.Ptr &&
            resources.Where(item => item.ImageIndex == 0).Select(item => item.Resource.NativePointer).Distinct().Count() == expectedImageResources &&
            colorView.Sampler.Ptr == dataView.Sampler.Ptr && renderer.PresentedFrames == 1 &&
            renderer.PresentedPoseVersion == pose.Version && renderer.PresentedGeneration == 8,
            identifier + " exact image, paired views and presentation");
        Action<byte[], JsonObject>? inspect = expectedRgb is { } rgb
            ? (bytes, capture) => VerifyPbrPixels(identifier, readback, bytes, capture, rgb) : null;
        var capture = SaveReadback(identifier, readback, expected, includePixelHash: true, inspectPixels: inspect);
        capture["coordinateSetCount"] = primitive.AdditionalTextureCoordinates.Count + 1;
        capture["decodedImageBytes"] = pixels.PixelBytes;
        if (expectedMipLevels > 1 || pixels.Images[0].IsLinearFloat)
        {
            capture["samplers"] = new JsonArray(document.Samplers.Select(value => (JsonNode)new JsonObject
            {
                ["minFilter"] = value.MinFilter.ToString(), ["magFilter"] = value.MagFilter.ToString(),
                ["wrapU"] = value.WrapU.ToString(), ["wrapV"] = value.WrapV.ToString()
            }).ToArray());
            capture["colorMipLevels"] = MipLevelEvidence(pixels, linear: false);
            capture["dataMipLevels"] = MipLevelEvidence(pixels, linear: true);
            var gpuImages = new JsonArray();
            foreach (var resource in resources.Where(item => item.ImageIndex == 0))
                gpuImages.Add(VerifyMipResource(identifier, resource, pixels.Images[0].Width, pixels.Images[0].Height, expectedMipLevels));
            capture["gpuImages"] = gpuImages;
        }
        _materialCaptures.Add(capture);
        return capture;
    }

    /// <summary>Snapshots dimensions and one actual texel per privately prepared level for interpretation checks.</summary>
    /// <param name="pixels">The image owner used by this actual renderer.</param>
    /// <param name="linear">Whether to observe the linear-data or sRGB-color chain.</param>
    /// <returns>Bounded evidence including level zero; no expected mip values are generated here.</returns>
    private static JsonArray MipLevelEvidence(SceneTexturePixels pixels, bool linear)
    {
        var result = new JsonArray();
        foreach (var level in pixels.GetMipLevels(0, linear))
        {
            var rgba = level.Pixels.Span;
            var value = new JsonObject
            {
                ["size"] = new JsonArray(level.Width, level.Height),
                ["bytesPerPixel"] = level.BytesPerPixel, ["isLinearFloat"] = level.IsLinearFloat
            };
            if (level.IsLinearFloat)
                value["firstLinearRgba"] = new JsonArray(BinaryPrimitives.ReadSingleLittleEndian(rgba),
                    BinaryPrimitives.ReadSingleLittleEndian(rgba[4..]), BinaryPrimitives.ReadSingleLittleEndian(rgba[8..]),
                    BinaryPrimitives.ReadSingleLittleEndian(rgba[12..]));
            else value["firstRgba"] = new JsonArray((int)rgba[0], (int)rgba[1], (int)rgba[2], (int)rgba[3]);
            result.Add(value);
        }
        return result;
    }

    /// <summary>Checks native mip resource dimensions and each actual D3D12 subresource copy footprint.</summary>
    /// <param name="identifier">The current analytic capture identity.</param><param name="resource">The exact uploaded source resource.</param>
    /// <param name="width">Expected source width.</param><param name="height">Expected source height.</param>
    /// <param name="levels">Complete expected mip count.</param><returns>Native resource identity and measured per-level footprints.</returns>
    private unsafe JsonObject VerifyMipResource(string identifier, SceneTextureResource resource, int width, int height, int levels)
    {
        var description = resource.Resource.Description;
        var bytesPerPixel = description.Format == Vortice.DXGI.Format.R32G32B32A32_Float ? 16 : 4;
        Require(description.Width == (ulong)width && description.Height == (uint)height && description.MipLevels == levels,
            identifier + " actual native resource dimensions and mip count");
        var footprints = new JsonArray();
        for (var level = 0; level < levels; level++)
        {
            PlacedSubresourceFootPrint footprint = default;
            uint rows = 0;
            ulong rowBytes = 0;
            _graphics.Device!.Device.GetCopyableFootprints(description, (uint)level, 1, 0, &footprint, &rows, &rowBytes, out var total);
            var mipWidth = Math.Max(1, width >> level);
            var mipHeight = Math.Max(1, height >> level);
            Require(footprint.Footprint.Width == mipWidth && footprint.Footprint.Height == mipHeight &&
                rows == mipHeight && rowBytes == (ulong)mipWidth * (uint)bytesPerPixel && footprint.Footprint.RowPitch >= rowBytes,
                identifier + " native mip " + level + " footprint");
            footprints.Add(new JsonObject
            {
                ["level"] = level, ["size"] = new JsonArray(mipWidth, mipHeight),
                ["rows"] = rows, ["rowBytes"] = rowBytes, ["rowPitch"] = footprint.Footprint.RowPitch, ["bytes"] = total
            });
        }
        return new JsonObject { ["resource"] = resource.Resource.NativePointer.ToInt64(), ["imageIndex"] = resource.ImageIndex,
            ["levels"] = levels, ["format"] = description.Format.ToString(), ["bytesPerPixel"] = bytesPerPixel, ["footprints"] = footprints };
    }

    /// <summary>Checks independent RGB expectations at the center and separated interior points under a constant orthographic view.</summary>
    /// <param name="identifier">The analytic case identity.</param><param name="readback">The exact native copy footprint.</param>
    /// <param name="bytes">Already fenced BGRA bytes.</param><param name="capture">Owned capture evidence.</param>
    /// <param name="expectedRgb">Independent red, green and blue byte expectations.</param>
    private void VerifyPbrPixels(string identifier, ScenePipelineProbeReadback readback, byte[] bytes,
        JsonObject capture, Vector3 expectedRgb)
    {
        var center = new JsonArray();
        var interior = new JsonArray();
        var centerPassed = true;
        var interiorPassed = true;
        for (var y = 63; y <= 65; y++)
        for (var x = 127; x <= 129; x++)
            centerPassed &= MatchesPbrPixel(readback, bytes, x, y, expectedRgb, center);
        for (var y = 80; y <= 94; y += 14)
        for (var x = 88; x <= 168; x += 40)
            interiorPassed &= MatchesPbrPixel(readback, bytes, x, y, expectedRgb, interior);
        interiorPassed &= MatchesPbrPixel(readback, bytes, 128, 48, expectedRgb, interior);
        capture["center3x3Bgra"] = center;
        capture["orthographicInteriorBgra"] = interior;
        capture["expectedRgbBytes"] = new JsonArray((int)expectedRgb.X, (int)expectedRgb.Y, (int)expectedRgb.Z);
        capture["rgbTolerance"] = 2;
        capture["centerPassed"] = centerPassed;
        capture["orthographicInteriorPassed"] = interiorPassed;
        _trace.Write("material-pixels", capture);
        Require(centerPassed && interiorPassed, identifier + " analytic PBR center and orthographic interior pixels");
    }

    /// <summary>Records one actual BGRA pixel and compares it with an independent RGB expectation and opaque alpha.</summary>
    /// <param name="readback">The current fenced footprint.</param><param name="bytes">The copied native bytes.</param>
    /// <param name="x">Interior pixel column.</param><param name="y">Interior pixel row.</param>
    /// <param name="expectedRgb">Expected red, green and blue bytes.</param><param name="samples">The bounded evidence array.</param>
    /// <returns>Whether each RGB component is within two bytes and alpha is exactly opaque.</returns>
    private static bool MatchesPbrPixel(ScenePipelineProbeReadback readback, byte[] bytes, int x, int y,
        Vector3 expectedRgb, JsonArray samples)
    {
        var offset = checked((int)(readback.Offset + (ulong)y * readback.RowPitch + (ulong)x * 4));
        samples.Add(new JsonObject
        {
            ["x"] = x, ["y"] = y,
            ["bgra"] = new JsonArray(bytes[offset], bytes[offset + 1], bytes[offset + 2], bytes[offset + 3])
        });
        return Math.Abs(bytes[offset] - expectedRgb.Z) <= 2 && Math.Abs(bytes[offset + 1] - expectedRgb.Y) <= 2 &&
            Math.Abs(bytes[offset + 2] - expectedRgb.X) <= 2 && bytes[offset + 3] == 255;
    }

    /// <summary>Compares missing-tangent native pixels with independent lighting expectations and authored controls.</summary>
    /// <param name="token">Probe lifetime retained through every sample, image preparation and fenced copy.</param>
    private async Task CaptureDerivativeMaterialsAsync(CancellationToken token)
    {
        var comparisons = new JsonArray();
        foreach (var item in ScenePipelineDerivativeInputs.Create())
        {
            token.ThrowIfCancellationRequested();
            var primitive = item.Document.Meshes[0].Primitives[0];
            var vertices = primitive.Vertices.ToArray();
            var indices = primitive.Indices.ToArray();
            Require(primitive.Tangents is null, item.Id + " source carries no authored tangents");
            var captures = await CaptureDerivativeDocumentAsync(item.Id, item.Document, item.Light, item.ExpectedGray, token);
            Require(primitive.Tangents is null && primitive.Vertices.SequenceEqual(vertices) &&
                primitive.Indices.SequenceEqual(indices), item.Id + " source vertices and indices remain unchanged");
            if (item.Reference is null) continue;
            var references = await CaptureDerivativeDocumentAsync(item.Id + "-authored", item.Reference,
                item.Light, item.ReferenceExpectedGray ?? item.ExpectedGray, token);
            for (var sample = 0; sample < captures.Count; sample++)
            {
                var actual = captures[sample];
                var reference = references[sample];
                var equivalent = DerivativeSamplesMatch(actual["center3x3Bgra"]!.AsArray(), reference["center3x3Bgra"]!.AsArray()) &&
                    DerivativeSamplesMatch(actual["orthographicInteriorBgra"]!.AsArray(), reference["orthographicInteriorBgra"]!.AsArray());
                var comparison = new JsonObject
                {
                    ["caseId"] = actual["caseId"]!.DeepClone(), ["referenceCaseId"] = reference["caseId"]!.DeepClone(),
                    ["sampleSeconds"] = actual["sampleSeconds"]!.DeepClone(), ["sampledRgbEquivalent"] = equivalent,
                    ["equivalenceExpected"] = item.ReferenceExpectedGray is null,
                    ["rgbTolerance"] = 2, ["exactPixelHashMatch"] = actual["pixelSha256"]!.GetValue<string>() ==
                        reference["pixelSha256"]!.GetValue<string>()
                };
                comparisons.Add(comparison);
                _trace.Write("derivative-authored-comparison", comparison);
                Require(equivalent == (item.ReferenceExpectedGray is null), item.Id + " sample " + sample +
                    (item.ReferenceExpectedGray is null ? " matches independently authored native pixels" :
                        " retains the distinct authored and derivative back-face conventions"));
            }
        }
        WriteJson("derivative-normal-comparisons.json", new JsonObject { ["comparisons"] = comparisons });
    }

    /// <summary>Checks face-local native lighting without splitting the source vertex or triangle identity domains.</summary>
    /// <param name="token">Probe cancellation retained through all absolute samples and fenced copies.</param>
    private async Task CaptureFlatNormalsAsync(CancellationToken token)
    {
        foreach (var item in ScenePipelineFlatNormalInputs.Create())
        {
            token.ThrowIfCancellationRequested();
            var primitive = item.Document.Meshes[0].Primitives[0];
            var vertices = primitive.Vertices.ToArray();
            var indices = primitive.Indices.ToArray();
            var expected = item.Pixels[0].ExpectedGray;
            Require(primitive.NormalMode == SceneNormalMode.Flat && vertices.Length == 4 &&
                item.Pixels.All(pixel => pixel.ExpectedGray.Count == expected.Count),
                item.Id + " explicit flat mode and complete analytic sample domain");
            await CaptureDerivativeDocumentAsync(item.Id, item.Document, item.Light, expected, token, item.Pixels);
            Require(primitive.Vertices.SequenceEqual(vertices) && primitive.Indices.SequenceEqual(indices),
                item.Id + " source vertices and triangle identities remain unchanged");
        }
        Require(_materialCaptures.Count == 13, "all thirteen flat-normal native captures retained");
    }

    /// <summary>Compares separated interior face samples against fixed Lambert bytes, including unequal adjacent-face values.</summary>
    /// <param name="identifier">Stable absolute capture identifier.</param><param name="readback">Fenced native target footprint.</param>
    /// <param name="bytes">Owned copied BGRA target bytes.</param><param name="capture">Evidence record for this exact frame.</param>
    /// <param name="pixels">Independent physical sample positions and analytic expectations.</param>
    /// <param name="sample">Absolute rest or 0-to-1-to-0 sample ordinal.</param>
    private void VerifyFlatNormalPixels(string identifier, ScenePipelineProbeReadback readback, byte[] bytes,
        JsonObject capture, IReadOnlyList<ScenePipelineFlatNormalPixel> pixels, int sample)
    {
        var observations = new JsonArray();
        var passed = true;
        foreach (var pixel in pixels)
        {
            var expected = pixel.ExpectedGray[sample];
            passed &= MatchesPbrPixel(readback, bytes, pixel.X, pixel.Y, new Vector3(expected), observations);
            observations[^1]!["expectedGray"] = expected;
        }
        capture["flatNormalPixels"] = observations;
        capture["flatNormalPixelsPassed"] = passed;
        capture["rgbTolerance"] = 2;
        _trace.Write("flat-normal-pixels", capture);
        Require(passed, identifier + " analytic Lambert face pixels");
    }

    /// <summary>Evaluates one immutable source through the production renderer, retaining absolute deformed and reseek samples.</summary>
    /// <param name="identifier">Stable source/control capture prefix.</param><param name="document">Complete bounded source document.</param>
    /// <param name="light">Independent unit light direction.</param><param name="expected">Expected gray byte per rest or clip sample.</param>
    /// <param name="token">Probe cancellation retained through all owned resources.</param>
    /// <param name="flatPixels">Optional face-specific analytic observations; null retains the existing uniform-pixel checks.</param>
    /// <returns>Fenced captures with independently checked pixels and exact submitted sample revisions.</returns>
    private async Task<IReadOnlyList<JsonObject>> CaptureDerivativeDocumentAsync(string identifier, ModelDocument document,
        Vector3 light, IReadOnlyList<int> expected, CancellationToken token,
        IReadOnlyList<ScenePipelineFlatNormalPixel>? flatPixels = null)
    {
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, 1024 * 1024, token);
        if (expected.Count == 1) evaluator.EvaluateRest(samples, token);
        else evaluator.EvaluateClip(samples, 0, 0, token);
        var pixels = await SceneTexturePixels.PrepareAsync(samples.Pose, 1024 * 1024, 1024 * 1024, token);
        token.ThrowIfCancellationRequested();
        Resize(257, 129);
        var renderer = new SceneRenderer(samples, pixels,
            new SceneRenderBudget(1024 * 1024, 1024 * 1024, 1024 * 1024),
            new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ,
                new Vector3(0.05f, 0.01f, 0.1f), light, 1, Vector3.Zero, perspective: false));
        _cleanup.Add(renderer, identifier + " renderer");
        renderer.Initialize(_lease!);
        var result = new List<JsonObject>();
        for (var sample = 0; sample < expected.Count; sample++)
        {
            token.ThrowIfCancellationRequested();
            var seconds = sample == 1 ? 1f : 0f;
            if (sample != 0) evaluator.EvaluateClip(samples, 0, seconds, token);
            var source = _left!.CurrentTarget().Buffer;
            var readback = OwnReadback(source);
            var frame = new NativeViewportFrame(12, System.Diagnostics.Stopwatch.GetTimestamp(), 0);
            if (!renderer.Render(_left, in frame)) throw new InvalidOperationException("The derivative-normal renderer did not present.");
            _frames++;
            var device = _graphics.Device!;
            var commands = device.BeginFrame(_right!);
            readback.Record(commands, source, ResourceStates.Present);
            commands.ClearRenderTargetView(_right!.CurrentTarget().Target, new Color4(0, 0, 0, 1));
            device.Present(_right);
            _frames++;
            var captureId = identifier + (expected.Count == 1 ? "" : sample switch
            {
                0 => "-initial", 1 => "-deformed", _ => "-reseek"
            });
            Require(renderer.PresentedFrames == sample + 1 && renderer.PresentedGeneration == 12 &&
                renderer.PresentedSampleRevision == samples.Revision && samples.Revision == sample + 1 &&
                renderer.PresentedPoseVersion == samples.Pose.Version &&
                samples.Pose.SampleTimeSeconds == seconds && samples.Normals.SampleTimeSeconds == seconds,
                captureId + " exact native sample publication");
            var capture = SaveReadback(captureId, readback, includePixelHash: true,
                inspectPixels: (bytes, metadata) =>
                {
                    if (flatPixels is null) VerifyPbrPixels(captureId, readback, bytes, metadata, new Vector3(expected[sample]));
                    else VerifyFlatNormalPixels(captureId, readback, bytes, metadata, flatPixels, sample);
                });
            capture["sampleSeconds"] = seconds;
            capture["sampleRevision"] = samples.Revision;
            capture["authoredTangents"] = document.Meshes[0].Primitives[0].Tangents is not null;
            capture["normalCoordinateSet"] = document.Materials[0].NormalTexture?.TextureCoordinateSet;
            capture["normalMode"] = document.Meshes[0].Primitives[0].NormalMode.ToString();
            _materialCaptures.Add(capture);
            result.Add(capture);
            if (sample == 2)
                Require(capture["pixelSha256"]!.GetValue<string>() == result[0]["pixelSha256"]!.GetValue<string>(),
                    identifier + " reseek restores every rendered pixel without accumulated deformation");
        }
        return result;
    }

    /// <summary>Compares the same bounded sampled pixels without requiring unrelated raster-edge bytes to match exactly.</summary>
    /// <param name="actual">Derivative-basis pixel observations.</param><param name="reference">Authored-basis observations.</param>
    /// <returns>True when coordinates and opaque alpha match and each RGB component is within two bytes.</returns>
    private static bool DerivativeSamplesMatch(JsonArray actual, JsonArray reference)
    {
        if (actual.Count != reference.Count) return false;
        for (var index = 0; index < actual.Count; index++)
        {
            var left = actual[index]!.AsObject();
            var right = reference[index]!.AsObject();
            if (left["x"]!.GetValue<int>() != right["x"]!.GetValue<int>() ||
                left["y"]!.GetValue<int>() != right["y"]!.GetValue<int>()) return false;
            for (var component = 0; component < 4; component++)
                if (Math.Abs(left["bgra"]![component]!.GetValue<byte>() - right["bgra"]![component]!.GetValue<byte>()) >
                    (component == 3 ? 0 : 2)) return false;
        }
        return true;
    }

    /// <summary>Exercises complete skin and authored morph bases using absolute paused samples and the existing pixel oracle.</summary>
    /// <param name="token">The retained probe lifetime, including every sample and image preparation.</param>
    private async Task CaptureDeformedMaterialsAsync(CancellationToken token)
    {
        var image = _inputs!.Document.Images[0];
        await CaptureDeformedMaterialAsync("material-normal-skin-one", ScenePipelineDeformedInputs.Skinned(image, 1),
            Vector3.UnitX, token);
        await CaptureDeformedMaterialAsync("material-normal-skin-five", ScenePipelineDeformedInputs.Skinned(image, 5),
            Vector3.UnitX, token);
        await CaptureDeformedMaterialAsync("material-normal-morph-tangent", ScenePipelineDeformedInputs.Morphed(image, false),
            Vector3.UnitX, token);
        await CaptureDeformedMaterialAsync("material-normal-morph-normal", ScenePipelineDeformedInputs.Morphed(image, true),
            Vector3.UnitZ, token);
    }

    /// <summary>Reuses one native renderer across 0-to-1-to-0 seeks, copying only genuinely submitted and fenced frames.</summary>
    /// <param name="identifier">The case prefix with initial, deformed and reseek capture suffixes.</param>
    /// <param name="document">The complete immutable animated normal-map fixture.</param>
    /// <param name="light">The analytic unit-axis direct light; ambient is zero.</param>
    /// <param name="token">The existing cancellation owner.</param>
    private async Task CaptureDeformedMaterialAsync(string identifier, ModelDocument document, Vector3 light,
        CancellationToken token)
    {
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, 1024 * 1024, token);
        evaluator.EvaluateClip(samples, 0, 0, token);
        var pixels = await SceneTexturePixels.PrepareAsync(samples.Pose, 1024 * 1024, 1024 * 1024, token);
        token.ThrowIfCancellationRequested();
        Resize(257, 129);
        var renderer = new SceneRenderer(samples, pixels,
            new SceneRenderBudget(1024 * 1024, 1024 * 1024, 1024 * 1024),
            new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, Vector3.UnitZ,
                new Vector3(0.05f, 0.01f, 0.1f), light, 1, Vector3.Zero));
        _cleanup.Add(renderer, identifier + " renderer");
        renderer.Initialize(_lease!);
        string? initialPixels = null;
        for (var sample = 0; sample < 3; sample++)
        {
            token.ThrowIfCancellationRequested();
            var time = sample == 1 ? 1f : 0f;
            if (sample != 0) evaluator.EvaluateClip(samples, 0, time, token);
            var source = _left!.CurrentTarget().Buffer;
            var readback = OwnReadback(source);
            var frame = new NativeViewportFrame(9, System.Diagnostics.Stopwatch.GetTimestamp(), 0);
            if (!renderer.Render(_left, in frame)) throw new InvalidOperationException("The deformed material renderer did not present.");
            _frames++;
            var device = _graphics.Device!;
            var commands = device.BeginFrame(_right!);
            readback.Record(commands, source, ResourceStates.Present);
            commands.ClearRenderTargetView(_right!.CurrentTarget().Target, new Color4(0.05f, 0.1f, 0.3f, 1));
            device.Present(_right);
            _frames++;
            var suffix = sample switch { 0 => "initial", 1 => "deformed", _ => "reseek" };
            var captureId = identifier + "-" + suffix;
            Require(renderer.PresentedFrames == sample + 1 && renderer.PresentedGeneration == 9 &&
                renderer.PresentedSampleRevision == samples.Revision && samples.Revision == sample + 1 &&
                renderer.PresentedPoseVersion == samples.Pose.Version && samples.Pose.ClipIndex == 0 &&
                samples.Pose.SampleTimeSeconds == time && samples.Normals.SampleTimeSeconds == time,
                captureId + " exact paused sample and native publication");
            var capture = SaveReadback(captureId, readback, sample == 1 ? 0 : 200, includePixelHash: true);
            var pixelHash = capture["pixelSha256"]!.GetValue<string>();
            capture["sampleSeconds"] = time;
            capture["sampleRevision"] = samples.Revision;
            _materialCaptures.Add(capture);
            if (sample == 0) initialPixels = pixelHash;
            if (sample == 2)
                Require(pixelHash == initialPixels, identifier + " reseek restores every rendered pixel without accumulation");
        }
    }

    /// <summary>Hashes actual fenced color rows while excluding native copy-footprint padding with unspecified contents.</summary>
    /// <param name="bytes">The already mapped and copied bytes; no second native read or fence is issued.</param>
    /// <param name="readback">The owned completed native copy's exact footprint.</param>
    /// <returns>The exact SHA-256 of width-times-height BGRA pixels in row order.</returns>
    private static string HashRenderedPixels(byte[] bytes, ScenePipelineProbeReadback readback)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var rowBytes = checked((int)readback.Width * 4);
        for (var row = 0u; row < readback.Height; row++)
        {
            var offset = checked((int)(readback.Offset + (ulong)row * readback.RowPitch));
            hash.AppendData(bytes.AsSpan(offset, rowBytes));
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>Records a native structural check or a separately scoped analytic material-pixel assertion.</summary>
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
