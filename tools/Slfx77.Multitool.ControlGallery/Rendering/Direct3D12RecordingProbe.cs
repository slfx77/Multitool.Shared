// SPDX-License-Identifier: 0BSD
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.NativeRendering.Sample;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Qualifies the public native recording adapter through a separately compiled application renderer.</summary>
internal sealed class Direct3D12RecordingProbe : IAsyncDisposable
{
    private const int Megabyte = 1024 * 1024;
    private readonly NativeViewportProbeTrace _trace;
    private readonly string _output;
    private readonly Direct3D12Graphics _graphics;
    private readonly Direct3D12Graphics _foreignGraphics;
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly JsonArray _checks = [];
    private readonly JsonArray _captures = [];
    private Task? _run;
    private Task? _disposal;
    private long _generation;
    private int _frames;
    private bool _finished;
    private bool _disposed;

    /// <summary>Retains both graphics providers before mounting their actual native surfaces.</summary>
    /// <param name="trace">Window-owned trace used through completed retirement.</param>
    /// <param name="output">An existing fresh evidence directory.</param>
    internal Direct3D12RecordingProbe(NativeViewportProbeTrace trace, string output)
    {
        _trace = trace;
        _output = output;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _foreignGraphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
        _cleanup.Add(_graphics, "public recording graphics", 3);
        _cleanup.Add(_foreignGraphics, "foreign recording graphics", 3);
    }

    /// <summary>Gets actual assertion, presentation and native ownership evidence.</summary>
    internal JsonObject State => new()
    {
        ["frames"] = _frames, ["captures"] = _captures.Count, ["checks"] = _checks.DeepClone(),
        ["passed"] = _finished && _checks.All(check => check!["passed"]!.GetValue<bool>()),
        ["disposed"] = _disposed, ["leases"] = _graphics.LeaseCount + _foreignGraphics.LeaseCount,
        ["device"] = _graphics.Device?.Identity ?? 0,
        ["fenceTarget"] = _graphics.Device?.LastSignaledFence ?? 0,
        ["fenceCompleted"] = _graphics.Device?.LastCompletedFence ?? 0,
        ["sampleAssembly"] = typeof(CustomTriangleRenderer).Assembly.GetName().Name
    };

