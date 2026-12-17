using System.Diagnostics.CodeAnalysis;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Rendering;
using Slfx77.Multitool.WinUI.Workflows;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Presents retained native rendering options for the current scene request.</summary>
/// <remarks>
///     This control borrows the view and its source lifetime. Its wireframe preference lasts
///     for this control's session; clear a source binding without disposing the control to retain it.
/// </remarks>
public sealed class NativeSceneRenderControls : UserControl, IDisposable, IAsyncDisposable
{
    private readonly SplitButton _capture = new() { MinWidth = 0, Visibility = Visibility.Collapsed };
    private readonly MenuFlyout _captureMenu = new();
    private readonly MenuFlyoutItem _copyCommand = new();
    private readonly NativeSceneRenderCommandSlots _slots;

    private readonly TextBlock _status = new()
        { TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Visibility = Visibility.Collapsed };

    private readonly ToggleButton _toggle = new() { MinWidth = 0 };

    [SuppressMessage("Usage", "CA2213", Justification =
        "Each capture job owns this linked source and disposes it in SaveCaptureAsync's finally before completing _captureTask. Clear and Dispose cancel the job; DisposeAsync drains that task before borrowed window services retire.")]
    private CancellationTokenSource? _captureCancellation;

    private Task _captureTask = Task.CompletedTask;
    private bool _commandCopied;
    private bool _disposed;
    private ModelDocument? _document;
    private string? _error;
    private Func<SceneCaptureState, string>? _formatCaptureCommand;
    private long _generation;
    private LocalizationController? _localization;
    private long _request;
    private string? _savedPath;
    private int _scene;
    private CancellationToken _sourceCancellation;
    private IStringCatalog _strings = SharedStrings.Create();
    private bool _updating;
    private NativeSceneView? _view;
    private IWindowWorkflowServices? _window;

    /// <summary>Creates stock rendering and capture controls without acquiring graphics, a source or a playback clock.</summary>
    public NativeSceneRenderControls()
    {
        _slots = new NativeSceneRenderCommandSlots(this, _toggle, _capture, _status);
        Content = _slots.Root;
        AutomationProperties.SetAutomationId(_toggle, "SceneRender.Wireframe");
        AutomationProperties.SetAutomationId(_status, "SceneRender.Status");
        AutomationProperties.SetAutomationId(_capture, "SceneRender.SaveImage");
        _toggle.Click += OnWireframe;
        _capture.Click += OnCapture;
        _captureMenu.Items.Add(_copyCommand);
        _copyCommand.Click += OnCopyCommand;
        AutomationProperties.SetAutomationId(_copyCommand, "SceneRender.CopyCaptureCommand");
        Loaded += OnLoaded;
        RefreshCaptions();
        RefreshState();
    }

    /// <summary>Moves the Save image command and its status line out of this control, for a host that places them elsewhere.</summary>
    /// <returns>The panel that now holds both; repeated calls return the same panel.</returns>
    /// <remarks>
    ///     This control keeps their captions, availability and status current, and still owns the capture job.
    ///     The wireframe toggle stays here unless <see cref="DetachWireframeToggle" /> takes it. Place the returned
    ///     panel once; it is not returned to this control.
    /// </remarks>
    public FrameworkElement DetachCaptureCommand()
    {
        VerifyAccess();
        return _slots.DetachCapture();
    }

    /// <summary>Moves the wireframe toggle out of this control, for a host that places it elsewhere, such as over the picture.</summary>
    /// <returns>The toggle; repeated calls return the same element.</returns>
    /// <remarks>
    ///     This control keeps the toggle current, applies it to the bound view and raises <see cref="WireframeChanged" />.
    ///     Place the returned element once. A control that has given both commands away collapses itself.
    /// </remarks>
    public FrameworkElement DetachWireframeToggle()
    {
        VerifyAccess();
        return _slots.DetachToggle();
    }

    /// <summary>Gets the last observed wireframe setting, retained across clear and language changes.</summary>
    /// <remarks>Use this value in the next source's initial appearance before binding its controls.</remarks>
    public bool Wireframe { get; private set; }

