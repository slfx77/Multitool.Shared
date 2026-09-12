using System.Reflection;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Exercises actual inspection packets while borrowing the existing two-slot source/native lifetime.</summary>
/// <remarks>No packet, provider result, sample or native frame is manufactured. Assertions inside contained
/// production events are also retained by the window's independent failure ledger.</remarks>
internal sealed class SceneInspectionGalleryFixture : IDisposable
{
    private readonly SceneCameraGallerySlot _a;
    private readonly SceneCameraGallerySlot _b;
    private readonly NativeViewportProbeTrace _trace;
    private readonly SceneCameraGalleryObservation _observations;
    private readonly Action<Exception> _report;
    private readonly HashSet<string> _completed = [];
    private NativeSceneCameraInput _attachedA;
    private readonly NativeSceneCameraInput _attachedB;
    private NativeSceneCameraClickEventArgs? _lastA;
    private NativeSceneCameraClickEventArgs? _lastB;
    private NativeSceneCameraClickEventArgs? _commandA;
    private NativeSceneCameraClickEventArgs? _commandB;
    private NativeSceneCameraClickEventArgs? _pendingPacket;
    private NativeSceneInspectionSnapshot? _pendingSelection;
    private NativeSceneViewSnapshot? _pendingFrame;
    private object? _firstPose;
    private object? _firstNormals;
    private string? _pendingRevocation;
    private SceneCameraGallerySource? _heldSource;
    private Task? _sourceOperation;
    private int _packetsA;
    private int _packetsB;
    private int _lateA;
    private int _lateB;
    private int _releasePacketsBefore;
    private int _subscriberLateBefore;
    private bool _releaseArmed;
    private bool _releaseObserved;
    private InvalidOperationException? _releaseFailure;
    private bool _subscriberArmed;
    private bool _subscriberObserved;
    private bool _clearOnState;
    private bool _clearObserved;
    private long _notifications;
    private long _settleNotifications;
    private long _settleFramesA;
    private long _settleFramesB;
    private bool _settleBarrier;
    private int _settlePendingNotifications;
    private bool _disposed;

    /// <summary>Configures the fixed shared-document profile and subscribes to the real existing input owners.</summary>
    /// <param name="a">First existing slot, configured orthographic for this route.</param>
    /// <param name="b">Second existing slot, with independently owned source/native resources.</param>
    /// <param name="trace">Window-owned actual event writer.</param>
    /// <param name="observations">Window-owned reference labels, never identity substitutes.</param>
    /// <param name="report">Independent retained assertion-error ledger.</param>
    internal SceneInspectionGalleryFixture(SceneCameraGallerySlot a, SceneCameraGallerySlot b,
        NativeViewportProbeTrace trace, SceneCameraGalleryObservation observations, Action<Exception> report)
    {
        _a = a; _b = b; _trace = trace; _observations = observations; _report = report;
        var document = SceneInspectionGalleryInputs.CreateDocument();
        var appearance = SceneInspectionGalleryInputs.CreateAppearance();
        a.ConfigureInspectionSource(document, appearance); b.ConfigureInspectionSource(document, appearance);
        a.View.ConfigureInspection(new SceneTriangleInspectionLimits(2, 2, 2, 2), 4);
        b.View.ConfigureInspection(new SceneTriangleInspectionLimits(2, 2, 2, 0), 4);
        _attachedA = a.Input; _attachedB = b.Input;
        AttachA();
        _attachedB.ClickRequested += OnBClick;
        _attachedB.ClickRequested += OnBLateClick;
        a.CaptureLostObserved += OnCaptureLost;
        a.View.StateChanged += OnViewChanged;
        b.View.StateChanged += OnViewChanged;
    }

    /// <summary>Gets explicit scenario commands; physical gestures are supplied independently through real native input.</summary>
    internal IReadOnlyList<KeyValuePair<string, Action>> Commands =>
    [
        new("OwnerConsume", OwnerConsume), new("Cycle", Cycle), new("CancelRetry", CancelRetry),
        new("BackClear", BackClear), new("BudgetRetry", BudgetRetry), new("PairStart", PairStart),
        new("PairPresented", PairPresented), new("PairInspect", PairInspect), new("RestPresented", RestPresented),
        new("RestInspect", RestInspect), new("SampleFailure", SampleFailure), new("AfterFailure", AfterFailure),
        new("RevokeBind", () => Revoke("binding-revoke")), new("RevokeClear", () => Revoke("clear-revoke")),
        new("RevokeInput", () => Revoke("input-replaced-revoke")), new("RevokeAppearance", () => Revoke("appearance-revoke")),
        new("RevokeSize", () => Revoke("size-revoke")), new("RevokeMount", () => Revoke("mount-revoke")),
        new("RevokeVisibility", () => Revoke("visibility-revoke")), new("FinishRevocation", FinishRevocation),
        new("ArmRelease", ArmRelease), new("FinishRelease", FinishRelease),
        new("ArmSubscriber", ArmSubscriber), new("FinishSubscriber", FinishSubscriber),
        new("PublishClear", PublishClear), new("FinishClear", FinishClear),
        new("CancelSource", CancelSource), new("RecoverSource", RecoverSource), new("InspectRecovery", InspectRecovery),
        new("OpenHeld", OpenHeld), new("BeginHeld", BeginHeld), new("ReleaseHeld", ReleaseHeld),
        new("InspectHeldRecovery", InspectHeldRecovery), new("BeginSettled", BeginSettled), new("FinishSettled", FinishSettled)
    ];

