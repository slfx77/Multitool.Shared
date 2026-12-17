using System.Diagnostics.CodeAnalysis;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Displays the existing native view's exact selection, bounded history and current geometric evidence.</summary>
/// <remarks>
///     The view remains the sole selection and source owner. This control borrows it and the window's
///     localization; language changes never query geometry, navigate, sample animation or acquire a source.
/// </remarks>
public sealed class NativeSceneInspectionControls : UserControl, IDisposable
{
    private readonly PresentationActivity _activity;
    private readonly Button _back = new() { MinWidth = 0 };
    private readonly Button _clear = new() { MinWidth = 0 };
    private readonly Button _detailsButton = new() { MinWidth = 0, Content = new SymbolIcon(Symbol.More) };
    private readonly Flyout _detailsFlyout = new();
    private readonly Grid _detailsLayout;
    private readonly ScrollViewer _detailsScroll;
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    private readonly TextBlock _evidence = new()
        { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

    private readonly Button _frame = new() { MinWidth = 0, Content = new SymbolIcon(Symbol.ZoomIn) };
    private readonly TextBlock _guidance = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

    private readonly TextBlock _identity = new()
        { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

    private readonly TextBlock _provenance = new()
        { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

    private readonly Button _source = new() { MinWidth = 0, Visibility = Visibility.Collapsed };
    private long _cameraBinding;
    private NativeSceneCameraInput? _cameraInput;
    private bool _disposed;
    private ModelDocument? _document;
    private string? _failure;
    private bool _forceRefresh;
    private long _generation;
    private bool _lastCanFrameSelection;
    private bool _lastDetailsOpen;
    private bool _lastFollowsAuthoredCamera;
    private NativeSceneInspectionSnapshot? _lastInspection;
    private LocalizationController? _localization;
    private Action<NativeSceneInspectionSnapshot>? _navigateSource;

    [SuppressMessage("Major Code Smell",
        "S1450:Private fields only used as local variables in methods should become local variables",
        Justification = "Pending state survives reentrant refresh calls; a local would discard the queued update.")]
    private bool _refreshPending;

    private bool _refreshing;

    private long _request;
    private bool _showsAuthoredCameraPrompt = true;
    private bool _showsIdlePrompt = true;
    private CancellationToken _sourceCancellation;
    private CancellationTokenRegistration _sourceRetired;
    private IStringCatalog _strings = SharedStrings.Create();
    private NativeSceneView? _view;

    /// <summary>Creates retained native commands and a plain one-line row without opening graphics or a source.</summary>
    public NativeSceneInspectionControls()
    {
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        commands.Children.Add(_back);
        commands.Children.Add(_clear);
        commands.Children.Add(_frame);
        commands.Children.Add(_source);
        var details = new StackPanel { Spacing = 4 };
        details.Children.Add(_guidance);
        details.Children.Add(_identity);
        details.Children.Add(_evidence);
        details.Children.Add(_provenance);
        details.Children.Add(_error);
        _detailsLayout = new Grid { RowSpacing = 4, MaxWidth = 560, MaxHeight = 400 };
        _detailsLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _detailsLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _detailsScroll = new ScrollViewer
        {
            Content = details, MaxHeight = 352, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Disabled
        };
        // Full command captions retain keyboard access without widening the flyout.
        var commandScroll = new ScrollViewer
        {
            Content = commands, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled
        };
        Grid.SetRow(commandScroll, 1);
        _detailsLayout.Children.Add(_detailsScroll);
        _detailsLayout.Children.Add(commandScroll);
        _detailsFlyout.Content = _detailsLayout;
        _detailsFlyout.FlyoutPresenterStyle = new Style(typeof(FlyoutPresenter))
        {
            Setters =
            {
                new Setter(MaxWidthProperty, double.PositiveInfinity),
                new Setter(HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch)
            }
        };
        var summary = new Grid { ColumnSpacing = 8 };
        summary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        summary.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        summary.Children.Add(SummaryText);
        Grid.SetColumn(_detailsButton, 1);
        summary.Children.Add(_detailsButton);
        // The compact row has the same minimum height before and after a pick, without a card around it
        // (owner request, October 2026). Full evidence opens outside layout so it cannot resize its authorizing viewport.
        Content = new Border { MinHeight = 32, Child = summary };
        _activity = new PresentationActivity(this, _detailsFlyout.Hide);
        AutomationProperties.SetAutomationId(SummaryText, "SceneInspection.Selection");
        AutomationProperties.SetAutomationId(_detailsScroll, "SceneInspection.Details");
        AutomationProperties.SetAutomationId(_detailsButton, "SceneInspection.ShowDetails");
        AutomationProperties.SetAutomationId(_guidance, "SceneInspection.Guidance");
        AutomationProperties.SetAutomationId(commandScroll, "SceneInspection.Commands");
        AutomationProperties.SetAutomationId(_back, "SceneInspection.Back");
        AutomationProperties.SetAutomationId(_clear, "SceneInspection.Clear");
        AutomationProperties.SetAutomationId(_frame, "SceneInspection.Frame");
        AutomationProperties.SetAutomationId(_source, "SceneInspection.OpenSource");
        AutomationProperties.SetAutomationId(_identity, "SceneInspection.Identity");
        AutomationProperties.SetAutomationId(_provenance, "SceneInspection.Source");
        AutomationProperties.SetAutomationId(_evidence, "SceneInspection.Evidence");
        AutomationProperties.SetAutomationId(_error, "SceneInspection.Error");
        _detailsButton.Click += OnDetailsClick;
        _detailsFlyout.Closed += OnDetailsClosed;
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
        TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1,
        IsTextSelectionEnabled = true, VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>
    ///     Gets or sets whether the row shows its prompt and its details command while nothing is selected; true by
    ///     default.
    /// </summary>
    /// <remarks>
    ///     False leaves the idle row empty at its usual height: no prompt text, and the details command reserved
    ///     (invisible, disabled and outside the control view) until there is a selection, selection history or an
    ///     inspection failure. The command stays presented while its flyout is open, so the flyout's focus can return
    ///     to it; once the flyout has closed it is reserved, and a command that holds keyboard focus then gives it to
    ///     the view's mounted viewport first. NativeScenePreview sets it false because its controls help strip shows
    ///     the prompt.
    /// </remarks>
    internal bool ShowsIdlePrompt
    {
        get => _showsIdlePrompt;
        set
        {
            VerifyAlive();
            if (_showsIdlePrompt == value)
            {
                return;
            }

            _showsIdlePrompt = value;
            RefreshState(true);
        }
    }

    /// <summary>
    ///     Gets or sets whether the row shows the authored-camera prompt while an authored camera is followed and
    ///     nothing is selected, also when <see cref="ShowsIdlePrompt" /> is false; true by default.
    /// </summary>
    /// <remarks>
    ///     NativeScenePreview sets it false while its controls help strip, which shows the same prompt, is shown, so
    ///     the notice that the camera follows the file stays on screen when that strip is hidden. Only stored once the
    ///     control is disposed.
    /// </remarks>
    internal bool ShowsAuthoredCameraPrompt
    {
        get => _showsAuthoredCameraPrompt;
        set
        {
            VerifyAccess();
            if (_showsAuthoredCameraPrompt == value)
            {
                return;
            }

            _showsAuthoredCameraPrompt = value;
            if (!_disposed)
            {
                RefreshState(true);
            }
        }
    }

    /// <summary>Detaches native and display observers before the presenter retires the borrowed view.</summary>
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
            _detailsButton.Click -= OnDetailsClick;
            _detailsFlyout.Closed -= OnDetailsClosed;
            _activity.Dispose();
            _back.Click -= OnBack;
            _clear.Click -= OnClear;
            _frame.Click -= OnFrame;
            _source.Click -= OnOpenSource;
            if (_localization is not null)
            {
                _localization.Language.Changed -= OnLanguageChanged;
            }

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
        {
            throw new InvalidOperationException("Adopt the native scene before attaching inspection controls.");
        }

        if (cameraInput is not null && !cameraInput.IsBoundToView(view))
        {
            throw new InvalidOperationException("Inspection framing requires this view's bound camera input.");
        }

        var cameraBinding = cameraInput?.BindingIdentity ?? 0;
        var generation = ClearBindingCore();
        VerifyAlive();
        sourceCancellation.ThrowIfCancellationRequested();
        var current = view.Snapshot;
        if (generation != _generation || !current.IsSourceCurrent || current.RequestIdentity != state.RequestIdentity ||
            !ReferenceEquals(current.Document, state.Document) ||
            (cameraInput is not null &&
             (!cameraInput.IsBoundToView(view) || cameraInput.BindingIdentity != cameraBinding)))
        {
            throw new OperationCanceledException("The inspection source changed while its controls were binding.",
                sourceCancellation);
        }

        _view = view;
        _document = state.Document;
        _request = state.RequestIdentity;
        _sourceCancellation = sourceCancellation;
        _navigateSource = navigateSource;
        _cameraInput = cameraInput;
        _cameraBinding = cameraBinding;
        if (_cameraInput is not null)
        {
            _cameraInput.StateChanged += OnCameraChanged;
        }

        view.StateChanged += OnViewChanged;
        _sourceRetired = sourceCancellation.Register(() => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && _generation == generation && sourceCancellation.IsCancellationRequested)
            {
                ClearBinding();
            }
        }));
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
        _sourceRetired.Dispose();
        _sourceRetired = default;
        if (_view is not null)
        {
            _view.StateChanged -= OnViewChanged;
        }

        if (_cameraInput is not null)
        {
            _cameraInput.StateChanged -= OnCameraChanged;
        }

        _cameraInput = null;
        _cameraBinding = 0;
        _view = null;
        _document = null;
        _request = 0;
        _navigateSource = null;
        _sourceCancellation = default;
        _lastInspection = null;
        _lastCanFrameSelection = false;
        _lastDetailsOpen = false;
        _lastFollowsAuthoredCamera = false;
        _failure = null;
        _detailsFlyout.Hide();
        RefreshState(true);
        return generation;
    }

