using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D12;
using Vortice.Mathematics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Observes the real renderer's submitted targets and vertices without implementing drawing or sampling policy.</summary>
internal sealed class SceneAtomicProbeRenderer : INativeViewportRenderer
{
    /// <summary>
    ///     The retained readback payload limit: 64 MiB plus the vertex copies of the large input's three captures at
    ///     <see cref="SceneGpuVertex.Stride" /> (119.5 MB at 152 bytes, which a fixed 64 MiB refused once the stride grew).
    /// </summary>
    private const ulong RetainedReadbackLimit =
        64UL * 1024 * 1024 + 3UL * SceneAtomicProbeInputs.LargeVertexCount * SceneGpuVertex.Stride;

    private readonly SceneRenderer _renderer;
    private readonly SceneSampleWorkspace _samples;
    private readonly Direct3D12Surface _sibling;
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly RetiredResourceDisposal _cleanup = new();
    private TaskCompletionSource<JsonObject>? _pending;
    private string? _identifier;
    private bool _stopping;
    private object[]? _orderStorage;
    private ulong _readbackBytes;

    /// <summary>Retains the actual renderer before Initialize and borrows the source and mounted sibling copy surface.</summary>
    /// <param name="renderer">Exclusively owned actual paired renderer.</param>
    /// <param name="samples">Exact borrowed complete source owner.</param>
    /// <param name="sibling">Sibling whose retained device records readbacks after actual Present.</param>
    /// <param name="trace">Contained evidence sink.</param>
    /// <param name="output">Fresh evidence directory.</param>
    internal SceneAtomicProbeRenderer(SceneRenderer renderer, SceneSampleWorkspace samples,
        Direct3D12Surface sibling, NativeViewportProbeTrace trace, string output)
    {
        _renderer = renderer; _samples = samples; _sibling = sibling; _trace = trace; _output = output;
        _cleanup.Add(renderer, "actual paired scene renderer");
        renderer.StateChanged += OnStateChanged;
    }

    /// <summary>Gets actual renderer readiness, with retirement disabling new use.</summary>
    public NativeViewportRenderState State => _stopping ? NativeViewportRenderState.Faulted : _renderer.State;
    /// <summary>Retains the actual renderer's static invalidation scheduling contract.</summary>
    public bool RequiresContinuousFrames => _renderer.RequiresContinuousFrames;
    /// <summary>Forwards actual readiness using this exact subscribed adapter identity.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Registers one owned capture task before a future real frame is requested.</summary>
    /// <param name="identifier">Frozen phase and unique output name.</param>
    /// <returns>The actual frame/copy completion, or the observed native failure.</returns>
    internal Task<JsonObject> Arm(string identifier)
    {
        if (_stopping || _pending is not null) throw new InvalidOperationException("Capture admission is one-at-a-time on the owner thread.");
        _identifier = identifier;
        _pending = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        return _pending.Task;
    }

    /// <summary>Observes a real host failure without leaving a pending capture waiting for a frame that cannot occur.</summary>
    /// <param name="error">Actual host failure retained by the probe evidence.</param>
    internal void FailPending(Exception error)
    {
        _pending?.TrySetException(error);
        _pending = null; _identifier = null;
    }

    /// <summary>Changes the actual renderer's camera without replacing scene resources.</summary>
    /// <param name="width">Exact target width used by the shared camera.</param>
    /// <param name="eyeX">Authored eye offset.</param>
    internal void SetCamera(uint width, float eyeX) => _renderer.SetParameters(SceneAtomicProbeInputs.Parameters(width, eyeX));

    /// <summary>Delegates native initialization to the actual paired renderer already owned by this adapter.</summary>
    /// <param name="graphics">The actual primary host lease.</param>
    public void Initialize(INativeViewportGraphicsLease graphics) => _renderer.Initialize(graphics);

