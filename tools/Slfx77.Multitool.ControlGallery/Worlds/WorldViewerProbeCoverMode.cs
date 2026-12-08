// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Exercises the live selector, keyboard focus and event ordering for an application cover.</summary>
internal static class WorldViewerProbeCoverMode
{
    private const string CoverId = "World.ViewMode.Cover";
    private const string SplitCoverId = "World.ViewMode.SplitCover";

    /// <summary>Starts from a two-view entry and restores its unregistered 2D presentation afterwards.</summary>
    internal static async Task CheckAsync(WorldViewerHost host, WorldViewerProbeTrace trace)
    {
        var selector = WorldViewerProbeWindow.Find<ComboBox>(host, "World.ViewMode") ??
                       throw new InvalidOperationException("The probe could not find the view selector.");
        var preferSplit = host.PreferSplitView;
        var allowChoice = false;
        var count = 0;
        Vector3? eyeAtEvent = null;
        var soloAtEvent = false;
        var coverAtModeChanged = false;
        var button = new Button { Content = "Cover focus target" };
        var center = new MapPoint(3000, 5000);

        void OnCoverChanged(object? sender, EventArgs args)
        {
            count++;
            eyeAtEvent = host.Scene?.CaptureCamera()?.Pose.Position;
            soloAtEvent = host.LastSwitchTransfersFocus;
        }

        void OnModeChanged(object? sender, EventArgs args) => coverAtModeChanged = host.IsSceneCoverShown;

        try
        {
            host.PreferSplitView = false;
            await host.SelectEntryAsync("plain");
            var opened = await host.SelectEntryAsync("town", WorldViewerMode.Map2D);
            var laidOut = await WorldViewerProbeWindow.WaitUntilAsync(() => host.Map.ViewState is not null);
            var standardIds = selector.Items.OfType<ComboBoxItem>().Select(AutomationProperties.GetAutomationId);
            trace.Check("cover-unregistered-has-three-standard-choices", opened && laidOut && standardIds.SequenceEqual(
                new[] { "World.ViewMode.Map2D", "World.ViewMode.Scene3D", "World.ViewMode.Split" }));

            host.SetSceneCover(button);
            host.SetSceneCoverMode(new WorldSceneCoverMode(static () => "Original art",
                static entry => entry.Id == "town", true, _ => allowChoice));
            var coverItem = FindItem(selector, CoverId);
            var splitCoverItem = FindItem(selector, SplitCoverId);
            trace.Check("cover-offer-has-stable-ids-and-captions", selector.Items.Count == 5 &&
                Equals(coverItem.Content, "Original art") && Equals(splitCoverItem.Content, "2D + Original art") &&
                AutomationProperties.GetName(coverItem) == "Original art" &&
                AutomationProperties.GetName(splitCoverItem) == "2D + Original art");
            host.CoverModeChanged += OnCoverChanged;
            host.ModeChanged += OnModeChanged;

            var previous = selector.SelectedItem;
            var refused = !host.TrySetSceneCover(false);
            selector.Focus(FocusState.Programmatic);
            Choose(selector, coverItem);
            var keptAtOnce = ReferenceEquals(previous, selector.SelectedItem);
            await Task.Yield();
            var focusAtYield = FocusManager.GetFocusedElement(host.XamlRoot);
            // The list closes after the refused choice; focus returns to the selector once it has closed.
            var vetoFocusReturned = await WorldViewerProbeWindow.WaitUntilAsync(() =>
                ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), selector));
            var kept = ReferenceEquals(previous, selector.SelectedItem);
            trace.Check("cover-veto-keeps-the-offered-choices", refused && count == 0 &&
                !host.IsSceneCoverShown && keptAtOnce && kept && selector.Items.Count == 5 && vetoFocusReturned,
                $"refused={refused}; events={count}; shown={host.IsSceneCoverShown}; keptAtOnce={keptAtOnce}; " +
                $"kept={kept}; selected={Id(selector.SelectedItem)}; items={selector.Items.Count}; " +
                $"focusAtYield={Describe(focusAtYield)}; vetoFocusReturned={vetoFocusReturned}; " +
                $"focus={Describe(FocusManager.GetFocusedElement(host.XamlRoot))}");

