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
    private readonly Direct3D12Trace _nativeTrace;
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
        _nativeTrace = new Direct3D12Trace(OnNativeTrace);
        _graphics = new Direct3D12Graphics(_nativeTrace);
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

        GuardUpdate("dispose graph", Submit(_left), () => graph.Initialize(budget, default),
            requiresFullRetirement: true);
        Require(graph.AllocationBytes == budget, "adapter-aligned exact budget accepted");
        GuardUpdate("initialize graph", Submit(_left), () => graph.BeginPose(1, default),
            requiresFullRetirement: false);
        Expect<InvalidOperationException>(() => Stage(graph, pose, 1, 0));
        Expect<ArgumentException>(() => graph.StageInstance(0, [], []));
        Expect<InvalidOperationException>(graph.CommitPose);
        Require(!graph.HasPose, "wrong order length and incomplete commit cannot publish A");
        GuardUpdate("begin sibling frame", Submit(_left), () => Stage(graph, pose, 0, 0),
            requiresFullRetirement: false);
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

    /// <summary>
    ///     Independently packs the fixture as the graph documents its packing (each bank's placements in instance order, the
    ///     distinct index ranges in first-use order, every range on a 256-byte boundary, the fixture fitting one page of
    ///     each) and sums the actual native allocation descriptions of its three pages: two vertex banks and one index page.
    /// </summary>
    /// <param name="device">Hardware device supplying alignment requirements.</param>
    /// <param name="pose">Five-placement fixture domain.</param>
    /// <returns>The complete two-bank committed byte budget.</returns>
    private static ulong ExpectedBudget(Direct3D12Device device, ScenePoseWorkspace pose)
    {
        long vertexEnd = 0;
        long indexEnd = 0;
        var unique = new HashSet<(int, int)>();
        foreach (var identity in pose.Instances)
        {
            var primitive = pose.Document.Meshes[identity.MeshIndex].Primitives[identity.PrimitiveIndex];
            vertexEnd = AlignRange(vertexEnd) + (long)primitive.Vertices.Count * SceneGpuVertex.Stride;
            if (unique.Add((identity.MeshIndex, identity.PrimitiveIndex)))
                indexEnd = AlignRange(indexEnd) + primitive.Indices.Count * 4L;
        }

        if (vertexEnd > SceneUploadPacking.PageBytes || indexEnd > SceneUploadPacking.PageBytes)
            throw new InvalidOperationException("The buffer fixture no longer fits one packed page.");
        return checked(2 * PageAllocation(device, vertexEnd) + PageAllocation(device, indexEnd));
    }

    /// <summary>The next 256-byte boundary at or after an offset, where a packed range starts.</summary>
    /// <param name="offset">The end of the previous range, or zero.</param>
    /// <returns>The aligned offset.</returns>
    private static long AlignRange(long offset) => (offset + 255) / 256 * 256;

    /// <summary>The adapter's committed size for one upload page of a length.</summary>
    /// <param name="device">Hardware device supplying alignment requirements.</param>
    /// <param name="length">The page length.</param>
    /// <returns>The allocation bytes.</returns>
    private static ulong PageAllocation(Direct3D12Device device, long length) =>
        device.Device.GetResourceAllocationInfo(0, Vortice.Direct3D12.ResourceDescription.Buffer(checked((ulong)length)))
            .SizeInBytes;

    /// <summary>Inspects frozen owner fields to corroborate preflight rejection before any native buffer construction.</summary>
    /// <param name="graph">Rejected graph retained for ordinary disposal.</param>
    /// <returns>True only when the page arrays, the index dictionary and the resource owner are all empty.</returns>
    private static bool Unallocated(SceneGeometryBuffers graph) =>
        SceneBufferProbeReadback.Field<SceneUploadBuffer[][]>(graph, "_vertexPages").Length == 0 &&
        SceneBufferProbeReadback.Field<SceneUploadBuffer[]>(graph, "_indexPages").Length == 0 &&
        SceneBufferProbeReadback.Field<Dictionary<(int Mesh, int Primitive), SceneUploadPacking.PackedRange>>(graph, "_indices").Count == 0 &&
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

    /// <summary>Checks callback-free admission against the submitted frame and the exact storage's retirement policy.</summary>
    /// <param name="attempt">Reentrant operation the armed sink would attempt, rejected before touching ownership.</param>
    /// <param name="submittedFence">The actual frame fence already signaled by the preceding Submit call.</param>
    /// <param name="update">Real production allocation or staging operation.</param>
    /// <param name="requiresFullRetirement">True for untracked index writes; false for the never-read private vertex bank.</param>
    private void GuardUpdate(string attempt, ulong submittedFence, Action update, bool requiresFullRetirement)
    {
        var device = _graphics.Device!;
        if (submittedFence == 0 || device.LastSubmittedFence != submittedFence ||
            device.LastSignaledFence != submittedFence)
            throw new InvalidOperationException("Expected the preceding frame's already-signaled submission fence.");
        var wasVerbose = _nativeTrace.Verbose;
        // Exercise callback suppression even after retirement-only signals exceed the ordinary trace throttle.
        _nativeTrace.Verbose = true;
        _armedOperation = attempt;
        try { update(); }
        finally
        {
            _armedOperation = null;
            _nativeTrace.Verbose = wasVerbose;
        }
        // Index chunks use the full-drain fallback. The private vertex bank has lastUse=0,
        // so its BeginPose/StageInstance must not add a signal for unrelated clear frames.
        var fenceMatches = requiresFullRetirement
            ? device.LastSignaledFence > submittedFence && device.LastCompletedFence >= device.LastSignaledFence
            : device.LastSignaledFence == submittedFence;
        Require(_sinkAttempts == 0 && device.LastSubmittedFence == submittedFence && fenceMatches &&
            device.LastCompletedFence != ulong.MaxValue && device.CompletedFenceValue != ulong.MaxValue,
            "callback-free update fence " + submittedFence);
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

    /// <summary>
    ///     Proves all ten vertex ranges have distinct addresses, every range in a bank's page starts on a 256-byte boundary,
    ///     overlaps no other and ends inside the page, and only repeated exact primitive indices share index ranges.
    /// </summary>
    /// <param name="graph">Published A graph.</param>
    /// <param name="pose">Exact five-instance source domain.</param>
    private void VerifyIdentity(SceneGeometryBuffers graph, ScenePoseWorkspace pose)
    {
        var storage = Enumerable.Range(0, 2).SelectMany(bank => Enumerable.Range(0, pose.Instances.Count)
            .Select(instance => (Bank: bank, Storage: graph.GetVertexStorage(bank, instance)))).ToArray();
        var addresses = storage.Select(static item => item.Storage.Page.GpuAddress + (ulong)item.Storage.Range.Offset)
            .ToArray();
        Require(addresses.Distinct().Count() == 10, "two distinct vertex banks for every repeated placement");
        Require(storage.GroupBy(static item => (item.Bank, item.Storage.Range.Page)).All(static page =>
                Packed(page.First().Storage.Page, page.Select(static item => item.Storage.Range))),
            "packed vertex ranges are 256-byte aligned, disjoint and inside their page");
        var indexStorage = Enumerable.Range(0, pose.Instances.Count).Select(graph.GetIndexStorage).ToArray();
        Require(indexStorage.GroupBy(static item => item.Range.Page).All(static page =>
                Packed(page.First().Page, page.Select(static item => item.Range).Distinct())),
            "packed index ranges are 256-byte aligned, disjoint and inside their page");
        var indexViews = Enumerable.Range(0, pose.Instances.Count).Select(graph.GetIndexView).ToArray();
        Require(indexViews[0].BufferLocation == indexViews[2].BufferLocation &&
            indexViews[1].BufferLocation == indexViews[3].BufferLocation &&
            indexViews.Select(static view => view.BufferLocation).Distinct().Count() == 3 &&
            indexViews.All(static view => view.Format == Format.R32_UInt),
            "only exact mesh primitive indices share immutable index ranges");
        _trace.Write("resource-identities", new JsonObject
        {
            ["vertexAddresses"] = new JsonArray(addresses.Select(static address => (JsonNode?)JsonValue.Create(address)).ToArray()),
            ["indexAddresses"] = new JsonArray(indexViews.Select(static view => (JsonNode?)JsonValue.Create(view.BufferLocation)).ToArray()),
            ["allocationBytes"] = graph.AllocationBytes
        });
    }

    /// <summary>Whether a page's ranges each start on a 256-byte boundary, overlap no other and end inside the page.</summary>
    /// <param name="page">The page the ranges share.</param>
    /// <param name="ranges">Every distinct range placed in the page.</param>
    /// <returns>True when the ranges are packed as documented.</returns>
    private static bool Packed(SceneUploadBuffer page, IEnumerable<SceneUploadPacking.PackedRange> ranges)
    {
        var end = 0;
        foreach (var range in ranges.OrderBy(static range => range.Offset))
        {
            if (range.Offset % 256 != 0 || range.Offset < end || range.Length > page.ByteLength - range.Offset) return false;
            end = range.Offset + range.Length;
        }

        return true;
    }

    /// <summary>Copies and compares every vertex byte of every placement's range in the chosen private or published bank.</summary>
    /// <param name="graph">Retained graph.</param>
    /// <param name="pose">Exact fixture source.</param>
    /// <param name="bank">Documented frozen private bank index.</param>
    /// <param name="delta">Independent expected fixture displacement.</param>
    /// <param name="label">Unique evidence label.</param>
    /// <param name="published">Whether the production view must point to this exact range.</param>
    private void ReadBank(SceneGeometryBuffers graph, ScenePoseWorkspace pose, int bank, float delta, string label, bool published)
    {
        for (var instance = 0; instance < pose.Instances.Count; instance++)
        {
            var (page, range) = graph.GetVertexStorage(bank, instance);
            if (published)
            {
                var view = graph.GetVertexView(instance);
                if (view.BufferLocation != page.GpuAddress + (ulong)range.Offset || view.StrideInBytes != SceneGpuVertex.Stride ||
                    view.SizeInBytes != range.Length)
                    throw new InvalidOperationException("Published view does not name the expected complete bank range.");
            }
            Compare(page, range.Offset, SceneBufferProbeFixtures.ExpectedVertices(pose, instance, delta), label + "-" + instance);
        }
        Require(true, "actual GPU bytes " + label + " all five placements");
    }

    /// <summary>Reads every unique source index range, including a 258-index chunk boundary and uint32 index 65536.</summary>
    /// <param name="graph">Initialized graph with immutable indices.</param>
    /// <param name="pose">Exact indexed source document.</param>
    private void ReadIndices(SceneGeometryBuffers graph, ScenePoseWorkspace pose)
    {
        var read = new HashSet<(int Mesh, int Primitive)>();
        for (var instance = 0; instance < pose.Instances.Count; instance++)
        {
            var identity = pose.Instances[instance];
            if (!read.Add((identity.MeshIndex, identity.PrimitiveIndex))) continue;
            var (page, range) = graph.GetIndexStorage(instance);
            Compare(page, range.Offset,
                SceneBufferProbeFixtures.ExpectedIndices(pose.Document.Meshes[identity.MeshIndex].Primitives[identity.PrimitiveIndex]),
                "indices-" + identity.MeshIndex + "-" + identity.PrimitiveIndex);
        }
        Require(read.Count == 3, "actual GPU uint32 bytes preserve full original triangle order");
    }

    /// <summary>Owns a readback before allocation, submits an actual native copy of one range and preserves exact compared byte artifacts.</summary>
    /// <param name="source">Borrowed scene upload page.</param>
    /// <param name="offset">The range's byte offset in the page.</param>
    /// <param name="expected">Independent CPU byte oracle; its length is the range's.</param>
    /// <param name="label">Unique file-safe evidence label.</param>
    private void Compare(SceneUploadBuffer source, int offset, byte[] expected, string label)
    {
        var device = _graphics.Device!;
        var readback = new SceneBufferProbeReadback(device, expected.Length);
        _cleanup.Add(readback, "GPU readback " + label);
        readback.Initialize();
        var commands = device.BeginFrame(_left!);
        readback.Record(commands, SceneBufferProbeReadback.Resource(source), offset);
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
            ["label"] = label, ["bytes"] = actual.Length, ["sourceAddress"] = source.GpuAddress + (ulong)offset,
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

    /// <summary>Submits one real clear and Present and captures its immediate frame fence.</summary>
    /// <param name="surface">Exact owned panel surface.</param>
    /// <returns>The successfully signaled command-submission fence, not a retirement-only signal.</returns>
    private ulong Submit(Direct3D12Surface surface)
    {
        var device = _graphics.Device!;
        var before = device.LastSignaledFence;
        var commands = device.BeginFrame(surface);
        var (_, target) = surface.CurrentTarget();
        commands.ClearRenderTargetView(target, ReferenceEquals(surface, _left)
            ? new Color4(0.08f, 0.2f, 0.55f, 1) : new Color4(0.5f, 0.12f, 0.08f, 1));
        device.Present(surface);
        _frames++;
        var submitted = device.LastSubmittedFence;
        if (submitted <= before || submitted != device.LastSignaledFence)
            throw new InvalidOperationException("The clear frame has no fresh immediate submission fence.");
        return submitted;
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
