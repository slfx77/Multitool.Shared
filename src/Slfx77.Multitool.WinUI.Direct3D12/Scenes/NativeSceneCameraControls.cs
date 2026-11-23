using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Presents compact native commands for the scene's existing registered camera input owner.</summary>
/// <remarks>
///     This control borrows input and localization; it owns no camera, movement clock, source or
///     collision provider. Clear before source replacement and dispose before retiring its input owner.
/// </remarks>
public sealed class NativeSceneCameraControls : UserControl, IDisposable
{
    private readonly MenuFlyoutSubItem _authored = new();
    private readonly List<ToggleMenuFlyoutItem> _authoredRows = [];
    private readonly ComboBoxItem _fly = new() { Tag = CameraMotionMode.Fly };
    private readonly Button _frame = new() { MinWidth = 0 };
    private readonly ToggleMenuFlyoutItem _freeCamera = new();
    private readonly ComboBox _mode = new() { MinWidth = 86, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly MenuFlyoutItem[] _namedViews;
    private readonly ComboBoxItem _orbit = new() { Tag = CameraMotionMode.Orbit };
    private readonly ToggleMenuFlyoutItem _orthographic = new() { Tag = CameraProjection.Orthographic };
    private readonly ToggleMenuFlyoutItem _perspective = new() { Tag = CameraProjection.Perspective };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly MenuFlyout _viewMenu = new();
    private readonly DropDownButton _views = new() { MinWidth = 0 };
    private readonly ComboBoxItem _walk = new() { Tag = CameraMotionMode.Walk };
    private bool _disposed;
    private string? _error;
    private long _generation;
    private NativeSceneCameraInput? _input;
    private long _inputBinding;
    private LocalizationController? _localization;
    private bool _presentationActive = true;
    private CancellationToken _sourceCancellation;
    private IStringCatalog _strings = SharedStrings.Create();
    private bool _updating;

    /// <summary>Creates retained native menus without acquiring a source or changing any camera.</summary>
    public NativeSceneCameraControls()
    {
        var commands = new ResponsiveCommandPanel();
        commands.Children.Add(_mode);
        commands.Children.Add(_views);
        commands.Children.Add(_frame);
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(commands);
        panel.Children.Add(_status);
        Content = panel;
        _mode.Items.Add(_orbit);
        _mode.Items.Add(_fly);
        _authored.Items.Add(_freeCamera);
        _viewMenu.Items.Add(_authored);
        _viewMenu.Items.Add(new MenuFlyoutSeparator());
        _viewMenu.Items.Add(_perspective);
        _viewMenu.Items.Add(_orthographic);
        _viewMenu.Items.Add(new MenuFlyoutSeparator());
        _namedViews = Enum.GetValues<CameraNamedView>().Select(view => new MenuFlyoutItem { Tag = view }).ToArray();
        foreach (var item in _namedViews)
        {
            _viewMenu.Items.Add(item);
            AutomationProperties.SetAutomationId(item, "SceneCamera.View." + item.Tag);
            item.Click += OnNamedView;
        }

        _views.Flyout = _viewMenu;
        AutomationProperties.SetAutomationId(_mode, "SceneCamera.Mode");
        AutomationProperties.SetAutomationId(_orbit, "SceneCamera.Mode.Orbit");
        AutomationProperties.SetAutomationId(_fly, "SceneCamera.Mode.Fly");
        AutomationProperties.SetAutomationId(_walk, "SceneCamera.Mode.Walk");
        AutomationProperties.SetAutomationId(_views, "SceneCamera.Views");
        AutomationProperties.SetAutomationId(_frame, "SceneCamera.Frame");
        AutomationProperties.SetAutomationId(_perspective, "SceneCamera.Projection.Perspective");
        AutomationProperties.SetAutomationId(_orthographic, "SceneCamera.Projection.Orthographic");
        AutomationProperties.SetAutomationId(_status, "SceneCamera.Status");
        AutomationProperties.SetAutomationId(_authored, "SceneCamera.Authored");
        AutomationProperties.SetAutomationId(_freeCamera, "SceneCamera.Free");
        _freeCamera.Click += OnAuthoredCamera;
        _mode.SelectionChanged += OnModeChanged;
        _perspective.Click += OnProjection;
        _orthographic.Click += OnProjection;
        _frame.Click += OnFrame;
        Loaded += OnLoaded;
        RefreshCaptions();
        RefreshState();
    }

    /// <summary>Detaches source and display observers while leaving the borrowed input and source alive.</summary>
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
            _mode.SelectionChanged -= OnModeChanged;
            _perspective.Click -= OnProjection;
            _orthographic.Click -= OnProjection;
            _frame.Click -= OnFrame;
            _freeCamera.Click -= OnAuthoredCamera;
            foreach (var item in _namedViews)
            {
                item.Click -= OnNamedView;
            }

            if (_localization is not null)
            {
                _localization.Language.Changed -= OnLanguageChanged;
            }

            _localization = null;
        }
    }

    /// <summary>Observes an already bound camera without selecting a mode or issuing a camera command.</summary>
    /// <param name="input">The view's existing registered input owner.</param>
    /// <param name="sourceCancellation">Optional additional source lifetime checked before every command.</param>
    /// <exception cref="InvalidOperationException">The input has no current source binding.</exception>
    /// <exception cref="OperationCanceledException">The source or a newer control binding supersedes this operation.</exception>
    public void Bind(NativeSceneCameraInput input, CancellationToken sourceCancellation = default)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(input);
        sourceCancellation.ThrowIfCancellationRequested();
        if (!input.IsBound)
        {
            throw new InvalidOperationException("Bind the native camera before attaching its controls.");
        }

        var inputBinding = input.BindingIdentity;
        var generation = ClearBindingCore();
        VerifyAlive();
        sourceCancellation.ThrowIfCancellationRequested();
        if (generation != _generation || !input.IsBound || input.BindingIdentity != inputBinding)
        {
            throw new OperationCanceledException("The camera changed while its controls were binding.");
        }

        _input = input;
        _inputBinding = inputBinding;
        _sourceCancellation = sourceCancellation;
        input.StateChanged += OnInputChanged;
        BindAuthoredRows(input);
        RefreshState();
    }

    /// <summary>Detaches commands and closes the transient menu without stopping or resetting the borrowed camera.</summary>
    public void ClearBinding()
    {
        VerifyAlive();
        ClearBindingCore();
    }

    /// <summary>Dismisses transient controls and gates commands while retaining the borrowed camera and source.</summary>
    /// <param name="active">Whether the owning pane currently presents this camera's 3D preview.</param>
    /// <remarks>
    ///     Source validity remains independent of visibility. Navigation closes both native popups before
    ///     their callbacks can issue commands; returning refreshes the existing selection without rebinding input.
    ///     Language changes continue to update retained controls while inactive.
    /// </remarks>
    public void SetPresentationActive(bool active)
    {
        VerifyAlive();
        _presentationActive = active;
        if (!active)
        {
            DismissTransientControls();
        }

        RefreshState();
    }

    /// <summary>Revokes the old input before native popup or selection callbacks can run.</summary>
    /// <returns>The generation that began this clear operation.</returns>
    private long ClearBindingCore()
    {
        var generation = checked(++_generation);
        if (_input is not null)
        {
            _input.StateChanged -= OnInputChanged;
        }

        _input = null;
        ClearAuthoredRows();
        _inputBinding = 0;
        _sourceCancellation = default;
        _error = null;
        DismissTransientControls();
        if (generation == _generation)
        {
            RefreshState();
        }

        return generation;
    }

    /// <summary>Closes the mode selector and view menu after their command authority has been revoked.</summary>
    private void DismissTransientControls()
    {
        _mode.IsDropDownOpen = false;
        _viewMenu.Hide();
    }

    /// <summary>Updates retained captions using the containing window's language without issuing camera commands.</summary>
    /// <param name="localization">Borrowed window display-language owner, or null to detach.</param>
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

    /// <summary>Checks exact input generation even before queued source-change notifications arrive.</summary>
    /// <returns>Whether commands still belong to this uncanceled input binding.</returns>
    private bool IsCurrent()
    {
        return !_disposed && !_sourceCancellation.IsCancellationRequested &&
               _input is { IsBound: true } input && input.BindingIdentity == _inputBinding;
    }

    /// <summary>Publishes actual camera state into existing menu rows without synthesizing user input.</summary>
    private void RefreshState()
    {
        var current = IsCurrent();
        var interactive = current && _presentationActive;
        var input = _input;
        var generation = _generation;
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            var canWalk = current && input!.CanWalk;
            if (canWalk && !_mode.Items.Contains(_walk))
            {
                _mode.Items.Add(_walk);
            }
            else if (!canWalk && _mode.Items.Contains(_walk))
            {
                // WinUI must detach its selection before the selected Walk row is removed during a rebind.
                // The update guard keeps this programmatic clear from issuing another camera command.
                _mode.SelectedItem = null;
                if (generation != _generation)
                {
                    return;
                }

                _mode.Items.Remove(_walk);
            }

            if (generation != _generation)
            {
                return;
            }

            _mode.SelectedItem = current
                ? input!.Mode switch
                {
                    CameraMotionMode.Orbit => _orbit,
                    CameraMotionMode.Fly => _fly,
                    CameraMotionMode.Walk => _walk,
                    _ => null
                }
                : null;
            if (generation != _generation)
            {
                return;
            }

            var authoredNode = current ? input!.AuthoredCameraNodeIndex : null;
            var free = current && authoredNode is null;
            var lens = authoredNode is { } node && input!.AuthoredCameraDocument is { } document
                ? document.Cameras[document.Nodes[node].CameraIndex!.Value].Perspective is not null
                : input?.State?.Lens.IsPerspective;
            _perspective.IsChecked = current && lens == true;
            _orthographic.IsChecked = current && lens == false;
            _freeCamera.IsChecked = free;
            _authored.IsEnabled = interactive && _authoredRows.Count != 0;
            foreach (var row in _authoredRows)
            {
                row.IsChecked = authoredNode == (int)row.Tag;
                row.IsEnabled = interactive;
            }

            _freeCamera.IsEnabled = interactive;
            var freeCommands = free && interactive;
            _perspective.IsEnabled = freeCommands;
            _orthographic.IsEnabled = freeCommands;
            foreach (var row in _namedViews)
            {
                row.IsEnabled = freeCommands;
            }

            _mode.IsEnabled = freeCommands;
            _views.IsEnabled = interactive;
            _frame.IsEnabled = freeCommands;
            var error = _error ?? input?.Failure?.Message;
            _status.Text = error is null ? "" : _strings.Format("SceneCamera.Error", error);
            _status.Visibility = _status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        finally
        {
            _updating = wasUpdating;
        }
    }

    /// <summary>Runs one actual input command and keeps native event failures within the status presentation.</summary>
    /// <param name="command">Command delegated to the registered input owner.</param>
    private void RunCommand(Action<NativeSceneCameraInput> command)
    {
        if (_disposed || _updating || !_presentationActive)
        {
            return;
        }

        if (!IsCurrent())
        {
            ClearBinding();
            return;
        }

        var input = _input!;
        var generation = _generation;
        try
        {
            _error = null;
            _sourceCancellation.ThrowIfCancellationRequested();
            command(input);
        }
        catch (Exception failure)
        {
            if (_disposed || generation != _generation || !ReferenceEquals(input, _input))
            {
                return;
            }

            _error = failure.Message;
        }

        if (!_disposed && generation == _generation && ReferenceEquals(input, _input))
        {
            RefreshState();
        }
    }

    /// <summary>Changes movement mode only from the retained selector's explicit native event.</summary>
    /// <param name="sender">The retained mode selector.</param>
    /// <param name="args">The native selection change.</param>
    private void OnModeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_mode.SelectedItem is ComboBoxItem { Tag: CameraMotionMode mode })
        {
            RunCommand(input => input.SetMode(mode));
        }
    }

    /// <summary>Delegates the selected projection without modifying source or animation state.</summary>
    /// <param name="sender">The selected projection item.</param>
    /// <param name="args">The native invocation.</param>
    private void OnProjection(object sender, RoutedEventArgs args)
    {
        if (sender is ToggleMenuFlyoutItem { Tag: CameraProjection projection })
        {
            RunCommand(input => input.SetProjection(projection));
        }
    }

    /// <summary>Delegates an exact axis or axonometric preset to the input owner.</summary>
    /// <param name="sender">The selected named-view item.</param>
    /// <param name="args">The native invocation.</param>
    private void OnNamedView(object sender, RoutedEventArgs args)
    {
        if (sender is MenuFlyoutItem { Tag: CameraNamedView view })
        {
            RunCommand(input => input.SetNamedView(view));
        }
    }

    /// <summary>Frames actual source bounds through the existing registered input.</summary>
    /// <param name="sender">The retained frame button.</param>
    /// <param name="args">The native invocation.</param>
    private void OnFrame(object sender, RoutedEventArgs args)
    {
        RunCommand(static input => input.Frame());
    }

    /// <summary>Creates source-bound rows using placement indices, retaining duplicate labels as distinct choices.</summary>
    /// <param name="input">The newly bound input owner whose document supplies labels only.</param>
    private void BindAuthoredRows(NativeSceneCameraInput input)
    {
        foreach (var node in input.AuthoredCameras)
        {
            var row = new ToggleMenuFlyoutItem { Tag = node };
            AutomationProperties.SetAutomationId(row, "SceneCamera.Authored.Node." + node);
            row.Click += OnAuthoredCamera;
            _authoredRows.Add(row);
            _authored.Items.Add(row);
        }

        RefreshAuthoredCaptions();
    }

    /// <summary>Detaches old source rows before any delayed popup event can issue a selection.</summary>
    private void ClearAuthoredRows()
    {
        foreach (var row in _authoredRows)
        {
            row.Click -= OnAuthoredCamera;
            _authored.Items.Remove(row);
        }

        _authoredRows.Clear();
    }

    /// <summary>Selects an exact current placement or restores the retained free view without changing playback.</summary>
    /// <param name="sender">The current source's native camera row.</param>
    /// <param name="args">The explicit native invocation.</param>
    private void OnAuthoredCamera(object sender, RoutedEventArgs args)
    {
        if (ReferenceEquals(sender, _freeCamera))
        {
            RunCommand(static input => input.SelectAuthoredCamera(null));
        }
        else if (sender is ToggleMenuFlyoutItem row && _authoredRows.Contains(row) && row.Tag is int node)
        {
            RunCommand(input => input.SelectAuthoredCamera(node));
        }
    }

    /// <summary>Refreshes retained placement captions without changing selection or depending on unique names.</summary>
    private void RefreshAuthoredCaptions()
    {
        _authored.Text = _strings.GetString("SceneCamera.Authored");
        _freeCamera.Text = _strings.GetString("SceneCamera.Free");
        var document = _input?.AuthoredCameraDocument;
        foreach (var row in _authoredRows)
        {
            var node = (int)row.Tag;
            var placement = document?.Nodes[node];
            var camera = placement?.CameraIndex is { } cameraIndex ? document!.Cameras[cameraIndex] : null;
            var label = !string.IsNullOrWhiteSpace(camera?.Name) ? camera.Name : placement?.Name;
            if (string.IsNullOrWhiteSpace(label))
            {
                label = _strings.GetString("SceneCamera.Unnamed");
            }

            row.Text = _strings.Format("SceneCamera.Placement", label, node);
            ToolTipService.SetToolTip(row, _strings.GetString("SceneCamera.AuthoredHelp"));
            AutomationProperties.SetName(row, row.Text);
            AutomationProperties.SetHelpText(row, _strings.GetString("SceneCamera.AuthoredHelp"));
        }
    }

    /// <summary>Clears stale source commands or refreshes the same retained source's actual state.</summary>
    /// <param name="sender">The observed input owner.</param>
    /// <param name="args">Its queued state change.</param>
    private void OnInputChanged(object? sender, EventArgs args)
    {
        if (!ReferenceEquals(sender, _input))
        {
            return;
        }

        if (!IsCurrent())
        {
            ClearBinding();
            return;
        }

        RefreshState();
    }

    /// <summary>Refreshes captions in retained controls and unopened menus without changing selected identities.</summary>
    private void RefreshCaptions()
    {
        ComboBoxCaption.SetText(_orbit, _strings.GetString("SceneCamera.Mode.Orbit"));
        ComboBoxCaption.SetText(_fly, _strings.GetString("SceneCamera.Mode.Fly"));
        ComboBoxCaption.SetText(_walk, _strings.GetString("SceneCamera.Mode.Walk"));
        _views.Content = _strings.GetString("SceneCamera.Views");
        _frame.Content = _strings.GetString("SceneCamera.Frame");
        _perspective.Text = _strings.GetString("SceneCamera.Projection.Perspective");
        _orthographic.Text = _strings.GetString("SceneCamera.Projection.Orthographic");
        foreach (var item in _namedViews)
        {
            item.Text = _strings.GetString("SceneCamera.View." + item.Tag);
        }

        AutomationProperties.SetName(_mode, _strings.GetString("SceneCamera.Mode"));
        AutomationProperties.SetName(_views, (string)_views.Content);
        AutomationProperties.SetName(_frame, (string)_frame.Content);
        ToolTipService.SetToolTip(_mode, _strings.GetString("SceneCamera.ModeHelp"));
        ToolTipService.SetToolTip(_frame, _strings.GetString("SceneCamera.FrameHelp"));
        RefreshAuthoredCaptions();
    }

    /// <summary>Changes display text only; source binding, movement mode and camera state remain untouched.</summary>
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

    /// <summary>Resolves inherited window localization after native mounting.</summary>
    /// <param name="sender">This retained control.</param>
    /// <param name="args">The native loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        SetLocalization(Localization.Localization.GetContext(this));
    }

    /// <summary>Requires the owning UI thread and a live control.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects access from a thread that does not own these native controls.</summary>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Scene camera controls require their owning UI thread.");
        }
    }
}