    /// <summary>Runs once after all three native panels are mounted and retains the complete terminal task.</summary>
    /// <param name="primary">The primary mounted presentation panel.</param>
    /// <param name="sibling">A second mounted panel sharing the primary device and recorder.</param>
    /// <param name="foreign">A panel supplied by a separately owned native graphics graph.</param>
    /// <returns>The bounded run's terminal task, including its original failure if any.</returns>
    internal Task RunAsync(SwapChainPanel primary, SwapChainPanel sibling, SwapChainPanel foreign)
    {
        if (_run is not null || _disposal is not null) throw new InvalidOperationException("The recording probe is one-shot.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _run = completion.Task;
        RunObserved(primary, sibling, foreign, completion);
        return _run;
    }

    /// <summary>Exercises external compilation, actual pixels, callback isolation and recovery without submitting failed recordings.</summary>
    /// <param name="primaryPanel">Mounted primary panel.</param>
    /// <param name="siblingPanel">Mounted shared-device panel.</param>
    /// <param name="foreignPanel">Mounted independent-owner panel.</param>
    /// <param name="completion">The already-published run completion.</param>
    private void RunObserved(SwapChainPanel primaryPanel, SwapChainPanel siblingPanel, SwapChainPanel foreignPanel,
        TaskCompletionSource completion)
    {
        Exception? failure = null;
        try
        {
            var token = _cancellation.Token;
            var lease = Acquire(_graphics, primaryPanel, "recording-primary");
            var siblingLease = Acquire(_graphics, siblingPanel, "recording-sibling");
            var foreignLease = Acquire(_foreignGraphics, foreignPanel, "recording-foreign");
            var surface = CreateSurface(lease, "primary");
            var siblingSurface = CreateSurface(siblingLease, "sibling");
            var foreignSurface = CreateSurface(foreignLease, "foreign");
            var renderer = CreateRenderer(lease, "public sample");
            var sibling = CreateRenderer(siblingLease, "sibling sample");
            Require(typeof(CustomTriangleRenderer).Assembly != typeof(Direct3D12Graphics).Assembly,
                "custom shaders and renderer are compiled in a separate public-API consumer assembly");
            Require(renderer.State == NativeViewportRenderState.Ready && !renderer.RequiresContinuousFrames,
                "external renderer implements the standard native viewport readiness contract");
            CheckDefaultContextGuards();
            var firstFrame = NextFrame();
            Require(((INativeViewportRenderer)renderer).Render(surface, in firstFrame),
                "standard viewport interface presents the external application renderer");
            _frames++;
            Require(renderer.LiveDescriptorCount == 1 && renderer.LastDescriptorIndex == 0 && renderer.LastDescriptorGeneration == 1,
                "the first draw retains its actual b7 descriptor until GPU retirement");
            var original = Capture(surface, "public-green", 0, token);
            Require(renderer.LiveDescriptorCount == 0,
                "actual readback completion returns the submitted descriptor range");
            Present(renderer, surface, 1, "repeated red frame", token);
            Present(renderer, surface, 0, "repeated green frame", token);
            Require(renderer.LastDescriptorIndex == 0 && renderer.LastDescriptorGeneration == 3 && renderer.LiveDescriptorCount == 1,
                "repeated draws reuse one slot with distinct ownership generations after completion");
            CheckPreCancellation(renderer, surface, token);
            var foreignFrame = NextFrame();
            Expect<ArgumentException>(() => renderer.Render(foreignSurface, in foreignFrame, 0, null, token),
                "a foreign native graphics graph is rejected before recording");
            Require(renderer.State == NativeViewportRenderState.Ready,
                "foreign-surface rejection preserves the unentered renderer context");
            CheckCallbackAbort(lease, surface, original, token);
            CheckCallbackCancellation(lease, surface, token);
            CheckReentrancyAndLifetime(renderer, lease, siblingLease, surface, siblingSurface, token);
            Present(sibling, siblingSurface, 1, "sibling recovery after callback aborts", token);
            Capture(siblingSurface, "sibling-red", 1, token);
            Require(lease.EstablishRetirement(out var retirementFailure) == NativeViewportRetirement.Drained && retirementFailure is null,
                "the public lease proves retirement before resizing the presentation surface");
            surface.Resize(192, 120);
            Require(surface.PixelWidth == 192 && surface.PixelHeight == 120, "the live public surface accepts resize after retirement");
            Present(renderer, surface, 0, "resized external renderer", token);
            Capture(surface, "resized-green", 0, token);
            CheckSubmissionRetirement(lease, surface, token);
            CheckSubmissionParticipants(lease, surface, token);
            CheckColorReplacement(lease, surface, token);
            Require(_graphics.LeaseCount == 2 && _foreignGraphics.LeaseCount == 1,
                "rejected callback disposal leaves all borrowed graphics leases owned");
            _finished = true;
            _trace.Write("suite-passed", State);
        }
        catch (Exception error) { failure = error; }
        try
        {
            WriteJson("recording.json", new JsonObject
            {
                ["state"] = State, ["captures"] = _captures.DeepClone(), ["failure"] = failure?.ToString(),
                ["oracle"] = "External SV_VertexID triangle, b7/space2 descriptor table over exact cached immutable color allocations, literal opaque UNorm green/red over blue.",
                ["limitations"] = new JsonArray("This probe qualifies public native integration, not game material or world fidelity.")
            });
        }
        catch (Exception error) { failure = failure is null ? error : new AggregateException(failure, error); }
        if (failure is null) completion.TrySetResult();
        else completion.TrySetException(failure);
    }

    /// <summary>Acquires and immediately registers a counted graphics lease before surface creation.</summary>
    /// <param name="graphics">The retained native graphics provider.</param>
    /// <param name="panel">The exact mounted native panel.</param>
    /// <param name="name">Stable diagnostic host identity.</param>
    /// <returns>A borrowed lease owned by the probe's retirement graph.</returns>
    private INativeViewportGraphicsLease Acquire(Direct3D12Graphics graphics, SwapChainPanel panel, string name)
    {
        var lease = graphics.ForPanel(panel, name).Acquire();
        _cleanup.Add(lease, name + " lease", 2);
        return lease;
    }

    /// <summary>Registers one actual panel-bound surface ahead of its enclosing graphics lease.</summary>
    /// <param name="lease">The existing counted lease.</param>
    /// <param name="name">A diagnostic label for cleanup evidence.</param>
    /// <returns>The actual native surface used for presentation and GPU readback.</returns>
    private Direct3D12Surface CreateSurface(INativeViewportGraphicsLease lease, string name)
    {
        var surface = (Direct3D12Surface)lease.CreateSurface(160, 100);
        _cleanup.Add(surface, name + " surface", 1);
        return surface;
    }

    /// <summary>Retains an external renderer before fallible shader compilation or pipeline initialization.</summary>
    /// <param name="lease">The renderer's borrowed native graphics lease.</param>
    /// <param name="name">A stable cleanup diagnostic label.</param>
    /// <returns>An initialized renderer retained until actual GPU retirement.</returns>
    private CustomTriangleRenderer CreateRenderer(INativeViewportGraphicsLease lease, string name)
    {
        var renderer = new CustomTriangleRenderer();
        _cleanup.Add(renderer, name);
        renderer.Initialize(lease);
        return renderer;
    }

    /// <summary>Allocates a distinct host frame identity without changing device state.</summary>
    /// <returns>The next monotonic generation and current native clock sample.</returns>
    private NativeViewportFrame NextFrame() => new(++_generation, Stopwatch.GetTimestamp(), 0);

    /// <summary>Presents one caller-selected color and verifies success acknowledgment.</summary>
    /// <param name="renderer">The external sample renderer.</param>
    /// <param name="surface">The exact destination surface.</param>
    /// <param name="color">Zero for green or one for red.</param>
    /// <param name="name">The receipt's assertion label.</param>
    /// <param name="token">Run cancellation.</param>
    /// <param name="afterDraw">Optional bounded application callback during recording.</param>
    private void Present(CustomTriangleRenderer renderer, INativeViewportSurface surface, uint color, string name,
        CancellationToken token, Action? afterDraw = null)
    {
        var previous = renderer.PresentedFrames;
        var frame = NextFrame();
        Require(renderer.Render(surface, in frame, color, afterDraw, token), name + ": actual Present succeeds");
        _frames++;
        Require(renderer.PresentedFrames == previous + 1 && renderer.PresentedGeneration == frame.Generation,
            name + ": only the successfully presented frame is acknowledged");
    }

    /// <summary>Checks early cancellation without entering either callback or faulting the reusable context.</summary>
    /// <param name="renderer">A ready external renderer.</param>
    /// <param name="surface">Its current surface.</param>
    /// <param name="token">Enclosing run cancellation.</param>
    private void CheckPreCancellation(CustomTriangleRenderer renderer, Direct3D12Surface surface, CancellationToken token)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellation.Cancel();
        var entered = false;
        var before = renderer.PresentedFrames;
        var frame = NextFrame();
        Expect<OperationCanceledException>(() => renderer.Prepare(() => entered = true, cancellation.Token),
            "pre-canceled public preparation never runs application code");
        Expect<OperationCanceledException>(() => renderer.Render(surface, in frame, 1, () => entered = true, cancellation.Token),
            "pre-canceled public frame never runs application code");
        Require(!entered && renderer.PresentedFrames == before && renderer.State == NativeViewportRenderState.Ready,
            "early cancellation preserves readiness and previous presentation");
    }