    /// <summary>Changes only retained labels using the containing window's display-language owner.</summary>
    /// <param name="localization">The borrowed localization controller, or null for shared English defaults.</param>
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

    /// <summary>Checks exact request and document identity before exposing commands or retained targets.</summary>
    /// <returns>Whether the borrowed source remains the same current, uncanceled adopted request.</returns>
    private bool IsCurrent()
    {
        if (_disposed || _sourceCancellation.IsCancellationRequested || _view is null)
        {
            return false;
        }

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
        if (_refreshing)
        {
            return;
        }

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
        var detailsOpen = current && _detailsFlyout.IsOpen;
        if (!force && Equals(inspection, _lastInspection) && followsAuthoredCamera == _lastFollowsAuthoredCamera &&
            canFrameSelection == _lastCanFrameSelection && detailsOpen == _lastDetailsOpen)
        {
            return;
        }

        _lastInspection = inspection;
        _lastFollowsAuthoredCamera = followsAuthoredCamera;
        _lastCanFrameSelection = canFrameSelection;
        _lastDetailsOpen = detailsOpen;
        var document = _document;
        var sceneIndex = current ? _view!.Snapshot.SceneIndex : null;
        var request = _request;
        var strings = _strings;
        var failure = _failure;
        var canNavigate = _navigateSource is not null;
        var prompt = strings.GetString(followsAuthoredCamera
            ? "SceneInspection.AuthoredCameraPrompt"
            : "SceneInspection.Prompt");
        var selected = inspection?.SelectedTarget is not null && inspection.SelectedNodeIndex is { } node &&
                       document is not null && (uint)node < (uint)document.Nodes.Count &&
                       ReferenceEquals(inspection.Domain?.CatalogIdentity, document);
        // An open flyout keeps its command presented, so the flyout's focus can return to it as it closes.
        var presented = ShowsIdlePrompt || selected || inspection?.HistoryCount > 0 || failure is not null ||
                        detailsOpen;
        if (current && !presented && _detailsButton.FocusState != FocusState.Unfocused)
        {
            // A disabled command cannot keep keyboard focus: the mounted viewport above the row takes it first.
            (_view!.Content as Control)?.Focus(FocusState.Programmatic);
        }

        _detailsButton.IsEnabled = current && presented;
        PresentDetailsButton(presented);
        if (!current)
        {
            _detailsFlyout.Hide();
        }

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
            if (evidence is not null && evidence.Target.Equals(inspection.SelectedTarget))
            {
                _evidence.Text = strings.Format("SceneInspection.HitDetails",
                    strings.GetString("SceneInspection.Kind." + evidence.Kind),
                    evidence.PrimitiveIndex is { } primitive ? primitive : strings.GetString("SceneInspection.Unknown"),
                    evidence.TriangleIndex is { } triangle ? triangle : strings.GetString("SceneInspection.Unknown"),
                    evidence.Distance is { } distance ? distance : strings.GetString("SceneInspection.Unknown"));
            }
            else
            {
                _evidence.Text = "";
            }
        }
        else
        {
            var showsPrompt = ShowsIdlePrompt || (followsAuthoredCamera && ShowsAuthoredCameraPrompt);
            SummaryText.Text = showsPrompt ? prompt : "";
            _identity.Text = "";
            _provenance.Text = "";
            _evidence.Text = "";
        }

