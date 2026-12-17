using System.Numerics;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Checks candidate preparation against a mounted native view without replacing its current source prematurely.</summary>
internal sealed class SceneViewProbeStagedPreparation
{
    private readonly SceneViewProbe _probe;

    /// <summary>Borrows the existing probe's graphics, source registration and final operation drain.</summary>
    /// <param name="probe">The registered window owner; no second graphics or source owner is created.</param>
    internal SceneViewProbeStagedPreparation(SceneViewProbe probe) => _probe = probe;

    /// <summary>Exercises actual candidate factories, admission, retirement and adoption before the original failure cases.</summary>
    /// <param name="holder">The mounted secondary slot, independent of the frozen main-scene captures.</param>
    internal async Task RunAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        var original = _probe.NewSource("staged-current");
        _probe.Require(await _probe.OpenAsync(view, original), "staged baseline source attaches");
        await _probe.SizeAsync(view, 256);
        await _probe.PresentedAsync(view, original);
        view.SetAppearance(SceneViewProbe.Appearance(.25f));
        await _probe.WaitAsync(() => view.Snapshot.PresentedCamera?.Pose.Position == new Vector3(.25f, 0, 2),
            "staged baseline camera naturally presents");

        await PrepareAndAbortAsync(view);
        await RejectCapabilityAsync(view);
        await RejectFactoryAsync(view);
        await SupersedePendingAsync(view);
        await CancelPendingAsync(view);
        await RetainCleanupFailureAsync(view);
        await ClearPendingAsync(view, original);
        await ReplacePendingAsync(view);
        await CommitAfterCurrentCancellationAsync(view);

