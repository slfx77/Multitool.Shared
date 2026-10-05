using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Tests actual public preparation failures independently of the three previously accepted process modes.</summary>
internal sealed class SceneViewProbePreparation
{
    private readonly SceneViewProbe _probe;
    private readonly List<SceneViewProbePreparationSource> _sources = [];
    private readonly HashSet<Exception> _expectedTyped = new(ReferenceEqualityComparer.Instance);
    private NativeSceneView? _retainedView;
    private NativeSceneRequest? _retainedRequest;
    private NativeSceneCleanupException? _retainedFailure;

    /// <summary>Borrows the registered window context without acquiring a second graphics owner.</summary>
    /// <param name="probe">Actual shared probe owner.</param>
    internal SceneViewProbePreparation(SceneViewProbe probe) => _probe = probe;

    /// <summary>Gets source callback observations; controller-retention proof is separately asserted and traced.</summary>
    internal JsonArray Sources => new(_sources.Select(source => (JsonNode)source.State).ToArray());

    /// <summary>Matches only typed exception objects already inspected through the actual public failure graph.</summary>
    /// <param name="failure">Observed complete typed failure, before aggregate traversal by the containing owner.</param>
    /// <returns>Whether this is an exact validated preparation/cleanup failure object.</returns>
    internal bool IsExpected(Exception failure) => _expectedTyped.Contains(failure);

    /// <summary>Unblocks all real cleanup callbacks when the enclosing mounted shutdown begins.</summary>
    internal void ReleaseAll() { foreach (var source in _sources) source.ReleaseDisposal(); }

    /// <summary>Checks every registered source callback and the controller's retained graph after public view shutdown.</summary>
    internal void VerifyShutdown()
    {
        _probe.Require(_sources.All(source => source.Acquisitions == 0 || source.Releases == 1 &&
            (source.CleanupFailure is null ? source.Released : !source.Released)),
            "preparation sources released exactly once or explicitly retained after actual failure");
        if (_retainedFailure is not null)
        {
            RequireRetained(_retainedView!, _retainedRequest!, _retainedFailure, "after mounted shutdown");
            _probe.Require(_retainedView!.Snapshot.State == NativeSceneViewState.Disposed &&
                _retainedView.Snapshot.RetainedCleanupFailures > 0,
                "disposed public view still reports exact retained preparation cleanup failure");
        }
    }

    /// <summary>Runs pre-transfer factory failure, transferred PNG failure and held dual failure on one real view.</summary>
    /// <param name="holder">Mounted secondary slot; the main source remains untouched throughout.</param>
    internal async Task RunAsync(Border holder)
    {
        await new SceneViewProbeStagedPreparation(_probe).RunAsync(holder);
        var view = _probe.NewView(holder);
        var factoryMarker = new InvalidOperationException("Expected public factory failure after local input release.");
        var factory = NewSource("factory-local", malformed: false, factoryFailure: factoryMarker);
        var baseline = NativeCounts();
        var factoryOperation = Open(view, factory);
        var factoryRequest = Current(view);
        var factoryFailure = await FailureAsync(factoryOperation);
        _probe.Require(ReferenceEquals(factoryFailure, factoryMarker) && !factory.Returned && factory.Input is not null &&
            factory.Acquisitions == 1 && factory.Releases == 1 && factory.Released,
            "actual factory propagates its exact error only after releasing its untransferred local input");
        _probe.Expect(factoryMarker);
        await _probe.ExpectFailureAsync(factoryOperation, "public Replace reports exact pre-transfer factory exception");
        RequireNoAdoption(view, factoryRequest, baseline, "factory failure");
        _probe.Require(ReferenceEquals(view.Snapshot.Failure, factoryMarker), "factory exception remains the current public failure");
        await RecoverAsync(view, factoryRequest.Identity, "factory");

        // Clear the healthy recovery before observing allocation invariance of another failed request.
        await ClearHealthyAsync(view);
        var malformed = NewSource("png-released", malformed: true);
        baseline = NativeCounts();
        var malformedOperation = Open(view, malformed);
        var malformedRequest = Current(view);
        var pngFailure = await FailureAsync(malformedOperation);
        _probe.Require(IsPngFailure(pngFailure) && malformed.Returned && malformed.Releases == 1 && malformed.Released,
            "actual transferred referenced PNG fails CRC admission and releases its source before Replace faults");
        _probe.Expect(pngFailure);
        await _probe.ExpectFailureAsync(malformedOperation, "public Replace propagates actual PNG admission exception");
        RequireNoAdoption(view, malformedRequest, baseline, "PNG admission failure");
        _probe.Require(ReferenceEquals(view.Snapshot.Failure, pngFailure), "actual PNG cause remains current in the public snapshot");
        await RecoverAsync(view, malformedRequest.Identity, "png");

        await ClearHealthyAsync(view);
        await HeldFailureAsync(view);
        _probe.Capture(_probe.Main, "healthy-after-preparation", "small-a");
    }