    /// <summary>Occurs on the UI thread after <see cref="Wireframe" /> changed value.</summary>
    /// <remarks>
    ///     Raised when the bound view reports another setting: a press of the toggle, a host's call on the view, or a
    ///     newly bound view whose setting differs. Clearing a binding raises nothing.
    /// </remarks>
    public event EventHandler? WireframeChanged;

    /// <summary>Gets whether this control still shows a command of its own; false once a host has taken both.</summary>
    internal bool HoldsCommands => _slots.HoldsCommands;

    /// <summary>Revokes capture requests and drains the native picker and PNG write before borrowed window services retire.</summary>
    /// <returns>The single outstanding capture task, if any; repeated calls observe the same retirement.</returns>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return new ValueTask(_captureTask);
    }

    /// <summary>Removes observers without stopping playback or retiring the borrowed scene or source.</summary>
    public void Dispose()
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            ClearBindingCore();
        }
        finally
        {
            Loaded -= OnLoaded;
            _toggle.Click -= OnWireframe;
            _capture.Click -= OnCapture;
            _copyCommand.Click -= OnCopyCommand;
            _captureMenu.Hide();
            if (_localization is not null)
            {
                _localization.Language.Changed -= OnLanguageChanged;
            }

            _localization = null;
        }
    }

    /// <summary>Borrows the existing window's save picker without adding another window or source owner.</summary>
    /// <param name="window">Window services retained by the presenter through asynchronous disposal.</param>
    public void SetWindowServices(IWindowWorkflowServices window)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(window);
        _window = window;
        RefreshState();
    }

    /// <summary>Observes an adopted scene's rendering options without changing its appearance.</summary>
    /// <param name="view">The existing window-owned view with an adopted source.</param>
    /// <param name="sourceCancellation">Additional source lifetime checked before every command.</param>
    /// <exception cref="InvalidOperationException">The view has no usable adopted source.</exception>
    /// <exception cref="OperationCanceledException">The source or a newer binding supersedes this operation.</exception>
    public void Bind(NativeSceneView view, CancellationToken sourceCancellation = default)
    {
        Bind(view, null, sourceCancellation);
    }

    /// <summary>Binds native commands and an optional producer-supplied capture recipe to one adopted request.</summary>
    /// <param name="view">The exact retained native view.</param>
    /// <param name="createCaptureCommand">Formats immutable source options and current rendering state; null hides copying.</param>
    /// <param name="sourceCancellation">The source and selection lifetime.</param>
    /// <exception cref="InvalidOperationException">The source has not been adopted.</exception>
    /// <exception cref="OperationCanceledException">The source was canceled or replaced while binding.</exception>
    public void Bind(NativeSceneView view, Func<SceneCaptureState, string>? createCaptureCommand,
        CancellationToken sourceCancellation = default)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(view);
        sourceCancellation.ThrowIfCancellationRequested();
        var snapshot = view.Snapshot;
        if (!snapshot.IsSourceCurrent || snapshot.Document is not { } document ||
            snapshot.SceneIndex is not { } scene ||
            snapshot.State is not (NativeSceneViewState.Prepared or NativeSceneViewState.Presented))
        {
            throw new InvalidOperationException("Adopt a usable scene before binding rendering controls.");
        }

        var generation = ClearBindingCore();
        VerifyAlive();
        sourceCancellation.ThrowIfCancellationRequested();
        var current = view.Snapshot;
        if (generation != _generation || !current.IsSourceCurrent ||
            current.RequestIdentity != snapshot.RequestIdentity ||
            !ReferenceEquals(current.Document, document) || current.SceneIndex != scene ||
            current.State is not (NativeSceneViewState.Prepared or NativeSceneViewState.Presented))
        {
            throw new OperationCanceledException("The scene changed while its rendering controls were binding.");
        }

        _view = view;
        _document = document;
        _request = current.RequestIdentity;
        _scene = scene;
        _sourceCancellation = sourceCancellation;
        _formatCaptureCommand = createCaptureCommand;
        view.StateChanged += OnViewChanged;
        view.KeyDown += OnCaptureKeyDown;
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
        _captureCancellation?.Cancel();
        if (_view is not null)
        {
            _view.StateChanged -= OnViewChanged;
            _view.KeyDown -= OnCaptureKeyDown;
        }

        _formatCaptureCommand = null;
        _commandCopied = false;
        _captureMenu.Hide();
        _view = null;
        _document = null;
        _request = 0;
        _sourceCancellation = default;
        _error = null;
        _savedPath = null;
        RefreshState();
        return generation;
    }

    /// <summary>Updates retained captions through the containing window's display-language owner.</summary>
    /// <param name="localization">Borrowed localization controller, or null to detach.</param>
    public void SetLocalization(LocalizationController? localization)
    {
        VerifyAlive();
        if (ReferenceEquals(_localization, localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = localization;
        if (_localization is not null)
        {
            _localization.Language.Changed += OnLanguageChanged;
        }

        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Cancels a pending save when navigation hides the preview, retaining its camera and rendering settings.</summary>
    public void CancelCapture()
    {
        VerifyAccess();
        _captureCancellation?.Cancel();
        _captureMenu.Hide();
    }

    /// <summary>Checks exact scene and request identity before using state or dispatching a command.</summary>
    /// <param name="snapshot">The actual current snapshot from the borrowed view.</param>
    /// <returns>Whether this snapshot still belongs to the live, uncanceled binding.</returns>
    private bool IsCurrent(NativeSceneViewSnapshot? snapshot)
    {
        return !_disposed &&
               !_sourceCancellation.IsCancellationRequested && _view is not null &&
               snapshot is { IsSourceCurrent: true } &&
               snapshot.RequestIdentity == _request && ReferenceEquals(snapshot.Document, _document) &&
               snapshot.SceneIndex == _scene &&
               snapshot.State is NativeSceneViewState.Prepared or NativeSceneViewState.Presented;
    }

    /// <summary>Reflects actual rendering state, then tells the host when the wireframe setting changed.</summary>
    private void RefreshState()
    {
        var wireframe = Wireframe;
        ReflectState();
        if (Wireframe != wireframe && !_disposed)
        {
            WireframeChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Reflects actual rendering state without generating a user command or losing an unbound preference.</summary>
    private void ReflectState()
    {
        var generation = _generation;
        var snapshot = _view?.Snapshot;
        var current = IsCurrent(snapshot);
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            if (current)
            {
                Wireframe = snapshot!.Wireframe;
            }

            _toggle.IsChecked = Wireframe;
            if (generation != _generation)
            {
                return;
            }

            _toggle.IsEnabled = current;
            if (generation != _generation)
            {
                return;
            }

            var canSave = _window?.SupportsSaveFilePicker == true;
            var captureCaption =
                _strings.GetString(canSave ? "SceneRender.SaveImage" : "SceneRender.CopyCaptureCommand");
            _capture.Content = captureCaption;
            AutomationProperties.SetName(_capture, captureCaption);
            _capture.Visibility =
                canSave || _formatCaptureCommand is not null ? Visibility.Visible : Visibility.Collapsed;
            _capture.IsEnabled = current && snapshot!.CanCapture && _captureTask.IsCompleted &&
                                 (canSave || _formatCaptureCommand is not null);
            _copyCommand.IsEnabled = current && snapshot!.CanCapture && _formatCaptureCommand is not null &&
                                     _captureTask.IsCompleted;
            var menu = _formatCaptureCommand is null ? null : _captureMenu;
            if (!ReferenceEquals(_capture.Flyout, menu))
            {
                _capture.Flyout = menu;
            }

            if (generation != _generation)
            {
                return;
            }

            _status.Text = _error is not null ? _strings.Format("SceneRender.Error", _error) : "";
            // Save confirmation must not add a row and resize the viewport that was just captured.
            var copyHelp =
                _strings.GetString(_commandCopied ? "SceneRender.CommandCopied" : "SceneRender.CopyCaptureCommandHelp");
            var captureHelp = !canSave ? copyHelp :
                _savedPath is null ? _strings.GetString("SceneRender.SaveImageHelp") :
                _strings.Format("SceneRender.SavedImage", _savedPath);
            ToolTipService.SetToolTip(_capture, captureHelp);
            AutomationProperties.SetHelpText(_capture, captureHelp);
            ToolTipService.SetToolTip(_copyCommand, copyHelp);
            AutomationProperties.SetHelpText(_copyCommand, copyHelp);
            if (generation != _generation)
            {
                return;
            }

            _status.Visibility = _status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        finally
        {
            _updating = wasUpdating;
        }
    }

    /// <summary>Publishes one save job before invoking native capture or the modal destination picker.</summary>
    /// <param name="sender">The retained save-image button.</param>
    /// <param name="args">The native click.</param>
    private void OnCapture(SplitButton sender, SplitButtonClickEventArgs args)
    {
        if (_window?.SupportsSaveFilePicker != true)
        {
            CopyCaptureCommand();
            return;
        }

        if (_disposed || !_captureTask.IsCompleted || !IsCurrent(_view?.Snapshot) ||
            !_view!.Snapshot.CanCapture || _window?.SupportsSaveFilePicker != true)
        {
            return;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _captureTask = completion.Task;
        _captureCancellation = CancellationTokenSource.CreateLinkedTokenSource(_sourceCancellation);
        _ = SaveCaptureAsync(_view, _window, _generation, _captureCancellation, completion);
    }

    /// <summary>Copies the producer's command after validating this exact source both before and after formatting.</summary>
    /// <remarks>
    ///     Inspector highlights are transient overlays; Save image includes them, while scene commands reproduce the
    ///     render state.
    /// </remarks>
    private void CopyCaptureCommand()
    {
        if (_disposed || !_captureTask.IsCompleted || !IsCurrent(_view?.Snapshot) ||
            !_view!.Snapshot.CanCapture || _formatCaptureCommand is not { } format)
        {
            return;
        }

        var view = _view;
        var generation = _generation;
        try
        {
            _error = null;
            _commandCopied = false;
            var state = view.CaptureState();
            var command = format(state);
            ArgumentException.ThrowIfNullOrWhiteSpace(command);
            if (_disposed || generation != _generation || !IsCurrent(view.Snapshot))
            {
                return;
            }

            var package = new DataPackage();
            package.SetText(command);
            Clipboard.SetContent(package);
            // Materialize the text so the command remains pasteable after this source or app closes.
            Clipboard.Flush();
            if (!_disposed && generation == _generation && IsCurrent(view.Snapshot))
            {
                _commandCopied = true;
            }
        }
        catch (Exception failure)
        {
            if (_disposed || generation != _generation)
            {
                return;
            }

            _error = failure.Message;
        }

        if (!_disposed && generation == _generation)
        {
            RefreshState();
        }
    }

    /// <summary>Copies only after an explicit invocation of the retained capture menu item.</summary>
    /// <param name="sender">The native flyout item.</param>
    /// <param name="args">The click notification.</param>
    private void OnCopyCommand(object sender, RoutedEventArgs args)
    {
        CopyCaptureCommand();
    }

    /// <summary>Retains the viewer's P shortcut without intercepting text fields or background-window input.</summary>
    /// <param name="sender">The exact bound view.</param>
    /// <param name="args">A routed viewport key press.</param>
    private void OnCaptureKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Handled || args.Key != VirtualKey.P || args.KeyStatus.WasKeyDown ||
            !ReferenceEquals(sender, _view) || _view?.Content is not NativeViewport viewport ||
            viewport.XamlRoot is not { } root || !NativeSceneCameraFocus.IsForeground(root) ||
            NativeSceneCameraFocus.IsKeyDown(VirtualKey.Control) ||
            NativeSceneCameraFocus.IsKeyDown(VirtualKey.Menu))
        {
            return;
        }

        var focused = FocusManager.GetFocusedElement(root);
        if (!ReferenceEquals(focused, viewport) && !ReferenceEquals(focused, viewport.Panel))
        {
            return;
        }

        if (!_copyCommand.IsEnabled)
        {
            return;
        }

        args.Handled = true;
        CopyCaptureCommand();
    }

    /// <summary>Saves owned displayed pixels through the shared exporter, rejecting canceled or replaced preview requests.</summary>
    /// <param name="view">The exact adopted native view.</param>
    /// <param name="window">The borrowed picker owner.</param>
    /// <param name="generation">The captured binding identity.</param>
    /// <param name="cancellation">This job's linked lifetime.</param>
    /// <param name="completion">The published task drained by the presenter on shutdown.</param>
    private async Task SaveCaptureAsync(NativeSceneView view, IWindowWorkflowServices window, long generation,
        CancellationTokenSource cancellation, TaskCompletionSource completion)
    {
        try
        {
            _error = null;
            _savedPath = null;
            RefreshState();
            var token = cancellation.Token;
            // Capture before the modal picker: the detached image owns its pixels and represents the clicked frame.
            var image = view.CaptureFrame(token);
            var path = await window.PickSaveFileAsync("capture", _strings.GetString("SceneRender.PngImage"), [".png"],
                token);
            token.ThrowIfCancellationRequested();
            if (path is null || _disposed || generation != _generation || !IsCurrent(view.Snapshot))
            {
                return;
            }

            await PngExporter.SavePngAsync(image, path, cancellationToken: token);
            if (!_disposed && generation == _generation && !token.IsCancellationRequested)
            {
                _savedPath = path;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception failure)
        {
            if (!_disposed && generation == _generation)
            {
                _error = failure.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_captureCancellation, cancellation))
            {
                _captureCancellation = null;
            }

            cancellation.Dispose();
            completion.TrySetResult();
            if (!_disposed)
            {
                RefreshState();
            }
        }
    }

    /// <summary>Applies an explicit user toggle to the exact current source and reports command failures inline.</summary>
    /// <param name="sender">The retained wireframe toggle.</param>
    /// <param name="args">The native click after the toggle's checked value changes.</param>
    private void OnWireframe(object sender, RoutedEventArgs args)
    {
        if (_disposed || _updating)
        {
            return;
        }

        if (!IsCurrent(_view?.Snapshot))
        {
            ClearBinding();
            return;
        }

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
            if (_disposed || generation != _generation || !ReferenceEquals(view, _view))
            {
                return;
            }

            _error = failure.Message;
        }

        if (_disposed || generation != _generation || !ReferenceEquals(view, _view))
        {
            return;
        }

        if (!IsCurrent(view.Snapshot))
        {
            ClearBinding();
            return;
        }

        RefreshState();
    }

    /// <summary>Expires stale source commands before queued state notifications can change the preference.</summary>
    /// <param name="sender">The observed native scene view.</param>
    /// <param name="args">The queued state notification.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        if (!ReferenceEquals(sender, _view))
        {
            return;
        }

        if (!IsCurrent(_view?.Snapshot))
        {
            ClearBinding();
            return;
        }

        RefreshState();
    }

    /// <summary>Updates visible and accessible captions without recreating the toggle.</summary>
    private void RefreshCaptions()
    {
        _toggle.Content = _strings.GetString("SceneRender.Wireframe");
        AutomationProperties.SetName(_toggle, (string)_toggle.Content);
        ToolTipService.SetToolTip(_toggle, _strings.GetString("SceneRender.WireframeHelp"));
        _capture.Content = _strings.GetString("SceneRender.SaveImage");
        _copyCommand.Text = _strings.GetString("SceneRender.CopyCaptureCommand");
        AutomationProperties.SetName(_copyCommand, _copyCommand.Text);
        AutomationProperties.SetName(_capture, (string)_capture.Content);
        ToolTipService.SetToolTip(_capture, _strings.GetString("SceneRender.SaveImageHelp"));
    }

    /// <summary>Changes display text while retaining the exact source and rendering setting.</summary>
    /// <param name="sender">The window language owner.</param>
    /// <param name="args">The display-only notification.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        RefreshCaptions();
        RefreshState();
    }

    /// <summary>Resolves inherited window localization after this retained control is mounted.</summary>
    /// <param name="sender">This retained control.</param>
    /// <param name="args">The native loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        SetLocalization(Localization.Localization.GetContext(this));
    }

    /// <summary>Requires a live control and its owning UI thread.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects native control access from a foreign thread.</summary>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Scene rendering controls require their owning UI thread.");
        }
    }
}