    /// <summary>Throws after real draw recording, preserving the last presented image while permanently faulting only that context.</summary>
    /// <param name="lease">Borrowed common device lease.</param>
    /// <param name="surface">Surface with the previous successful green image.</param>
    /// <param name="reference">Actual earlier green readback.</param>
    /// <param name="token">Run cancellation.</param>
    private void CheckCallbackAbort(INativeViewportGraphicsLease lease, Direct3D12Surface surface, byte[] reference, CancellationToken token)
    {
        var renderer = CreateRenderer(lease, "throwing sample");
        var expected = new InvalidOperationException("Application callback failure after a recorded red draw.");
        var frame = NextFrame();
        var fence = _graphics.Device!.LastSubmittedFence;
        var actual = Expect<InvalidOperationException>(() => renderer.Render(surface, in frame, 1, () => throw expected, token),
            "a throwing application callback aborts the unsubmitted recording");
        Require(ReferenceEquals(expected, actual) && renderer.PresentedFrames == 0 &&
            renderer.State == NativeViewportRenderState.Faulted && _graphics.Device.LastSubmittedFence == fence,
            "callback failure preserves its exception and publishes no frame or submission fence");
        Expect<InvalidOperationException>(() => renderer.Render(surface, in frame, 0, null, token),
            "an aborted renderer cannot reuse its faulted recording context");
        var retained = Capture(surface, "aborted-red-retains-green", 0, token);
        Require(retained.AsSpan().SequenceEqual(reference), "discarded red commands never replace the prior green presentation");
    }

    /// <summary>Cancels after a real draw and checks the same unsubmitted ownership boundary.</summary>
    /// <param name="lease">Borrowed common device lease.</param>
    /// <param name="surface">Existing primary surface.</param>
    /// <param name="token">Enclosing run cancellation.</param>
    private void CheckCallbackCancellation(INativeViewportGraphicsLease lease, Direct3D12Surface surface, CancellationToken token)
    {
        var renderer = CreateRenderer(lease, "canceling sample");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var frame = NextFrame();
        var fence = _graphics.Device!.LastSubmittedFence;
        var error = Expect<OperationCanceledException>(() => renderer.Render(surface, in frame, 1, cancellation.Cancel, cancellation.Token),
            "cancellation after a recorded draw aborts before presentation");
        Require(error.CancellationToken == cancellation.Token && renderer.PresentedFrames == 0 &&
            renderer.State == NativeViewportRenderState.Faulted && _graphics.Device.LastSubmittedFence == fence && renderer.LiveDescriptorCount == 0,
            "admitted cancellation faults only its renderer and does not submit the partial frame");
    }