    /// <summary>Copies fixture progress without claiming expected numerical values or asynchronous completion.</summary>
    /// <returns>Current owned scalar state for actual helper orchestration.</returns>
    internal JsonObject State() => new()
    {
        ["protocol"] = "native-inspection-gallery-v1", ["completed"] = new JsonArray(_completed.Order(StringComparer.Ordinal).Select(static value => (JsonNode?)JsonValue.Create(value)).ToArray()),
        ["packetsA"] = _packetsA, ["packetsB"] = _packetsB, ["lateA"] = _lateA, ["lateB"] = _lateB,
        ["pendingRevocation"] = _pendingRevocation, ["releaseObserved"] = _releaseObserved,
        ["subscriberObserved"] = _subscriberObserved, ["clearObserved"] = _clearObserved,
        ["sourceOperationCompleted"] = _sourceOperation?.IsCompleted, ["releaseHeld"] = _heldSource?.ReleaseHeld,
        ["releaseEntered"] = _heldSource is not null && _heldSource.ReleaseEntered.IsCompleted,
        ["heldSourceReleased"] = _heldSource?.Released, ["settleBarrier"] = _settleBarrier,
        ["notifications"] = _notifications, ["A"] = Selection(_a.View.Inspection), ["B"] = Selection(_b.View.Inspection)
    };

    /// <summary>Installs early and late observers against the exact current A input, including after replacement.</summary>
    private void AttachA()
    {
        _attachedA.ClickRequested += OnAClick;
        _attachedA.ClickRequested += OnALateClick;
    }

    /// <summary>Removes both exact A delegates before replacing or retiring their source input owner.</summary>
    private void DetachA()
    {
        _attachedA.ClickRequested -= OnAClick;
        _attachedA.ClickRequested -= OnALateClick;
    }

