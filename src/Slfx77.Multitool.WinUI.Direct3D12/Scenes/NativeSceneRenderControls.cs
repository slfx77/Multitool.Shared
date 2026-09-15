using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Presents retained native rendering options for the current scene request.</summary>
/// <remarks>This control borrows the view and its source lifetime. Its wireframe preference lasts
/// for this control's session; clear a source binding without disposing the control to retain it.</remarks>
public sealed class NativeSceneRenderControls : UserControl, IDisposable
{
    private readonly ToggleButton _toggle = new() { MinWidth = 0 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private NativeSceneView? _view;
    private SceneDocument? _document;
    private long _request;
    private int _scene;
    private long _generation;
    private CancellationToken _sourceCancellation;
    private LocalizationController? _localization;
    private IStringCatalog _strings = SharedStrings.Create();
    private string? _error;
    private bool _wireframe;
    private bool _updating;
    private bool _disposed;

    /// <summary>Creates one stock themed toggle without acquiring graphics, a source or a playback clock.</summary>
    public NativeSceneRenderControls()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(_toggle);
        panel.Children.Add(_status);
        Content = panel;
        AutomationProperties.SetAutomationId(_toggle, "SceneRender.Wireframe");
        AutomationProperties.SetAutomationId(_status, "SceneRender.Status");
        _toggle.Click += OnWireframe;
        Loaded += OnLoaded;
        RefreshCaptions();
        RefreshState();
    }

    /// <summary>Gets the last observed wireframe setting, retained across clear and language changes.</summary>
    /// <remarks>Use this value in the next source's initial appearance before binding its controls.</remarks>
    public bool Wireframe => _wireframe;

