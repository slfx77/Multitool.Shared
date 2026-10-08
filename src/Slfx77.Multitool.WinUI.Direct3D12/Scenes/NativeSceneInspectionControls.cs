using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Displays the existing native view's exact selection, bounded history and current geometric evidence.</summary>
/// <remarks>
///     The view remains the sole selection and source owner. This control borrows it and the window's
///     localization; language changes never query geometry, navigate, sample animation or acquire a source.
/// </remarks>
public sealed class NativeSceneInspectionControls : UserControl, IDisposable
{
    private readonly Button _back = new() { MinWidth = 0 };
    private readonly Button _clear = new() { MinWidth = 0 };
    private readonly Button _frame = new() { MinWidth = 0, Content = new SymbolIcon(Symbol.ZoomIn) };
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    private readonly TextBlock _evidence = new()
        { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, IsTextSelectionEnabled = true };

    private readonly TextBlock _identity = new()
        { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, IsTextSelectionEnabled = true };

    private readonly TextBlock _provenance = new()
        { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, IsTextSelectionEnabled = true };

    private readonly Button _source = new() { MinWidth = 0, Visibility = Visibility.Collapsed };
    private bool _disposed;
    private NativeSceneCameraInput? _cameraInput;
    private long _cameraBinding;
    private ModelDocument? _document;
    private string? _failure;
    private bool _forceRefresh;
    private long _generation;
    private bool _lastCanFrameSelection;
    private bool _lastFollowsAuthoredCamera;
    private NativeSceneInspectionSnapshot? _lastInspection;
    private LocalizationController? _localization;
    private Action<NativeSceneInspectionSnapshot>? _navigateSource;
    private bool _refreshing;
    private bool _refreshPending;
    private long _request;
    private CancellationToken _sourceCancellation;
    private IStringCatalog _strings = SharedStrings.Create();
    private NativeSceneView? _view;