    /// <summary>Records the actual early A packet and runs only an explicitly armed subscriber-reentry case.</summary>
    /// <param name="sender">Actual current input.</param>
    /// <param name="packet">Unmodified controller-minted click.</param>
    private void OnAClick(object? sender, NativeSceneCameraClickEventArgs packet)
    {
        try
        {
            Require(ReferenceEquals(sender, _a.Input), "A packet arrived from a retired input.");
            _lastA = packet; _packetsA++;
            RecordPacket(_a, packet, _packetsA);
            if (!_subscriberArmed) return;
            _subscriberArmed = false;
            var context = packet.InputAuthority;
            var binding = packet.InputBinding;
            var command = packet.CameraCommand;
            var owners = SceneCameraGalleryObservation.Invariants(_a.View, false, true);
            var appearance = SceneViewProbeCapture.Playback(_a.View).Appearance;
            _a.View.SetPresentationActive(false); _a.View.SetPresentationActive(true);
            SceneCameraGalleryObservation.RequireSame(owners, SceneCameraGalleryObservation.Invariants(_a.View, false, true));
            Require(!ReferenceEquals(context, Context(_a)) && binding == Binding(_a) && command == Controller(_a).CameraCommand,
                "Subscriber reentry did not isolate the opaque context change.");
            Require(ReferenceEquals(appearance, SceneViewProbeCapture.Playback(_a.View).Appearance), "Subscriber reentry replaced the actual appearance.");
            Require(!_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection),
                "A revoked subscriber packet remained admissible.");
            _subscriberObserved = true;
            _trace.Write("inspection-subscriber-revoked", new JsonObject { ["packet"] = _observations.Tag(packet), ["contextChanged"] = true });
        }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Records the actual B packet without performing an automatic query.</summary>
    /// <param name="sender">Actual current B input.</param>
    /// <param name="packet">Unmodified actual click.</param>
    private void OnBClick(object? sender, NativeSceneCameraClickEventArgs packet)
    {
        try { Require(ReferenceEquals(sender, _b.Input), "B input identity changed."); _lastB = packet; _packetsB++; RecordPacket(_b, packet, _packetsB); }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Independently records whether production delivers the original packet after A's earlier subscriber.</summary>
    /// <param name="sender">Actual event sender.</param>
    /// <param name="packet">Original unmodified event packet.</param>
    private void OnALateClick(object? sender, NativeSceneCameraClickEventArgs packet)
    {
        try { Require(ReferenceEquals(sender, _a.Input), "Late A input identity changed."); _lateA++; }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Records ordinary late B delivery independently of its saved packet.</summary>
    /// <param name="sender">Actual event sender.</param>
    /// <param name="packet">Original unmodified event packet.</param>
    private void OnBLateClick(object? sender, NativeSceneCameraClickEventArgs packet)
    {
        try { Require(ReferenceEquals(sender, _b.Input), "Late B input identity changed."); _lateB++; }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Observes actual queued selection state and executes the one armed post-publication Clear.</summary>
    /// <param name="sender">Current borrowed view.</param>
    /// <param name="args">Actual queued native view event.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        try
        {
            if (_disposed) return;
            _notifications++;
            _ = _a.View.Inspection; _ = _b.View.Inspection;
            if (!_clearOnState || !ReferenceEquals(sender, _a.View)) return;
            _clearOnState = false;
            _a.View.ClearInspection();
            Require(_a.View.Inspection.SelectedTarget is null && _a.View.Inspection.HistoryCount == 0, "Queued Clear did not publish.");
            _clearObserved = true;
            _trace.Write("inspection-post-publication-cleared", new JsonObject { ["notification"] = _notifications });
        }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Observes one armed actual ReleasePointerCapture callback and revokes only the click context.</summary>
    /// <param name="sender">The existing slot observing its native panel.</param>
    /// <param name="args">Actual capture-loss notification.</param>
    private void OnCaptureLost(object? sender, EventArgs args)
    {
        if (!_releaseArmed) return;
        _releaseArmed = false;
        try
        {
            Require(ReferenceEquals(sender, _a), "Release observer belongs to another slot.");
            var input = _a.Input;
            Require(SceneBufferProbeReadback.Field<bool>(input, "_cleaning") && SceneBufferProbeReadback.Field<bool>(input, "_releasingCapture"),
                "The release callback was not inside the actual input release cleanup.");
            var context = Context(_a); var binding = Binding(_a); var command = Controller(_a).CameraCommand;
            var owners = SceneCameraGalleryObservation.Invariants(_a.View, false, true);
            var appearance = SceneViewProbeCapture.Playback(_a.View).Appearance;
            _trace.Write("inspection-release-callback-entered", new JsonObject { ["context"] = _observations.Tag(context), ["binding"] = binding, ["cameraCommand"] = command });
            _a.View.SetPresentationActive(false); _a.View.SetPresentationActive(true);
            SceneCameraGalleryObservation.RequireSame(owners, SceneCameraGalleryObservation.Invariants(_a.View, false, true));
            Require(!ReferenceEquals(context, Context(_a)) && binding == Binding(_a) && command == Controller(_a).CameraCommand,
                "Release reentry changed a different authority boundary.");
            Require(input.Failure is InvalidOperationException failure && failure.Message == "Camera input cleanup is still executing a native callback.",
                "Release reentry did not report the exact contained in-flight cleanup diagnostic.");
            Require(ReferenceEquals(appearance, SceneViewProbeCapture.Playback(_a.View).Appearance) && input.HasPendingCleanup &&
                SceneBufferProbeReadback.Field<HashSet<NativeSceneCameraInput>>(Controller(_a), "_retiredCameraInputs").Contains(input),
                "Release reentry changed appearance or failed to retain the exact pending input owner.");
            _releaseFailure = (InvalidOperationException)input.Failure!;
            _releaseObserved = true;
            _trace.Write("inspection-release-callback-returned", new JsonObject { ["inputFailure"] = input.Failure!.ToString(),
                ["failureTag"] = _observations.Tag(_releaseFailure), ["cleanupPending"] = true,
                ["controllerRetainsExactInput"] = true, ["contextChanged"] = true });
        }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Appends a fully current packet without deriving expected intersections.</summary>
    /// <param name="slot">Actual originating view.</param>
    /// <param name="packet">Actual retained packet.</param>
    /// <param name="count">Observed packet ordinal in this fixture slot.</param>
    private void RecordPacket(SceneCameraGallerySlot slot, NativeSceneCameraClickEventArgs packet, int count) =>
        _trace.Write("inspection-packet", new JsonObject { ["slot"] = slot.Name, ["count"] = count,
            ["packet"] = _observations.Tag(packet), ["viewAuthority"] = _observations.Tag(packet.ViewAuthority),
            ["inputAuthority"] = _observations.Tag(packet.InputAuthority), ["binding"] = packet.InputBinding,
            ["ordinal"] = packet.Ordinal, ["click"] = Click(slot, packet) });

    /// <summary>Requires a real fresh packet for a new scenario while retaining exact references for intentional retries.</summary>
    /// <param name="slot">Actual addressed slot.</param>
    /// <returns>The newest packet not previously used to start a fixture command.</returns>
    private NativeSceneCameraClickEventArgs Fresh(SceneCameraGallerySlot slot)
    {
        Ready(slot);
        var packet = ReferenceEquals(slot, _a) ? _lastA : _lastB;
        var previous = ReferenceEquals(slot, _a) ? _commandA : _commandB;
        Require(packet is not null && !ReferenceEquals(packet, previous), "A new actual physical click is required.");
        if (ReferenceEquals(slot, _a)) _commandA = packet; else _commandB = packet;
        return packet!;
    }

    /// <summary>Rejects observations before an actual paused complete frame is acknowledged.</summary>
    /// <param name="slot">Actual view to admit.</param>
    private static void Ready(SceneCameraGallerySlot slot)
    {
        var snapshot = slot.View.Snapshot;
        Require(snapshot.State == NativeSceneViewState.Presented && snapshot.IsSourceCurrent && snapshot.CanPlay &&
            !snapshot.IsPlaying && snapshot.SampleRevision > 0 && snapshot.SampleRevision == snapshot.PresentedRevision &&
            snapshot.PresentedCamera is not null && slot.Input.IsBound, "A current paused presented frame is required.");
    }

    /// <summary>Reads only the real private prepared workspace behind the existing frozen development accessor.</summary>
    /// <param name="slot">Already admitted live slot.</param>
    /// <returns>A synchronous borrowed sample reference; no sampling method is invoked.</returns>
    private static SceneSampleWorkspace Samples(SceneCameraGallerySlot slot) =>
        SceneBufferProbeReadback.Field<PreparedScene>(SceneViewProbeCapture.Playback(slot.View), "_prepared").Samples;

    /// <summary>Reads the exact controller owned by one existing view.</summary>
    /// <param name="slot">Actual slot.</param>
    /// <returns>The borrowed development-only controller reference.</returns>
    private static NativeSceneController Controller(SceneCameraGallerySlot slot) => SceneBufferProbeReadback.Field<NativeSceneController>(slot.View, "_controller");
    /// <summary>Reads the opaque current input context without changing it.</summary>
    /// <param name="slot">Actual input owner.</param>
    /// <returns>The observed marker.</returns>
    private static object Context(SceneCameraGallerySlot slot) => SceneBufferProbeReadback.Field<object>(slot.Input, "_clickContextAuthority");
    /// <summary>Reads the current input binding without substituting it for opaque identity.</summary>
    /// <param name="slot">Actual input owner.</param>
    /// <returns>The observed local binding number.</returns>
    private static long Binding(SceneCameraGallerySlot slot) => SceneBufferProbeReadback.Field<long>(slot.Input, "_binding");

    /// <summary>Checks the exact nullable provider field to make accidental foreign-view preparation observable.</summary>
    /// <param name="slot">Configured actual view.</param>
    /// <returns>Whether the real configured state still has no provider.</returns>
    private static bool ProviderAbsent(SceneCameraGallerySlot slot)
    {
        var state = SceneBufferProbeReadback.Field<NativeSceneInspectionState>(Controller(slot), "_inspection");
        var field = typeof(NativeSceneInspectionState).GetField("_provider", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The exact frozen provider field is unavailable.");
        return field.GetValue(state) is null;
    }

    /// <summary>Copies actual normalized release coordinates and acknowledged camera in the independent oracle schema.</summary>
    /// <param name="slot">The current originating native slot.</param>
    /// <param name="packet">Actual packet used by the query.</param>
    /// <returns>Owned numerical and provenance observations.</returns>
    private static JsonObject Click(SceneCameraGallerySlot slot, NativeSceneCameraClickEventArgs packet)
    {
        var surface = SceneViewProbeCapture.Viewport(slot.View).Session!.Surface!;
        return new JsonObject { ["position"] = new JsonArray((double)packet.Position.X, (double)packet.Position.Y),
            ["camera"] = SceneCameraGalleryObservation.Frame(packet.Snapshot.PresentedCamera),
            ["pixelWidth"] = surface.PixelWidth, ["pixelHeight"] = surface.PixelHeight,
            ["request"] = packet.Snapshot.RequestIdentity, ["revision"] = packet.Snapshot.SampleRevision,
            ["presentedRevision"] = packet.Snapshot.PresentedRevision, ["presentationGeneration"] = packet.Snapshot.PresentationGeneration };
    }

    /// <summary>Copies source-bound selection and actual scalar results without predicting geometry.</summary>
    /// <param name="snapshot">Public inspection observation.</param>
    /// <returns>Owned JSON with original indices and exact retained reference labels.</returns>
    private JsonObject Selection(NativeSceneInspectionSnapshot snapshot) => new()
    {
        ["domain"] = _observations.Tag(snapshot.Domain), ["target"] = _observations.Tag(snapshot.SelectedTarget),
        ["node"] = snapshot.SelectedNodeIndex, ["history"] = snapshot.HistoryCount,
        ["result"] = snapshot.CurrentResult is not { } result ? null : new JsonObject
        {
            ["node"] = snapshot.SelectedNodeIndex, ["occurrence"] = result.Target.OccurrenceIndex,
            ["kind"] = result.Kind.ToString(), ["distance"] = result.Distance,
            ["position"] = result.Position is { } position ? SceneCameraGalleryObservation.Vector(position) : null,
            ["primitiveIndex"] = result.PrimitiveIndex, ["triangleIndex"] = result.TriangleIndex
        }
    };

    /// <summary>Requires exact target/history/evidence identities, not merely equal labels or node numbers.</summary>
    /// <param name="before">Retained prior observation.</param>
    /// <param name="after">Current public observation.</param>
    private static void SameSelection(NativeSceneInspectionSnapshot before, NativeSceneInspectionSnapshot after) =>
        Require(ReferenceEquals(before.Domain, after.Domain) && ReferenceEquals(before.SelectedTarget, after.SelectedTarget) &&
            ReferenceEquals(before.CurrentResult, after.CurrentResult) && before.HistoryCount == after.HistoryCount, "Inspection state changed unexpectedly.");

    /// <summary>Records one named required outcome once; repeated commands cannot substitute for missing cases.</summary>
    /// <param name="name">Exact frozen outcome identifier.</param>
    private void Complete(string name)
    {
        Require(_completed.Add(name), "A required inspection outcome was repeated: " + name);
        _trace.Write("inspection-outcome", new JsonObject { ["name"] = name, ["A"] = Selection(_a.View.Inspection),
            ["B"] = Selection(_b.View.Inspection), ["packetsA"] = _packetsA, ["packetsB"] = _packetsB });
    }

    /// <summary>Records an actual geometric hit for the independently frozen scalar checker.</summary>
    /// <param name="name">Frozen geometric phase.</param>
    /// <param name="slot">Actual querying slot.</param>
    /// <param name="packet">Exact original click used by this query.</param>
    /// <param name="node">Predeclared expected original selected node, or null for an accepted miss.</param>
    /// <param name="poseProfile">Predeclared rest or translated source state.</param>
    /// <param name="faces">The explicit policy used by the actual successful query.</param>
    private void Hit(string name, SceneCameraGallerySlot slot, NativeSceneCameraClickEventArgs packet, int? node,
        string poseProfile = "rest", InspectionTriangleFaces faces = InspectionTriangleFaces.Both)
    {
        var observed = slot.View.Inspection;
        Require(observed.SelectedNodeIndex == node && (node.HasValue ? observed.CurrentResult is not null : observed.CurrentResult is null), "Original selected-node/result evidence differs.");
        var state = Selection(observed);
        _trace.Write("inspection-hit", new JsonObject { ["phase"] = name, ["slot"] = slot.Name,
            ["poseProfile"] = poseProfile, ["faces"] = faces.ToString(), ["click"] = Click(slot, packet), ["result"] = state["result"]?.DeepClone() });
    }

    /// <summary>Proves initial exact shared values, foreign authority rejection and one successful consumption.</summary>
    private void OwnerConsume()
    {
        var packet = Fresh(_a); Ready(_b);
        var first = _a.View.Snapshot; var second = _b.View.Snapshot;
        Require(ReferenceEquals(first.Document, second.Document) && first.RequestIdentity == 1 && second.RequestIdentity == 1 &&
            first.SampleRevision == 1 && second.SampleRevision == 1 && first.SceneIndex == second.SceneIndex &&
            ReferenceEquals(SceneViewProbeCapture.Playback(_a.View).Appearance, SceneViewProbeCapture.Playback(_b.View).Appearance) &&
            !ReferenceEquals(_a.CurrentSource, _b.CurrentSource), "The actual first requests do not isolate shared values and independent source owners.");
        var ownAuthority = SceneBufferProbeReadback.Field<object>(Controller(_a), "_clickAuthority");
        var siblingAuthority = SceneBufferProbeReadback.Field<object>(Controller(_b), "_clickAuthority");
        Require(ReferenceEquals(packet.ViewAuthority, ownAuthority) && !ReferenceEquals(packet.ViewAuthority, siblingAuthority) &&
            ReferenceEquals(packet.InputAuthority, Context(_a)), "The actual packet has the wrong opaque owner.");
        var before = _b.View.Inspection;
        Require(ProviderAbsent(_b) && !_b.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection) && ProviderAbsent(_b),
            "Foreign inspection entered B's provider or was accepted.");
        SameSelection(before, _b.View.Inspection);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "A rejected its own actual packet.");
        Hit("owner-consume", _a, packet, 1);
        var applied = _a.View.Inspection;
        Require(!_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "A consumed packet cycled twice.");
        SameSelection(applied, _a.View.Inspection);
        _trace.Write("inspection-owner-proof", new JsonObject { ["sharedDocument"] = true, ["sharedAppearance"] = true,
            ["independentOwners"] = true, ["ownAuthority"] = true, ["foreignAuthority"] = false,
            ["presentedCamerasSameReference"] = ReferenceEquals(first.PresentedCamera, second.PresentedCamera),
            ["foreignProviderAbsent"] = true });
        Complete("owner-consume");
    }

    /// <summary>Uses a second actual release to select the deeper occluded placement.</summary>
    private void Cycle()
    {
        var packet = Fresh(_a);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "Repeated physical click was rejected.");
        Hit("cycle", _a, packet, 3);
        Require(_a.View.Inspection.HistoryCount == 1, "Cycling did not retain the previous target.");
        Complete("cycle");
    }

    /// <summary>Proves an already canceled caller token preserves evidence and the exact packet remains retryable.</summary>
    private void CancelRetry()
    {
        var packet = Fresh(_a); var before = _a.View.Inspection;
        Require(before.CurrentResult is not null, "Cancellation requires prior actual evidence.");
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        var observed = false;
        try { _a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection, cancellation.Token); }
        catch (OperationCanceledException failure) when (failure.CancellationToken == cancellation.Token)
        {
            observed = true;
            _trace.Write("inspection-expected-cancellation", new JsonObject { ["packet"] = _observations.Tag(packet), ["exception"] = failure.ToString() });
        }
        Require(observed, "The admitted canceled caller did not throw its actual cancellation.");
        SameSelection(before, _a.View.Inspection);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "The canceled packet could not retry.");
        Hit("cancel-retry", _a, packet, 1); Complete("cancel-retry");
    }