    /// <summary>Holds actual post-admission source cleanup, then proves both causes remain request-owned through recovery.</summary>
    /// <param name="view">The same public view used for ordinary preparation recovery.</param>
    private async Task HeldFailureAsync(NativeSceneView view)
    {
        var marker = new InvalidOperationException("Expected held source cleanup failure after actual PNG admission failure.");
        var source = NewSource("png-retained", malformed: true, holdRelease: true, cleanupFailure: marker);
        var baseline = NativeCounts();
        var operation = Open(view, source);
        var request = Current(view);
        try
        {
            await _probe.WaitAsync(() => source.ReleaseEntered.IsCompleted, "actual malformed-input source cleanup entered");
            _probe.Require(!operation.IsCompleted && source.Returned && source.Releases == 1 && !source.Released &&
                view.Snapshot.State == NativeSceneViewState.Preparing && view.Snapshot.Failure is null,
                "public preparation stays pending while its transferred input awaits real source cleanup");
            RequireNoAdoption(view, request, baseline, "held PNG cleanup");
            var originalHandleRelease = source.Input!.DisposeAsync();
            _probe.Require(originalHandleRelease.IsCompletedSuccessfully && !operation.IsCompleted && source.Releases == 1,
                "disposing the transferred public input handle cannot bypass its held internal cleanup");
            await originalHandleRelease;
            source.ReleaseDisposal();
            var observed = await FailureAsync(operation);
            var leaves = FailureLeaves(observed);
            _probe.Require(leaves.Count > 0 && leaves.All(failure => failure is NativeSceneCleanupException cleanup &&
                ReferenceEquals(cleanup.FailedInput, source.Input) && ReferenceEquals(cleanup.SourceOwner, source) &&
                ReferenceEquals(cleanup.CleanupFailure, marker) && IsPngFailure(cleanup.PreparationFailure)),
                "public failure graph contains only exact retained input/source and actual PNG plus cleanup causes");
            foreach (var leaf in leaves) _expectedTyped.Add(leaf);
            var typed = (NativeSceneCleanupException)leaves[0];
            _probe.Require(leaves.Cast<NativeSceneCleanupException>().All(failure =>
                ReferenceEquals(failure.PreparationFailure, typed.PreparationFailure)),
                "every retained wrapper preserves the same original PNG preparation cause identity");
            _retainedView = view; _retainedRequest = request; _retainedFailure = typed;
            RequireRetained(view, request, typed, "after public Replace fault");
            RequireNoAdoption(view, request, baseline, "dual preparation cleanup failure");
            _probe.Require(ReferenceEquals(view.Snapshot.Failure, typed) && !request.IsRetired && request.IsRetiring &&
                source.Releases == 1 && !source.Released,
                "failed preparation stays faulted and retains incomplete cleanup without false retirement");
            await _probe.ExpectFailureAsync(operation, "public Replace preserves preparation and source cleanup failures");

            // Failed retirement is cached. Clear first nulls selection while propagating that same retained failure.
            var clear = view.ClearAsync(); _probe.Track(clear);
            await _probe.ExpectFailureAsync(clear, "explicit Clear reports retained preparation cleanup failure");
            _probe.Require(view.Snapshot.State == NativeSceneViewState.Empty && view.Snapshot.Failure is null &&
                view.Snapshot.RetainedCleanupFailures > 0 && source.Releases == 1,
                "failed Clear clears selection without discarding or retrying its failed source owner");
            RequireRetained(view, request, typed, "after expected failing Clear");
            await RecoverAsync(view, request.Identity, "cleanup");
            RequireRetained(view, request, typed, "after healthy later source Present");
        }
        finally { source.ReleaseDisposal(); }
    }