    /// <summary>Exercises real native replacement, retained byte charges, pinned reuse and failed-publication recovery.</summary>
    /// <param name="lease">Borrowed stock lease whose sample explicitly prepares and drains previous submitted uses.</param>
    /// <param name="surface">The mounted target used for literal pixel comparisons.</param>
    /// <param name="token">Enclosing run cancellation.</param>
    private void CheckColorReplacement(INativeViewportGraphicsLease lease, Direct3D12Surface surface, CancellationToken token)
    {
        var renderer = CreateRenderer(lease, "cache replacement sample");
        Present(renderer, surface, 0, "initial cache resident", token);
        var bytes = renderer.ColorAllocationBytes;
        Require(bytes >= 256 && renderer.PublishedColor == 0 && renderer.ColorResidentBytes == bytes &&
            renderer.ColorTotalBytes == bytes && renderer.ColorReservedBytes == 0,
            "accepted submission publishes one exact native allocation with its aligned byte charge");
        Present(renderer, surface, 1, "replacement cache resident", token, () =>
            Require(renderer.PublishedColor == 0 && renderer.ColorResidentBytes == bytes &&
                renderer.ColorReservedBytes == bytes && renderer.ColorTotalBytes == bytes * 2,
                "recording a replacement keeps the old resident usable and charges both native allocations"));
        Require(renderer.PublishedColor == 1 && renderer.ColorResidentBytes == bytes &&
            renderer.ColorRetiringBytes == bytes && renderer.ColorTotalBytes == bytes * 2,
            "publication retains the displaced allocation's charge until actual completion");
        var red = Capture(surface, "cache-replacement-red", 1, token);
        Require(renderer.ColorRetiringBytes == 0 && renderer.ColorTotalBytes == bytes,
            "readback completion releases the displaced color without releasing the current resident");
        Present(renderer, surface, 1, "pinned resident reuse", token);
        Require(renderer.ColorPinnedBytes == bytes && renderer.ColorTotalBytes == bytes,
            "repeated source selection pins the existing buffer without allocating its replacement");
        Require(lease.EstablishRetirement(out var failure) == NativeViewportRetirement.Drained && failure is null &&
            renderer.ColorPinnedBytes == 0 && renderer.PublishedColor == 1,
            "actual retirement releases the frame pin and preserves the published resource");

        var expected = new InvalidOperationException("Abort provisional cache replacement.");
        var frame = NextFrame();
        var fence = _graphics.Device!.LastSubmittedFence;
        var error = Expect<InvalidOperationException>(() => renderer.Render(surface, in frame, 0, () => throw expected, token),
            "a failing callback abandons the provisional native color replacement");
        Require(ReferenceEquals(error, expected) && renderer.PublishedColor == 1 &&
            renderer.ColorReservedBytes == 0 && renderer.ColorRetiringBytes == 0 && renderer.ColorTotalBytes == bytes &&
            _graphics.Device.LastSubmittedFence == fence,
            "aborted replacement releases only the new allocation and retains the old resident without a new frame submission");
        var retained = Capture(surface, "cache-aborted-green-retains-red", 1, token);
        Require(red.AsSpan().SequenceEqual(retained), "aborted cache replacement preserves the earlier native red pixels");
        Require(lease.EstablishRetirement(out failure) == NativeViewportRetirement.Drained && failure is null,
            "all cached-color uses retire before enclosing cache disposal");
        renderer.Dispose();
        Require(renderer.ColorTotalBytes == 0 && renderer.ColorPinnedBytes == 0,
            "enclosing disposal releases every native allocation and its memory charge");
    }