    /// <summary>Tests source-domain Back and Clear without treating restored targets as fresh geometric results.</summary>
    private void BackClear()
    {
        var frame = _a.View.Snapshot;
        var domain = _a.View.Inspection.Domain;
        Require(_a.View.BackInspection() && _a.View.Inspection.SelectedNodeIndex == 3 && _a.View.Inspection.CurrentResult is null,
            "Back did not restore the previous original node without evidence.");
        _a.View.ClearInspection();
        var state = _a.View.Inspection;
        Require(ReferenceEquals(state.Domain, domain) && state.SelectedTarget is null && state.CurrentResult is null && state.HistoryCount == 0 &&
            _a.View.Snapshot.SampleRevision == frame.SampleRevision && ReferenceEquals(_a.View.Snapshot.PresentedCamera, frame.PresentedCamera),
            "Back/Clear changed the source/sample/camera or retained selection.");
        Complete("back-clear");
    }

    /// <summary>Preserves B's real zero-result failure and retries the same actual click with an empty Back-face query.</summary>
    private void BudgetRetry()
    {
        var packet = Fresh(_b); var observed = false;
        try { _b.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection); }
        catch (InvalidOperationException failure) when (failure.Message == "Inspection result budget exceeded; results are not truncated.")
        {
            observed = true;
            _trace.Write("inspection-expected-budget", new JsonObject { ["packet"] = _observations.Tag(packet), ["exception"] = failure.ToString() });
        }
        Require(observed && _b.View.Inspection.SelectedTarget is null && _b.View.Inspection.HistoryCount == 0, "The actual zero-result budget did not fail atomically.");
        Require(_b.View.TryInspect(packet, InspectionTriangleFaces.Back, InspectionMissBehavior.RetainSelection), "The same budget-failed packet could not retry with an empty face policy.");
        Hit("zero-budget-retry", _b, packet, null, faces: InspectionTriangleFaces.Back);
        Require(!_b.View.TryInspect(packet, InspectionTriangleFaces.Back, InspectionMissBehavior.RetainSelection), "The accepted empty query did not consume its packet.");
        Complete("zero-budget-retry");
    }

    /// <summary>Samples the real alternate pair with the same local version and rejects the old actual frame immediately.</summary>
    private void PairStart()
    {
        _pendingPacket = Fresh(_a);
        var samples = Samples(_a);
        Require(samples.Revision == 1 && samples.Pose.Version == 1, "The initial pair witness is not A/local1.");
        _firstPose = samples.Pose; _firstNormals = samples.Normals;
        Require(_a.View.Seek(0, 1), "The translated absolute pose did not publish.");
        Require(samples.Revision == 2 && samples.Pose.Version == 1 && !ReferenceEquals(samples.Pose, _firstPose) &&
            !ReferenceEquals(samples.Normals, _firstNormals), "The real alternate pair/local1 witness was not observed.");
        Require(!_a.View.TryInspect(_pendingPacket, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "An unpresented new pair admitted an old packet.");
        Complete("pair-start");
    }

    /// <summary>Repeats old-packet rejection only after the alternate pair's actual native presentation.</summary>
    private void PairPresented()
    {
        Ready(_a);
        Require(_pendingPacket is not null && _a.View.Snapshot.SampleRevision == 2 &&
            !_a.View.TryInspect(_pendingPacket, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "The newly presented pair revived an old local1 packet.");
        Complete("pair-after-present");
    }

    /// <summary>Queries the actually presented translated pair, then samples exact rest for later acknowledgement.</summary>
    private void PairInspect()
    {
        var packet = Fresh(_a);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "The actual translated packet was rejected.");
        Hit("pair-inspect", _a, packet, 3, "translated"); Complete("pair-inspect");
        _pendingPacket = packet;
        Require(_a.View.SampleRest(), "Rest did not publish after the translated pair.");
        Require(!_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "Rest sampling revived the translated packet.");
    }

    /// <summary>Requires actual rest presentation and the recycled original pair at its next local version.</summary>
    private void RestPresented()
    {
        Ready(_a); var samples = Samples(_a);
        Require(samples.Revision == 3 && samples.Pose.Version == 2 && ReferenceEquals(samples.Pose, _firstPose) &&
            ReferenceEquals(samples.Normals, _firstNormals) && _pendingPacket is not null &&
            !_a.View.TryInspect(_pendingPacket, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "The actual recycled pair/frame proof differs.");
        Complete("rest-after-present");
    }

    /// <summary>Queries the fresh actual rest packet and restores the nearest original node.</summary>
    private void RestInspect()
    {
        var packet = Fresh(_a);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "The actual recycled-rest packet was rejected.");
        Hit("rest-inspect", _a, packet, 1); Complete("rest-inspect");
    }

    /// <summary>Exercises the actual unreferenced-vertex overflow while preserving the prior drawable pair and evidence.</summary>
    private void SampleFailure()
    {
        Ready(_a);
        var before = SceneCameraGalleryObservation.Invariants(_a.View, true, true);
        var selection = _a.View.Inspection;
        Require(!_a.View.Seek(1, 1), "The authored overflow pose unexpectedly succeeded.");
        Require(_a.View.Snapshot.Failure is ArithmeticException failure && failure.Message == "Position deformation produced a non-finite result.",
            "The actual sample failed for an unexpected reason.");
        SceneCameraGalleryObservation.RequireSame(before, SceneCameraGalleryObservation.Invariants(_a.View, true, true));
        SameSelection(selection, _a.View.Inspection);
        _trace.Write("inspection-expected-sample-failure", new JsonObject { ["exception"] = _a.View.Snapshot.Failure!.ToString(), ["preservedPairAndFrame"] = true });
        Complete("sample-failure");
    }

    /// <summary>Queries a real click after failed sampling, then clears that diagnostic with another successful rest sample.</summary>
    private void AfterFailure()
    {
        var packet = Fresh(_a);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "The retained drawable pair rejected its actual current click.");
        Hit("after-failure-inspect", _a, packet, 3); Complete("after-failure-inspect");
        Require(_a.View.SampleRest(), "A valid rest sample did not recover after the expected overflow.");
    }

    /// <summary>Revokes a fresh packet using one exact actual input or lifecycle command.</summary>
    /// <param name="name">Frozen revocation outcome, with asynchronous layout transitions finished explicitly.</param>
    private void Revoke(string name)
    {
        Require(_pendingRevocation is null, "Finish the preceding actual lifecycle transition first.");
        var packet = Fresh(_a);
        _pendingSelection = _a.View.Inspection; _pendingFrame = _a.View.Snapshot; _pendingPacket = packet;
        var context = Context(_a); var input = _a.Input;
        switch (name)
        {
            case "binding-revoke": _a.Bind(); break;
            case "clear-revoke": _a.Input.ClearBinding(); break;
            case "input-replaced-revoke":
                DetachA();
                try { _a.ReplaceInputForInspection(); }
                finally { _attachedA = _a.Input; AttachA(); }
                Require(!ReferenceEquals(input, _a.Input), "The actual input owner was not replaced.");
                break;
            case "appearance-revoke": _a.ExternalCamera(); break;
            case "size-revoke": _pendingRevocation = name; _a.ToggleSize(); return;
            case "mount-revoke": _pendingRevocation = name; _a.ToggleMount(); return;
            case "visibility-revoke": _pendingRevocation = name; _a.ToggleVisibility(); return;
            default: throw new ArgumentOutOfRangeException(nameof(name));
        }
        Require(!ReferenceEquals(context, Context(_a)), "The input context did not change after revocation.");
        Require(!_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "An old packet survived explicit input/camera revocation.");
        PreservedSelectionWithoutEvidence();
        if (name == "appearance-revoke") _a.ResetCamera();
        else if (!_a.Input.IsBound) _a.Bind();
        Complete(name);
    }

    /// <summary>Observes the actual changed native/layout state before restoring the same original geometry.</summary>
    private void FinishRevocation()
    {
        var name = _pendingRevocation ?? throw new InvalidOperationException("No actual lifecycle transition is pending.");
        var viewport = SceneViewProbeCapture.Viewport(_a.View);
        if (name == "size-revoke") Require(viewport.Panel.ActualWidth == 432, "The expanded actual panel has not been observed.");
        else if (name == "mount-revoke") Require(!viewport.IsMounted, "The actual view has not unmounted.");
        else Require(_a.Host.Visibility == Microsoft.UI.Xaml.Visibility.Collapsed && !_a.View.Snapshot.CanPlay, "The actual view has not suspended while hidden.");
        Require(_pendingPacket is not null && !_a.View.TryInspect(_pendingPacket, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection),
            "An old packet survived its actual lifecycle transition.");
        PreservedSelectionWithoutEvidence();
        if (name == "size-revoke") _a.ToggleSize();
        else if (name == "mount-revoke") _a.ToggleMount();
        else _a.ToggleVisibility();
        _pendingRevocation = null;
        Complete(name);
    }

    /// <summary>Checks stable source-domain target/history across an intentional camera or lifecycle change.</summary>
    private void PreservedSelectionWithoutEvidence()
    {
        var before = _pendingSelection ?? throw new InvalidOperationException("Missing retained selection boundary.");
        var frame = _pendingFrame ?? throw new InvalidOperationException("Missing retained source/sample boundary.");
        var after = _a.View.Inspection; var current = _a.View.Snapshot;
        Require(ReferenceEquals(before.Domain, after.Domain) && ReferenceEquals(before.SelectedTarget, after.SelectedTarget) &&
            before.HistoryCount == after.HistoryCount && after.CurrentResult is null &&
            ReferenceEquals(frame.Document, current.Document) && frame.RequestIdentity == current.RequestIdentity && frame.SampleRevision == current.SampleRevision,
            "Same-source revocation changed selection/history or source/sample identity.");
    }

    /// <summary>Arms one actual native release callback and captures classified-packet count before the physical gesture.</summary>
    private void ArmRelease()
    {
        Ready(_a); Require(!_releaseArmed && !_releaseObserved, "The release case was already armed or completed.");
        _releasePacketsBefore = _packetsA; _releaseArmed = true;
        _trace.Write("inspection-release-armed", new JsonObject { ["packetsBefore"] = _packetsA });
    }

    /// <summary>Requires outer release completion, exact contained diagnostic and no minted packet before explicit Bind recovery.</summary>
    private void FinishRelease()
    {
        Require(_releaseObserved && !_releaseArmed && _packetsA == _releasePacketsBefore, "The original release minted a packet or its native callback was absent.");
        var input = _a.Input;
        var retired = SceneBufferProbeReadback.Field<HashSet<NativeSceneCameraInput>>(Controller(_a), "_retiredCameraInputs");
        Require(!input.HasPendingCleanup && !retired.Contains(input) && ReferenceEquals(input.Failure, _releaseFailure) &&
            input.Failure is InvalidOperationException failure && failure.Message == "Camera input cleanup is still executing a native callback.",
            "Outer release failed or a different input error replaced the exact contained diagnostic.");
        _trace.Write("inspection-release-outer-completed", new JsonObject { ["inputFailure"] = input.Failure!.ToString(),
            ["failureTag"] = _observations.Tag(_releaseFailure), ["sameFailure"] = true, ["pendingOwner"] = false, ["packetsUnchanged"] = true });
        _a.Bind();
        Require(input.Failure is null && input.IsBound, "Explicit Bind did not recover after actual outer cleanup.");
        Complete("release-context-revoke");
    }

    /// <summary>Arms an earlier actual packet subscriber while retaining the independent late-delivery count.</summary>
    private void ArmSubscriber()
    {
        Ready(_a); Require(!_subscriberArmed && !_subscriberObserved, "The subscriber case was already used.");
        _subscriberLateBefore = _lateA; _subscriberArmed = true;
    }

    /// <summary>Requires observed first-subscriber revocation and suppressed later delivery of that same packet.</summary>
    private void FinishSubscriber()
    {
        Require(_subscriberObserved && !_subscriberArmed && _lateA == _subscriberLateBefore && _lastA is not null &&
            !_a.View.TryInspect(_lastA, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "The later subscriber received or admitted revoked authority.");
        _commandA = _lastA;
        Complete("subscriber-context-revoke");
    }

    /// <summary>Publishes from a new physical packet and arms a queued observer to clear that completed selection.</summary>
    private void PublishClear()
    {
        var packet = Fresh(_a); Require(!_clearOnState && !_clearObserved, "The post-publication case was already used.");
        _clearOnState = true;
        try { Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "Post-publication source packet was rejected."); }
        catch { _clearOnState = false; throw; }
    }

    /// <summary>Checks completed queued Clear without allowing the old query to restore its selection afterward.</summary>
    private void FinishClear()
    {
        Require(_clearObserved && !_clearOnState && _a.View.Inspection.SelectedTarget is null && _a.View.Inspection.CurrentResult is null &&
            _a.View.Inspection.HistoryCount == 0, "A trailing old mutation overwrote the observed Clear.");
        Complete("post-publication-clear");
    }

    /// <summary>Attempts the saved packet after actual source cancellation but before its queued clear can run.</summary>
    private void CancelSource()
    {
        var packet = Fresh(_a); var request = _a.View.Snapshot.RequestIdentity;
        _a.CancelSourceForInspection();
        Require(_a.View.Snapshot.RequestIdentity == request && !_a.View.Snapshot.IsSourceCurrent &&
            !_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "Source cancellation was not rejected before dispatch.");
        Require(_a.View.Inspection.Domain is null && _a.View.Inspection.HistoryCount == 0, "Canceled source inspection state remained bound.");
        Complete("source-cancel-before-dispatch");
    }

    /// <summary>Starts an ordinary independently owned replacement after actual dispatched source clear.</summary>
    private void RecoverSource()
    {
        Require(_a.View.Snapshot.State == NativeSceneViewState.Empty, "The actual source-clear operation has not completed its current selection change.");
        _sourceOperation = _a.ReplaceForInspection();
    }

    /// <summary>Queries a fresh real packet only after the recovered source operation and actual frame are complete.</summary>
    private void InspectRecovery()
    {
        Require(_sourceOperation?.IsCompletedSuccessfully == true, "The actual recovery operation is incomplete.");
        var packet = Fresh(_a);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "Recovered source rejected its fresh actual packet.");
        Hit("source-recovery", _a, packet, 1); Complete("source-recovery");
    }

    /// <summary>Registers a source with a held normal-release gate through the same existing slot factory and operation ledger.</summary>
    private void OpenHeld()
    {
        Ready(_a);
        _sourceOperation = _a.ReplaceForInspection(holdRelease: true);
        _heldSource = _a.CurrentSource;
        Require(_heldSource is { ReleaseHeld: true } && !_heldSource.ReleaseEntered.IsCompleted, "The held source owner/gate was not registered before use.");
        Complete("held-source-open");
    }

    /// <summary>Establishes actual held-source selection, then starts replacement whose old source release must wait.</summary>
    private void BeginHeld()
    {
        Require(_sourceOperation?.IsCompletedSuccessfully == true && _heldSource is not null && ReferenceEquals(_heldSource, _a.CurrentSource),
            "The held source has not completed actual adoption.");
        var packet = Fresh(_a);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection), "Held source rejected its own actual click.");
        Hit("held-source-initial-inspection", _a, packet, 1);
        _pendingSelection = _a.View.Inspection;
        _sourceOperation = _a.ReplaceForInspection();
        Require(_a.View.Inspection.Domain is null && _a.View.Inspection.HistoryCount == 0, "Replacement retained the old inspection domain.");
    }

    /// <summary>Requires actual held release entry and incomplete replacement before allowing normal source retirement.</summary>
    private void ReleaseHeld()
    {
        var heldSource = _heldSource ?? throw new InvalidOperationException(
            "Held source release/selection/drain boundaries were not actually observed.");
        Require(heldSource is { ReleaseHeld: true, Released: false } && heldSource.ReleaseEntered.IsCompleted &&
            _sourceOperation is { IsCompleted: false } && _a.View.Inspection.Domain is null && _a.View.Inspection.SelectedTarget is null,
            "Held source release/selection/drain boundaries were not actually observed.");
        _trace.Write("inspection-held-source", new JsonObject { ["owner"] = _observations.Tag(heldSource),
            ["releaseEntered"] = true, ["released"] = false, ["operationCompleted"] = false, ["oldDomainCleared"] = true });
        Complete("held-source-drain");
        heldSource.AllowRelease();
    }

    /// <summary>Queries the actual later source after the exact held owner and replacement operation finish.</summary>
    private void InspectHeldRecovery()
    {
        Require(_heldSource?.Released == true && _sourceOperation?.IsCompletedSuccessfully == true, "Held retirement or exact replacement operation is incomplete.");
        var packet = Fresh(_a);
        Require(_a.View.TryInspect(packet, InspectionTriangleFaces.Both, InspectionMissBehavior.RetainSelection) &&
            !ReferenceEquals(_pendingSelection?.Domain, _a.View.Inspection.Domain), "The later request reused the old source domain or rejected its own packet.");
        Hit("held-source-recovery", _a, packet, 1); Complete("held-source-recovery");
    }

    /// <summary>Records actual pending-notification/frame counts and repeatedly reads stable selection before an actual dispatcher barrier.</summary>
    private void BeginSettled()
    {
        Ready(_a); Ready(_b);
        _settleBarrier = false; _settleNotifications = _notifications;
        _settleFramesA = SceneViewProbeCapture.Playback(_a.View).PresentedFrames;
        _settleFramesB = SceneViewProbeCapture.Playback(_b.View).PresentedFrames;
        _settlePendingNotifications = (SceneBufferProbeReadback.Field<bool>(Controller(_a), "_notificationQueued") ? 1 : 0) +
            (SceneBufferProbeReadback.Field<bool>(Controller(_b), "_notificationQueued") ? 1 : 0);
        var first = _a.View.Inspection; var second = _b.View.Inspection;
        for (var index = 0; index < 200; index++) { SameSelection(first, _a.View.Inspection); SameSelection(second, _b.View.Inspection); }
        Require(_a.View.DispatcherQueue.TryEnqueue(() => _settleBarrier = true), "The actual dispatcher rejected the settled-state barrier.");
    }

    /// <summary>Checks that unchanged getter reads produced no extra notifications or native frames beyond those already queued.</summary>
    private void FinishSettled()
    {
        Require(_settleBarrier && _notifications == _settleNotifications + _settlePendingNotifications &&
            SceneViewProbeCapture.Playback(_a.View).PresentedFrames == _settleFramesA &&
            SceneViewProbeCapture.Playback(_b.View).PresentedFrames == _settleFramesB, "The declared unchanged getter interval did not settle without extra notifications/frames.");
        _trace.Write("inspection-getter-settled", new JsonObject { ["readsPerView"] = 200, ["notificationsBefore"] = _settleNotifications,
            ["alreadyQueued"] = _settlePendingNotifications, ["notificationsAfter"] = _notifications,
            ["framesA"] = _settleFramesA, ["framesB"] = _settleFramesB });
        Complete("getter-settled");
    }

    /// <summary>Checks the frozen scenario counts before normal close while always allowing existing owner drainage after a failure.</summary>
    internal void PrepareClose()
    {
        try
        {
            Require(_completed.Count == 28 && _packetsA == 20 && _packetsB == 1 && _lateA == 19 && _lateB == 1 &&
                _a.Input.Failure is null && _b.Input.Failure is null && !_a.Input.HasPendingCleanup && !_b.Input.HasPendingCleanup,
                "The frozen inspection scenario/packet/cleanup set is incomplete.");
            Ready(_a); Ready(_b);
        }
        catch (Exception failure) { _report(failure); }
        finally { Dispose(); }
    }

    /// <summary>Records successful mounted owner drainage only after the existing window has completed it.</summary>
    /// <param name="nativeReleased">Actual existing shared-window graphics retirement result.</param>
    internal void RecordClosed(bool nativeReleased)
    {
        try
        {
            Require(_completed.Count == 28 && nativeReleased && _a.ViewRetired && _b.ViewRetired && _a.AllSourcesReleased && _b.AllSourcesReleased &&
                _a.PendingOperations == 0 && _b.PendingOperations == 0, "Actual final source/native drainage or scenario coverage is incomplete.");
            Complete("final-mounted-close");
        }
        catch (Exception failure) { _report(failure); }
    }

    /// <summary>Detaches only fixture observers and opens any held diagnostic latch before the existing slot/window owner drain.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _a.AllowHeldReleases(); _b.AllowHeldReleases();
        DetachA();
        _attachedB.ClickRequested -= OnBClick; _attachedB.ClickRequested -= OnBLateClick;
        _a.CaptureLostObserved -= OnCaptureLost;
        _a.View.StateChanged -= OnViewChanged; _b.View.StateChanged -= OnViewChanged;
    }

    /// <summary>Throws an actual fixture assertion failure for the caller or independent event ledger to retain.</summary>
    /// <param name="condition">Observed actual condition.</param>
    /// <param name="message">Concrete failed boundary.</param>
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
