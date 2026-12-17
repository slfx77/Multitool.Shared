using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Workflows;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Coordinates optional map presentation through the existing scene, source and camera owners.</summary>
/// <remarks>
///     All calls run on the owning UI thread. Map geometry is copied under the native controller's
///     synchronous pose borrow; this coordinator creates no source, playback clock, navigation or GPU owner.
/// </remarks>
internal sealed class NativeSceneMapCoordinator : IDisposable
{
    private readonly NativeSceneCameraInput _input;
    private readonly NativeScenePreview _preview;
    private readonly Action<string, object>? _trace;
    private readonly IWindowWorkflowServices _window;
    private bool _active = true;
    private bool _changing;
    private MapCoordinateSpace? _coordinates;
    private bool _disposed;
    private string? _error;
    private bool _hasAnimation;
    private bool _mapVisible;
    private MapFocus? _pendingSceneFocus;
    private long _request;
    private CancellationToken _sourceCancellation;

    /// <summary>Binds persistent native composition controls to their existing camera and window services.</summary>
    /// <param name="preview">The retained native composition.</param>
    /// <param name="input">Its registered camera owner.</param>
    /// <param name="window">Borrowed localization and diagnostics.</param>
    /// <param name="trace">Optional existing developer trace.</param>
    internal NativeSceneMapCoordinator(NativeScenePreview preview, NativeSceneCameraInput input,
        IWindowWorkflowServices window, Action<string, object>? trace)
    {
        _preview = preview;
        _input = input;
        _window = window;
        _trace = trace;
        Localization.Localization.SetContext(preview.Map, window.Localization);
        window.Localization.BindChoice(preview.SceneModeItem, _ => Strings.GetString("SceneMap.Scene"));
        window.Localization.BindChoice(preview.MapModeItem, _ => Strings.GetString("SceneMap.Map"));
        window.Localization.Bind(preview.ViewMode, AutomationProperties.NameProperty,
            _ => Strings.GetString("SceneMap.ViewMode"));
        window.Localization.Bind(preview.MapMessage, TextBlock.TextProperty,
            _ => _error is null ? "" : Strings.Format("SceneMap.Unavailable", _error));
        preview.ViewMode.SelectionChanged += ModeChanged;
        preview.View.StateChanged += SceneChanged;
    }

    /// <summary>Gets shared captions for the window's current language without replacing controls or documents.</summary>
    private IStringCatalog Strings => SharedStrings.Create(_window.Localization.Language.Culture,
        _window.Localization.Language.IsPseudoLocalized);

    /// <summary>Checks the exact adopted request and token without waiting for queued cancellation cleanup.</summary>
    private bool IsCurrent => !_disposed && _coordinates is not null && !_sourceCancellation.IsCancellationRequested &&
                              _preview.View.Snapshot is { IsSourceCurrent: true } state &&
                              state.RequestIdentity == _request;