    /// <summary>Forwards a real frame, then copies its exact pre-Present buffer and current GPU vertex bank through a sibling submission.</summary>
    /// <param name="surface">Current primary surface retained by the real NativeViewportSession.</param>
    /// <param name="frame">Actual current generation/timestamp supplied by that session.</param>
    /// <returns>The actual primary renderer's presentation result.</returns>
    public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
    {
        if (_pending is null) return _renderer.Render(surface, frame);
        var completion = _pending;
        try
        {
            var native = (Direct3D12Surface)surface;
            var source = native.CurrentTarget().Buffer;
            ReserveReadbacks(native.Device, source);
            var pixels = new ScenePipelineProbeReadback(native.Device);
            _cleanup.Add(pixels, "actual presented target readback");
            pixels.Initialize(source);
            if (!_renderer.Render(surface, frame)) throw new InvalidOperationException("Actual paired renderer did not present.");
            var result = Capture(native, source, pixels, _identifier!, frame.Generation);
            _trace.Write("atomic-capture", result);
            _pending = null; _identifier = null;
            completion.SetResult(result);
            return true;
        }
        catch (Exception error)
        {
            _pending = null; _identifier = null;
            completion.SetException(error);
            throw;
        }
    }

    /// <summary>Preflights all retained readback payload before allocating any destination for this capture.</summary>
    /// <param name="device">Borrowed native owner.</param>
    /// <param name="source">Exact current target whose actual footprint determines pixel copy bytes.</param>
    /// <remarks>The limit (<see cref="RetainedReadbackLimit" />) counts copy payload, excluding committed-allocation alignment, resource objects and driver overhead.</remarks>
    private unsafe void ReserveReadbacks(Direct3D12Device device, ID3D12Resource source)
    {
        PlacedSubresourceFootPrint footprint = default;
        uint rows = 0;
        ulong rowBytes = 0;
        device.Device.GetCopyableFootprints(source.Description, 0, 1, 0, &footprint, &rows, &rowBytes, out var bytes);
        foreach (var instance in _samples.Pose.Instances)
            bytes = checked(bytes + checked((ulong)_samples.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Vertices.Count * SceneGpuVertex.Stride));
        var total = checked(_readbackBytes + bytes);
        if (total > RetainedReadbackLimit) throw new InvalidOperationException("Retained atomic readback payload exceeds its limit.");
        _readbackBytes = total;
    }