    /// <summary>Creates retained native commands and an AWE-style card without opening graphics or a source.</summary>
    public NativeSceneInspectionControls()
    {
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml")
        });
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        commands.Children.Add(_back);
        commands.Children.Add(_clear);
        commands.Children.Add(_frame);
        commands.Children.Add(_source);
        var details = new StackPanel { Spacing = 4 };
        details.Children.Add(SummaryText);
        details.Children.Add(_identity);
        details.Children.Add(_evidence);
        details.Children.Add(_provenance);
        details.Children.Add(_error);
        var content = new Grid { RowSpacing = 4 };
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var scroll = new ScrollViewer
        {
            Content = details, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        // Long command captions must not consume the width or measured height of the inspection text.
        var commandScroll = new ScrollViewer
        {
            Content = commands, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled
        };
        Grid.SetRow(commandScroll, 1);
        content.Children.Add(scroll);
        content.Children.Add(commandScroll);
        // Evidence must not resize the viewport that authorized it; long localized details remain scrollable.
        Content = new Border
        {
            Style = (Style)Resources["MultitoolCardBorderStyle"], Height = 112,
            Padding = new Thickness(8), Child = content
        };
        AutomationProperties.SetAutomationId(SummaryText, "SceneInspection.Selection");
        AutomationProperties.SetAutomationId(scroll, "SceneInspection.Details");
        AutomationProperties.SetAutomationId(commandScroll, "SceneInspection.Commands");
        AutomationProperties.SetAutomationId(_back, "SceneInspection.Back");
        AutomationProperties.SetAutomationId(_clear, "SceneInspection.Clear");
        AutomationProperties.SetAutomationId(_frame, "SceneInspection.Frame");
        AutomationProperties.SetAutomationId(_source, "SceneInspection.OpenSource");
        AutomationProperties.SetAutomationId(_identity, "SceneInspection.Identity");
        AutomationProperties.SetAutomationId(_provenance, "SceneInspection.Source");
        AutomationProperties.SetAutomationId(_evidence, "SceneInspection.Evidence");
        AutomationProperties.SetAutomationId(_error, "SceneInspection.Error");
        _back.Click += OnBack;
        _clear.Click += OnClear;
        _frame.Click += OnFrame;
        _source.Click += OnOpenSource;
        Loaded += OnLoaded;
        RefreshCaptions();
        RefreshState(true);
    }

    /// <summary>The retained selected-name or prompt text, also exposed for legacy composition callers.</summary>
    public TextBlock SummaryText { get; } = new()
    {
        TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>Detaches native and display observers before the presenter retires the borrowed view.</summary>
    public void Dispose()
    {
        VerifyAccess();
        if (_disposed) return;
        _disposed = true;
        try
        {
            ClearBindingCore();
        }
        finally
        {
            Loaded -= OnLoaded;
            _back.Click -= OnBack;
            _clear.Click -= OnClear;
            _frame.Click -= OnFrame;
            _source.Click -= OnOpenSource;
            if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
            _localization = null;
        }
    }

    /// <summary>Observes the view's exact current request without changing its selection or playback.</summary>
    /// <param name="view">An already adopted native view with inspection configured by its owner.</param>
    /// <param name="navigateSource">Optional real source/record navigation supplied by the producer; null hides the command.</param>
    /// <param name="sourceCancellation">The admitted source lifetime checked before every command and refresh.</param>
    /// <exception cref="InvalidOperationException">The view has no current adopted document.</exception>
    public void Bind(NativeSceneView view, Action<NativeSceneInspectionSnapshot>? navigateSource = null,
        CancellationToken sourceCancellation = default)
    {
        BindCore(view, navigateSource, null, sourceCancellation);
    }

    /// <summary>Observes inspection and enables framing through this view's existing camera owner.</summary>
    /// <param name="view">The already adopted native view.</param>
    /// <param name="navigateSource">Optional real source navigation; null hides that command.</param>
    /// <param name="cameraInput">The camera input already bound to the same view.</param>
    /// <param name="sourceCancellation">The source lifetime checked before every command.</param>
    /// <exception cref="InvalidOperationException">The view or its camera has no matching current binding.</exception>
    public void Bind(NativeSceneView view, Action<NativeSceneInspectionSnapshot>? navigateSource,
        NativeSceneCameraInput cameraInput, CancellationToken sourceCancellation)
    {
        ArgumentNullException.ThrowIfNull(cameraInput);
        BindCore(view, navigateSource, cameraInput, sourceCancellation);
    }

    /// <summary>Attaches borrowed source and optional camera observers after checking their exact identities.</summary>
    /// <param name="view">The adopted source owner.</param>
    /// <param name="navigateSource">Optional adapter navigation.</param>
    /// <param name="cameraInput">Optional matching camera input; no new camera is created.</param>
    /// <param name="sourceCancellation">The admitted source lifetime.</param>
    private void BindCore(NativeSceneView view, Action<NativeSceneInspectionSnapshot>? navigateSource,
        NativeSceneCameraInput? cameraInput, CancellationToken sourceCancellation)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(view);
        sourceCancellation.ThrowIfCancellationRequested();
        var state = view.Snapshot;
        if (!state.IsSourceCurrent || state.Document is null)
            throw new InvalidOperationException("Adopt the native scene before attaching inspection controls.");
        if (cameraInput is not null && !cameraInput.IsBoundToView(view))
            throw new InvalidOperationException("Inspection framing requires this view's bound camera input.");
        var cameraBinding = cameraInput?.BindingIdentity ?? 0;
        var generation = ClearBindingCore();
        VerifyAlive();
        sourceCancellation.ThrowIfCancellationRequested();
        var current = view.Snapshot;
        if (generation != _generation || !current.IsSourceCurrent || current.RequestIdentity != state.RequestIdentity ||
            !ReferenceEquals(current.Document, state.Document) ||
            (cameraInput is not null && (!cameraInput.IsBoundToView(view) || cameraInput.BindingIdentity != cameraBinding)))
            throw new OperationCanceledException("The inspection source changed while its controls were binding.",
                sourceCancellation);
        _view = view;
        _document = state.Document;
        _request = state.RequestIdentity;
        _sourceCancellation = sourceCancellation;
        _navigateSource = navigateSource;
        _cameraInput = cameraInput;
        _cameraBinding = cameraBinding;
        if (_cameraInput is not null) _cameraInput.StateChanged += OnCameraChanged;
        view.StateChanged += OnViewChanged;
        RefreshState(true);
    }

    /// <summary>Detaches the old request and callback without clearing the view's retained selection or source.</summary>
    public void ClearBinding()
    {
        VerifyAlive();
        ClearBindingCore();
    }

    /// <summary>Revokes borrowed request authority before publishing the empty control state.</summary>
    /// <returns>The new binding generation, used to reject reentrant replacements.</returns>
    private long ClearBindingCore()
    {
        var generation = checked(++_generation);
        if (_view is not null) _view.StateChanged -= OnViewChanged;
        if (_cameraInput is not null) _cameraInput.StateChanged -= OnCameraChanged;
        _cameraInput = null;
        _cameraBinding = 0;
        _view = null;
        _document = null;
        _request = 0;
        _navigateSource = null;
        _sourceCancellation = default;
        _lastInspection = null;
        _lastCanFrameSelection = false;
        _lastFollowsAuthoredCamera = false;
        _failure = null;
        RefreshState(true);
        return generation;
    }

    /// <summary>Changes only retained labels using the containing window's display-language owner.</summary>
    /// <param name="localization">The borrowed localization controller, or null for shared English defaults.</param>
    public void SetLocalization(LocalizationController? localization)
    {
        VerifyAlive();
        if (ReferenceEquals(_localization, localization)) return;
        if (_localization is not null) _localization.Language.Changed -= OnLanguageChanged;
        _localization = localization;
        if (_localization is not null) _localization.Language.Changed += OnLanguageChanged;
        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Checks exact request and document identity before exposing commands or retained targets.</summary>
    /// <returns>Whether the borrowed source remains the same current, uncanceled adopted request.</returns>
    private bool IsCurrent()
    {
        if (_disposed || _sourceCancellation.IsCancellationRequested || _view is null) return false;
        var state = _view.Snapshot;
        return state.IsSourceCurrent && state.RequestIdentity == _request && ReferenceEquals(state.Document, _document);
    }

    /// <summary>
    ///     Reads fresh controller evidence and updates controls only when selection, camera mode, evidence or display language
    ///     changes.
    /// </summary>
    /// <param name="force">Whether captions or a new binding require updating otherwise identical scalar state.</param>
    private void RefreshState(bool force = false)
    {
        _refreshPending = true;
        _forceRefresh |= force;
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            while (_refreshPending)
            {
                _refreshPending = false;
                var forced = _forceRefresh;
                _forceRefresh = false;
                PublishState(forced);
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>Publishes one immutable observation; reentrant binding or language callbacks schedule a final refresh.</summary>
    /// <param name="force">Whether identical evidence still needs its display captions refreshed.</param>
    private void PublishState(bool force)
    {
        var current = IsCurrent();
        // This getter expires stale geometry after camera/sample changes; saved snapshots never authorize evidence.
        var inspection = current ? _view!.Inspection : null;
        var followsAuthoredCamera = current && _view!.Snapshot.AuthoredCameraNodeIndex.HasValue;
        var canFrameSelection = current && !followsAuthoredCamera && IsCameraCurrent();
        if (!force && Equals(inspection, _lastInspection) && followsAuthoredCamera == _lastFollowsAuthoredCamera &&
            canFrameSelection == _lastCanFrameSelection) return;
        _lastInspection = inspection;
        _lastFollowsAuthoredCamera = followsAuthoredCamera;
        _lastCanFrameSelection = canFrameSelection;
        var document = _document;
        var sceneIndex = current ? _view!.Snapshot.SceneIndex : null;
        var request = _request;
        var strings = _strings;
        var failure = _failure;
        var canNavigate = _navigateSource is not null;
        var selected = inspection?.SelectedTarget is not null && inspection.SelectedNodeIndex is { } node &&
                       document is not null && (uint)node < (uint)document.Nodes.Count &&
                       ReferenceEquals(inspection.Domain?.CatalogIdentity, document);
        _back.IsEnabled = current && inspection?.HistoryCount > 0;
        _clear.IsEnabled = current && (selected || inspection?.HistoryCount > 0);
        // Empty selection guidance needs the full width, including with long localized captions.
        _back.Visibility = _clear.Visibility = _clear.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        _source.Visibility = canNavigate && selected ? Visibility.Visible : Visibility.Collapsed;
        _source.IsEnabled = current && selected && canNavigate;
        _frame.Visibility = selected && _cameraInput is not null ? Visibility.Visible : Visibility.Collapsed;
        _frame.IsEnabled = selected && canFrameSelection;
        if (selected)
        {
            var index = inspection!.SelectedNodeIndex!.Value;
            var label = document!.Nodes[index].Name;
            SummaryText.Text = string.IsNullOrWhiteSpace(label) ? strings.GetString("SceneInspection.Unnamed") : label;
            _identity.Text = strings.Format("SceneInspection.Identity", request,
                inspection.Domain!.SourceGeneration, sceneIndex, index, inspection.SelectedTarget!.OccurrenceIndex);
            _provenance.Text = strings.Format("SceneInspection.Source", document.Name,
                document.SourceIdentity ?? strings.GetString("SceneInspection.Unknown"));
            var evidence = inspection.CurrentResult;
            _evidence.Text = evidence is not null && evidence.Target.Equals(inspection.SelectedTarget)
                ? strings.Format("SceneInspection.HitDetails",
                    strings.GetString("SceneInspection.Kind." + evidence.Kind),
                    evidence.PrimitiveIndex is { } primitive ? primitive : strings.GetString("SceneInspection.Unknown"),
                    evidence.TriangleIndex is { } triangle ? triangle : strings.GetString("SceneInspection.Unknown"),
                    evidence.Distance is { } distance ? distance : strings.GetString("SceneInspection.Unknown"))
                : "";
        }
        else
        {
            SummaryText.Text = strings.GetString(followsAuthoredCamera
                ? "SceneInspection.AuthoredCameraPrompt" : "SceneInspection.Prompt");
            _identity.Text = "";
            _provenance.Text = "";
            _evidence.Text = "";
        }

        _identity.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        _provenance.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        _evidence.Visibility = _evidence.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ToolTipService.SetToolTip(_identity, _identity.Text);
        ToolTipService.SetToolTip(_evidence, _evidence.Text);
        ToolTipService.SetToolTip(_provenance, _provenance.Text);
        _error.Text = failure is null ? "" : strings.Format("SceneInspection.Error", failure);
        _error.Visibility = failure is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Delegates one real selection command and reports failures without replacing the source or navigation owner.</summary>
    /// <param name="command">The command to execute against this exact current borrowed view.</param>
    private void RunCommand(Action<NativeSceneView> command)
    {
        if (_disposed) return;
        if (!IsCurrent())
        {
            ClearBindingCore();
            return;
        }

        var view = _view!;
        var generation = _generation;
        try
        {
            _failure = null;
            command(view);
        }
        catch (Exception exception)
        {
            if (_disposed || !ReferenceEquals(view, _view) || generation != _generation) return;
            _failure = exception.Message;
        }

        if (!_disposed && ReferenceEquals(view, _view) && generation == _generation) RefreshState(true);
    }

    /// <summary>Restores the previous exact target and immediately refreshes history availability without a new pick.</summary>
    /// <param name="sender">The retained Back button.</param>
    /// <param name="args">The native invocation.</param>
    private void OnBack(object sender, RoutedEventArgs args)
    {
        RunCommand(static view => view.BackInspection());
    }

    /// <summary>Clears the controller's current selection and history without changing camera or playback.</summary>
    /// <param name="sender">The retained Clear button.</param>
    /// <param name="args">The native invocation.</param>
    private void OnClear(object sender, RoutedEventArgs args)
    {
        RunCommand(static view => view.ClearInspection());
    }

    /// <summary>Frames the current selected placement without replacing selection, history or playback.</summary>
    /// <param name="sender">The retained framing button.</param>
    /// <param name="args">The native invocation.</param>
    private void OnFrame(object sender, RoutedEventArgs args)
    {
        RunCommand(_ =>
        {
            if (IsCameraCurrent()) _cameraInput!.FrameSelection();
        });
    }

    /// <summary>Rejects an input rebound to another request even before its queued notification arrives.</summary>
    /// <returns>Whether the original camera binding still belongs to the observed view.</returns>
    private bool IsCameraCurrent()
    {
        return _view is not null && _cameraInput is { } input && input.IsBoundToView(_view) &&
               input.BindingIdentity == _cameraBinding;
    }

    /// <summary>Refreshes framing availability when the borrowed camera binding or mode changes.</summary>
    /// <param name="sender">The observed camera input.</param>
    /// <param name="args">Its state notification.</param>
    private void OnCameraChanged(object? sender, EventArgs args)
    {
        if (!_disposed && ReferenceEquals(sender, _cameraInput)) RefreshState();
    }

    /// <summary>Invokes only an explicit producer callback with a freshly revalidated source-domain selection.</summary>
    /// <param name="sender">The optional source navigation button.</param>
    /// <param name="args">The native invocation.</param>
    private void OnOpenSource(object sender, RoutedEventArgs args)
    {
        RunCommand(view =>
        {
            var inspection = view.Inspection;
            if (inspection.SelectedTarget is not null && ReferenceEquals(inspection.Domain?.CatalogIdentity, _document))
                _navigateSource?.Invoke(inspection);
        });
    }

    /// <summary>Refreshes the same source after selection, Back, camera, sample or retirement changes.</summary>
    /// <param name="sender">The observed view.</param>
    /// <param name="args">Its dispatcher notification.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _view)) return;
        if (!IsCurrent())
        {
            ClearBindingCore();
            return;
        }

        RefreshState();
    }

    /// <summary>Updates native button captions, names and tooltips without issuing their commands.</summary>
    private void RefreshCaptions()
    {
        _back.Content = _strings.GetString("SceneInspection.Back");
        _clear.Content = _strings.GetString("SceneInspection.Clear");
        _source.Content = _strings.GetString("SceneInspection.OpenSource");
        AutomationProperties.SetName(_back, (string)_back.Content);
        AutomationProperties.SetName(_clear, (string)_clear.Content);
        AutomationProperties.SetName(_frame, _strings.GetString("SceneInspection.Frame"));
        AutomationProperties.SetName(_source, (string)_source.Content);
        ToolTipService.SetToolTip(_back, _strings.GetString("SceneInspection.BackHelp"));
        ToolTipService.SetToolTip(_clear, _strings.GetString("SceneInspection.ClearHelp"));
        ToolTipService.SetToolTip(_frame, _strings.GetString("SceneInspection.FrameHelp"));
        ToolTipService.SetToolTip(_source, _strings.GetString("SceneInspection.OpenSourceHelp"));
    }

    /// <summary>Reformats retained source values using the new display language without changing selection or playback.</summary>
    /// <param name="sender">The borrowed window language.</param>
    /// <param name="args">The display-only notification.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed) return;
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        RefreshCaptions();
        RefreshState(true);
    }

    /// <summary>Uses an inherited localization context when the containing pane supplies one.</summary>
    /// <param name="sender">This retained control.</param>
    /// <param name="args">The native mounting event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (!_disposed && Localization.Localization.GetContext(this) is { } context)
            SetLocalization(context);
    }

    /// <summary>Requires a live control on its owning native dispatcher.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects native control access from a foreign thread.</summary>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess)
            throw new InvalidOperationException("Scene inspection controls require their owning UI thread.");
    }
}
