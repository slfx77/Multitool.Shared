// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Slfx77.Multitool.WinUI.Rendering;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>The world viewer probe's checks of <see cref="WorldViewerHost.LastSwitchTransfersFocus" />.</summary>
/// <remarks>
///     Requests go through the view selector's SelectedItem and its production handler, a public host member, or
///     programmatic keyboard focus on a pane's own focusable element, which the split pane treats as keyboard activity; no
///     physical input is used. Each check compares the value a <see cref="WorldViewerHost.ModeChanged" /> handler read with
///     the request that raised the event, and counts events, since a request that leaves the active view unchanged raises
///     none. The stage runs without a split preference and opens the plain and then the town itself, so it needs only
///     the probe's source and the default presenter factory; it ends with the town reopened in 2D without split view and
///     the preference restored.
/// </remarks>
internal static class WorldViewerProbeSoloSwitch
{
    /// <summary>The town scene's start-pose eye, which the probe source places off the map's default center.</summary>
    private static readonly Vector3 StartEye = new(2048, -6144, 600);

    /// <summary>Runs the solo-switch checks on the probe's host.</summary>
    /// <param name="host">The existing probe host with its default presenter factory, used on its UI thread.</param>
    /// <param name="trace">The existing probe receipt.</param>
    /// <returns>The stage, after the split preference is restored and the town is shown in 2D without split view.</returns>
    internal static async Task CheckAsync(WorldViewerHost host, WorldViewerProbeTrace trace)
    {
        var viewMode = WorldViewerProbeWindow.Find<ComboBox>(host, "World.ViewMode") ??
                       throw new InvalidOperationException("Missing automation identity World.ViewMode.");
        var preferSplit = host.PreferSplitView;
        var events = new List<bool>();
        EventHandler onModeChanged = (_, _) => events.Add(host.LastSwitchTransfersFocus);
        host.ModeChanged += onModeChanged;
        try
        {
            // Every entry the stage opens then starts in one view, whatever preference an earlier stage left.
            host.PreferSplitView = false;
            await CheckSoloAsync(host, trace, viewMode, events);
            await CheckSplitAsync(host, trace, viewMode, events);
            await CheckEntriesAsync(host, trace, events);
        }
        finally
        {
            host.ModeChanged -= onModeChanged;
            host.PreferSplitView = preferSplit;
            host.TrySetMode(WorldViewerMode.Map2D);
        }
    }

    /// <summary>
    ///     Reopens the town, whose map then rests at its home center with nothing selected, and chooses "3D scene": the
    ///     handler reads true although no place is carried, so the eye stays at the scene's start pose. The switch back to
    ///     2D through <see cref="WorldViewerHost.TrySetMode" /> is a solo switch too.
    /// </summary>
    /// <param name="host">The probe host.</param>
    /// <param name="trace">The probe receipt.</param>
    /// <param name="viewMode">The host's view selector.</param>
    /// <param name="events">The values read by the stage's <see cref="WorldViewerHost.ModeChanged" /> handler.</param>
    /// <returns>The step, ending with the town in 2D without split view.</returns>
    private static async Task CheckSoloAsync(WorldViewerHost host, WorldViewerProbeTrace trace, ComboBox viewMode,
        List<bool> events)
    {
        var opened = await host.SelectEntryAsync("plain") && await host.SelectEntryAsync("town");
        var laidOut = await WorldViewerProbeWindow.WaitUntilAsync(() => host.Map.ViewState is not null);
        var home = host.Map.ViewState?.Center;
        var count = events.Count;
        var chosen = await ChooseAsync(viewMode, "World.ViewMode.Scene3D");
        var ready = await WorldViewerProbeWindow.WaitUntilAsync(() =>
            host.Scene is { IsReady: true } scene && scene.CaptureCamera() is not null);
        var eye = host.Scene?.CaptureCamera()?.Pose.Position;
        trace.Check("solo-switch-reads-true-when-no-place-is-carried",
            opened && laidOut && host.SelectedElementId is null && home is { } center &&
            Math.Abs(center.X - 4096) <= 1e-6 && Math.Abs(center.Y - 4096) <= 1e-6 && chosen && ready &&
            events.Count == count + 1 && events[^1] && host.LastSwitchTransfersFocus &&
            host is { Mode: WorldViewerMode.Scene3D, IsSplitView: false } && eye is { } position &&
            Vector3.Distance(position, StartEye) <= 1e-2f,
            Invariant($"opened={opened}; home={home}; ready={ready}; events={Describe(events, count)}; eye={eye}"));

        count = events.Count;
        var back = host.TrySetMode(WorldViewerMode.Map2D);
        trace.Check("solo-switch-to-2d-reads-true",
            back && events.Count == count + 1 && events[^1] && host.LastSwitchTransfersFocus &&
            host is { Mode: WorldViewerMode.Map2D, IsSplitView: false },
            Invariant($"back={back}; events={Describe(events, count)}"));
    }