        var clear = view.ClearAsync(); _probe.Track(clear);
        await clear;
        _probe.Require(view.Snapshot.State == NativeSceneViewState.Empty,
            "staged checks clear their native scene before the original preparation cases");
    }

    /// <summary>Checks pending and ready candidates, literal selected geometry bounds, and explicit retirement before adoption.</summary>
    /// <param name="view">Actual mounted view with a healthy current source and nondefault camera.</param>
    private async Task PrepareAndAbortAsync(NativeSceneView view)
    {
        var before = view.Snapshot;
        var content = view.Content;
        var native = NativeCounts();
        var source = _probe.NewSource("staged-held-abort", holdAcquisition: true);
        var operation = Prepare(view, source);
        await _probe.WaitAsync(() => source.Acquisitions == 1, "staged held factory entered");
        RequireUnchanged(view, before, content, "while the candidate factory is held");
        _probe.Require(!operation.IsCompleted && NativeCounts() == native,
            "pending candidate allocates no viewport, native session or graphics lease");
        source.ReleaseAcquisition();
        var request = await RequirePreparedAsync(operation, "held candidate");
        var prepared = request.Prepared!;
        var samples = prepared.Samples;
        var pose = samples.Pose;
        var version = pose.Version;
        var bounds = request.MeasurePreviewBounds(CancellationToken.None);
        var again = request.MeasurePreviewBounds(CancellationToken.None);
        _probe.Require(bounds is not null && again is not null &&
            bounds.Minimum == new Vector3(-.375f, -.375f, 0) && bounds.Maximum == new Vector3(.125f, .75f, 0) &&
            again.Minimum == bounds.Minimum && again.Maximum == bounds.Maximum &&
            ReferenceEquals(request.Prepared, prepared) && ReferenceEquals(prepared.Samples, samples) &&
            ReferenceEquals(prepared.Samples.Pose, pose) &&
            pose.Version == version && source.Acquisitions == 1,
            "staged bounds use one prepared sample and exclude the unreferenced outlying vertex");
        RequireUnchanged(view, before, content, "after the candidate is prepared and measured");
        _probe.Require(request.Viewport is null && request.Playback is null && NativeCounts() == native,
            "ready staged candidate has no native renderer before commit");
        var abort = view.AbortPreparedAsync(request); _probe.Track(abort);
        await abort;
        _probe.Require(request.IsRetired && source.Releases == 1 && source.Released,
            "explicit staged abort drains its source exactly once");
        RequireUnchanged(view, before, content, "after explicit candidate abort");
    }

    /// <summary>Rejects an actual unsupported selected material while preserving the currently presented source.</summary>
    /// <param name="view">The actual healthy native control.</param>
    private async Task RejectCapabilityAsync(NativeSceneView view)
    {
        var before = view.Snapshot;
        var content = view.Content;
        var native = NativeCounts();
        var source = _probe.NewSource("staged-capability", documentFactory: UnsupportedMaterialDocument);
        var operation = Prepare(view, source);
        var failure = await FailureAsync(operation);
        _probe.Require(failure is NativeSceneCapabilityException { InnerException: NotSupportedException } &&
            failure.Message.Contains("fixture.staged-preparation", StringComparison.Ordinal) &&
            source.Acquisitions == 1 && source.Releases == 1 && source.Released && NativeCounts() == native,
            "actual selected material rejection is typed and drains its staged source without native allocation");
        _probe.Expect(failure);
        await _probe.ExpectFailureAsync(operation, "staged material capability rejection remains observable");
        RequireUnchanged(view, before, content, "after unsupported material rejection");
    }

    /// <summary>Ensures an adapter factory's own unsupported error is not relabeled as native material capability.</summary>
    /// <param name="view">The actual healthy native control.</param>
    private async Task RejectFactoryAsync(NativeSceneView view)
    {
        var before = view.Snapshot;
        var content = view.Content;
        var marker = new NotSupportedException("Expected staged adapter factory failure.");
        _probe.Expect(marker);
        var operation = view.PrepareReplacementAsync(_ => Task.FromException<NativeSceneInput>(marker), Preparation());
        _probe.Track(operation);
        var failure = await FailureAsync(operation);
        _probe.Require(ReferenceEquals(failure, marker), "staged adapter factory preserves its exact error identity");
        await _probe.ExpectFailureAsync(operation, "staged factory failure remains observable");
        RequireUnchanged(view, before, content, "after adapter factory failure");
    }

    /// <summary>Drains a held predecessor across two successive replacements before allowing the latest candidate to acquire.</summary>
    /// <param name="view">The actual healthy native control.</param>
    private async Task SupersedePendingAsync(NativeSceneView view)
    {
        var before = view.Snapshot;
        var content = view.Content;
        var first = _probe.NewSource("staged-superseded", holdAcquisition: true);
        var original = Prepare(view, first);
        await _probe.WaitAsync(() => first.Acquisitions == 1, "superseded candidate factory entered");
        var intermediate = _probe.NewSource("staged-intermediate");
        var waiting = Prepare(view, intermediate);
        var next = _probe.NewSource("staged-successor");
        var replacement = Prepare(view, next);
        _probe.Require(!original.IsCompleted && !waiting.IsCompleted && !replacement.IsCompleted &&
            first.AcquisitionToken.IsCancellationRequested && intermediate.Acquisitions == 0 && next.Acquisitions == 0,
            "third staged request cannot bypass the held source through an unstarted intermediate request");
        RequireUnchanged(view, before, content, "while superseding a held candidate twice");
        first.ReleaseAcquisition();
        _probe.Require(await original is null && first.Releases == 1 && first.Released,
            "late superseded candidate retires once and cannot become current");
        _probe.Require(await waiting is null && intermediate.Acquisitions == 0 && intermediate.Releases == 0,
            "superseded intermediate candidate never acquires a source while draining its predecessor");
        var request = await RequirePreparedAsync(replacement, "successor candidate");
        RequireUnchanged(view, before, content, "after preparing the successor candidate");
        var abort = view.AbortPreparedAsync(request); _probe.Track(abort);
        await abort;
        _probe.Require(next.Acquisitions == 1 && next.Releases == 1 && next.Released,
            "successor candidate also retains single acquisition and retirement");
    }

    /// <summary>Cancels a pending factory through its real source token without clearing an unrelated current view.</summary>
    /// <param name="view">The actual healthy native control.</param>
    private async Task CancelPendingAsync(NativeSceneView view)
    {
        var before = view.Snapshot;
        var content = view.Content;
        var token = _probe.NewToken();
        var source = _probe.NewSource("staged-canceled", holdAcquisition: true);
        var operation = Prepare(view, source, token.Token);
        await _probe.WaitAsync(() => source.Acquisitions == 1, "cancelable candidate factory entered");
        await token.CancelAsync();
        source.ReleaseAcquisition();
        _probe.Require(await operation is null && source.AcquisitionToken.IsCancellationRequested &&
            source.Releases == 1 && source.Released,
            "source cancellation drains its late staged input and returns no candidate");
        RequireUnchanged(view, before, content, "after pending source cancellation");
    }

    /// <summary>Keeps a failed candidate cleanup reachable without making the live source faulted.</summary>
    /// <param name="view">The actual healthy native control.</param>
    private async Task RetainCleanupFailureAsync(NativeSceneView view)
    {
        var before = view.Snapshot;
        var content = view.Content;
        var marker = new InvalidOperationException("Expected staged candidate cleanup failure.");
        var source = _probe.NewSource("staged-retained-cleanup", failure: marker);
        var request = await RequirePreparedAsync(Prepare(view, source), "cleanup-failure candidate");
        var abort = view.AbortPreparedAsync(request); _probe.Track(abort);
        await _probe.ExpectFailureAsync(abort, "staged abort reports its exact retained cleanup failure");
        var requests = SceneBufferProbeReadback.Field<HashSet<NativeSceneRequest>>(view.CameraController, "_requests");
        _probe.Require(requests.Contains(request) && request.IsRetiring && !request.IsRetired &&
            view.Snapshot.RetainedCleanupFailures > before.RetainedCleanupFailures &&
            source.Releases == 1 && !source.Released,
            "actual controller retains the failed staged request and source without claiming retirement");
        RequireUnchanged(view, before, content, "after retained candidate cleanup failure");
    }

    /// <summary>Clears current and transitive pending ownership while the oldest source factory remains in flight.</summary>
    /// <param name="view">The actual healthy native control.</param>
    /// <param name="current">The baseline source that must retire as part of this explicit clear.</param>
    private async Task ClearPendingAsync(NativeSceneView view, SceneViewProbeSource current)
    {
        var source = _probe.NewSource("staged-cleared", holdAcquisition: true);
        var operation = Prepare(view, source, CancellationToken.None);
        await _probe.WaitAsync(() => source.Acquisitions == 1, "clearable candidate factory entered");
        var intermediate = _probe.NewSource("staged-clear-intermediate");
        var waiting = Prepare(view, intermediate, CancellationToken.None);
        var latest = _probe.NewSource("staged-clear-latest");
        var replacement = Prepare(view, latest, CancellationToken.None);
        var clear = view.ClearAsync(); _probe.Track(clear);
        _probe.Require(view.Snapshot.State == NativeSceneViewState.Empty && !clear.IsCompleted &&
            intermediate.Acquisitions == 0 && latest.Acquisitions == 0,
            "explicit Clear removes selection but drains the oldest source through waiting candidate replacements");
        source.ReleaseAcquisition();
        _probe.Require(await operation is null && await waiting is null && await replacement is null,
            "every cleared candidate in the pending chain remains unadoptable");
        await clear;
        _probe.Require(source.Releases == 1 && source.Released && current.Releases == 1 && current.Released &&
            intermediate.Acquisitions == 0 && intermediate.Releases == 0 &&
            latest.Acquisitions == 0 && latest.Releases == 0 &&
            view.Content is null && view.Snapshot.State == NativeSceneViewState.Empty,
            "explicit Clear drains both current and pending sources exactly once");
    }

    /// <summary>Requires ordinary public replacement to drain staged predecessors before acquiring its own source.</summary>
    /// <param name="view">The same native control after explicit clear.</param>
    private async Task ReplacePendingAsync(NativeSceneView view)
    {
        var held = _probe.NewSource("staged-legacy-held", holdAcquisition: true);
        var original = Prepare(view, held);
        await _probe.WaitAsync(() => held.Acquisitions == 1, "legacy replacement's staged predecessor entered");
        var intermediate = _probe.NewSource("staged-legacy-intermediate");
        var waiting = Prepare(view, intermediate);
        var source = _probe.NewSource("staged-legacy-replacement");
        var replacement = _probe.OpenAsync(view, source);
        _probe.Require(!replacement.IsCompleted && source.Acquisitions == 0 && intermediate.Acquisitions == 0,
            "public Replace cannot acquire through an unstarted candidate while its oldest predecessor is held");
        held.ReleaseAcquisition();
        _probe.Require(await original is null && await waiting is null && held.Releases == 1 && held.Released &&
            intermediate.Acquisitions == 0 && intermediate.Releases == 0,
            "public Replace drains the complete staged chain without acquiring its superseded intermediate source");
        _probe.Require(await replacement && source.Acquisitions == 1 && source.Releases == 0,
            "public Replace acquires exactly once after staged predecessors drain");
        await _probe.SizeAsync(view, 256);
        await _probe.PresentedAsync(view, source);
    }

    /// <summary>Commits the prepared candidate after the previous source cancels, without reacquisition or resampling.</summary>
    /// <param name="view">The same native control after its earlier explicit clear.</param>
    private async Task CommitAfterCurrentCancellationAsync(NativeSceneView view)
    {
        var currentToken = _probe.NewToken();
        var current = _probe.NewSource("staged-current-cancel");
        _probe.Require(await _probe.OpenAsync(view, current, currentToken.Token), "cancelable staged baseline attaches");
        await _probe.SizeAsync(view, 256);
        await _probe.PresentedAsync(view, current);
        var source = _probe.NewSource("staged-committed", holdAcquisition: true);
        var operation = Prepare(view, source, CancellationToken.None);
        await _probe.WaitAsync(() => source.Acquisitions == 1, "commit candidate factory entered");
        await currentToken.CancelAsync();
        await _probe.WaitAsync(() => current.Released && view.Snapshot.State == NativeSceneViewState.Empty,
            "old source cancellation retires only the current scene");
        _probe.Require(!source.AcquisitionToken.IsCancellationRequested && !operation.IsCompleted,
            "old current-source cancellation does not cancel a newer staged candidate");
        source.ReleaseAcquisition();
        var request = await RequirePreparedAsync(operation, "commit candidate");
        var prepared = request.Prepared!;
        var samples = prepared.Samples;
        var version = samples.Revision;
        var commit = view.CommitPreparedAsync(request, SceneViewProbe.Appearance(), Limits());
        _probe.Track(commit);
        _probe.Require(await commit, "prepared candidate commits through the actual native controller");
        await _probe.SizeAsync(view, 256);
        await _probe.PresentedAsync(view, source);
        _probe.Require(view.Snapshot.RequestIdentity == request.Identity && ReferenceEquals(request.Prepared, prepared) &&
            ReferenceEquals(prepared.Samples, samples) &&
            view.Snapshot.SampleRevision == version && source.Acquisitions == 1 && source.Releases == 0,
            "successful staged commit presents the original prepared sample with one retained source acquisition");
    }

    /// <summary>Starts candidate preparation through the same controller used by the shared scene presenter.</summary>
    /// <param name="view">The actual mounted control.</param>
    /// <param name="source">Registered once-owned source fixture.</param>
    /// <param name="token">Optional source lifetime canceled by this probe.</param>
    /// <returns>The tracked production preparation task.</returns>
    private Task<NativeSceneRequest?> Prepare(NativeSceneView view, SceneViewProbeSource source,
        CancellationToken token = default)
    {
        var operation = view.PrepareReplacementAsync(source.AcquireAsync, Preparation(), token);
        _probe.Track(operation);
        return operation;
    }

    /// <summary>Requires a genuine prepared candidate rather than accepting cancellation as success.</summary>
    /// <param name="operation">Already tracked production task.</param>
    /// <param name="phase">Fixture identity used in the failure receipt.</param>
    /// <returns>The exact request retained by the actual controller.</returns>
    private async Task<NativeSceneRequest> RequirePreparedAsync(Task<NativeSceneRequest?> operation, string phase)
    {
        var request = await operation;
        _probe.Require(request?.Prepared is not null && !request.IsRetiring && !request.IsRetired,
            phase + " owns a complete prepared scene");
        return request!;
    }

    /// <summary>Checks source, current camera, sample and native host continuity without depending on event timing.</summary>
    /// <param name="view">Actual control being observed.</param>
    /// <param name="before">Snapshot of the healthy presented source.</param>
    /// <param name="content">Exact native host retained before candidate work.</param>
    /// <param name="phase">Preparation boundary being checked.</param>
    private void RequireUnchanged(NativeSceneView view, NativeSceneViewSnapshot before, object? content, string phase)
    {
        var after = view.Snapshot;
        _probe.Require(after.State == NativeSceneViewState.Presented && after.Failure is null &&
            after.RequestIdentity == before.RequestIdentity && ReferenceEquals(after.Document, before.Document) &&
            after.SampleRevision == before.SampleRevision && after.PresentedRevision == before.PresentedRevision &&
            after.PresentedCamera is not null && before.PresentedCamera is not null &&
            after.PresentedCamera.ViewProjection == before.PresentedCamera.ViewProjection && ReferenceEquals(view.Content, content),
            "current source and camera stay usable " + phase);
    }

    /// <summary>Snapshots actual native allocations for candidates that must remain CPU-only.</summary>
    /// <returns>Current device identity, active leases and historical native scene registrations.</returns>
    private (long Device, int Leases, int Sessions) NativeCounts() =>
        (_probe.NativeDeviceIdentity, _probe.NativeLeaseCount, _probe.NativeSessionCount);

    /// <summary>Returns positive bounded CPU budgets for the untextured analytic source.</summary>
    /// <returns>The same preparation policy used by the existing native lifecycle probe.</returns>
    private static NativeScenePreparationOptions Preparation() => new(64 * 1024 * 1024, 1024 * 1024, 0);

    /// <summary>Returns bounded native allocation limits for the existing analytic mesh.</summary>
    /// <returns>Explicit geometry, texture and depth limits for the same probe profile.</returns>
    private static NativeSceneLimits Limits() => new(64 * 1024 * 1024, 1024 * 1024, 16 * 1024 * 1024);

    /// <summary>Builds the accepted analytic geometry with one explicitly unresolved material preparation requirement.</summary>
    /// <returns>A structurally valid source that the actual native capability admission must reject.</returns>
    private static ModelDocument UnsupportedMaterialDocument()
    {
        var source = SceneAtomicProbeInputs.Create(false);
        var material = SceneMaterial.FromSource("pending staged material", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert, requiredPreparation: new SceneMaterialPreparationRequirement(
                "fixture.staged-preparation", "Source material preparation is intentionally incomplete.")));
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            materials: [material], animations: source.Animations);
    }

    /// <summary>Captures the real operation failure for type and identity checks without accepting a successful result.</summary>
    /// <param name="operation">The actual controller task already retained for shutdown.</param>
    /// <returns>The original exception graph.</returns>
    private static async Task<Exception> FailureAsync(Task operation)
    {
        try { await operation; }
        catch (Exception failure) { return failure; }
        throw new InvalidOperationException("The staged preparation unexpectedly completed without its required failure.");
    }
}
