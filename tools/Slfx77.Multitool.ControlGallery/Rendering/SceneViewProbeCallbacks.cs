using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Records actual native property callback propagation in its own process mode.</summary>
internal sealed class SceneViewProbeCallbacks
{
    private readonly SceneViewProbe _probe;

    /// <summary>Borrows the explicit owner without acquiring another native or source lifetime.</summary>
    /// <param name="probe">Existing window-owned probe context.</param>
    internal SceneViewProbeCallbacks(SceneViewProbe probe) => _probe = probe;
    /// <summary>Runs the actual throwing native callbacks in a separate explicit process mode without masking projection behavior.</summary>
    /// <param name="holder">Actual callback-test view slot.</param>
    internal async Task RunAsync(Border holder)
    {
        await ThrowingMountAsync(holder);
        await ThrowingDetachAsync(holder);
        _probe.Capture(_probe.Main, "healthy-after-callbacks", "small-a");
    }

    /// <summary>Exercises the current-retiring snapshot getter through an actual mount failure and a held source release.</summary>
    /// <param name="holder">Actual view slot.</param>
    private async Task ThrowingMountAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        var source = _probe.NewSource("throw-mount-source", holdRelease: true);
        var expected = new InvalidOperationException("Expected exact native mount callback failure.");
        _probe.Expect(expected);
        var entered = false;
        var registration = view.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (_, _) =>
        {
            if (entered || view.Content is not NativeViewport) return;
            entered = true;
            _probe.Trace.Write("native-property-throw", new JsonObject { ["phase"] = "mount", ["error"] = expected.ToString() });
            throw expected; // Actual projection behavior is deliberately not contained or translated by the fixture.
        });
        Task<bool>? opening = null;
        try
        {
            opening = _probe.OpenAsync(view, source);
            await _probe.WaitAsync(() => source.ReleaseEntered.IsCompleted, "mount callback failure reaches actual source retirement");
            var snapshot = view.Snapshot;
            var request = SceneBufferProbeReadback.Field<NativeSceneRequest>(
                SceneBufferProbeReadback.Field<NativeSceneController>(view, "_controller"), "_current");
            _probe.Require(entered && request.IsRetiring && request.Prepared is not null && snapshot.RequestIdentity == request.Identity &&
                snapshot.State == NativeSceneViewState.Faulted && snapshot.SampleRevision == 0 && snapshot.PresentedCamera is null &&
                ReferenceEquals(snapshot.Document, source.Document) && !opening.IsCompleted,
                "actual current-retiring PreparedScene snapshot remains readable while source disposal waits");
            source.ReleaseDisposal();
            await _probe.ExpectFailureAsync(opening, "exact mount callback exception remains observable through public ReplaceAsync");
            _probe.Require(source.Released && source.Releases == 1, "mount failure drains actual source once");
        }
        finally
        {
            source.ReleaseDisposal();
            view.UnregisterPropertyChangedCallback(ContentControl.ContentProperty, registration);
        }
    }

    /// <summary>Throws a truly empty aggregate on native detach while an actual source drain is held.</summary>
    /// <param name="holder">Actual view slot.</param>
    private async Task ThrowingDetachAsync(Border holder)
    {
        var view = _probe.NewView(holder);
        var source = _probe.NewSource("throw-detach-source", holdRelease: true);
        _probe.Require(await _probe.OpenAsync(view, source), "detach source attached");
        await _probe.SizeAsync(view, 256); await _probe.PresentedAsync(view, source);
        var expected = new AggregateException();
        _probe.Expect(expected);
        var entered = false;
        var registration = view.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (_, _) =>
        {
            if (entered || view.Content is not null) return;
            entered = true;
            _probe.Trace.Write("native-property-throw", new JsonObject { ["phase"] = "detach-empty", ["error"] = expected.ToString() });
            throw expected;
        });
        try
        {
            var clear = view.ClearAsync(); _probe.Track(clear);
            await _probe.WaitAsync(() => source.ReleaseEntered.IsCompleted && entered, "detach callback and real source drain both entered");
            var shutdown = view.DisposeAsync().AsTask(); _probe.Track(shutdown);
            _probe.Require(!clear.IsCompleted && !shutdown.IsCompleted && view.Snapshot.State == NativeSceneViewState.Disposed,
                "throwing detach cannot skip the held source drain in clear or shutdown");
            source.ReleaseDisposal();
            await _probe.ExpectFailureAsync(clear, "exact empty aggregate survives clear");
            await _probe.ExpectFailureAsync(shutdown, "exact empty aggregate survives final shutdown collection");
            _probe.Require(source.Released && source.Releases == 1, "throwing detach still releases the held source exactly once");
        }
        finally
        {
            source.ReleaseDisposal();
            view.UnregisterPropertyChangedCallback(ContentControl.ContentProperty, registration);
        }
    }
}
