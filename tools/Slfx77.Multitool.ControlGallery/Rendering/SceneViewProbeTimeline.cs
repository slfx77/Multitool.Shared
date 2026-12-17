using System.Numerics;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Checks independent clip timing and borrowed transport lifetime through actual native presentation.</summary>
/// <remarks>This adds lifecycle and retained-pose evidence; the existing frozen pixel oracle remains unchanged.</remarks>
internal sealed class SceneViewProbeTimeline
{
    private readonly SceneViewProbe _probe;

    /// <summary>Borrows the existing window owner, assertion recorder and bounded UI waits.</summary>
    /// <param name="probe">The owner that retains every created view, source and native lease through shutdown.</param>
    internal SceneViewProbeTimeline(SceneViewProbe probe) => _probe = probe;

    /// <summary>Runs two valid loop intervals, transport commands, departure and stale-source rejection.</summary>
    /// <param name="holder">Actual separate visual slot, leaving the original pixel-oracle source intact.</param>
    internal async Task RunAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        var source = _probe.NewSource("timeline-a", documentFactory: CreateDocument);
        var lifetime = _probe.NewToken();
        _probe.Require(await _probe.OpenAsync(view, source, lifetime.Token), "timeline source attaches through actual preparation");
        await _probe.SizeAsync(view, 256);
        await _probe.PresentedAsync(view, source);
        var identity = view.Snapshot.RequestIdentity;
        var timeline = new SceneAnimationTimeline(source.Document!, [new(0, 1, loop: true), new(1, 2, loop: true)]);
        var revision = view.Snapshot.SampleRevision;
        _probe.Require(view.SeekTimeline(timeline, 2.5), "public timeline seek accepts two independently looping clips");
        _probe.Require(view.Snapshot.PresentedRevision == 0 && view.Snapshot.SampleRevision > revision &&
            ReferenceEquals(view.Snapshot.AnimationTimeline, timeline) && view.Snapshot.PresentationTimeSeconds == 2.5 &&
            view.Snapshot.ClipIndex is null && view.Snapshot.Position == 0,
            "timeline seek publishes global time and invalidates the previous acknowledged pose");
        await _probe.PresentedAsync(view, source);
        RequirePose(view, .25f, .25f, "global 2.5 samples both local half-second poses");
        var capture = view.CaptureState();
        _probe.Require(capture.PresentationTimeSeconds == 2.5 && capture.ClipIndex is null && capture.ClipTimeSeconds == 0 &&
            capture.AnimationLayers is { Count: 2 } layers && layers[0] == new SceneAnimationLayer(0, .5f) &&
            layers[1] == new SceneAnimationLayer(1, .5f), "acknowledged capture retains both original clip identities and local times");

        using var transport = new NativeScenePlaybackSession(view, identity, source.Document!, 0, timeline, lifetime.Token);
        _probe.Require(transport.Snapshot.Duration is null && transport.Snapshot.Position == TimeSpan.FromSeconds(2.5) &&
            transport.Snapshot.Capabilities.HasFlag(PlaybackCapabilities.Seek),
            "timeline transport exposes seek and global position without an aggregate duration");
        await transport.SeekAsync(TimeSpan.FromSeconds(1.5));
        await _probe.PresentedAsync(view, source);
        RequirePose(view, .25f, .75f, "global 1.5 preserves the second clip beyond the first clip endpoint");
        _probe.Require(capture.PresentationTimeSeconds == 2.5 && capture.AnimationLayers![0].TimeSeconds == .5f &&
            capture.AnimationLayers[1].TimeSeconds == .5f, "later native sampling cannot mutate previously copied capture layers");

        await RequireAdvancingAsync(view, transport);
        await transport.PauseAsync();
        var paused = view.Snapshot.PresentationTimeSeconds;
        var playback = SceneViewProbeCapture.Playback(view);
        var frames = playback.PresentedFrames;
        SceneViewProbeCapture.Viewport(view).Invalidate();
        await _probe.WaitAsync(() => playback.PresentedFrames > frames, "actual paused timeline redraw");
        _probe.Require(!view.Snapshot.IsPlaying && view.Snapshot.PresentationTimeSeconds == paused &&
            transport.Snapshot.State == PlaybackState.Paused,
            "timeline pause retains its committed global time through actual redraw");
        await RequireAdvancingAsync(view, transport);
        await transport.StopAsync();
        _probe.Require(!view.Snapshot.IsPlaying && view.Snapshot.PresentationTimeSeconds == 0 &&
            ReferenceEquals(view.Snapshot.AnimationTimeline, timeline) && transport.Snapshot.State == PlaybackState.Stopped,
            "timeline transport Stop resets global time while retaining both clip policies");
        await _probe.PresentedAsync(view, source);
        RequirePose(view, 0, 0, "timeline Stop restores both authored start poses without accumulation");