    /// <summary>
    ///     Chooses "2D + 3D", activates each pane by keyboard focus, leaves split view on the active pane and then switches,
    ///     and leaves split view for the other pane: only the switch made without split view reads true.
    /// </summary>
    /// <param name="host">The probe host.</param>
    /// <param name="trace">The probe receipt.</param>
    /// <param name="viewMode">The host's view selector.</param>
    /// <param name="events">The values read by the stage's <see cref="WorldViewerHost.ModeChanged" /> handler.</param>
    /// <returns>The step, ending with the town in 2D without split view and keyboard focus on the selector.</returns>
    private static async Task CheckSplitAsync(WorldViewerHost host, WorldViewerProbeTrace trace, ComboBox viewMode,
        List<bool> events)
    {
        var count = events.Count;
        var split = await ChooseAsync(viewMode, "World.ViewMode.Split");
        trace.Check("split-choice-reads-false-without-mode-changed",
            split && events.Count == count && !host.LastSwitchTransfersFocus &&
            host is { Mode: WorldViewerMode.Map2D, IsSplitView: true },
            Invariant($"split={split}; events={Describe(events, count)}"));

        // From the selector, focus entering the scene pane is a change of focus, so the pane raises its activation.
        var parked = await ParkFocusAsync(host, viewMode);
        var viewport = host.Scene is NativeWorldScenePresenter { SceneView.Content: NativeViewport native }
            ? native
            : null;
        count = events.Count;
        var scene = parked && viewport is not null && await FocusPaneAsync(host, viewport, WorldViewerMode.Scene3D);
        trace.Check("scene-pane-focus-in-split-reads-false-in-mode-changed",
            scene && events.Count == count + 1 && !events[^1] && !host.LastSwitchTransfersFocus && host.IsSplitView,
            Invariant($"parked={parked}; viewport={viewport is not null}; mode={host.Mode}; events={Describe(events, count)}"));

        var canvas = WorldViewerProbeWindow.Find<Control>(host.Map, "Map.Viewport");
        count = events.Count;
        var map = canvas is not null && await FocusPaneAsync(host, canvas, WorldViewerMode.Map2D);
        trace.Check("map-pane-focus-in-split-reads-false-in-mode-changed",
            map && events.Count == count + 1 && !events[^1] && !host.LastSwitchTransfersFocus && host.IsSplitView,
            Invariant($"canvas={canvas is not null}; mode={host.Mode}; events={Describe(events, count)}"));

        // Focus leaves both panes before they are hidden, so no late focus event activates a pane during the next steps.
        parked = await ParkFocusAsync(host, viewMode);
        count = events.Count;
        var unsplit = host.TrySetMode(WorldViewerMode.Map2D);
        var quiet = events.Count == count && !host.LastSwitchTransfersFocus &&
                    host is { Mode: WorldViewerMode.Map2D, IsSplitView: false };
        var solo = host.TrySetMode(WorldViewerMode.Scene3D);
        trace.Check("solo-switch-after-leaving-split-on-the-active-pane-reads-true",
            unsplit && quiet && solo && events.Count == count + 1 && events[^1] &&
            host.LastSwitchTransfersFocus && host is { Mode: WorldViewerMode.Scene3D, IsSplitView: false },
            Invariant($"parked={parked}; quiet={quiet}; events={Describe(events, count)}"));

        count = events.Count;
        var resplit = host.TrySetSplitView() && events.Count == count && !host.LastSwitchTransfersFocus;
        var other = host.TrySetMode(WorldViewerMode.Map2D);
        trace.Check("leaving-split-for-the-other-pane-reads-false-in-mode-changed",
            resplit && other && events.Count == count + 1 && !events[^1] && !host.LastSwitchTransfersFocus &&
            host is { Mode: WorldViewerMode.Map2D, IsSplitView: false },
            Invariant($"resplit={resplit}; events={Describe(events, count)}"));
    }