    /// <summary>Publishes a fixture source description before invoking any source factory.</summary>
    /// <param name="name">Unique fixture identity.</param>
    /// <param name="malformed">Whether referenced encoded image admission must fail.</param>
    /// <param name="factoryFailure">Optional exact pre-transfer error.</param>
    /// <param name="holdRelease">Whether to await the explicit cleanup latch.</param>
    /// <param name="cleanupFailure">Optional exact source cleanup error.</param>
    /// <returns>The registered source retained through the whole probe shutdown.</returns>
    private SceneViewProbePreparationSource NewSource(string name, bool malformed, Exception? factoryFailure = null,
        bool holdRelease = false, Exception? cleanupFailure = null)
    {
        var source = new SceneViewProbePreparationSource(name, malformed, factoryFailure, holdRelease, cleanupFailure);
        _sources.Add(source);
        return source;
    }

    /// <summary>Invokes actual public preparation with positive sample, encoded-image and pixel budgets.</summary>
    /// <param name="view">The actual public target control.</param>
    /// <param name="source">Registered factory-owned source.</param>
    /// <returns>The production task already retained for final shutdown.</returns>
    private Task<bool> Open(NativeSceneView view, SceneViewProbePreparationSource source)
    {
        var operation = view.ReplaceAsync(source.AcquireAsync, new NativeScenePreparationOptions(64 * 1024 * 1024, 1024 * 1024, 4),
            SceneViewProbe.Appearance(), new NativeSceneLimits(64 * 1024 * 1024, 1024 * 1024, 16 * 1024 * 1024));
        _probe.Track(operation);
        return operation;
    }

    /// <summary>Requires the actual public operation to fault, without turning success or false into an expected error.</summary>
    /// <param name="operation">Already tracked production task.</param>
    /// <returns>The actual error graph for exact identity/cause inspection.</returns>
    private static async Task<Exception> FailureAsync(Task operation)
    {
        try { await operation; }
        catch (Exception failure) { return failure; }
        throw new InvalidOperationException("The public preparation unexpectedly completed without its required failure.");
    }

    /// <summary>Recognizes the frozen malformed fixture's actual admission failure, excluding budgets and WIC failures.</summary>
    /// <param name="failure">Actual preparation exception.</param>
    /// <returns>Whether the error originated in the checked PNG chunk admission path.</returns>
    private static bool IsPngFailure(Exception? failure) => failure is InvalidDataException &&
        failure.Message == "The PNG chunk CRC does not match its type and contents." &&
        failure.StackTrace?.Contains("ScenePngAdmission.CheckChunks", StringComparison.Ordinal) == true &&
        failure.StackTrace.Contains("SceneTexturePixels.PrepareAsync", StringComparison.Ordinal);

    /// <summary>Returns distinct actual exception leaves, keeping typed preparation/cleanup objects intact.</summary>
    /// <param name="failure">Actual public operation failure graph.</param>
    /// <returns>Reference-distinct leaves; empty aggregates remain unexpected leaves.</returns>
    private static List<Exception> FailureLeaves(Exception failure)
    {
        var result = new List<Exception>();
        var seen = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<Exception>(); pending.Push(failure);
        while (pending.TryPop(out var current))
        {
            if (!seen.Add(current)) continue;
            if (current is AggregateException { InnerExceptions.Count: > 0 } aggregate)
                foreach (var child in aggregate.InnerExceptions) pending.Push(child);
            else result.Add(current);
        }
        return result;
    }

    /// <summary>Reads the current exact production request without mutating lifecycle state.</summary>
    /// <param name="view">Actual control containing the private controller.</param>
    /// <returns>The currently registered request, or an explicit missing-owner failure.</returns>
    private static NativeSceneRequest Current(NativeSceneView view) =>
        SceneBufferProbeReadback.Field<NativeSceneRequest>(Controller(view), "_current");

    /// <summary>Reads the actual control's controller reference, never creating or replacing one.</summary>
    /// <param name="view">Actual public control.</param>
    /// <returns>The production ownership coordinator.</returns>
    private static NativeSceneController Controller(NativeSceneView view) =>
        view.CameraController;

