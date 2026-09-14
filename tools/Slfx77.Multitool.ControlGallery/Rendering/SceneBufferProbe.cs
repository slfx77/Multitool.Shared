using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Runs bounded actual buffer submissions against frozen production code and retains every native owner.</summary>
internal sealed class SceneBufferProbe : IDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly Direct3D12Graphics _graphics;
    private readonly RetiredResourceDisposal _cleanup = new();
    private Direct3D12Surface? _left;
    private Direct3D12Surface? _right;
    private string? _armedOperation;
    private int _sinkAttempts;
    private bool _started;
    private bool _disposed;
    private readonly JsonArray _checks = [];
    private long _frames;

    /// <summary>Publishes the graphics owner before any native allocation and scopes evidence to a fresh directory.</summary>
    /// <param name="trace">Borrowed contained evidence writer, retained through final cleanup.</param>
    /// <param name="output">Existing fresh evidence directory supplied by the explicit probe mode.</param>
    internal SceneBufferProbe(NativeViewportProbeTrace trace, string output)
    {
        _trace = trace;
        _output = output;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(OnNativeTrace));
        _cleanup.Add(_graphics, "native graphics", 3);
    }

    /// <summary>Gets a fresh serializable snapshot of observed native state and completed assertions.</summary>
    internal JsonObject State => new()
    {
        ["device"] = _graphics.Device?.Identity ?? 0, ["adapter"] = _graphics.Device?.Adapter,
        ["leases"] = _graphics.LeaseCount, ["frames"] = _frames,
        ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
        ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0,
        ["sinkAttempts"] = _sinkAttempts, ["checks"] = _checks.DeepClone(), ["disposed"] = _disposed
    };

    /// <summary>Runs once on the native panels' owner thread, retaining failed or partially initialized resources.</summary>
    /// <param name="left">Mounted first panel, used for real byte-copy submissions.</param>
    /// <param name="right">Mounted sibling panel, proving a usable shared recorder after updates.</param>
    internal void Run(SwapChainPanel left, SwapChainPanel right)
    {
        if (_started) throw new InvalidOperationException("The buffer probe is one-shot.");
        _started = true;
        _left = CreateSurface(left, "left");
        _right = CreateSurface(right, "right");
        var device = _graphics.Device!;
        var evaluator = new ScenePoseEvaluator(SceneBufferProbeFixtures.Create());
        var pose = evaluator.CreateWorkspace(0);
        evaluator.EvaluateRest(pose);
        Require(pose.Instances.Count == 5, "five exact source placements");
        var budget = ExpectedBudget(device, pose);
        var rejected = OwnGraph(device, pose);
        Expect<ArgumentOutOfRangeException>(() => rejected.Initialize(budget - 1, default));
        Require(Unallocated(rejected) && rejected.AllocationBytes == 0,
            "aligned budget rejects before any scene resource ownership");
        var canceled = OwnGraph(device, pose);
        Expect<OperationCanceledException>(() => canceled.Initialize(budget, new CancellationToken(true)));
        Require(Unallocated(canceled), "pre-canceled initialization owns no native scene resources");
        var graph = OwnGraph(device, pose);

        Submit(_left);
        GuardUpdate("dispose graph", 1, () => graph.Initialize(budget, default));
        Require(graph.AllocationBytes == budget, "adapter-aligned exact budget accepted");
        Submit(_left);
        GuardUpdate("initialize graph", 2, () => graph.BeginPose(1, default));
        Expect<InvalidOperationException>(() => Stage(graph, pose, 1, 0));
        Expect<ArgumentException>(() => graph.StageInstance(0, [], []));
        Expect<InvalidOperationException>(graph.CommitPose);
        Require(!graph.HasPose, "wrong order length and incomplete commit cannot publish A");
        Submit(_left);
        GuardUpdate("begin sibling frame", 3, () => Stage(graph, pose, 0, 0));
        for (var instance = 1; instance < pose.Instances.Count; instance++) Stage(graph, pose, instance, 0);
        graph.CommitPose();
        Require(graph.HasPose && graph.PoseVersion == 1, "complete A publication");
        VerifyIdentity(graph, pose);
        ReadBank(graph, pose, 0, 0, "A", published: true);
        ReadIndices(graph, pose);
        Require(graph.GetVertexView(4).SizeInBytes == 65537 * SceneGpuVertex.Stride &&
            graph.GetIndexView(4).Format == Format.R32_UInt, "65536 index and full high vertex domain retained");

        var addressesA = Enumerable.Range(0, pose.Instances.Count)
            .Select(graph.GetVertexView).Select(static view => view.BufferLocation).ToArray();
        using var cancellation = new CancellationTokenSource();
        graph.BeginPose(2, cancellation.Token);
        for (var instance = 0; instance < pose.Instances.Count; instance++) Stage(graph, pose, instance, 100);
        cancellation.Cancel();
        Expect<OperationCanceledException>(graph.CommitPose);
        Require(graph.PoseVersion == 1 && addressesA.SequenceEqual(Enumerable.Range(0, pose.Instances.Count)
            .Select(graph.GetVertexView).Select(static view => view.BufferLocation)),
            "fully staged canceled B preserves all published A views and version");
        ReadBank(graph, pose, 1, 100, "B-canceled-private", published: false);
        ReadBank(graph, pose, 0, 0, "A-after-cancel", published: true);
        graph.BeginPose(3, default);
        for (var instance = 0; instance < pose.Instances.Count; instance++) Stage(graph, pose, instance, -50);
        graph.CommitPose();
        Require(graph.PoseVersion == 3, "restaged C publishes after canceled B");
        ReadBank(graph, pose, 1, -50, "C", published: true);
        ReadBank(graph, pose, 0, 0, "A-retained-other-bank", published: false);
        CheckEmpty(device);
        Submit(_right);
        device.PrepareResourceUpdates();
        Require(device.LastCompletedFence >= device.LastSignaledFence && device.LastSignaledFence > 3 &&
            device.CompletedFenceValue != ulong.MaxValue && device.Device.DeviceRemovedReason.Success &&
            _graphics.LeaseCount == 2, "healthy sibling submission and real completed fence after all readbacks");
        _trace.Write("suite-passed", State);
    }

    /// <summary>Transfers a real lease before surface creation, then retains the successfully returned surface.</summary>
    /// <param name="panel">Mounted exact native panel.</param>
    /// <param name="host">Stable evidence label.</param>
    /// <returns>The owned production surface, also held by staged cleanup.</returns>
    private Direct3D12Surface CreateSurface(SwapChainPanel panel, string host)
    {
        var lease = _graphics.ForPanel(panel, host).Acquire();
        _cleanup.Add(lease, "native lease " + host, 2);
        var surface = (Direct3D12Surface)lease.CreateSurface(384, 256);
        _cleanup.Add(surface, "native surface " + host, 1);
        return surface;
    }

    /// <summary>Retains a graph before any allocation, map, cancellation or preflight failure.</summary>
    /// <param name="device">Borrowed native device.</param>
    /// <param name="pose">Exact source and placement domain.</param>
    /// <returns>An owned, not-yet-initialized graph.</returns>
    private SceneGeometryBuffers OwnGraph(Direct3D12Device device, ScenePoseWorkspace pose)
    {
        var graph = new SceneGeometryBuffers(device, pose);
        _cleanup.Add(graph, "native scene graph");
        return graph;
    }

    /// <summary>Independently sums actual native allocation descriptions using exact source identities.</summary>
    /// <param name="device">Hardware device supplying alignment requirements.</param>
    /// <param name="pose">Five-placement fixture domain.</param>
    /// <returns>The complete two-bank committed byte budget.</returns>
    private static ulong ExpectedBudget(Direct3D12Device device, ScenePoseWorkspace pose)
    {
        ulong result = 0;
        var unique = new HashSet<(int, int)>();
        foreach (var identity in pose.Instances)
        {
            var primitive = pose.Document.Meshes[identity.MeshIndex].Primitives[identity.PrimitiveIndex];
            result = checked(result + 2 * device.Device.GetResourceAllocationInfo(0,
                Vortice.Direct3D12.ResourceDescription.Buffer(checked((ulong)primitive.Vertices.Count * SceneGpuVertex.Stride))).SizeInBytes);
            if (unique.Add((identity.MeshIndex, identity.PrimitiveIndex)))
                result = checked(result + device.Device.GetResourceAllocationInfo(0,
                    Vortice.Direct3D12.ResourceDescription.Buffer(checked((ulong)primitive.Indices.Count * 4))).SizeInBytes);
        }
        return result;
    }

    /// <summary>Inspects frozen owner fields to corroborate preflight rejection before any native buffer construction.</summary>
    /// <param name="graph">Rejected graph retained for ordinary disposal.</param>
    /// <returns>True only when arrays, index dictionary and resource owner are all empty.</returns>
    private static bool Unallocated(SceneGeometryBuffers graph) =>
        SceneBufferProbeReadback.Field<SceneUploadBuffer[][]>(graph, "_vertices").Length == 0 &&
        SceneBufferProbeReadback.Field<Dictionary<(int, int), SceneUploadBuffer>>(graph, "_indices").Count == 0 &&
        !SceneBufferProbeReadback.Field<RetiredResourceDisposal>(graph, "_resources").HasPending;

    /// <summary>Stages one complete explicit fixture input without using native buffer memory as an oracle.</summary>
    /// <param name="graph">Active transaction owner.</param>
    /// <param name="pose">Exact original source domain.</param>
    /// <param name="instance">Next placement in order.</param>
    /// <param name="delta">Transaction-specific supplied position displacement.</param>
    private static void Stage(SceneGeometryBuffers graph, ScenePoseWorkspace pose, int instance, float delta)
    {
        var positions = SceneBufferProbeFixtures.Positions(pose, instance, delta);
        graph.StageInstance(instance, positions, SceneBufferProbeFixtures.Normals(positions.Length));
    }

    /// <summary>Requires a real fresh submitted fence and no trace callback during native update admission.</summary>
    /// <param name="attempt">Reentrant operation the armed sink would attempt, rejected before touching ownership.</param>
    /// <param name="target">First three actual fence targets, avoiding the trace throttling blind spot.</param>
    /// <param name="update">Real production allocation or staging operation.</param>
    private void GuardUpdate(string attempt, ulong target, Action update)
    {
        var device = _graphics.Device!;
        if (device.LastSignaledFence != target - 1) throw new InvalidOperationException("Expected early unthrottled fence target.");
        _armedOperation = attempt;
        try { update(); }
        finally { _armedOperation = null; }
        Require(_sinkAttempts == 0 && device.LastSignaledFence == target &&
            device.LastCompletedFence >= target && device.LastCompletedFence != ulong.MaxValue,
            "callback-free update fence " + target);
    }

    /// <summary>Counts and rejects an unexpected reentry request before any graph disposal, initialization or sibling recording.</summary>
    /// <param name="name">Actual production diagnostic event.</param>
    /// <param name="details">Borrowed diagnostic fields.</param>
    private void OnNativeTrace(string name, JsonObject? details)
    {
        if (_armedOperation is { } attempted)
        {
            _sinkAttempts++;
            _trace.Write("forbidden-reentry-attempt", new JsonObject { ["operation"] = attempted, ["nativeEvent"] = name });
            throw new InvalidOperationException("Forbidden update callback attempted " + attempted);
        }
        _trace.Write(name, details);
    }

    /// <summary>Proves all ten vertex allocations are distinct while only repeated exact primitive indices share indices.</summary>
    /// <param name="graph">Published A graph.</param>
    /// <param name="pose">Exact five-instance source domain.</param>
    private void VerifyIdentity(SceneGeometryBuffers graph, ScenePoseWorkspace pose)
    {
        var banks = SceneBufferProbeReadback.Field<SceneUploadBuffer[][]>(graph, "_vertices");
        Require(banks.Length == 2 && banks.All(bank => bank.Length == pose.Instances.Count) &&
            banks.SelectMany(static bank => bank).Select(static buffer => buffer.GpuAddress).Distinct().Count() == 10,
            "two distinct vertex banks for every repeated placement");
        var indexViews = Enumerable.Range(0, pose.Instances.Count).Select(graph.GetIndexView).ToArray();
        Require(indexViews[0].BufferLocation == indexViews[2].BufferLocation &&
            indexViews[1].BufferLocation == indexViews[3].BufferLocation &&
            indexViews.Select(static view => view.BufferLocation).Distinct().Count() == 3 &&
            indexViews.All(static view => view.Format == Format.R32_UInt),
            "only exact mesh primitive indices share immutable index resources");
        _trace.Write("resource-identities", new JsonObject
        {
            ["vertexAddresses"] = new JsonArray(banks.SelectMany(static bank => bank)
                .Select(static buffer => (JsonNode?)JsonValue.Create(buffer.GpuAddress)).ToArray()),
            ["indexAddresses"] = new JsonArray(indexViews.Select(static view => (JsonNode?)JsonValue.Create(view.BufferLocation)).ToArray()),
            ["allocationBytes"] = graph.AllocationBytes
        });
    }

    /// <summary>Copies and compares every vertex byte in the chosen private or published bank.</summary>
    /// <param name="graph">Retained graph.</param>
    /// <param name="pose">Exact fixture source.</param>
    /// <param name="bank">Documented frozen private bank index.</param>
    /// <param name="delta">Independent expected fixture displacement.</param>
    /// <param name="label">Unique evidence label.</param>
    /// <param name="published">Whether the production view must point to this exact resource.</param>
    private void ReadBank(SceneGeometryBuffers graph, ScenePoseWorkspace pose, int bank, float delta, string label, bool published)
    {
        var buffers = SceneBufferProbeReadback.Field<SceneUploadBuffer[][]>(graph, "_vertices")[bank];
        for (var instance = 0; instance < buffers.Length; instance++)
        {
            if (published)
            {
                var view = graph.GetVertexView(instance);
                if (view.BufferLocation != buffers[instance].GpuAddress || view.StrideInBytes != SceneGpuVertex.Stride || view.SizeInBytes != buffers[instance].ByteLength)
                    throw new InvalidOperationException("Published view does not name the expected complete bank.");
            }
            Compare(buffers[instance], SceneBufferProbeFixtures.ExpectedVertices(pose, instance, delta), label + "-" + instance);
        }
        Require(true, "actual GPU bytes " + label + " all five placements");
    }

    /// <summary>Reads every unique source index resource, including a 258-index chunk boundary and uint32 index 65536.</summary>
    /// <param name="graph">Initialized graph with immutable indices.</param>
    /// <param name="pose">Exact indexed source document.</param>
    private void ReadIndices(SceneGeometryBuffers graph, ScenePoseWorkspace pose)
    {
        var indices = SceneBufferProbeReadback.Field<Dictionary<(int Mesh, int Primitive), SceneUploadBuffer>>(graph, "_indices");
        foreach (var entry in indices)
            Compare(entry.Value, SceneBufferProbeFixtures.ExpectedIndices(pose.Document.Meshes[entry.Key.Mesh].Primitives[entry.Key.Primitive]),
                "indices-" + entry.Key.Mesh + "-" + entry.Key.Primitive);
        Require(true, "actual GPU uint32 bytes preserve full original triangle order");
    }

    /// <summary>Owns a readback before allocation, submits an actual native copy and preserves exact compared byte artifacts.</summary>
    /// <param name="source">Borrowed scene upload owner.</param>
    /// <param name="expected">Independent CPU byte oracle.</param>
    /// <param name="label">Unique file-safe evidence label.</param>
    private void Compare(SceneUploadBuffer source, byte[] expected, string label)
    {
        var device = _graphics.Device!;
        var readback = new SceneBufferProbeReadback(device, expected.Length);
        _cleanup.Add(readback, "GPU readback " + label);
        readback.Initialize();
        var commands = device.BeginFrame(_left!);
        readback.Record(commands, SceneBufferProbeReadback.Resource(source));
        var (_, target) = _left!.CurrentTarget();
        commands.ClearRenderTargetView(target, new Color4(0.08f, 0.2f, 0.55f, 1));
        device.Present(_left);
        _frames++;
        var before = device.LastSignaledFence;
        var actual = readback.Read();
        if (device.LastSignaledFence <= before || device.LastCompletedFence < device.LastSignaledFence ||
            device.LastCompletedFence == ulong.MaxValue) throw new InvalidOperationException("No actual GPU copy fence was proved.");
        WriteNew(label + ".actual.bin", actual);
        WriteNew(label + ".expected.bin", expected);
        _trace.Write("gpu-readback", new JsonObject
        {
            ["label"] = label, ["bytes"] = actual.Length, ["sourceAddress"] = source.GpuAddress,
            ["actualSha256"] = Convert.ToHexStringLower(SHA256.HashData(actual)),
            ["expectedSha256"] = Convert.ToHexStringLower(SHA256.HashData(expected)),
            ["target"] = device.LastSignaledFence, ["completed"] = device.LastCompletedFence,
            ["equal"] = actual.AsSpan().SequenceEqual(expected)
        });
        if (!actual.AsSpan().SequenceEqual(expected)) throw new InvalidOperationException("Native GPU bytes differ: " + label);
    }

    /// <summary>Writes an immutable evidence file without replacing prior output.</summary>
    /// <param name="name">Unique name under the fresh explicit probe directory.</param>
    /// <param name="bytes">Owned byte evidence.</param>
    private void WriteNew(string name, byte[] bytes)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        stream.Write(bytes);
    }

    /// <summary>Checks final cancellation even with no instances, then publishes a later complete empty transaction.</summary>
    /// <param name="device">Borrowed initialized hardware device.</param>
    private void CheckEmpty(Direct3D12Device device)
    {
        var evaluator = new ScenePoseEvaluator(SceneBufferProbeFixtures.Empty());
        var pose = evaluator.CreateWorkspace(0);
        evaluator.EvaluateRest(pose);
        var graph = OwnGraph(device, pose);
        var canceled = OwnGraph(device, pose);
        Expect<OperationCanceledException>(() => canceled.Initialize(0, new CancellationToken(true)));
        Require(Unallocated(canceled), "pre-canceled empty initialization remains unallocated");
        graph.Initialize(0, default);
        graph.BeginPose(1, default); graph.CommitPose();
        using var cancellation = new CancellationTokenSource();
        graph.BeginPose(2, cancellation.Token);
        cancellation.Cancel();
        Expect<OperationCanceledException>(graph.CommitPose);
        Require(graph.PoseVersion == 1 && graph.HasPose && graph.AllocationBytes == 0,
            "empty canceled publication preserves previous version with zero native allocations");
        graph.BeginPose(3, default); graph.CommitPose();
        Expect<ArgumentOutOfRangeException>(() => graph.GetVertexView(0));
        Require(graph.PoseVersion == 3, "empty scene restages without inventing geometry");
    }

    /// <summary>Submits one real clear and Present, leaving actual queue work for the next update admission.</summary>
    /// <param name="surface">Exact owned panel surface.</param>
    private void Submit(Direct3D12Surface surface)
    {
        var commands = _graphics.Device!.BeginFrame(surface);
        var (_, target) = surface.CurrentTarget();
        commands.ClearRenderTargetView(target, ReferenceEquals(surface, _left)
            ? new Color4(0.08f, 0.2f, 0.55f, 1) : new Color4(0.5f, 0.12f, 0.08f, 1));
        _graphics.Device.Present(surface);
        _frames++;
    }

    /// <summary>Requires the exact expected exception type without treating successful execution as rejection.</summary>
    /// <typeparam name="T">Expected bounded validation or cancellation exception.</typeparam>
    /// <param name="operation">Operation whose failure is the explicit test input.</param>
    private static void Expect<T>(Action operation) where T : Exception
    {
        try { operation(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name + " was not observed.");
    }

    /// <summary>Records one meaningful completed assertion or stops at its first failure.</summary>
    /// <param name="condition">Actual measured condition.</param>
    /// <param name="description">Stable human-readable gate label.</param>
    private void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
        _checks.Add(JsonValue.Create(description));
        _trace.Write("check", new JsonObject { ["name"] = description });
    }

    /// <summary>Proves retirement before staged buffers, surfaces, leases and device cleanup; uncertainty retains all owners.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_graphics.Device is { } device && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
            throw new InvalidOperationException("Scene probe GPU retirement remains uncertain.", failure);
        _cleanup.Dispose();
        _disposed = true;
        _trace.Write("scene-buffer-resources-released", State);
    }
}