    /// <summary>Rejects nested entry and lifetime mutation inside a callback while allowing the outer frame to complete.</summary>
    /// <param name="renderer">The ready primary renderer.</param>
    /// <param name="lease">Its borrowed graphics lease.</param>
    /// <param name="siblingLease">A second lease on the same recorder.</param>
    /// <param name="surface">Primary native surface.</param>
    /// <param name="siblingSurface">Sibling surface on the same device.</param>
    /// <param name="token">Run cancellation.</param>
    private void CheckReentrancyAndLifetime(CustomTriangleRenderer renderer, INativeViewportGraphicsLease lease,
        INativeViewportGraphicsLease siblingLease, Direct3D12Surface surface, Direct3D12Surface siblingSurface, CancellationToken token)
    {
        var nested = Direct3D12RenderContext.FromLease(siblingLease);
        var nestedFrame = NextFrame();
        var entered = false;
        renderer.Prepare(() =>
        {
            Expect<InvalidOperationException>(() => nested.Prepare(() => entered = true,
                static (in Direct3D12PreparationContext context, Action action) => action(), token),
                "preparation callback rejects nested adapter preparation");
            Expect<InvalidOperationException>(renderer.Dispose,
                "preparation callback cannot dispose its enclosing application renderer");
        }, token);
        Present(renderer, surface, 0, "outer frame survives rejected callback mutations", token, () =>
        {
            Expect<InvalidOperationException>(() => nested.Prepare(() => entered = true,
                static (in Direct3D12PreparationContext context, Action action) => action(), token),
                "frame callback rejects nested preparation on a sibling context");
            Expect<InvalidOperationException>(() => nested.Render(siblingSurface, in nestedFrame, () => entered = true,
                static (in Direct3D12FrameContext context, Action action) => action(), token),
                "frame callback rejects nested rendering on a sibling context");
            Expect<InvalidOperationException>(() => lease.EstablishRetirement(out _), "callback cannot claim lease retirement");
            Expect<InvalidOperationException>(lease.Dispose, "callback cannot release its borrowed lease");
            Expect<InvalidOperationException>(() => surface.Resize(161, 101), "callback cannot resize its active surface");
            Expect<InvalidOperationException>(surface.Dispose, "callback cannot dispose its active surface");
            Expect<InvalidOperationException>(_graphics.Dispose, "callback cannot dispose its graphics provider");
            Expect<InvalidOperationException>(renderer.Dispose, "frame callback cannot dispose its enclosing application renderer");
        });
        Require(!entered && surface.PixelWidth == 160 && surface.PixelHeight == 100,
            "rejected nested callbacks leave the original surface and caller code untouched");
    }

    /// <summary>Checks public default contexts reject borrowing without touching any uninitialized native reference.</summary>
    private void CheckDefaultContextGuards()
    {
        Direct3D12PreparationContext preparation = default;
        var preparationRejected = false;
        try { _ = preparation.Device; }
        catch (InvalidOperationException) { preparationRejected = true; }
        Require(preparationRejected, "default preparation context rejects native device access");
        Direct3D12FrameContext frame = default;
        var frameRejected = false;
        try { _ = frame.CommandList; }
        catch (InvalidOperationException) { frameRejected = true; }
        Require(frameRejected, "default frame context rejects native recorder access");
        var participant = new Direct3D12SubmissionProbeParticipant();
        var enlistmentRejected = false;
        try { frame.Enlist(participant); }
        catch (InvalidOperationException) { enlistmentRejected = true; }
        Require(enlistmentRejected && participant.NotificationCount == 0,
            "default frame context rejects participant enlistment without delivering an outcome");
    }