    /// <summary>Snapshots native registration counts around preparation that must never reach native adoption.</summary>
    /// <returns>Device identity, active leases and all historically registered actual scene sessions.</returns>
    private (long Device, int Leases, int Sessions) NativeCounts() =>
        (_probe.NativeDeviceIdentity, _probe.NativeLeaseCount, _probe.NativeSessionCount);

    /// <summary>Rejects accidental native attachment, prepared publication or allocation during a failed input request.</summary>
    /// <param name="view">Exact source view.</param>
    /// <param name="request">Captured production request identity.</param>
    /// <param name="before">Native owner observations before source acquisition.</param>
    /// <param name="phase">Actual failure/wait phase.</param>
    private void RequireNoAdoption(NativeSceneView view, NativeSceneRequest request,
        (long Device, int Leases, int Sessions) before, string phase)
    {
        var snapshot = view.Snapshot;
        _probe.Require(ReferenceEquals(Current(view), request) && snapshot.RequestIdentity == request.Identity &&
            request.Prepared is null && request.Playback is null && request.Viewport is null && view.Content is null &&
            snapshot.Document is null && snapshot.SampleRevision == 0 && snapshot.PresentedRevision == 0 &&
            snapshot.PresentedCamera is null && NativeCounts() == before,
            phase + " has no prepared source, viewport, native session or Present");
    }

    /// <summary>Checks real controller/request roots rather than inferring retention from the fixture's own references.</summary>
    /// <param name="view">Actual public view, including after its disposal.</param>
    /// <param name="request">Exact failed production request.</param>
    /// <param name="failure">Previously verified typed owner and dual cause object.</param>
    /// <param name="phase">Publication, clearing, recovery or shutdown boundary.</param>
    private void RequireRetained(NativeSceneView view, NativeSceneRequest request,
        NativeSceneCleanupException failure, string phase)
    {
        var requests = SceneBufferProbeReadback.Field<HashSet<NativeSceneRequest>>(Controller(view), "_requests");
        var gate = SceneBufferProbeReadback.Field<object>(request, "_failureGate");
        bool retained;
        lock (gate)
            retained = SceneBufferProbeReadback.Field<HashSet<Exception>>(request, "_cleanupFailures").Contains(failure);
        _probe.Require(requests.Contains(request) && retained && !request.IsRetired &&
            ReferenceEquals(failure.FailedInput.RetainedSourceOwner, failure.SourceOwner),
            "controller request retains exact failed input, source and both causes " + phase);
        _probe.Trace.Write("preparation-retained", new JsonObject { ["phase"] = phase, ["request"] = request.Identity,
            ["controllerOwnsRequest"] = requests.Contains(request), ["requestOwnsFailure"] = retained,
            ["inputOwnsSource"] = ReferenceEquals(failure.FailedInput.RetainedSourceOwner, failure.SourceOwner),
            ["preparationError"] = failure.PreparationFailure!.ToString(), ["cleanupError"] = failure.CleanupFailure.ToString() });
    }

    /// <summary>Reopens and actually presents a later healthy source on the same control after an observed failure.</summary>
    /// <param name="view">The unchanged public control instance.</param>
    /// <param name="failedIdentity">Earlier controller-local request identity.</param>
    /// <param name="suffix">Unique recovery source/capture label.</param>
    private async Task RecoverAsync(NativeSceneView view, long failedIdentity, string suffix)
    {
        var healthy = _probe.NewSource("recovered-" + suffix);
        _probe.Require(await _probe.OpenAsync(view, healthy), "same public view accepts healthy source after " + suffix);
        await _probe.SizeAsync(view, 256); await _probe.PresentedAsync(view, healthy);
        var snapshot = view.Snapshot;
        _probe.Require(snapshot.RequestIdentity > failedIdentity && snapshot.Failure is null && !snapshot.IsPlaying,
            "healthy later request clears current preparation failure after " + suffix);
        _probe.Capture(view, "recovered-" + suffix, "small-a");
    }

    /// <summary>Drains successful recovery before the next failed-input allocation comparison.</summary>
    /// <param name="view">Actual healthy recovery control.</param>
    private async Task ClearHealthyAsync(NativeSceneView view)
    {
        var clear = view.ClearAsync(); _probe.Track(clear); await clear;
        _probe.Require(view.Snapshot.State == NativeSceneViewState.Empty && view.Content is null,
            "healthy recovery fully clears before next independent preparation failure");
    }
}
