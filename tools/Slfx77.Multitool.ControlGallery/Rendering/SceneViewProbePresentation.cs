using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Exercises public playback, camera and departure using one explicit probe owner.</summary>
internal sealed class SceneViewProbePresentation
{
    private readonly SceneViewProbe _probe;

    /// <summary>Borrows the explicit owner without acquiring another native or source lifetime.</summary>
    /// <param name="probe">Existing window-owned probe context.</param>
    internal SceneViewProbePresentation(SceneViewProbe probe) => _probe = probe;

    /// <summary>Checks controlled endpoints separately from real composition-driven playback and native visibility transitions.</summary>
    /// <param name="holder">Actual visual parent used for genuine unload/remount.</param>
    /// <param name="source">Exact retained main source owner.</param>
    internal async Task RunAsync(Border holder, SceneViewProbeSource source)
    {
        var view = _probe.Main;
        var identity = view.Snapshot.RequestIdentity;
        var viewport = SceneViewProbeCapture.Viewport(view);
        var playback = SceneViewProbeCapture.Playback(view);
        var session = viewport.Session!;
        var lease = session.Graphics;
        var revision = view.Snapshot.SampleRevision;
        _probe.Require(view.Seek(0, 1), "exact public seek to original clip zero endpoint");
        _probe.Require(view.Snapshot.PresentedRevision == 0 && view.Snapshot.SampleRevision > revision, "successful seek invalidates exact previous frame proof");
        _probe.Capture(view, "seek-b", "small-b");
        _probe.Require(view.Snapshot.Position == 1 && view.Snapshot.ClipIndex == 0, "seek publishes exact clip/time");
        _probe.Require(view.SampleRest(), "public rest sample succeeds");
        _probe.Capture(view, "rest", "small-rest");
        _probe.Require(view.Snapshot.ClipIndex is null && view.Snapshot.Position == 0, "rest clears clip identity and time");

        _probe.Require(view.Play(0, 1), "public nonloop Play starts the actual interval");
        _probe.Capture(view, "play-end", "small-b", SceneViewProbeCapture.BoundaryTimestamp(view, 1));
        _probe.Require(view.Snapshot.Position == 1 && !view.Snapshot.IsPlaying, "real control endpoint sample stops clock at one second");
        _probe.Require(view.Play(0, 1), "public replay from end starts");
        view.Pause();
        _probe.Require(view.Snapshot.Position == 0 && !view.Snapshot.IsPlaying, "public replay first samples zero and Pause retains it");
        _probe.Capture(view, "replay", "small-rest");
        _probe.Require(view.Play(0, 1, true), "public loop Play starts");
        _probe.Capture(view, "loop-periods", "small-rest", SceneViewProbeCapture.BoundaryTimestamp(view, 2));
        _probe.Require(view.Snapshot.Position == 0 && !view.Snapshot.IsPlaying, "whole loop periods sample zero before synchronous capture pause");

        revision = view.Snapshot.SampleRevision;
        var priorPresented = view.Snapshot.PresentedRevision;
        _probe.Require(!view.Seek(1, 1), "actual arithmetic-overflow clip is rejected");
        _probe.Require(view.Snapshot.SampleRevision == revision && view.Snapshot.PresentedRevision == priorPresented &&
            view.Snapshot.Position == 0 && view.Snapshot.Failure is ArithmeticException,
            "failed paired sample preserves active revision position and acknowledged frame");
        _probe.Capture(view, "failed-sample", "small-failure");
        _probe.Require(view.SampleRest() && view.Snapshot.Failure is null, "valid rest recovers after actual sample failure");

        await StartNaturalAsync(view);
        var beforeResize = view.Snapshot;
        await _probe.SizeAsync(view, 512);
        await _probe.WaitAsync(() => view.Snapshot.IsPlaying && view.Snapshot.Position > beforeResize.Position &&
            view.Snapshot.PresentedCamera?.AspectRatio == 4, "actual playback continues across native resize");
        _probe.Require(view.Snapshot.RequestIdentity == identity && ReferenceEquals(playback, SceneViewProbeCapture.Playback(view)),
            "resize preserves actual source and playback owners");
        view.Pause();
        var paused = view.Snapshot.Position;
        var frames = playback.PresentedFrames;
        viewport.Invalidate();
        await _probe.WaitAsync(() => playback.PresentedFrames > frames, "actual paused redraw");
        _probe.Require(view.Snapshot.Position == paused && !view.Snapshot.IsPlaying, "actual redraw after public Pause does not sample advancing time");
        _probe.Require(view.SampleRest(), "rest after natural playback");
        await _probe.SizeAsync(view, 256);

        view.SetAppearance(SceneViewProbe.Appearance(.25f));
        _probe.Require(view.Snapshot.PresentedRevision == 0 && view.Snapshot.PresentedCamera is null, "camera update invalidates previous camera/frame proof");
        _probe.Capture(view, "eye", "small-eye");
        await _probe.SizeAsync(view, 512);
        _probe.Capture(view, "wide", "small-wide");
        view.SetAppearance(SceneViewProbe.Appearance());
        await _probe.SizeAsync(view, 256);
        _probe.Capture(view, "restored", "small-restored");

        await StartNaturalAsync(view);
        _probe.Require(view.Snapshot.Position > 0 && view.Snapshot.IsPlaying, "actual positive playing frame precedes hide");
        view.Visibility = Visibility.Collapsed;
        await _probe.WaitAsync(() => !view.Snapshot.IsPlaying && view.Snapshot.Position == 0, "hidden source stops and resets");
        view.Visibility = Visibility.Visible;
        await _probe.PresentedAsync(view, source);
        _probe.Require(!view.Snapshot.IsPlaying && view.Snapshot.Position == 0 && view.Snapshot.RequestIdentity == identity,
            "visibility activation redraws exact source without autoplay");
        _probe.Capture(view, "hide-show", "small-remount");

        await StartNaturalAsync(view);
        var oldSurface = session.Surface;
        holder.Child = null;
        await _probe.WaitAsync(() => !view.Snapshot.IsPlaying && view.Snapshot.Position == 0 && session.Surface is null,
            "actual playing source unload stops and releases only surface");
        _probe.Require(ReferenceEquals(session.Graphics, lease) && ReferenceEquals(playback, SceneViewProbeCapture.Playback(view)),
            "unload retains exact backend and graphics lease");
        holder.Child = view;
        await _probe.PresentedAsync(view, source);
        _probe.Require(!view.Snapshot.IsPlaying && view.Snapshot.RequestIdentity == identity && !ReferenceEquals(oldSurface, session.Surface),
            "real remount replaces surface and preserves stopped source identity");
        _probe.Capture(view, "remount", "small-remount");
        _probe.Require(source.Acquisitions == 1 && source.Releases == 0, "camera navigation and playback never reacquire source");
    }

    /// <summary>Observes at least two actual advancing presented revisions from normal WinUI composition callbacks.</summary>
    /// <param name="view">Active visible actual control.</param>
    private async Task StartNaturalAsync(NativeSceneView view)
    {
        _probe.Require(view.Seek(0, 0), "natural playback resets through public exact seek");
        var revision = view.Snapshot.SampleRevision;
        _probe.Require(view.Play(0, 9), "natural playback uses explicit authored nine-second interval");
        await _probe.WaitAsync(() => view.Snapshot.State == NativeSceneViewState.Presented && view.Snapshot.IsPlaying &&
            view.Snapshot.SampleRevision >= revision + 2 && view.Snapshot.Position > 0, "two actual advancing composition frames");
        var first = view.Snapshot;
        await _probe.WaitAsync(() => view.Snapshot.PresentedRevision > first.PresentedRevision && view.Snapshot.Position > first.Position,
            "actual natural clock position progression");
        _probe.Require(view.Snapshot.IsPlaying, "natural progression retains explicit play intent");
    }
}