    /// <summary>Checks real submission and abandonment notifications independently from fenced resource release.</summary>
    /// <param name="lease">Borrowed native lease retained through notification and retirement.</param>
    /// <param name="surface">Mounted target whose ownership cannot change from a participant callback.</param>
    /// <param name="token">Cancellation observed before recording and after each application callback.</param>
    private void CheckSubmissionParticipants(INativeViewportGraphicsLease lease, Direct3D12Surface surface, CancellationToken token)
    {
        var context = Direct3D12RenderContext.FromLease(lease);
        var resources = new RetiredResourceDisposal();
        var transferred = false;
        var releases = 0;
        _cleanup.Add(() => { if (!transferred) resources.Dispose(); }, "untransferred participant submission fixture");
        resources.Add(() => releases++, "participant submission resource");
        var priorFence = _graphics.Device!.LastSubmittedFence;
        var beforeRetirement = false;
        var leaseDisposalRejected = false;
        var resizeRejected = false;
        var preparationRejected = false;
        var notificationFailure = new InvalidOperationException("Submission observer intentionally fails after Execute succeeds.");
        var throwing = new Direct3D12SubmissionProbeParticipant(_ => throw notificationFailure);
        var observed = new Direct3D12SubmissionProbeParticipant(outcome =>
        {
            beforeRetirement = outcome == SubmissionOutcome.Submitted && releases == 0 &&
                _graphics.Device.LastSubmittedFence > priorFence &&
                _graphics.Device.LastSignaledFence == _graphics.Device.LastSubmittedFence &&
                _graphics.Device.PendingSubmissionResources == 1;
            leaseDisposalRejected = RejectsInvalidOperation(lease.Dispose);
            resizeRejected = RejectsInvalidOperation(() => surface.Resize(193, 120));
            preparationRejected = RejectsInvalidOperation(() => context.Prepare(0,
                static (in Direct3D12PreparationContext preparation, int state) => { }, token));
        });
        var frame = NextFrame();
        var submittedFailure = Expect<AggregateException>(() => context.Render(surface, in frame,
            (Throwing: throwing, Observed: observed, Resources: resources, Accepted: (Action)(() => transferred = true)),
            static (in Direct3D12FrameContext recording,
                (Direct3D12SubmissionProbeParticipant Throwing, Direct3D12SubmissionProbeParticipant Observed,
                    RetiredResourceDisposal Resources, Action Accepted) state) =>
            {
                recording.Enlist(state.Throwing);
                recording.Enlist(state.Observed);
                recording.Enlist(state.Observed);
                recording.RetireAfterFrame(state.Resources, "participant frame resource");
                state.Accepted();
            }, token), "a throwing submission observer reports its failure after Execute");
        Require(submittedFailure.Flatten().InnerExceptions.Contains(notificationFailure),
            "the caller receives the original submission notification failure");
        Require(throwing.NotificationCount == 1 && throwing.LastOutcome == SubmissionOutcome.Submitted &&
            observed.NotificationCount == 1 && observed.LastOutcome == SubmissionOutcome.Submitted && context.IsFaulted,
            "successful Execute remains Submitted and reference-duplicate participants are notified once");
        Require(transferred && beforeRetirement,
            "Submitted publishes its new frame fence before notification while deferred resources remain retained");
        Require(leaseDisposalRejected && resizeRejected && preparationRejected &&
            surface.PixelWidth == 192 && surface.PixelHeight == 120,
            "submission callbacks cannot dispose leases, resize surfaces or reenter preparation");
        Require(lease.EstablishRetirement(out var failure) == NativeViewportRetirement.Drained && failure is null &&
            releases == 1 && _graphics.Device.PendingSubmissionResources == 0,
            "a throwing submission observer does not suppress actual fenced resource retirement");
        Require(throwing.NotificationCount == 1 && observed.NotificationCount == 1,
            "retirement does not redeliver an already dispatched submission outcome");

        var aborted = Direct3D12RenderContext.FromLease(lease);
        var abandoned = new RetiredResourceDisposal();
        var abandonedTransferred = false;
        var abandonedReleases = 0;
        _cleanup.Add(() => { if (!abandonedTransferred) abandoned.Dispose(); }, "untransferred participant abandonment fixture");
        abandoned.Add(() => abandonedReleases++, "participant abandoned resource");
        var abandonmentFailure = new InvalidOperationException("Abandonment observer intentionally fails.");
        var throwingAbandoned = new Direct3D12SubmissionProbeParticipant(_ => throw abandonmentFailure);
        var observedAbandoned = new Direct3D12SubmissionProbeParticipant();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var abortedFrame = NextFrame();
        priorFence = _graphics.Device.LastSubmittedFence;
        var abortFailure = Expect<AggregateException>(() => aborted.Render(surface, in abortedFrame,
            (Throwing: throwingAbandoned, Observed: observedAbandoned, Resources: abandoned,
                Accepted: (Action)(() => abandonedTransferred = true), Cancellation: cancellation),
            static (in Direct3D12FrameContext recording,
                (Direct3D12SubmissionProbeParticipant Throwing, Direct3D12SubmissionProbeParticipant Observed,
                    RetiredResourceDisposal Resources, Action Accepted, CancellationTokenSource Cancellation) state) =>
            {
                recording.Enlist(state.Throwing);
                recording.Enlist(state.Observed);
                recording.Enlist(state.Observed);
                recording.RetireAfterFrame(state.Resources, "participant aborted frame resource");
                state.Accepted();
                state.Cancellation.Cancel();
            }, cancellation.Token), "admitted cancellation abandons the enlisted unsubmitted recording");
        Require(abortFailure.Flatten().InnerExceptions.Contains(abandonmentFailure) &&
            abortFailure.Flatten().InnerExceptions.OfType<OperationCanceledException>().Any(error => error.CancellationToken == cancellation.Token),
            "abandonment preserves both the original cancellation and participant failure");
        Require(throwingAbandoned.NotificationCount == 1 &&
            throwingAbandoned.LastOutcome == SubmissionOutcome.DefinitelyAbandoned &&
            observedAbandoned.NotificationCount == 1 && observedAbandoned.LastOutcome == SubmissionOutcome.DefinitelyAbandoned,
            "abandonment notifies each distinct participant once despite an earlier observer failure");
        Require(abandonedTransferred && abandonedReleases == 1 && aborted.IsFaulted &&
            _graphics.Device.LastSubmittedFence == priorFence && _graphics.Device.PendingSubmissionResources == 0,
            "participant failure does not suppress definitely abandoned release or submit the abandoned frame");
        Require(lease.EstablishRetirement(out failure) == NativeViewportRetirement.Drained && failure is null &&
            abandonedReleases == 1 && throwingAbandoned.NotificationCount == 1 && observedAbandoned.NotificationCount == 1,
            "later retirement does not repeat abandonment callbacks or resource release");
    }

    /// <summary>Observes the expected rejection inside a failure-contained participant without hiding a failed probe assertion.</summary>
    /// <param name="action">The ownership or preparation operation which must reject callback reentry.</param>
    /// <returns>True only when the operation throws InvalidOperationException.</returns>
    private static bool RejectsInvalidOperation(Action action)
    {
        try { action(); }
        catch (InvalidOperationException) { return true; }
        return false;
    }