        await transport.SeekAsync(TimeSpan.FromSeconds(2.5));
        await _probe.PresentedAsync(view, source);
        await RequireDepartureAsync(view, source, timeline, "paused");
        await RequireAdvancingAsync(view, transport);
        await RequireDepartureAsync(view, source, timeline, "playing");
        _probe.Require(source.Acquisitions == 1 && source.Releases == 0 && view.Snapshot.RequestIdentity == identity,
            "timeline seeks, transport commands and visibility retain the exact source lease");

        await RequireAdvancingAsync(view, transport);
        await RequireReplacementAsync(view, source, transport, timeline);
    }

    /// <summary>Observes real composition-driven advancement from the current global position without manufacturing timestamps.</summary>
    /// <param name="view">Actual currently visible timeline view.</param>
    /// <param name="transport">Borrowed command adapter for that exact timeline and request.</param>
    private async Task RequireAdvancingAsync(NativeSceneView view, NativeScenePlaybackSession transport)
    {
        var prior = view.Snapshot;
        await transport.PlayAsync();
        _probe.Require(view.Snapshot.IsPlaying && view.Snapshot.PresentationTimeSeconds == prior.PresentationTimeSeconds,
            "timeline Play resumes the committed global position before composition advances");
        await _probe.WaitAsync(() => view.Snapshot.State == NativeSceneViewState.Presented && view.Snapshot.IsPlaying &&
            view.Snapshot.PresentedRevision >= prior.SampleRevision + 2 &&
            view.Snapshot.PresentationTimeSeconds > prior.PresentationTimeSeconds, "two actual advancing timeline presentations");
        _probe.Require(ReferenceEquals(view.Snapshot.AnimationTimeline, transport.Timeline) &&
            view.Snapshot.PlaybackIntervalEndSeconds is null && view.Snapshot.PlaybackLoop is null,
            "natural timeline playback keeps independent intervals and one unbounded clock");
    }

    /// <summary>Hides and reactivates the actual preview, requiring both paused and playing timelines to reset without reacquisition.</summary>
    /// <param name="view">Visible view with a positive committed global time.</param>
    /// <param name="source">Exact retained source owner.</param>
    /// <param name="timeline">Selected immutable policy that must survive preview departure.</param>
    /// <param name="phase">Paused or playing case label used by the evidence recorder.</param>
    private async Task RequireDepartureAsync(NativeSceneView view, SceneViewProbeSource source,
        SceneAnimationTimeline timeline, string phase)
    {
        _probe.Require(view.Snapshot.PresentationTimeSeconds > 0, phase + " timeline has positive time before departure");
        view.Visibility = Visibility.Collapsed;
        await _probe.WaitAsync(() => !view.Snapshot.IsPlaying && view.Snapshot.PresentationTimeSeconds == 0,
            phase + " timeline preview departure resets global time");
        view.Visibility = Visibility.Visible;
        await _probe.PresentedAsync(view, source);
        _probe.Require(!view.Snapshot.IsPlaying && view.Snapshot.PresentationTimeSeconds == 0 &&
            ReferenceEquals(view.Snapshot.AnimationTimeline, timeline), phase + " timeline reactivation preserves policy without autoplay");
        RequirePose(view, 0, 0, phase + " timeline departure presents both start poses");
    }

    /// <summary>Replaces the real source, then checks that stale public commands cannot affect the new native request.</summary>
    /// <param name="view">View whose retained source will be replaced.</param>
    /// <param name="source">Old tracked owner expected to retire exactly once.</param>
    /// <param name="transport">Old borrowed transport that must reject all subsequent playback mutation.</param>
    /// <param name="timeline">Old exact-document policy that must not bind by duplicate labels.</param>
    private async Task RequireReplacementAsync(NativeSceneView view, SceneViewProbeSource source,
        NativeScenePlaybackSession transport, SceneAnimationTimeline timeline)
    {
        // Acquisition uses a temporary preparation token, unlinked after adoption. Observe the
        // renderer's retained request token to check cancellation of an already adopted source.
        var requestToken = SceneBufferProbeReadback.Field<CancellationToken>(
            SceneViewProbeCapture.Playback(view), "_sourceCancellation");
        _probe.Require(requestToken.CanBeCanceled && !requestToken.IsCancellationRequested,
            "adopted timeline retains a live request cancellation token");
        var replacement = _probe.NewSource("timeline-b", documentFactory: CreateDocument);
        _probe.Require(await _probe.OpenAsync(view, replacement), "timeline replacement attaches a fresh same-label document");
        await _probe.PresentedAsync(view, replacement);
        _probe.Require(requestToken.IsCancellationRequested, "timeline replacement cancels the adopted renderer request");
        _probe.Require(source.Acquisitions == 1 && source.Releases == 1 && source.Released &&
            replacement.Acquisitions == 1 && replacement.Releases == 0 &&
            !ReferenceEquals(source.Document, replacement.Document) && source.Document!.Name == replacement.Document!.Name,
            "timeline replacement retires the old exact source once despite duplicate document names");
        var current = view.Snapshot;
        var canceled = false;
        try { await transport.SeekAsync(TimeSpan.FromSeconds(9)); }
        catch (OperationCanceledException) { canceled = true; }
        _probe.Require(canceled, "old timeline transport rejects seeking after source replacement");
        canceled = false;
        try { await transport.StopAsync(); }
        catch (OperationCanceledException) { canceled = true; }
        _probe.Require(canceled, "old timeline transport rejects Stop even while the replacement is already stopped");
        var rejected = false;
        try { view.SeekTimeline(timeline, 9); }
        catch (ArgumentException) { rejected = true; }
        _probe.Require(rejected, "old exact-document timeline cannot select the replacement source");
        transport.Dispose();
        _probe.Require(view.Snapshot.RequestIdentity == current.RequestIdentity &&
            view.Snapshot.SampleRevision == current.SampleRevision && view.Snapshot.PresentedRevision == current.PresentedRevision &&
            view.Snapshot.AnimationTimeline is null && !view.Snapshot.IsPlaying && replacement.Releases == 0,
            "stale commands and transport disposal leave the replacement view and its source untouched");
    }

    /// <summary>Checks actual retained renderer pose and paired normals against independently specified fixture translations.</summary>
    /// <param name="view">The exact presented view whose native renderer owns the sampled buffers.</param>
    /// <param name="firstX">Expected first-node translation from its one-second linear channel.</param>
    /// <param name="secondX">Expected second-node translation from its two-second linear channel.</param>
    /// <param name="name">Stable assertion identity.</param>
    private void RequirePose(NativeSceneView view, float firstX, float secondX, string name)
    {
        var renderer = SceneBufferProbeReadback.Field<SceneRenderer>(SceneViewProbeCapture.Playback(view), "_renderer");
        var samples = SceneBufferProbeReadback.Field<SceneSampleWorkspace>(renderer, "_samples");
        var snapshot = view.Snapshot;
        _probe.Require(ReferenceEquals(samples.Document, snapshot.Document) && samples.Revision == snapshot.PresentedRevision &&
            snapshot.SampleRevision == snapshot.PresentedRevision && samples.Normals.PoseVersion == samples.Pose.Version &&
            samples.Pose.Instances.Count == 2 && samples.Pose.WorldMatrices.Span[0].Translation == new Vector3(firstX, -.25f, 0) &&
            samples.Pose.WorldMatrices.Span[1].Translation == new Vector3(secondX, .25f, 0), name);
        _probe.Trace.Write("timeline-pose", new JsonObject
        {
            ["name"] = name, ["request"] = snapshot.RequestIdentity, ["revision"] = snapshot.SampleRevision,
            ["presentedRevision"] = snapshot.PresentedRevision, ["globalSeconds"] = snapshot.PresentationTimeSeconds,
            ["firstX"] = samples.Pose.WorldMatrices.Span[0].Translation.X,
            ["secondX"] = samples.Pose.WorldMatrices.Span[1].Translation.X
        });
    }

    /// <summary>Creates two duplicate-labeled rigid placements with valid, disjoint one-second and two-second translation channels.</summary>
    /// <returns>A fresh immutable two-triangle scene with no textures, external assets or deliberately overflowing animation.</returns>
    private static ModelDocument CreateDocument()
    {
        var vertices = new[] { new Vector3(-.125f, -.125f, 0), new Vector3(.125f, -.125f, 0), new Vector3(0, .125f, 0) }
            .Select(position => new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero));
        return new ModelDocument("timeline-native-probe", "same",
            [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", new SceneTrs(new Vector3(0, -.25f, 0), Quaternion.Identity, Vector3.One), meshIndex: 0),
             new SceneNode("same", new SceneTrs(new Vector3(0, .25f, 0), Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("same", [new ScenePrimitive("same", vertices, [0, 1, 2], materialIndex: 0)])],
            materials: [new SceneMaterial("same", Vector4.One, doubleSided: true, unlit: true)],
            animations:
            [new SceneAnimation("same", [], durationSeconds: 1, transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, -.25f, 0, .5f, -.25f, 0])]),
             new SceneAnimation("same", [], durationSeconds: 2, transformTracks:
                [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 2], [0, .25f, 0, 1, .25f, 0])])]);
    }
}
