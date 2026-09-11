using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Exercises source and observer ownership through one explicit probe owner.</summary>
internal sealed class SceneViewProbeOwnership
{
    private readonly SceneViewProbe _probe;

    /// <summary>Borrows the explicit owner without acquiring another native or source lifetime.</summary>
    /// <param name="probe">Existing window-owned probe context.</param>
    internal SceneViewProbeOwnership(SceneViewProbe probe) => _probe = probe;

    /// <summary>Runs nonthrowing native callback/source cases separately from projection-throw experiments.</summary>
    /// <param name="holder">Actual secondary view slot.</param>
    internal async Task RunAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        var canceled = _probe.NewToken(); canceled.Cancel();
        var skipped = _probe.NewSource("pre-canceled");
        _probe.Require(!await _probe.OpenAsync(view, skipped, canceled.Token) && skipped.Acquisitions == 0,
            "pre-canceled actual source request never invokes its factory");

        view.Visibility = Visibility.Collapsed;
        var hidden = _probe.NewSource("initially-hidden");
        _probe.Require(await _probe.OpenAsync(view, hidden), "initially hidden source attaches without presentation");
        _probe.Require(view.Snapshot.PresentedRevision == 0 && !view.Play(0, 1),
            "initially hidden control has no acknowledged frame and rejects Play");
        view.Visibility = Visibility.Visible;
        await _probe.SizeAsync(view, 256);
        await _probe.PresentedAsync(view, hidden);
        _probe.Require(!view.Snapshot.IsPlaying && hidden.Acquisitions == 1, "show wakes initially hidden source without autoplay or reacquisition");

        var slow = _probe.NewSource("late-factory-a", holdAcquisition: true);
        var late = _probe.OpenAsync(view, slow);
        await _probe.WaitAsync(() => slow.Acquisitions == 1, "A actual factory entered");
        var next = _probe.NewSource("late-factory-b");
        var replacement = _probe.OpenAsync(view, next);
        _probe.Require(!late.IsCompleted && !replacement.IsCompleted && next.Acquisitions == 0,
            "replacement actually drains the previous held factory before acquiring B");
        slow.ReleaseAcquisition();
        _probe.Require(!await late && await replacement && slow.Releases == 1 && slow.Released && slow.AcquisitionToken.IsCancellationRequested,
            "late canceled A retires once and cannot mount over B");
        await _probe.SizeAsync(view, 256); await _probe.PresentedAsync(view, next);

        var a = _probe.NewSource("queued-cancel-a");
        var token = _probe.NewToken();
        _probe.Require(await _probe.OpenAsync(view, a, token.Token), "queued cancellation source attached");
        await _probe.PresentedAsync(view, a);
        var aIdentity = view.Snapshot.RequestIdentity;
        token.Cancel();
        var b = _probe.NewSource("queued-cancel-b");
        var bOpen = _probe.OpenAsync(view, b); // No dispatcher yield between cancellation enqueue and new identity.
        _probe.Require(view.Snapshot.RequestIdentity > aIdentity, "B identity published before queued A cancellation can run");
        _probe.Require(await bOpen, "B survives queued stale cancellation");
        await _probe.PresentedAsync(view, b);
        _probe.Require(!ReferenceEquals(a.Document, b.Document) && a.Document!.Name == b.Document!.Name && a.Released,
            "exact new document survives despite equal labels and stale cancellation");