    /// <summary>Exercises public transfer, real fence retirement, release reentry and retry without treating Present as completion.</summary>
    /// <param name="lease">Borrowed native lease used to prove queue retirement.</param>
    /// <param name="surface">The mounted target retained through each submission.</param>
    /// <param name="token">Cancellation checked before new native work.</param>
    private void CheckSubmissionRetirement(INativeViewportGraphicsLease lease, Direct3D12Surface surface, CancellationToken token)
    {
        var context = Direct3D12RenderContext.FromLease(lease);
        var releases = new RetiredResourceDisposal();
        var transferred = false;
        var attempts = 0;
        _cleanup.Add(() => { if (!transferred) releases.Dispose(); }, "untransferred public release fixture");
        releases.Add(() =>
        {
            attempts++;
            Expect<InvalidOperationException>(lease.Dispose, "a deferred disposer cannot release its borrowed lease");
            Expect<InvalidOperationException>(() => surface.Resize(193, 120), "a deferred disposer cannot resize the presentation surface");
            Expect<InvalidOperationException>(() => context.Prepare(0,
                static (in Direct3D12PreparationContext preparation, int state) => { }, token),
                "a deferred disposer cannot reenter native preparation");
            if (attempts == 1) throw new InvalidOperationException("First release intentionally fails after proven completion.");
        }, "retryable public retirement");
        var frame = NextFrame();
        Require(context.Render(surface, in frame, (Resources: releases, Accepted: (Action)(() => transferred = true)),
            static (in Direct3D12FrameContext recording, (RetiredResourceDisposal Resources, Action Accepted) state) =>
            {
                recording.RetireAfterFrame(state.Resources, "public frame resource");
                state.Accepted();
            }, token), "the public frame transfers deferred ownership and presents");
        _frames++;
        Require(transferred && attempts == 0 && _graphics.Device!.PendingSubmissionResources == 1,
            "successful presentation retains resources until actual completion proof");
        Require(lease.EstablishRetirement(out var failure) == NativeViewportRetirement.Drained && failure is null,
            "a failed release does not invalidate the actual GPU retirement proof");
        Require(attempts == 1 && _graphics.Device!.PendingSubmissionResources == 1,
            "failed deferred release remains owned for a later retry");
        context.Prepare(0, static (in Direct3D12PreparationContext preparation, int state) => { }, token);
        Require(attempts == 2 && _graphics.Device!.PendingSubmissionResources == 0,
            "later admission retries deferred release and restores its bounded capacity");

        var aborted = Direct3D12RenderContext.FromLease(lease);
        var abandoned = new RetiredResourceDisposal();
        var abandonedTransferred = false;
        var abandonedReleases = 0;
        _cleanup.Add(() => { if (!abandonedTransferred) abandoned.Dispose(); }, "untransferred canceled release fixture");
        abandoned.Add(() => abandonedReleases++, "definitely unsubmitted resource");
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var abortedFrame = NextFrame();
        var priorFence = _graphics.Device!.LastSubmittedFence;
        Expect<OperationCanceledException>(() => aborted.Render(surface, in abortedFrame,
            (Resources: abandoned, Accepted: (Action)(() => abandonedTransferred = true), Cancellation: canceled),
            static (in Direct3D12FrameContext recording,
                (RetiredResourceDisposal Resources, Action Accepted, CancellationTokenSource Cancellation) state) =>
            {
                recording.RetireAfterFrame(state.Resources, "aborted frame resource");
                state.Accepted();
                state.Cancellation.Cancel();
            }, canceled.Token), "cancellation after ownership transfer aborts an unsubmitted frame");
        Require(abandonedTransferred && abandonedReleases == 1 && aborted.IsFaulted &&
            _graphics.Device.PendingSubmissionResources == 0 && _graphics.Device.LastSubmittedFence == priorFence,
            "definitely unsubmitted resources retire once without submitting the abandoned frame");
    }

