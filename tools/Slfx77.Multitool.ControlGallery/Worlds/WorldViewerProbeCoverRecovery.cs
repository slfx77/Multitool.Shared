// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Workspaces;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Exercises a cover request after the ordinary scene transfer has already stopped making progress.</summary>
internal static class WorldViewerProbeCoverRecovery
{
    internal static async Task CheckAsync(WorldViewerHost parent, WorldViewerProbeTrace trace)
    {
        // The second host covers the whole shared Maps page the parent composed, as it covered the parent's columns.
        var panel = (parent.Content as MapWorkspace)?.Content as Grid ??
                    throw new InvalidOperationException("The cover recovery probe requires the parent's composed Maps page.");
        await using var host = new WorldViewerHost();
        Grid.SetRowSpan(host, Math.Max(1, panel.RowDefinitions.Count));
        Grid.SetColumnSpan(host, Math.Max(1, panel.ColumnDefinitions.Count));
        var presenter = new RecoveryPresenter();
        host.SetScenePresenterFactory(_ => presenter);
        host.SetSceneCoverMode(new WorldSceneCoverMode(static () => "Probe cover", static e => e.Id == "town", false));
        host.SetSceneCover(new Button { Content = "Probe cover" });
        var changes = 0;
        host.CoverModeChanged += (_, _) => changes++;
        panel.Children.Add(host);
        try
        {
            await host.SetSourceAsync(new WorldViewerProbeSource());
            foreach (var fault in new[] { true, false })
            {
                await host.SelectEntryAsync("plain");
                presenter.WaitForFirstFrame = fault;
                var opened = await host.SelectEntryAsync("town", WorldViewerMode.Map2D);
                var mapReady = await WorldViewerProbeWindow.WaitUntilAsync(() => host.Map.ViewState is not null);
                var moved = host.Map.TrySetView(new MapPoint(3000, 5000), 0.2);
                var plain = host.TrySetMode(WorldViewerMode.Scene3D);
                var bound = await WorldViewerProbeWindow.WaitUntilAsync(() => presenter.Presentation is not null &&
                    (fault || presenter.CameraAttempts > 0));
                if (fault)
                {
                    presenter.FailBeforeFirstFrame();
                }

                var before = changes;
                var attempts = presenter.CameraAttempts;
                var chosen = host.TrySetSceneCover(false);
                trace.Check(fault ? "cover-after-reported-fault-settles" : "cover-after-refused-camera-settles",
                    opened && mapReady && moved && plain && bound && chosen && host.IsSceneCoverShown &&
                    changes == before + 1 && (fault || presenter.CameraAttempts > attempts));
            }

            await CheckRetryAsync(host, presenter, trace);

            await host.SelectEntryAsync("plain");
            using var canceled = new CancellationTokenSource();
            var openedMap = await host.SelectEntryAsync("town", WorldViewerMode.Map2D, canceled.Token);
            var ready = await WorldViewerProbeWindow.WaitUntilAsync(() => host.Map.ViewState is not null);
            var movedMap = host.Map.TrySetView(new MapPoint(3000, 5000), 0.2);
            canceled.Cancel();
            var beforeCancelChoice = changes;
            var selected = host.TrySetSceneCover(false);
            trace.Check("cover-with-canceled-entry-settles", openedMap && ready && movedMap && selected &&
                host.IsSceneCoverShown && changes == beforeCancelChoice + 1);
        }
        finally
        {
            panel.Children.Remove(host);
        }
    }

    private static async Task CheckRetryAsync(WorldViewerHost host, RecoveryPresenter presenter,
        WorldViewerProbeTrace trace)
    {
        await host.SelectEntryAsync("plain");
        presenter.RefuseNextBind = true;
        var failed = !await host.SelectEntryAsync("town", WorldViewerMode.Scene3D);
        var map = host.TrySetMode(WorldViewerMode.Map2D);
        var ready = await WorldViewerProbeWindow.WaitUntilAsync(() => host.Map.ViewState is not null);
        var center = new MapPoint(3000, 5000);
        var moved = host.Map.TrySetView(center, 0.2);
        var changes = 0;
        Vector3? eyeAtEvent = null;
        void OnCoverChanged(object? sender, EventArgs args)
        {
            changes++;
            eyeAtEvent = presenter.CaptureCamera()?.Pose.Position;
        }

        presenter.WaitForFirstFrame = true;
        presenter.AcceptCamera = true;
        host.CoverModeChanged += OnCoverChanged;
        try
        {
            var chosen = host.TrySetSceneCover(false);
            var rebound = await WorldViewerProbeWindow.WaitUntilAsync(() => presenter.IsPreparing);
            var waited = changes == 0 && presenter.CameraAttempts == 0;
            presenter.PresentFirstFrame();
            trace.Check("cover-retry-settles-after-new-camera", failed && map && ready && moved && chosen && rebound &&
                waited && host.IsSceneCoverShown && changes == 1 && presenter.CameraAttempts == 1 &&
                eyeAtEvent is { } eye && Math.Abs(eye.X - center.X) < 1e-3 && Math.Abs(-eye.Y - center.Y) < 1e-3);
        }
        finally
        {
            host.CoverModeChanged -= OnCoverChanged;
            presenter.WaitForFirstFrame = false;
            presenter.AcceptCamera = false;
        }
    }

    private sealed class RecoveryPresenter : IWorldScenePresenter
    {
        private CameraNavigationState _camera = new(new Vector3(9000, 200, 700), new Vector3(9000, 300, 650),
            Vector3.UnitZ, CameraLens.Perspective(1.1f, 0.25f, 100_000), new CameraNavigationLimits(1, 1000, 1, 100));

        internal bool WaitForFirstFrame { get; set; }
        internal bool RefuseNextBind { get; set; }
        internal bool AcceptCamera { get; set; }
        internal int CameraAttempts { get; private set; }
        public FrameworkElement View { get; } = new Grid();
        public FrameworkElement? SettingsPanel => null;
        public WorldScenePresentation? Presentation { get; private set; }
        public Exception? Failure { get; private set; }
        public bool IsReady => Presentation is not null && !WaitForFirstFrame && Failure is null;
        public bool IsPreparing => Presentation is not null && WaitForFirstFrame && Failure is null;
        public IWorldElementTargets? Elements => null;
        public ulong? SelectedElementId => null;
        public InspectionTarget? SelectedTarget => null;
        public event EventHandler? SelectionChanged { add { } remove { } }
        public event EventHandler? StateChanged;

        public Task<bool> SetPresentationAsync(WorldScenePresentation presentation, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Presentation = presentation;
            CameraAttempts = 0;
            if (RefuseNextBind)
            {
                RefuseNextBind = false;
                Failure = new InvalidOperationException("Probe binding refused once.");
                return Task.FromResult(false);
            }

            Failure = null;
            return Task.FromResult(true);
        }

        internal void PresentFirstFrame()
        {
            WaitForFirstFrame = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        internal void FailBeforeFirstFrame()
        {
            Failure = new InvalidOperationException("Probe failure before the first frame.");
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public CameraNavigationState? CaptureCamera() => Presentation is null ? null : _camera;
        public bool TryApplyCamera(CameraNavigationState camera)
        {
            CameraAttempts++;
            if (AcceptCamera)
            {
                _camera = camera;
            }

            return AcceptCamera;
        }

        public Task ClearAsync()
        {
            Presentation = null;
            Failure = null;
            return Task.CompletedTask;
        }

        public void SetPresentationActive(bool active) { }
        public bool SelectElement(ulong? elementId) => false;
        public bool NavigateToElement(ulong elementId) => false;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