    /// <summary>Unsubscribes native observers and retires the map before the containing presenter releases its source.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _preview.ViewMode.SelectionChanged -= ModeChanged;
        _preview.View.StateChanged -= SceneChanged;
        ClearBinding();
        _preview.Map.Dispose();
    }

    /// <summary>Enables map mode only for the newly adopted source with a complete explicit plane mapping.</summary>
    /// <param name="coordinates">Adapter-owned world/cell identity and units, or null to omit map mode.</param>
    /// <param name="cancellationToken">The existing adopted source and selection lifetime.</param>
    internal void Bind(MapCoordinateSpace? coordinates, CancellationToken cancellationToken)
    {
        ClearBinding();
        if (coordinates is null)
        {
            return;
        }

        if (!coordinates.HasWorldMapping)
        {
            throw new ArgumentException("A scene map requires an explicit world plane.", nameof(coordinates));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var state = _preview.View.Snapshot;
        if (!state.IsSourceCurrent)
        {
            throw new InvalidOperationException("Map mode requires an adopted scene.");
        }

        _coordinates = coordinates;
        _request = state.RequestIdentity;
        _sourceCancellation = cancellationToken;
        _hasAnimation = NativeSceneAnimationPresence.OffersControls(state.Document!, state.AnimationTimeline);
        _preview.ViewMode.Visibility = Visibility.Visible;
    }

    /// <summary>Revokes transferred focus and releases copied maps before native source retirement.</summary>
    internal void ClearBinding()
    {
        _coordinates = null;
        _pendingSceneFocus = null;
        _request = 0;
        _sourceCancellation = default;
        _mapVisible = false;
        _error = null;
        _preview.Map.Clear();
        _preview.Map.SetPresentationActive(false);
        _preview.MapMessage.Visibility = Visibility.Collapsed;
        _preview.ViewMode.Visibility = Visibility.Collapsed;
        _preview.MapModeItem.IsEnabled = true;
        SetModeSelection(0);
        if (!_disposed)
        {
            _preview.CameraControls.SetPresentationActive(_active);
            _preview.SetMapMode(false, _hasAnimation);
        }

        _hasAnimation = false;
    }

    /// <summary>Routes pane activation to its visible preview and stops the hidden scene's playback.</summary>
    /// <param name="active">Whether the owning workflow is visible.</param>
    internal void SetPresentationActive(bool active)
    {
        _active = active;
        _preview.CameraControls.SetPresentationActive(active && !_mapVisible);
        _preview.Map.SetPresentationActive(active && _mapVisible);
        _preview.View.SetPresentationActive(active && !_mapVisible);
    }

    /// <summary>Switches only the current source's native views; unsupported maps leave the usable scene visible.</summary>
    /// <param name="sender">The retained mode selector.</param>
    /// <param name="args">The committed invariant item change.</param>
    private void ModeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_changing || !IsCurrent || !_active)
        {
            return;
        }

        try
        {
            if (_preview.ViewMode.SelectedIndex == 1)
            {
                ShowMap();
            }
            else
            {
                ShowScene();
            }
        }
        catch (OperationCanceledException) when (_sourceCancellation.IsCancellationRequested || !IsCurrent)
        {
            ClearBinding();
        }
        catch (Exception failure)
        {
            if (!IsCurrent)
            {
                ClearBinding();
                return;
            }

            _error = failure.Message;
            _preview.MapMessage.Text = Strings.Format("SceneMap.Unavailable", _error);
            _preview.MapMessage.Visibility = Visibility.Visible;
            _preview.MapModeItem.IsEnabled = false;
            _mapVisible = false;
            _pendingSceneFocus = null;
            _preview.Map.SetPresentationActive(false);
            SetModeSelection(0);
            _preview.SetMapMode(false, _hasAnimation);
            _preview.CameraControls.SetPresentationActive(_active);
            _preview.View.SetPresentationActive(_active);
            _window.ReportFailure(nameof(NativeSceneMapCoordinator), failure);
        }
    }

    /// <summary>Copies the stopped scene through its actual placement mapping, then transfers focus before hiding 3D.</summary>
    private void ShowMap()
    {
        if (_mapVisible)
        {
            return;
        }

        var camera = _input.State ?? throw new InvalidOperationException("The scene camera is not ready.");
        if (!_preview.View.Stop())
        {
            throw new InvalidOperationException("The scene could not stop before map preparation.");
        }

        var presentation = _preview.View.CreatePlanMap(_coordinates!, _sourceCancellation);
        var selected = _preview.View.Inspection.SelectedTarget;
        if (!MapFocus.TryCreate(presentation.Domain, _coordinates!, camera, selected, out var focus))
        {
            throw new InvalidOperationException("The scene focus cannot be represented in this map frame.");
        }

        _sourceCancellation.ThrowIfCancellationRequested();
        if (!IsCurrent)
        {
            throw new OperationCanceledException("The map source changed.");
        }

        _preview.Map.SetDocument(presentation.Document, presentation, target => presentation.Describe(target, Strings),
            true, _sourceCancellation);
        if (!_preview.Map.TryRestoreFocus(focus!))
        {
            throw new InvalidOperationException("The map rejected its current scene focus.");
        }

        _pendingSceneFocus = null;
        _mapVisible = true;
        _preview.CameraControls.SetPresentationActive(false);
        _preview.View.SetPresentationActive(false);
        _preview.SetMapMode(true, _hasAnimation);
        _preview.Map.SetPresentationActive(_active);
        _trace?.Invoke("map-shown", new
        {
            request = _request, presentation.PoseVersion,
            world = _coordinates!.WorldId, cell = _coordinates.CellId, units = _coordinates.Units,
            focus = focus!.Point, occurrence = selected?.OccurrenceIndex
        });
    }

    /// <summary>Retains outgoing map focus until the existing native surface is active and ready to accept it.</summary>
    private void ShowScene()
    {
        if (!_mapVisible)
        {
            return;
        }

        _pendingSceneFocus = _preview.Map.CaptureFocus();
        _mapVisible = false;
        _preview.Map.SetPresentationActive(false);
        _preview.SetMapMode(false, _hasAnimation);
        _preview.CameraControls.SetPresentationActive(_active);
        _preview.View.SetPresentationActive(_active);
        RestoreSceneFocus();
    }

    /// <summary>Applies compatible camera and selection only after the native source/surface accepts a real command.</summary>
    private void RestoreSceneFocus()
    {
        if (!IsCurrent || _mapVisible || !_active || _pendingSceneFocus is not { } focus)
        {
            return;
        }

        if (_preview.View.Snapshot.State != NativeSceneViewState.Presented)
        {
            return;
        }

        if (_preview.View.Inspection.Domain is not { } domain || !focus.IsCompatibleWith(domain, _coordinates!))
        {
            _pendingSceneFocus = null;
            return;
        }

        if (_input.State is { } camera && !focus.TryApplyToCamera(domain, _coordinates!, camera, out _))
        {
            throw new InvalidOperationException("The map focus cannot be represented by the retained scene camera.");
        }

        if (!_input.TryRestoreMapFocus(focus, _coordinates!))
        {
            return;
        }

        if (!_preview.View.TryRestoreInspection(focus.Domain, focus.SelectedTarget))
        {
            return;
        }

        _pendingSceneFocus = null;
        _trace?.Invoke("map-focus-restored", new
        {
            request = _request, focus = focus.Point,
            occurrence = focus.SelectedTarget?.OccurrenceIndex, camera = _input.State
        });
    }

    /// <summary>Expires old maps on source replacement and completes one deferred same-source return.</summary>
    /// <param name="sender">The existing native scene view.</param>
    /// <param name="args">A committed state notification.</param>
    private void SceneChanged(object? sender, EventArgs args)
    {
        if (_disposed || _coordinates is null)
        {
            return;
        }

        if (!IsCurrent)
        {
            ClearBinding();
            return;
        }

        try
        {
            RestoreSceneFocus();
        }
        catch (OperationCanceledException) when (!IsCurrent)
        {
            ClearBinding();
        }
        catch (Exception failure)
        {
            _pendingSceneFocus = null;
            _error = failure.Message;
            _preview.MapMessage.Text = Strings.Format("SceneMap.Unavailable", _error);
            _preview.MapMessage.Visibility = Visibility.Visible;
            _window.ReportFailure(nameof(NativeSceneMapCoordinator), failure);
        }
    }

    /// <summary>Updates selection without recursively executing a second view transition.</summary>
    /// <param name="index">Invariant index of the scene or map item.</param>
    private void SetModeSelection(int index)
    {
        _changing = true;
        try
        {
            _preview.ViewMode.SelectedIndex = index;
        }
        finally
        {
            _changing = false;
        }
    }
}