    /// <summary>Records actual buffer copies, requires a submitted fence, and saves immutable native bytes.</summary>
    /// <param name="surface">Borrowed current primary surface.</param>
    /// <param name="source">Its exact just-presented buffer, never inferred from a ring index.</param>
    /// <param name="pixels">Already-owned initialized target readback.</param>
    /// <param name="identifier">Frozen phase name.</param>
    /// <param name="generation">Exact primary presentation generation.</param>
    /// <returns>Owned evidence retaining scalar version/identity alongside actual byte artifacts.</returns>
    private JsonObject Capture(Direct3D12Surface surface, ID3D12Resource source,
        ScenePipelineProbeReadback pixels, string identifier, long generation)
    {
        var device = surface.Device;
        if (!ReferenceEquals(device, _sibling.Device)) throw new InvalidOperationException("Copy surface belongs to another device.");
        var geometry = SceneBufferProbeReadback.Field<SceneGeometryBuffers>(_renderer, "_geometry");
        var bank = SceneBufferProbeReadback.Field<int>(geometry, "_publishedBank");
        var ranges = Enumerable.Range(0, _samples.Pose.Instances.Count)
            .Select(index => geometry.GetVertexStorage(bank, index)).ToArray();
        var order = SceneBufferProbeReadback.Field<SceneDrawOrder>(_renderer, "_order");
        object[] storage = [SceneBufferProbeReadback.Field<int[]>(order, "_indices"),
            SceneBufferProbeReadback.Field<double[]>(order, "_depths"), SceneBufferProbeReadback.Field<byte[]>(order, "_passes")];
        if (_orderStorage is not null && storage.Where((value, index) => !ReferenceEquals(value, _orderStorage[index])).Any())
            throw new InvalidOperationException("Draw order storage was replaced across samples.");
        _orderStorage ??= storage;
        var copies = new SceneBufferProbeReadback[ranges.Length];
        for (var index = 0; index < ranges.Length; index++)
        {
            var (page, range) = ranges[index];
            var view = geometry.GetVertexView(index);
            if (view.BufferLocation != page.GpuAddress + (ulong)range.Offset || view.StrideInBytes != SceneGpuVertex.Stride ||
                view.SizeInBytes != range.Length)
                throw new InvalidOperationException("Readback is not the actual published vertex view.");
            copies[index] = new SceneBufferProbeReadback(device, range.Length);
            _cleanup.Add(copies[index], "actual posed vertex readback");
            copies[index].Initialize();
        }
        var commands = device.BeginFrame(_sibling);
        for (var index = 0; index < ranges.Length; index++)
            copies[index].Record(commands, ranges[index].Page.Resource, ranges[index].Range.Offset);
        pixels.Record(commands, source, ResourceStates.Present);
        commands.ClearRenderTargetView(_sibling.CurrentTarget().Target, new Color4(.05f, .1f, .3f, 1));
        device.Present(_sibling);
        var bytes = pixels.Read();
        var pixelFile = Save(identifier + ".bgra", bytes);
        var vertices = new JsonArray();
        for (var index = 0; index < copies.Length; index++)
        {
            var vertex = Save(identifier + "-vertices-" + index + ".bin", copies[index].Read());
            var instance = _samples.Pose.Instances[index];
            vertex["instance"] = index; vertex["node"] = instance.NodeIndex; vertex["mesh"] = instance.MeshIndex;
            vertex["primitive"] = instance.PrimitiveIndex; vertex["stride"] = SceneGpuVertex.Stride;
            vertex["count"] = ranges[index].Range.Length / SceneGpuVertex.Stride;
            vertex["address"] = ranges[index].Page.GpuAddress + (ulong)ranges[index].Range.Offset;
            vertex["indexAddress"] = geometry.GetIndexView(index).BufferLocation;
            vertices.Add(vertex);
        }
        pixelFile["caseId"] = identifier; pixelFile["rowPitch"] = pixels.RowPitch; pixelFile["offset"] = pixels.Offset;
        pixelFile["size"] = new JsonArray(JsonValue.Create(pixels.Width), JsonValue.Create(pixels.Height));
        pixelFile["resourceFormat"] = source.Description.Format.ToString();
        // The view label records frozen SceneFrameTargets.Prepare policy; it is not inferred from captured pixels.
        pixelFile["viewFormat"] = "B8G8R8A8_UNorm_SRgb";
        pixelFile["vertices"] = vertices; pixelFile["bank"] = bank; pixelFile["revision"] = _samples.Revision;
        pixelFile["poseVersion"] = _samples.Pose.Version; pixelFile["normalVersion"] = _samples.Normals.Version;
        pixelFile["normalPoseVersion"] = _samples.Normals.PoseVersion; pixelFile["geometryRevision"] = geometry.PoseVersion;
        pixelFile["presentedRevision"] = _renderer.PresentedSampleRevision; pixelFile["generation"] = generation;
        pixelFile["presentedGeneration"] = _renderer.PresentedGeneration;
        pixelFile["fenceTarget"] = device.LastSignaledFence; pixelFile["fenceCompleted"] = device.LastCompletedFence;
        pixelFile["orderStorageRetained"] = true;
        return pixelFile;
    }

    /// <summary>Saves complete owned bytes once; expected attributes and pixels are never read by the native fixture.</summary>
    /// <param name="name">Unique frozen-phase file name.</param>
    /// <param name="bytes">Actual fenced GPU readback.</param>
    /// <returns>Owned file identity and checksum.</returns>
    private JsonObject Save(string name, byte[] bytes)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        stream.Write(bytes);
        return new JsonObject { ["path"] = name, ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes)), ["bytes"] = bytes.Length };
    }

    /// <summary>Forwards readiness with the exact adapter identity subscribed by NativeViewport.</summary>
    /// <param name="sender">Actual retained renderer.</param>
    /// <param name="args">Actual readiness event.</param>
    private void OnStateChanged(object? sender, EventArgs args)
    {
        if (!_stopping && ReferenceEquals(sender, _renderer)) StateChanged?.Invoke(this, args);
    }

    /// <summary>Releases already-retired inner resources and readbacks while preserving failed owners for retry.</summary>
    public void Dispose()
    {
        if (!_stopping)
        {
            _stopping = true;
            _renderer.StateChanged -= OnStateChanged;
            _pending?.TrySetCanceled(); _pending = null;
        }
        _cleanup.Dispose();
    }
}
