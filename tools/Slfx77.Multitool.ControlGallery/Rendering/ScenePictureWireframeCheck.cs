// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>
///     Checks that a scene preview's render controls report a changed wireframe setting once per change, for a host
///     that moved the wireframe toggle onto the picture and applies the setting to further 3D surfaces (review B4).
/// </summary>
/// <remarks>Part of <see cref="ScenePictureLayoutChecks" />. Use on the probe window's UI thread.</remarks>
internal sealed class ScenePictureWireframeCheck
{
    private readonly Action<string, bool, JsonObject> _check;
    private readonly NativeScenePreview _preview;
    private readonly Func<Task> _settle;
    private int _events;

    /// <summary>Borrows the probe window's preview and report.</summary>
    /// <param name="preview">The mounted preview.</param>
    /// <param name="check">Records one gated check: its name, the result and the measured details.</param>
    /// <param name="settle">Runs layout and yields for deferred work.</param>
    internal ScenePictureWireframeCheck(NativeScenePreview preview, Action<string, bool, JsonObject> check,
        Func<Task> settle)
    {
        _preview = preview;
        _check = check;
        _settle = settle;
    }

    /// <summary>Starts counting the render controls' changes, as a host's subscription does.</summary>
    internal void Attach()
    {
        _preview.RenderControls.WireframeChanged += OnWireframeChanged;
    }

    /// <summary>
    ///     Checks that the render controls report a changed wireframe setting once per change: after the host set it
    ///     on the view, and after the on-picture toggle was pressed through its automation peer.
    /// </summary>
    /// <param name="toggle">The toggle on the picture, or null when it is missing.</param>
    /// <returns>Completion with the wireframe setting as it was.</returns>
    /// <remarks>
    ///     A press the automation peer does not carry to the view is recorded, and the view is then set back
    ///     directly, so the gate stays on the event: two changes, two events, and the toggle agreeing with the view.
    /// </remarks>
    internal async Task CheckAsync(ToggleButton? toggle)
    {
        var controls = _preview.RenderControls;
        var initial = controls.Wireframe;
        var before = _events;
        _preview.View.SetWireframe(!initial);
        var followed = await SceneSelectionProbeWindow.WaitUntilAsync(() => controls.Wireframe == !initial);
        await _settle();
        var afterHost = _events - before;
        var checkedAfterHost = toggle?.IsChecked;
        var refused = toggle is null ? "The on-picture toggle is missing." : Press(toggle);
        var pressed = refused is null && await SceneSelectionProbeWindow.WaitUntilAsync(() =>
            controls.Wireframe == initial && _preview.View.Snapshot.Wireframe == initial);
        if (!pressed)
        {
            _preview.View.SetWireframe(initial);
            await SceneSelectionProbeWindow.WaitUntilAsync(() => controls.Wireframe == initial);
        }

        await _settle();
        var events = _events - before;
        _check("picture-layout-wireframe-changed-raised",
            followed && afterHost == 1 && checkedAfterHost == !initial && events == 2 &&
            controls.Wireframe == initial && toggle?.IsChecked == initial &&
            _preview.View.Snapshot.Wireframe == initial,
            new JsonObject
            {
                ["initial"] = initial, ["followedHost"] = followed, ["eventsAfterHostChange"] = afterHost,
                ["toggleCheckedAfterHostChange"] = checkedAfterHost, ["pressedThroughAutomation"] = pressed,
                ["automationRefusal"] = refused, ["events"] = events, ["wireframe"] = controls.Wireframe,
                ["toggleChecked"] = toggle?.IsChecked, ["viewWireframe"] = _preview.View.Snapshot.Wireframe
            });
    }

    /// <summary>Presses a toggle through its automation peer, as a screen reader's default action does.</summary>
    /// <param name="toggle">The toggle.</param>
    /// <returns>Why the press was not made, or null when the peer accepted it.</returns>
    private static string? Press(ToggleButton toggle)
    {
        if (!toggle.IsEnabled)
        {
            return "The toggle is disabled.";
        }

        if (FrameworkElementAutomationPeer.CreatePeerForElement(toggle)?.GetPattern(PatternInterface.Toggle) is not
            IToggleProvider provider)
        {
            return "The toggle offers no automation Toggle pattern.";
        }

        try
        {
            provider.Toggle();
            return null;
        }
        catch (Exception failure) when (failure is InvalidOperationException or COMException)
        {
            return failure.Message;
        }
    }

    /// <summary>Counts one change of the render controls' wireframe setting.</summary>
    /// <param name="sender">The render controls.</param>
    /// <param name="args">Unused.</param>
    private void OnWireframeChanged(object? sender, EventArgs args)
    {
        _events++;
    }
}