    /// <summary>
    ///     Reselects the open town without and then with a split preference, opens the map-only plain, makes a refused 3D
    ///     request, one that changes nothing and a refused "2D + 3D" request, and reopens the town.
    /// </summary>
    /// <param name="host">The probe host, without a split preference.</param>
    /// <param name="trace">The probe receipt.</param>
    /// <param name="events">The values read by the stage's <see cref="WorldViewerHost.ModeChanged" /> handler.</param>
    /// <returns>The step, ending with the town reopened in 2D without split view or a split preference.</returns>
    private static async Task CheckEntriesAsync(WorldViewerHost host, WorldViewerProbeTrace trace, List<bool> events)
    {
        var count = events.Count;
        var solo = await host.SelectEntryAsync("town", WorldViewerMode.Scene3D);
        var soloRead = events.Count == count + 1 && events[^1] &&
                       host is { Mode: WorldViewerMode.Scene3D, IsSplitView: false };
        host.PreferSplitView = true;
        var split = await host.SelectEntryAsync("town", WorldViewerMode.Map2D);
        host.PreferSplitView = false;
        trace.Check("reselecting-the-open-entry-follows-the-split-preference",
            solo && soloRead && split && events.Count == count + 2 && !events[^1] && !host.LastSwitchTransfersFocus &&
            host is { Mode: WorldViewerMode.Map2D, IsSplitView: true },
            Invariant($"solo={solo}; split={split}; events={Describe(events, count)}"));

        // Each refusal comes while the value differs from what that request would set if accepted (true for a 3D
        // request without split view, false for "2D + 3D"), so a refusal that wrote it would fail the check.
        count = events.Count;
        var plain = await host.SelectEntryAsync("plain");
        var keptFalse = !host.LastSwitchTransfersFocus;
        var refusedMode = !host.TrySetMode(WorldViewerMode.Scene3D);
        var stillFalse = !host.LastSwitchTransfersFocus;
        var same = host.TrySetMode(WorldViewerMode.Map2D);
        var updated = host.LastSwitchTransfersFocus;
        var refusedSplit = !host.TrySetSplitView();
        var stillTrue = host.LastSwitchTransfersFocus;
        var town = await host.SelectEntryAsync("town");
        trace.Check("entry-opens-and-refused-requests-leave-it-unchanged",
            plain && keptFalse && refusedMode && stillFalse && updated && refusedSplit && stillTrue && town &&
            host.LastSwitchTransfersFocus && events.Count == count,
            Invariant($"plain={plain}; keptFalse={keptFalse}; refusedMode={refusedMode}; stillFalse={stillFalse}; ") +
            Invariant($"refusedSplit={refusedSplit}; stillTrue={stillTrue}; town={town}; events={Describe(events, count)}"));
        trace.Check("request-that-changes-nothing-still-sets-it-without-mode-changed",
            same && stillFalse && updated && events.Count == count &&
            host is { CurrentEntry.Id: "town", Mode: WorldViewerMode.Map2D, IsSplitView: false },
            Invariant($"same={same}; before={!stillFalse}; updated={updated}; entry={host.CurrentEntry?.Id}; ") +
            Invariant($"events={Describe(events, count)}"));
    }

    /// <summary>Chooses a view selector item through SelectedItem and the selector's production handler.</summary>
    /// <param name="viewMode">The host's view selector.</param>
    /// <param name="automationId">The item's automation identity.</param>
    /// <returns>Whether the item became selected.</returns>
    /// <exception cref="InvalidOperationException">The selector has no such item.</exception>
    private static async Task<bool> ChooseAsync(ComboBox viewMode, string automationId)
    {
        var item = viewMode.Items.OfType<ComboBoxItem>()
                       .FirstOrDefault(candidate => AutomationProperties.GetAutomationId(candidate) == automationId) ??
                   throw new InvalidOperationException("Missing automation identity " + automationId + ".");
        viewMode.SelectedItem = item;
        return await WorldViewerProbeWindow.WaitUntilAsync(() => ReferenceEquals(viewMode.SelectedItem, item));
    }

    /// <summary>Moves keyboard focus to the view selector, outside both panes, and waits until it is there.</summary>
    /// <param name="host">The probe host.</param>
    /// <param name="viewMode">The host's view selector.</param>
    /// <returns>Whether the selector holds keyboard focus.</returns>
    private static async Task<bool> ParkFocusAsync(WorldViewerHost host, ComboBox viewMode)
    {
        return viewMode.Focus(FocusState.Programmatic) &&
               await WorldViewerProbeWindow.WaitUntilAsync(() =>
                   ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), viewMode));
    }

    /// <summary>Gives a pane's own focusable element keyboard focus and waits until the host activates that pane.</summary>
    /// <param name="host">The probe host in split view.</param>
    /// <param name="target">The focusable element inside the pane.</param>
    /// <param name="pane">The pane that should become active.</param>
    /// <returns>Whether the element took focus once laid out and the host then showed the pane as active.</returns>
    private static async Task<bool> FocusPaneAsync(WorldViewerHost host, Control target, WorldViewerMode pane)
    {
        return await WorldViewerProbeWindow.WaitUntilAsync(() => target.ActualWidth > 0) &&
               target.Focus(FocusState.Programmatic) &&
               await WorldViewerProbeWindow.WaitUntilAsync(() => host.Mode == pane);
    }

    /// <summary>Formats the values the handler read since a step began, for a receipt line.</summary>
    /// <param name="events">The values read by the stage's handler.</param>
    /// <param name="from">The number of values read before the step.</param>
    /// <returns>The values in order, separated by commas.</returns>
    private static string Describe(List<bool> events, int from)
    {
        return string.Join(',', events.Skip(from));
    }

    /// <summary>Formats receipt text invariantly.</summary>
    /// <param name="text">The interpolated text.</param>
    /// <returns>The text.</returns>
    private static string Invariant(FormattableString text)
    {
        return text.ToString(CultureInfo.InvariantCulture);
    }
}