        await LateCleanupAsync(view);
        await MountReplacementAsync(holder);
        await ObserverCasesAsync(holder);
        _probe.Capture(_probe.Main, "healthy-after-ownership", "small-a");
    }

    /// <summary>Lets B actually present while automatically cleared A's source cleanup is still pending, then fails only A.</summary>
    /// <param name="view">The actual public view whose canceled source clears itself.</param>
    private async Task LateCleanupAsync(NativeSceneView view)
    {
        var failure = new InvalidOperationException("Expected old-A source cleanup failure.");
        var a = _probe.NewSource("late-cleanup-a", holdRelease: true, failure: failure);
        var token = _probe.NewToken();
        _probe.Require(await _probe.OpenAsync(view, a, token.Token), "late cleanup A attached");
        await _probe.PresentedAsync(view, a);
        var oldIdentity = view.Snapshot.RequestIdentity;
        token.Cancel();
        await _probe.WaitAsync(() => a.ReleaseEntered.IsCompleted && view.Snapshot.State == NativeSceneViewState.Empty,
            "automatic cancellation clear entered held source disposal");
        var pending = SceneViewProbeBackground.Capture(view, oldIdentity);
        _probe.Track(pending.Clear); _probe.Track(pending.Observer);
        _probe.Trace.Write("background-observer-bound", new JsonObject { ["request"] = oldIdentity,
            ["clearTask"] = pending.Clear.Id, ["observerTask"] = pending.Observer.Id,
            ["observerType"] = pending.Observer.GetType().FullName });
        var b = _probe.NewSource("late-cleanup-b");
        _probe.Require(await _probe.OpenAsync(view, b), "B opens after A current selection cleared");
        await _probe.PresentedAsync(view, b);
        _probe.Require(view.Seek(0, 1), "B exact endpoint prepared before old cleanup failure");
        _probe.Capture(view, "b-before-old-failure", "small-b");
        var before = view.Snapshot;
        var observerErrors = new List<Exception>();
        var delivered = 0;
        EventHandler observer = (sender, _) =>
        {
            try
            {
                var value = view.Snapshot;
                delivered++;
                if (!ReferenceEquals(sender, view) || value.Failure is not null || value.RequestIdentity != before.RequestIdentity ||
                    !ReferenceEquals(value.Document, b.Document) || value.SampleRevision != before.SampleRevision)
                    observerErrors.Add(new InvalidOperationException("B observer saw a transient stale-source failure or identity."));
            }
            catch (Exception observerFailure) { observerErrors.Add(observerFailure); }
        };
        view.StateChanged += observer;
        try
        {
            a.ReleaseDisposal();
            await _probe.ExpectFailureAsync(pending.Clear, "exact old-A automatic Clear faults after actual source drain");
            await pending.Observer;
            _probe.Require(pending.Observer.IsCompletedSuccessfully, "actual old-A background failure handler completed");
            var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _probe.Require(view.DispatcherQueue.TryEnqueue(() => barrier.SetResult()), "post-handler UI barrier queued");
            await barrier.Task;
            var after = view.Snapshot;
            _probe.Require(delivered > 0 && observerErrors.Count == 0 && after.State == NativeSceneViewState.Presented && after.Failure is null &&
                after.RequestIdentity == before.RequestIdentity && ReferenceEquals(after.Document, b.Document) &&
                after.SampleRevision == before.SampleRevision && after.RetainedCleanupFailures > 0 && a.Releases == 1 && !a.Released,
                "completed late A handler and every B observer retain exact healthy B");
            _probe.Trace.Write("background-observer-completed", new JsonObject { ["request"] = oldIdentity,
                ["clearTask"] = pending.Clear.Id, ["observerTask"] = pending.Observer.Id, ["notifications"] = delivered,
                ["observerErrors"] = observerErrors.Count, ["observerCompleted"] = pending.Observer.IsCompletedSuccessfully });
            _probe.Capture(view, "b-after-old-failure", "small-b");
        }
        finally { view.StateChanged -= observer; a.ReleaseDisposal(); }
    }

    /// <summary>Starts a new actual source from the native Content property callback while the old mount is still executing.</summary>
    /// <param name="holder">Actual slot for a fresh isolated view.</param>
    private async Task MountReplacementAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        var a = _probe.NewSource("mount-reentry-a");
        var b = _probe.NewSource("mount-reentry-b");
        Task<bool>? nested = null;
        Exception? callbackFailure = null;
        var entered = false;
        var registration = view.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (_, _) =>
        {
            if (entered || view.Content is not NativeViewport) return;
            entered = true;
            try { nested = _probe.OpenAsync(view, b); }
            catch (Exception failure) { callbackFailure = failure; }
        });
        try
        {
            var original = _probe.OpenAsync(view, a);
            _probe.Require(!await original, "superseded mount returns false after real property callback");
            _probe.Require(entered && callbackFailure is null && nested is not null, "actual Content property callback starts tracked B");
            _probe.Require(await nested!, "nested current source attaches");
            await _probe.SizeAsync(view, 256); await _probe.PresentedAsync(view, b);
            _probe.Require(a.Released && a.Releases == 1 && b.Acquisitions == 1, "reentrant old source retires once");
        }
        finally { view.UnregisterPropertyChangedCallback(ContentControl.ContentProperty, registration); }
    }

    /// <summary>Records contained observer actions, then asserts outside the production event boundary.</summary>
    /// <param name="holder">Actual independent view slot.</param>
    private async Task ObserverCasesAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        var source = _probe.NewSource("observer-source");
        _probe.Require(await _probe.OpenAsync(view, source), "observer source attached");
        await _probe.SizeAsync(view, 256); await _probe.PresentedAsync(view, source);
        var marker = new InvalidOperationException("Expected contained state observer exception.");
        var entered = false;
        var second = false;
        Exception? observationFailure = null;
        Task? clear = null;
        EventHandler first = (_, _) =>
        {
            if (entered) return;
            entered = true;
            try { clear = view.ClearAsync(); _probe.Track(clear); }
            catch (Exception failure) { observationFailure = failure; }
            _probe.Trace.Write("observer-throw", new JsonObject { ["error"] = marker.ToString(), ["entered"] = true });
            throw marker;
        };
        EventHandler later = (_, _) =>
        {
            try { _ = view.Snapshot; second = entered; }
            catch (Exception failure) { observationFailure = failure; }
        };
        view.StateChanged += first;
        view.StateChanged += later;
        try
        {
            view.SetAppearance(SceneViewProbe.Appearance(.25f));
            await _probe.WaitAsync(() => second, "second actual observer runs after first observer throws");
            _probe.Require(entered && observationFailure is null && clear is not null, "contained callbacks record success without swallowed assertions");
            await clear!;
            _probe.Require(view.Snapshot.State == NativeSceneViewState.Empty && source.Released,
                "observer source reentry remains current and releases actual source");
        }
        finally { view.StateChanged -= first; view.StateChanged -= later; }
    }

}