    /// <summary>Observes an adopted scene's rendering options without changing its appearance.</summary>
    /// <param name="view">The existing window-owned view with an adopted source.</param>
    /// <param name="sourceCancellation">Additional source lifetime checked before every command.</param>
    /// <exception cref="InvalidOperationException">The view has no usable adopted source.</exception>
    /// <exception cref="OperationCanceledException">The source or a newer binding supersedes this operation.</exception>
    public void Bind(NativeSceneView view, CancellationToken sourceCancellation = default)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(view);
        sourceCancellation.ThrowIfCancellationRequested();
        var snapshot = view.Snapshot;
        if (!snapshot.IsSourceCurrent || snapshot.Document is not { } document || snapshot.SceneIndex is not { } scene ||
            snapshot.State is not (NativeSceneViewState.Prepared or NativeSceneViewState.Presented))
            throw new InvalidOperationException("Adopt a usable scene before binding rendering controls.");
        var generation = ClearBindingCore();
        VerifyAlive();
        sourceCancellation.ThrowIfCancellationRequested();
        var current = view.Snapshot;
        if (generation != _generation || !current.IsSourceCurrent || current.RequestIdentity != snapshot.RequestIdentity ||
            !ReferenceEquals(current.Document, document) || current.SceneIndex != scene ||
            current.State is not (NativeSceneViewState.Prepared or NativeSceneViewState.Presented))
            throw new OperationCanceledException("The scene changed while its rendering controls were binding.");
        _view = view; _document = document; _request = current.RequestIdentity; _scene = scene;
        _sourceCancellation = sourceCancellation;
        view.StateChanged += OnViewChanged;
        RefreshState();
    }

    /// <summary>Detaches source commands while retaining the session's last observed rendering preference.</summary>
    public void ClearBinding()
    {
        VerifyAlive();
        ClearBindingCore();
    }

    /// <summary>Revokes the borrowed source before native control callbacks can observe another binding.</summary>
    /// <returns>The generation that began this clear operation.</returns>
    private long ClearBindingCore()
    {
        var generation = checked(++_generation);
        if (_view is not null) _view.StateChanged -= OnViewChanged;
        _view = null; _document = null; _request = 0; _sourceCancellation = default; _error = null;
        RefreshState();
        return generation;
    }

    /// <summary>Updates retained captions through the containing window's display-language owner.</summary>
    /// <param name="localization">Borrowed localization controller, or null to detach.</param>
    public void SetLocalization(LocalizationController? localization)
    {
        VerifyAlive();
        if (ReferenceEquals(_localization, localization)) return;
        if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
        _localization = localization;
        if (_localization is not null) _localization.Language.Changed += OnLanguageChanged;
        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Removes observers without stopping playback or retiring the borrowed scene or source.</summary>
    public void Dispose()
    {
        VerifyAccess();
        if (_disposed) return;
        _disposed = true;
        try { ClearBindingCore(); }
        finally
        {
            Loaded -= OnLoaded;
            _toggle.Click -= OnWireframe;
            if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
            _localization = null;
        }
    }

    /// <summary>Checks exact scene and request identity before using state or dispatching a command.</summary>
    /// <param name="snapshot">The actual current snapshot from the borrowed view.</param>
    /// <returns>Whether this snapshot still belongs to the live, uncanceled binding.</returns>
    private bool IsCurrent(NativeSceneViewSnapshot? snapshot) => !_disposed &&
        !_sourceCancellation.IsCancellationRequested && _view is not null && snapshot is { IsSourceCurrent: true } &&
        snapshot.RequestIdentity == _request && ReferenceEquals(snapshot.Document, _document) &&
        snapshot.SceneIndex == _scene && snapshot.State is NativeSceneViewState.Prepared or NativeSceneViewState.Presented;

    /// <summary>Reflects actual rendering state without generating a user command or losing an unbound preference.</summary>
    private void RefreshState()
    {
        var generation = _generation;
        var snapshot = _view?.Snapshot;
        var current = IsCurrent(snapshot);
        var wasUpdating = _updating; _updating = true;
        try
        {
            if (current) _wireframe = snapshot!.Wireframe;
            _toggle.IsChecked = _wireframe;
            if (generation != _generation) return;
            _toggle.IsEnabled = current;
            if (generation != _generation) return;
            _status.Text = _error is null ? "" : _strings.Format("SceneRender.Error", _error);
            if (generation != _generation) return;
            _status.Visibility = _status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        finally { _updating = wasUpdating; }
    }

    /// <summary>Applies an explicit user toggle to the exact current source and reports command failures inline.</summary>
    /// <param name="sender">The retained wireframe toggle.</param>
    /// <param name="args">The native click after the toggle's checked value changes.</param>
    private void OnWireframe(object sender, RoutedEventArgs args)
    {
        if (_disposed || _updating) return;
        if (!IsCurrent(_view?.Snapshot)) { ClearBinding(); return; }
        var view = _view!;
        var generation = _generation;
        try
        {
            _error = null;
            _sourceCancellation.ThrowIfCancellationRequested();
            view.SetWireframe(_toggle.IsChecked == true);
        }
        catch (Exception failure)
        {
            if (_disposed || generation != _generation || !ReferenceEquals(view, _view)) return;
            _error = failure.Message;
        }
        if (_disposed || generation != _generation || !ReferenceEquals(view, _view)) return;
        if (!IsCurrent(view.Snapshot)) { ClearBinding(); return; }
        RefreshState();
    }

    /// <summary>Expires stale source commands before queued state notifications can change the preference.</summary>
    /// <param name="sender">The observed native scene view.</param>
    /// <param name="args">The queued state notification.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        if (!ReferenceEquals(sender, _view)) return;
        if (!IsCurrent(_view?.Snapshot)) { ClearBinding(); return; }
        RefreshState();
    }

    /// <summary>Updates visible and accessible captions without recreating the toggle.</summary>
    private void RefreshCaptions()
    {
        _toggle.Content = _strings.GetString("SceneRender.Wireframe");
        AutomationProperties.SetName(_toggle, (string)_toggle.Content);
        ToolTipService.SetToolTip(_toggle, _strings.GetString("SceneRender.WireframeHelp"));
    }

    /// <summary>Changes display text while retaining the exact source and rendering setting.</summary>
    /// <param name="sender">The window language owner.</param><param name="args">The display-only notification.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed) return;
        _strings = SharedStrings.Create(_localization?.Language.Culture, _localization?.Language.IsPseudoLocalized ?? false);
        RefreshCaptions();
        RefreshState();
    }

    /// <summary>Resolves inherited window localization after this retained control is mounted.</summary>
    /// <param name="sender">This retained control.</param><param name="args">The native loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args) =>
        SetLocalization(Slfx77.Multitool.WinUI.Localization.Localization.GetContext(this));

    /// <summary>Requires a live control and its owning UI thread.</summary>
    private void VerifyAlive() { VerifyAccess(); ObjectDisposedException.ThrowIf(_disposed, this); }

    /// <summary>Rejects native control access from a foreign thread.</summary>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess) throw new InvalidOperationException("Scene rendering controls require their owning UI thread.");
    }
}