    /// <summary>Captures actual presented pixels and compares interior samples with literal UNorm colors.</summary>
    /// <param name="surface">The exact successfully presented native surface.</param>
    /// <param name="id">A unique evidence filename stem.</param>
    /// <param name="color">Zero expects green; one expects red.</param>
    /// <param name="token">Run cancellation after mandatory GPU retirement.</param>
    /// <returns>The owned actual tightly packed GPU readback.</returns>
    private byte[] Capture(Direct3D12Surface surface, string id, uint color, CancellationToken token)
    {
        var pixels = surface.CapturePresentedFrame(Megabyte, token);
        var width = checked((int)surface.PixelWidth);
        var height = checked((int)surface.PixelHeight);
        Require(pixels.Length == width * height * 4, id + ": complete actual native readback");
        CheckPixel(pixels, width, width / 2, height / 2, color == 0 ? (byte)0 : (byte)255,
            color == 0 ? (byte)255 : (byte)0, 0, id + ": literal application triangle color");
        CheckPixel(pixels, width, 2, 2, 0, 0, 255, id + ": literal application clear color");
        using (var stream = new FileStream(Path.Combine(_output, id + ".bgra"), FileMode.CreateNew, FileAccess.Write)) stream.Write(pixels);
        var rgba = (byte[])pixels.Clone();
        for (var offset = 0; offset < rgba.Length; offset += 4)
            (rgba[offset], rgba[offset + 2]) = (rgba[offset + 2], rgba[offset]);
        var png = PngExporter.WritePngToMemory(width, height, rgba);
        using (var stream = new FileStream(Path.Combine(_output, id + ".png"), FileMode.CreateNew, FileAccess.Write)) stream.Write(png);
        var evidence = new JsonObject
        {
            ["id"] = id, ["width"] = width, ["height"] = height, ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(pixels)),
            ["source"] = "presented stock surface drawn by the external public-API sample",
            ["fenceTarget"] = _graphics.Device!.LastSignaledFence, ["fenceCompleted"] = _graphics.Device.LastCompletedFence
        };
        _captures.Add(evidence);
        _trace.Write("capture", (JsonObject)evidence.DeepClone());
        return pixels;
    }

    /// <summary>Checks one interior pixel without deriving a shader expression or generated image oracle.</summary>
    /// <param name="pixels">Actual packed BGRA bytes.</param><param name="width">Actual surface width.</param>
    /// <param name="x">Physical sample column.</param><param name="y">Physical sample row.</param>
    /// <param name="red">Literal red byte.</param><param name="green">Literal green byte.</param>
    /// <param name="blue">Literal blue byte.</param><param name="name">Receipt label.</param>
    private void CheckPixel(byte[] pixels, int width, int x, int y, byte red, byte green, byte blue, string name)
    {
        var offset = (y * width + x) * 4;
        Require(pixels[offset] == blue && pixels[offset + 1] == green && pixels[offset + 2] == red && pixels[offset + 3] == 255,
            name, new JsonObject
            {
                ["position"] = new JsonArray(x, y), ["expectedRgba"] = new JsonArray(red, green, blue, 255),
                ["actualRgba"] = new JsonArray(pixels[offset + 2], pixels[offset + 1], pixels[offset], pixels[offset + 3])
            });
    }

    /// <summary>Requires the intended managed rejection while preserving the original exception for identity checks.</summary>
    /// <typeparam name="T">The required exception family.</typeparam><param name="action">The exact operation under test.</param>
    /// <param name="name">The assertion label.</param><returns>The actual rejection exception.</returns>
    private T Expect<T>(Action action, string name) where T : Exception
    {
        try { action(); }
        catch (T error) { Require(true, name); return error; }
        Require(false, name);
        throw new InvalidOperationException(name);
    }

    /// <summary>Records an assertion and stops before further native work if it fails.</summary>
    /// <param name="condition">The independently observed result.</param><param name="name">Stable assertion name.</param>
    /// <param name="details">Optional actual measurements.</param>
    private void Require(bool condition, string name, JsonObject? details = null)
    {
        details ??= new JsonObject();
        details["name"] = name;
        details["passed"] = condition;
        _checks.Add(details);
        _trace.Write("check", (JsonObject)details.DeepClone());
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Writes one fresh receipt without overwriting earlier evidence.</summary>
    /// <param name="name">A local filename owned by the probe.</param><param name="value">Complete receipt content.</param>
    private void WriteJson(string name, JsonObject value)
    {
        using var stream = new FileStream(Path.Combine(_output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(value.ToJsonString());
    }

    /// <summary>Publishes one asynchronous retirement operation while the native panels remain mounted.</summary>
    /// <returns>The common device-drain and ordered release task.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null) return new ValueTask(_disposal);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = DisposeObservedAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Drains both actual queues before releasing renderers, surfaces, leases and devices.</summary>
    /// <param name="completion">The already-published cleanup completion.</param>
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
            foreach (var graphics in new[] { _graphics, _foreignGraphics })
                if (graphics.Device is { } device && device.EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                    throw new InvalidOperationException("Public recording probe cannot prove device retirement.", failure);
            _cleanup.Dispose();
            Require(_graphics.LeaseCount == 0 && _foreignGraphics.LeaseCount == 0,
                "all public sample pipelines, native surfaces and graphics leases retire without leaks");
            _cancellation.Dispose();
            _disposed = true;
            WriteJson("recording-cleanup.json", State);
            completion.TrySetResult();
        }
        catch (Exception error) { completion.TrySetException(error); }
    }
}