            allowChoice = true;
            host.Map.TrySetView(center, 0.2);
            selector.Focus(FocusState.Programmatic);
            Choose(selector, coverItem);
            var settled = await WorldViewerProbeWindow.WaitUntilAsync(() => count > 0);
            var focused = await WorldViewerProbeWindow.WaitUntilAsync(() =>
                ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), button));
            trace.Check("cover-settles-once-after-camera-transfer", settled && count == 1 && soloAtEvent &&
                coverAtModeChanged && host.IsSceneCoverShown && eyeAtEvent is { } eye &&
                Math.Abs(eye.X - center.X) < 1e-3 && Math.Abs(-eye.Y - center.Y) < 1e-3);
            trace.Check("committed-cover-focuses-its-control", focused);

            selector.Focus(FocusState.Programmatic);
            Choose(selector, FindItem(selector, "World.ViewMode.Scene3D"));
            var viewport = (host.Scene as NativeWorldScenePresenter)?.SceneView.Content as Control;
            var focusReturned = viewport is not null && await WorldViewerProbeWindow.WaitUntilAsync(() =>
                ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), viewport));
            trace.Check("leaving-cover-settles-and-focuses-viewport", !host.IsSceneCoverShown &&
                count == 2 && focusReturned);
            var splitChosen = host.TrySetSceneCover(true);
            trace.Check("split-cover-choice-uses-the-second-id", splitChosen && host.IsSplitView &&
                host.IsSceneCoverShown && selector.SelectedItem is ComboBoxItem selected &&
                AutomationProperties.GetAutomationId(selected) == SplitCoverId);

            var plainSplit = FindItem(selector, "World.ViewMode.Split");
            foreach (var start in new[] { splitCoverItem, coverItem })
            {
                Choose(selector, start);
                var before = count;
                Choose(selector, plainSplit);
                trace.Check($"plain-split-clears-{AutomationProperties.GetAutomationId(start)}",
                    host.IsSplitView && !host.IsSceneCoverShown && count == before + 1 &&
                    ReferenceEquals(selector.SelectedItem, plainSplit));
            }

            // The resize handle between the two views is collapsed, and has no automation peer, until both are shown.
            var splitter = WorldViewerProbeWindow.Find<Control>(host, "World.ViewSplitter");
            var splitterName = splitter is null
                ? null
                : FrameworkElementAutomationPeer.CreatePeerForElement(splitter)?.GetName();
            trace.Check("shown-view-splitter-is-named", splitter?.Visibility == Visibility.Visible &&
                !string.IsNullOrWhiteSpace(splitterName),
                $"visibility={splitter?.Visibility}; name={splitterName ?? "no peer"}");

            Choose(selector, coverItem);
            var beforeLayoutChange = count;
            var layoutChanged = host.TrySetSplitView();
            trace.Check("programmatic-split-keeps-cover-without-an-event", layoutChanged && host.IsSplitView &&
                host.IsSceneCoverShown && count == beforeLayoutChange && ReferenceEquals(selector.SelectedItem, splitCoverItem));

            // An entry without a cover replaces one whose cover is chosen: both cover choices leave the selector.
            host.PreferSplitView = false;
            Choose(selector, coverItem);
            var coverChosen = host.IsSceneCoverShown && ReferenceEquals(selector.SelectedItem, coverItem);
            var left = await host.SelectEntryAsync("plain");
            trace.Check("leaving-a-chosen-cover-drops-its-choices", coverChosen && left && !host.IsSceneCoverShown &&
                selector.Items.Count == 3 && Id(selector.SelectedItem) == "World.ViewMode.Map2D",
                $"chosen={coverChosen}; left={left}; shown={host.IsSceneCoverShown}; items={selector.Items.Count}; " +
                $"selected={Id(selector.SelectedItem)}");
            await host.SelectEntryAsync("town", WorldViewerMode.Map2D);
        }
        finally
        {
            host.CoverModeChanged -= OnCoverChanged;
            host.ModeChanged -= OnModeChanged;
            host.SetSceneCoverMode(null);
            host.SetSceneCover(null);
            host.TrySetMode(WorldViewerMode.Map2D);
            host.PreferSplitView = preferSplit;
        }

        await WorldViewerProbeCoverRecovery.CheckAsync(host, trace);
    }

    private static string Id(object? item) =>
        item is ComboBoxItem choice ? AutomationProperties.GetAutomationId(choice) : item?.GetType().Name ?? "none";

    private static string Describe(object? element) => element switch
    {
        null => "none",
        FrameworkElement { Name.Length: > 0 } named => $"{named.GetType().Name}:{named.Name}",
        UIElement ui when AutomationProperties.GetAutomationId(ui) is { Length: > 0 } id => $"{ui.GetType().Name}:{id}",
        _ => element.GetType().Name
    };

    private static ComboBoxItem FindItem(ComboBox selector, string id) =>
        selector.Items.OfType<ComboBoxItem>().Single(item => AutomationProperties.GetAutomationId(item) == id);

    private static void Choose(ComboBox selector, ComboBoxItem item)
    {
        selector.IsDropDownOpen = true;
        selector.SelectedItem = item;
        selector.IsDropDownOpen = false;
    }
}