        _guidance.Text = prompt;
        _guidance.Visibility = selected ? Visibility.Collapsed : Visibility.Visible;
        ToolTipService.SetToolTip(SummaryText, SummaryText.Text.Length == 0 ? null : SummaryText.Text);
        AutomationProperties.SetName(SummaryText, SummaryText.Text);
        _identity.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        _provenance.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        _evidence.Visibility = _evidence.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ToolTipService.SetToolTip(_identity, _identity.Text);
        ToolTipService.SetToolTip(_evidence, _evidence.Text);
        ToolTipService.SetToolTip(_provenance, _provenance.Text);
        _error.Text = failure is null ? "" : strings.Format("SceneInspection.Error", failure);
        _error.Visibility = failure is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    ///     Presents the details command, or reserves its place: invisible, not hit-testable and outside the control and
    ///     content views, so the row keeps its height while nothing is selected and a pick never resizes the viewport.
    /// </summary>
    /// <param name="presented">Whether the command is presented.</param>
    /// <remarks>The caller disables a reserved command, which also takes it out of the tab order.</remarks>
    private void PresentDetailsButton(bool presented)
    {
        _detailsButton.Opacity = presented ? 1 : 0;
        _detailsButton.IsHitTestVisible = presented;
        if (presented)
        {
            _detailsButton.ClearValue(AutomationProperties.AccessibilityViewProperty);
        }
        else
        {
            AutomationProperties.SetAccessibilityView(_detailsButton, AccessibilityView.Raw);
        }
    }

    /// <summary>Opens bounded inspection evidence without changing selection, camera, playback or viewport layout.</summary>
    /// <param name="sender">The retained native details command.</param>
    /// <param name="args">The keyboard or pointer invocation.</param>
    private void OnDetailsClick(object sender, RoutedEventArgs args)
    {
        if (_disposed || !_activity.IsActive)
        {
            return;
        }

        if (!IsCurrent())
        {
            ClearBindingCore();
            return;
        }

        var generation = _generation;
        RefreshState(true);
        if (_disposed || generation != _generation || !IsCurrent() || !_activity.IsActive)
        {
            return;
        }

        if (XamlRoot is { } root)
        {
            _detailsLayout.MaxWidth = Math.Min(560, Math.Max(1, root.Size.Width - 64));
            _detailsLayout.MaxHeight = Math.Min(400, Math.Max(1, root.Size.Height - 64));
            _detailsScroll.MaxHeight = Math.Max(1, _detailsLayout.MaxHeight - 48);
        }

        if (!_disposed && generation == _generation && IsCurrent() && _activity.IsActive)
        {
            _detailsFlyout.ShowAt(_detailsButton);
        }
    }

    /// <summary>
    ///     Publishes the row again once the details flyout has closed and returned focus, so a command kept presented
    ///     for the open flyout is reserved when nothing is left to inspect.
    /// </summary>
    /// <param name="sender">The details flyout.</param>
    /// <param name="args">Unused.</param>
    private void OnDetailsClosed(object? sender, object args)
    {
        if (!_disposed && !DispatcherQueue.TryEnqueue(RefreshAfterDetails))
        {
            RefreshState(true);
        }
    }

    /// <summary>Publishes the row after a closed details flyout, unless the control was disposed meanwhile.</summary>
    private void RefreshAfterDetails()
    {
        if (!_disposed)
        {
            RefreshState(true);
        }
    }

    /// <summary>Delegates one real selection command and reports failures without replacing the source or navigation owner.</summary>
    /// <param name="command">The command to execute against this exact current borrowed view.</param>
    private void RunCommand(Action<NativeSceneView> command)
    {
        if (_disposed)
        {
            return;
        }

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
            if (_disposed || !ReferenceEquals(view, _view) || generation != _generation)
            {
                return;
            }

            _failure = exception.Message;
        }

        if (!_disposed && ReferenceEquals(view, _view) && generation == _generation)
        {
            RefreshState(true);
        }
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
            if (IsCameraCurrent())
            {
                _cameraInput!.FrameSelection();
            }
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
        if (!_disposed && ReferenceEquals(sender, _cameraInput))
        {
            RefreshState();
        }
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
            {
                _navigateSource?.Invoke(inspection);
            }
        });
    }

    /// <summary>Refreshes the same source after selection, Back, camera, sample or retirement changes.</summary>
    /// <param name="sender">The observed view.</param>
    /// <param name="args">Its dispatcher notification.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _view))
        {
            return;
        }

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
        var details = _strings.GetString("SceneInspection.Details");
        AutomationProperties.SetName(_detailsButton, details);
        AutomationProperties.SetName(_detailsScroll, details);
        ToolTipService.SetToolTip(_detailsButton, _strings.GetString("SceneInspection.DetailsHelp"));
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
        if (_disposed)
        {
            return;
        }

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
        {
            SetLocalization(context);
        }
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
        {
            throw new InvalidOperationException("Scene inspection controls require their owning UI thread.");
        }
    }
}
