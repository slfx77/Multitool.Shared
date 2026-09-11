using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Foundation;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Composes actual native scene animation controls with mounted window-owned source and graphics retirement.</summary>
internal sealed class SceneAnimationGalleryWindow : Window, IAsyncDisposable
{
    private readonly ApplicationShell _shell = new();
    private readonly Grid _scenePane = new() { RowSpacing = 12 };
    private readonly Grid _body = new() { RowSpacing = 12 };
    private readonly TextBlock _away = new() { Text = "Return to Animation to inspect the retained source.", Visibility = Visibility.Collapsed };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, Height = 96, FontSize = 11 };
    private readonly NativeSceneView _view = new() { MinHeight = 180 };
    private readonly NativeSceneAnimationControls _controls = new();
    private readonly DisplayLanguage _language = new(GalleryStrings.Create);
    private readonly LocalizationController _localization;
    private readonly WindowChrome _chrome;
    private readonly WindowLifetime _lifetime;
    private readonly NativeViewportProbeTrace _trace;
    private readonly Direct3D12Graphics _graphics;
    private readonly List<SceneAnimationGallerySource> _sources = [];
    private readonly List<CancellationTokenSource> _tokens = [];
    private readonly List<Task> _operations = [];
    private readonly List<Exception> _failures = [];
    private SceneAnimationGallerySource? _source;
    private CancellationTokenSource? _sourceToken;
    private IPlaybackSession? _observedSession;
    private ComboBox? _observedSelector;
    private Slider? _observedPosition;
    private long _generation;
    private bool _closing;
    private bool _active = true;
    private bool _hidden;
    private bool _nativeReleased;

    /// <summary>Registers pre-close retirement before any actual source factory or graphics allocation runs.</summary>
    /// <param name="tracePath">A fresh JSON-lines evidence path; existing output is never replaced.</param>
    internal SceneAnimationGalleryWindow(string tracePath)
    {
        _trace = new NativeViewportProbeTrace(tracePath);
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(_trace.Write));
        _localization = new LocalizationController(_language);
        _shell.BindLocalization(_localization);
        _shell.Title = "Native scene animation gallery";
        Content = _shell;
        _chrome = new WindowChrome(this, _shell);
        _lifetime = new WindowLifetime(this, _shell, ReleaseOwnersAsync, ReportFailure);
        Title = _shell.Title;
        AppWindow.Resize(new SizeInt32(1120, 860));
        _view.Configure(_graphics);
        _controls.SetLocalization(_localization);
        _view.StateChanged += OnViewChanged;
        _controls.Loaded += OnControlsLoaded;
        AutomationProperties.SetAutomationId(_view, "SceneAnimationGallery.View");
        AutomationProperties.SetAutomationId(_controls, "SceneAnimationGallery.Controls");
        AutomationProperties.SetAutomationId(_state, "SceneAnimationGallery.State");
        BuildWorkspace();
        _shell.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Uses existing shell/card styling and places the actual shared transport below the viewport.</summary>
    private void BuildWorkspace()
    {
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(commands, "Replace source", "Replace", ReplaceSource);
        AddCommand(commands, "Hide/show view", "Hide", ToggleVisibility);
        AddCommand(commands, "Toggle language", "Language", ToggleLanguage);
        var diagnostics = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(diagnostics, "Rebind during enumeration", "ReentryEnumeration", RebindDuringEnumeration);
        AddCommand(diagnostics, "Rebind from disposed session", "ReentrySession", RebindFromSessionDisposal);
        AddCommand(diagnostics, "Hold replacement", "HoldReplace", () => StartReplacement(true));
        AddCommand(diagnostics, "Release acquisition", "ReleaseSource", () => _source?.ReleaseAcquisition());
        var diagnosticHost = new Expander { Header = "Source binding diagnostics", Content = diagnostics,
            HorizontalAlignment = HorizontalAlignment.Stretch };
        _body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var viewportCard = new Border { Style = (Style)Application.Current.Resources["MultitoolCardBorderStyle"],
            Child = _view, Padding = new Thickness(8) };
        var controlsCard = new Border { Style = (Style)Application.Current.Resources["MultitoolCardBorderStyle"],
            Child = _controls, Padding = new Thickness(12) };
        _body.Children.Add(viewportCard);
        Grid.SetRow(controlsCard, 1); _body.Children.Add(controlsCard);
        _scenePane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _scenePane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _scenePane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _scenePane.Children.Add(commands);
        Grid.SetRow(_body, 1); _scenePane.Children.Add(_body);
        Grid.SetRow(diagnosticHost, 2); _scenePane.Children.Add(diagnosticHost);
        var pages = new Grid(); pages.Children.Add(_scenePane); pages.Children.Add(_away);
        var workspace = new Grid { Padding = new Thickness(16), RowSpacing = 8 };
        workspace.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        workspace.Children.Add(pages);
        var footer = new Grid { ColumnSpacing = 8 };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(_state);
        var footerCommands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center };
        AddCommand(footerCommands, "Read state", "Read", ReadState);
        AddCommand(footerCommands, "Close", "Close", RequestClose);
        Grid.SetColumn(footerCommands, 1); footer.Children.Add(footerCommands);
        Grid.SetRow(footer, 1); workspace.Children.Add(footer);
        _shell.Workspace = workspace;
        var animation = new NavigationViewItem { Content = "Animation", Tag = "animation", Icon = new SymbolIcon(Symbol.Play) };
        var away = new NavigationViewItem { Content = "Other pane", Tag = "away" };
        AutomationProperties.SetAutomationId(animation, "SceneAnimationGallery.Animation");
        AutomationProperties.SetAutomationId(away, "SceneAnimationGallery.Away");
        _shell.ExploreNavigationItem.MenuItems.Add(animation);
        _shell.ExploreNavigationItem.MenuItems.Add(away);
        _shell.Navigation.SelectionChanged += OnNavigationChanged;
        _shell.Navigation.SelectedItem = animation;
    }

    /// <summary>Adds a native command whose failures are retained outside contained production observers.</summary>
    /// <param name="panel">Owned command row.</param>
    /// <param name="caption">Invariant development command label.</param>
    /// <param name="id">Stable automation suffix.</param>
    /// <param name="action">Synchronous admission or already-tracked asynchronous operation starter.</param>
    private void AddCommand(Panel panel, string caption, string id, Action action)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "SceneAnimationGallery." + id);
        button.Click += (_, _) =>
        {
            if (_closing) return;
            try { action(); }
            catch (Exception failure) { ReportFailure(failure); }
        };
        panel.Children.Add(button);
    }

    /// <summary>Starts one actual replacement with its owner, token and completion marker already retained.</summary>
    private void ReplaceSource() => StartReplacement(false);

    /// <summary>Publishes normal or deliberately held source acquisition for replacement and close-drain checks.</summary>
    /// <param name="holdAcquisition">Whether acquisition waits for release or real source cancellation.</param>
    private void StartReplacement(bool holdAcquisition)
    {
        if (_closing) return;
        var generation = checked(++_generation);
        var source = new SceneAnimationGallerySource(_sources.Count + 1, holdAcquisition);
        var token = new CancellationTokenSource();
        _sources.Add(source); _tokens.Add(token);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _operations.Add(completion.Task);
        _ = ReplaceObservedAsync(source, token, generation, completion);
    }

    /// <summary>Awaits real preparation and rejects an obsolete binding before publishing shared controls.</summary>
    /// <param name="source">Registered immutable source owner.</param>
    /// <param name="token">Retained caller source lifetime.</param>
    /// <param name="generation">Window operation identity captured before callbacks.</param>
    /// <param name="completion">Already published operation marker drained during close.</param>
    private async Task ReplaceObservedAsync(SceneAnimationGallerySource source, CancellationTokenSource token,
        long generation, TaskCompletionSource completion)
    {
        try
        {
            _controls.ClearBinding();
            if (_closing || generation != _generation) return;
            _sourceToken?.Cancel();
            if (_closing || generation != _generation) return;
            _source = source; _sourceToken = token;
            _trace.Write("source-started", new JsonObject { ["source"] = source.Name, ["generation"] = generation });
            var adopted = await _view.ReplaceAsync(source.AcquireAsync,
                new NativeScenePreparationOptions(64 * 1024 * 1024, 1024 * 1024, 0),
                new NativeSceneAppearance(new CameraPose(new Vector3(0, 0, 2), -Vector3.UnitZ, Vector3.UnitY),
                    CameraLens.Orthographic(2, 1, 3), Vector3.Zero, Vector3.UnitX, .5f, new Vector3(.25f)),
                new NativeSceneLimits(64 * 1024 * 1024, 1024 * 1024, 16 * 1024 * 1024), token.Token);
            if (!adopted || _closing || generation != _generation || token.IsCancellationRequested) return;
            var beforeBinding = _view.Snapshot;
            _controls.Bind(_view, source.Clips, token.Token);
            if (_closing || generation != _generation) return;
            var afterBinding = _view.Snapshot;
            if (afterBinding.SampleRevision != beforeBinding.SampleRevision || afterBinding.ClipIndex != beforeBinding.ClipIndex ||
                afterBinding.Position != beforeBinding.Position || afterBinding.IsPlaying != beforeBinding.IsPlaying)
                throw new InvalidOperationException("Binding animation controls changed the actual source sample or play state.");
            _trace.Write("bind-observed", new JsonObject
            {
                ["requestBefore"] = beforeBinding.RequestIdentity, ["requestAfter"] = afterBinding.RequestIdentity,
                ["revisionBefore"] = beforeBinding.SampleRevision, ["revisionAfter"] = afterBinding.SampleRevision,
                ["clipBefore"] = beforeBinding.ClipIndex, ["clipAfter"] = afterBinding.ClipIndex,
                ["positionBefore"] = beforeBinding.Position, ["positionAfter"] = afterBinding.Position,
                ["playingBefore"] = beforeBinding.IsPlaying, ["playingAfter"] = afterBinding.IsPlaying
            });
            ObserveSession();
            _trace.Write("source-adopted", SnapshotJson());
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || _closing || generation != _generation) { }
        catch (Exception failure) { ReportFailure(failure); }
        finally
        {
            try
            {
                if (!source.Transferred) await source.DisposeAsync();
                _trace.Write("source-operation-complete", new JsonObject { ["source"] = source.Name, ["generation"] = generation });
                completion.SetResult();
                if (!_closing) ReadState();
            }
            catch (Exception failure) { completion.TrySetException(failure); ReportFailure(failure); }
        }
    }

    /// <summary>Stops/resets on actual navigation departure while keeping the same source and native controls.</summary>
    /// <param name="sender">Shared shell navigation.</param>
    /// <param name="args">Actual native selection.</param>
    private void OnNavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_closing) return;
        try
        {
            _active = (args.SelectedItem as NavigationViewItem)?.Tag as string == "animation";
            _view.SetPresentationActive(_active);
            _scenePane.Visibility = _active ? Visibility.Visible : Visibility.Collapsed;
            _away.Visibility = _active ? Visibility.Collapsed : Visibility.Visible;
            ReadState();
        }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Changes real ancestor visibility; the existing presentation attachments own departure/reset timing.</summary>
    private void ToggleVisibility()
    {
        _hidden = !_hidden;
        _body.Visibility = _hidden ? Visibility.Collapsed : Visibility.Visible;
        ReadState();
    }

    /// <summary>Updates actual display catalogs in place without reconstructing a source, row or session.</summary>
    private void ToggleLanguage()
    {
        var source = _source;
        var view = _view;
        var controls = _controls;
        var before = view.Snapshot;
        var selector = Find<ComboBox>(controls);
        var rows = selector?.Items.Cast<ComboBoxItem>().ToArray() ?? [];
        var tags = rows.Select(row => row.Tag).ToArray();
        var names = rows.Select(row => row.Content?.ToString()).ToArray();
        var session = Find<ExternalPlaybackTransport>(controls)?.Session;
        _language.SetLanguage(_language.IsPseudoLocalized ? "en-US" : DisplayLanguage.PseudoLanguage);
        var after = _view.Snapshot;
        var currentSelector = Find<ComboBox>(_controls);
        var sameRows = ReferenceEquals(selector, currentSelector) && rows.Length == (currentSelector?.Items.Count ?? 0) &&
            rows.Select((row, index) => ReferenceEquals(row, currentSelector!.Items[index]) &&
                ReferenceEquals(tags[index], row.Tag) && names[index] == row.Content?.ToString()).All(same => same);
        var sameSource = ReferenceEquals(source, _source) && ReferenceEquals(before.Document, after.Document) &&
            before.RequestIdentity == after.RequestIdentity && before.SceneIndex == after.SceneIndex;
        var sameControls = ReferenceEquals(view, _view) && ReferenceEquals(controls, _controls);
        var sameSession = ReferenceEquals(session, Find<ExternalPlaybackTransport>(_controls)?.Session);
        var samePolicy = before.ClipIndex == after.ClipIndex && before.IsPlaying == after.IsPlaying &&
            before.PlaybackIntervalEndSeconds == after.PlaybackIntervalEndSeconds && before.PlaybackLoop == after.PlaybackLoop;
        var sameSample = before.SampleRevision == after.SampleRevision && before.Position == after.Position;
        _trace.Write("language-observed", new JsonObject
        {
            ["sameSource"] = sameSource, ["sameControls"] = sameControls, ["sameRowsAndLabels"] = sameRows,
            ["sameSession"] = sameSession, ["samePlaybackPolicy"] = samePolicy, ["sameSample"] = sameSample,
            ["clipBefore"] = before.ClipIndex, ["clipAfter"] = after.ClipIndex,
            ["playingBefore"] = before.IsPlaying, ["playingAfter"] = after.IsPlaying,
            ["positionBefore"] = before.Position, ["positionAfter"] = after.Position,
            ["revisionBefore"] = before.SampleRevision, ["revisionAfter"] = after.SampleRevision,
            ["cameraAspectBefore"] = before.PresentedCamera?.AspectRatio,
            ["cameraAspectAfter"] = after.PresentedCamera?.AspectRatio,
            ["samePresentedCameraPoseReference"] = ReferenceEquals(before.PresentedCamera?.Pose, after.PresentedCamera?.Pose)
        });
        if (!sameSource || !sameControls || !sameRows || !sameSession || !samePolicy || !before.IsPlaying && !sameSample)
            throw new InvalidOperationException("The language change did not retain the actual source, controls and playback binding.");
        ReadState();
    }

    /// <summary>Exercises caller enumeration reentry through public Bind while preserving the newer reversed row binding.</summary>
    private void RebindDuringEnumeration()
    {
        var source = RequireSource();
        var before = _view.Snapshot;
        var canceled = false;
        try { _controls.Bind(_view, ReentrantRows(source), _sourceToken!.Token); }
        catch (OperationCanceledException) { canceled = true; }
        var selector = Find<ComboBox>(_controls) ?? throw new InvalidOperationException("Native clip selector is absent.");
        if (!canceled || (selector.Items[0] as ComboBoxItem)?.Tag is not NativeSceneAnimationClip { ClipIndex: 4 } ||
            _view.Snapshot.SampleRevision != before.SampleRevision)
            throw new InvalidOperationException("The older enumeration did not preserve the exact newer binding.");
        ObserveSession();
        _trace.Write("enumeration-reentry-passed", SnapshotJson());
        ReadState();
    }

    /// <summary>Calls an actual newer Bind before yielding the older caller's first descriptor.</summary>
    /// <param name="source">The exact current source retained during synchronous enumeration.</param>
    /// <returns>The old descriptor sequence, which must be rejected after its callback.</returns>
    private IEnumerable<NativeSceneAnimationClip> ReentrantRows(SceneAnimationGallerySource source)
    {
        _controls.Bind(_view, source.Clips.Reverse(), _sourceToken!.Token);
        foreach (var clip in source.Clips) yield return clip;
    }

    /// <summary>Triggers actual native selection and rebinds from the retired borrowed session's synchronous Changed event.</summary>
    private void RebindFromSessionDisposal()
    {
        var source = RequireSource();
        var transport = Find<ExternalPlaybackTransport>(_controls) ?? throw new InvalidOperationException("Transport is absent.");
        var previous = transport.Session ?? throw new InvalidOperationException("Select a positive-interval clip first.");
        var selector = Find<ComboBox>(_controls) ?? throw new InvalidOperationException("Clip selector is absent.");
        var before = _view.Snapshot;
        var entered = false;
        Exception? callbackFailure = null;
        EventHandler handler = (_, _) =>
        {
            if (entered) return;
            entered = true;
            try
            {
                if (!ReferenceEquals(previous.Snapshot, PlaybackSnapshot.Empty) || ReferenceEquals(previous, transport.Session))
                    throw new InvalidOperationException("The callback did not originate after actual borrowed-session retirement.");
                _controls.Bind(_view, source.Clips.Reverse(), _sourceToken!.Token);
            }
            catch (Exception failure) { callbackFailure = failure; }
        };
        previous.Changed += handler;
        try
        {
            selector.SelectedItem = selector.Items.Cast<ComboBoxItem>().First(row =>
                row.Tag is NativeSceneAnimationClip clip && clip.ClipIndex != before.ClipIndex && clip.ClipIndex < 2);
        }
        finally { previous.Changed -= handler; }
        if (callbackFailure is not null) throw new InvalidOperationException("The actual retired-session callback failed.", callbackFailure);
        if (!entered || ReferenceEquals(previous, transport.Session) || _view.Snapshot.SampleRevision != before.SampleRevision ||
            _view.Snapshot.ClipIndex != before.ClipIndex)
            throw new InvalidOperationException("The retired session callback did not preserve the newer binding and prior sample.");
        ObserveSession();
        _trace.Write("session-reentry-passed", SnapshotJson());
        ReadState();
    }

    /// <summary>Requires an idle, actually presented source before synchronous binding diagnostics.</summary>
    /// <returns>The exact current source; no clock or native state is changed.</returns>
    private SceneAnimationGallerySource RequireSource()
    {
        if (_closing || _operations.Any(task => !task.IsCompleted) || _source is null ||
            _sourceToken?.IsCancellationRequested != false || !_view.Snapshot.IsSourceCurrent ||
            _view.Snapshot.State != NativeSceneViewState.Presented)
            throw new InvalidOperationException("Wait for the current source's actual presentation first.");
        return _source;
    }

    /// <summary>Finds a public native descendant for observation, never production private fields.</summary>
    /// <typeparam name="T">Actual native element type.</typeparam>
    /// <param name="parent">Current retained visual subtree.</param>
    /// <returns>The first matching element, or null before native template creation.</returns>
    private static T? Find<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is T match) return match;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            if (Find<T>(VisualTreeHelper.GetChild(parent, index)) is { } child) return child;
        return null;
    }

    /// <summary>Moves diagnostic observation to the actual public borrowed session without changing its playback state.</summary>
    private void ObserveSession()
    {
        ObserveNativeControls();
        var current = Find<ExternalPlaybackTransport>(_controls)?.Session;
        if (ReferenceEquals(current, _observedSession)) return;
        if (_observedSession is not null) _observedSession.Changed -= OnSessionChanged;
        _observedSession = current;
        if (current is not null) current.Changed += OnSessionChanged;
    }

    /// <summary>Records immediate completed-command state, including an endpoint that may wrap before the next presented frame.</summary>
    /// <param name="sender">Actual borrowed session.</param>
    /// <param name="args">Actual session notification.</param>
    private void OnSessionChanged(object? sender, EventArgs args)
    {
        if (!ReferenceEquals(sender, _observedSession) || _closing) return;
        try { _trace.Write("session-changed", SnapshotJson()); }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Records public queued sample/presentation state without treating observer exceptions as passing checks.</summary>
    /// <param name="sender">The exact retained native scene view.</param>
    /// <param name="args">Queued production state notification.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        if (_closing || !ReferenceEquals(sender, _view)) return;
        try { ObserveSession(); _trace.Write("view-changed", SnapshotJson()); }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Attaches observational handlers after the actual retained native controls mount.</summary>
    /// <param name="sender">Actual scene animation controls.</param>
    /// <param name="args">Native loaded notification.</param>
    private void OnControlsLoaded(object sender, RoutedEventArgs args)
    {
        if (_closing) return;
        try { ObserveSession(); }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Moves observations to actual template instances, including a transport first expanded after initial rest.</summary>
    private void ObserveNativeControls()
    {
        var selector = Find<ComboBox>(_controls);
        if (!ReferenceEquals(selector, _observedSelector))
        {
            if (_observedSelector is not null) _observedSelector.SelectionChanged -= OnSelectionObserved;
            _observedSelector = selector;
            if (selector is not null) selector.SelectionChanged += OnSelectionObserved;
        }
        var transport = Find<ExternalPlaybackTransport>(_controls);
        var position = transport is null ? null : Find<Slider>(transport);
        if (position is not null && AutomationProperties.GetAutomationId(position) != "SceneAnimation.Playback.Position")
            throw new InvalidOperationException("The observed slider is not the actual shared scene timeline.");
        if (!ReferenceEquals(position, _observedPosition))
        {
            if (_observedPosition is not null) _observedPosition.ValueChanged -= OnPositionObserved;
            _observedPosition = position;
            if (position is not null) position.ValueChanged += OnPositionObserved;
        }
    }

    /// <summary>Observes native selection after the shared control's own handler.</summary>
    /// <param name="sender">Actual native selector.</param>
    /// <param name="args">Native selection event.</param>
    private void OnSelectionObserved(object sender, SelectionChangedEventArgs args)
    {
        if (_closing) return;
        try { ObserveSession(); _trace.Write("selection-observed", SnapshotJson()); }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Observes native value publication without adding a seek or claiming every value is a user gesture.</summary>
    /// <param name="sender">Actual native timeline slider.</param>
    /// <param name="args">Value publication from gesture or backend display refresh.</param>
    private void OnPositionObserved(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_closing) return;
        try
        {
            var state = SnapshotJson(); state["nativeValue"] = args.NewValue;
            _trace.Write("position-observed", state);
        }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Captures actual source/sample/session values without expiring buffers or manufactured time.</summary>
    /// <returns>An owned JSON snapshot; object hashes are diagnostic labels, not identity proofs.</returns>
    private JsonObject SnapshotJson()
    {
        var snapshot = _view.Snapshot;
        var transport = Find<ExternalPlaybackTransport>(_controls);
        var session = transport?.Session;
        var playback = session?.Snapshot;
        return new JsonObject
        {
            ["request"] = snapshot.RequestIdentity, ["source"] = snapshot.Document?.Name,
            ["exactSource"] = ReferenceEquals(snapshot.Document, _source?.Document), ["state"] = snapshot.State.ToString(),
            ["current"] = snapshot.IsSourceCurrent, ["sampleRevision"] = snapshot.SampleRevision,
            ["presentedRevision"] = snapshot.PresentedRevision, ["presentationGeneration"] = snapshot.PresentationGeneration,
            ["clip"] = snapshot.ClipIndex, ["position"] = snapshot.Position, ["playing"] = snapshot.IsPlaying,
            ["interval"] = snapshot.PlaybackIntervalEndSeconds, ["loop"] = snapshot.PlaybackLoop,
            ["canPlay"] = snapshot.CanPlay, ["failure"] = snapshot.Failure?.ToString(),
            ["retainedCleanupFailures"] = snapshot.RetainedCleanupFailures,
            ["viewId"] = RuntimeHelpers.GetHashCode(_view), ["controlsId"] = RuntimeHelpers.GetHashCode(_controls),
            ["sessionId"] = session is null ? 0 : RuntimeHelpers.GetHashCode(session),
            ["sessionState"] = playback?.State.ToString(), ["sessionTicks"] = playback?.Position.Ticks,
            ["sessionDurationTicks"] = playback?.Duration?.Ticks, ["sessionCapabilities"] = playback?.Capabilities.ToString(),
            ["cameraAspect"] = snapshot.PresentedCamera?.AspectRatio,
            ["eyeX"] = snapshot.PresentedCamera?.Pose.Position.X,
            ["eyeY"] = snapshot.PresentedCamera?.Pose.Position.Y,
            ["eyeZ"] = snapshot.PresentedCamera?.Pose.Position.Z
        };
    }

    /// <summary>Publishes actual state, ownership, layout and native row identities for a separate interaction harness.</summary>
    private void ReadState()
    {
        var state = SnapshotJson();
        state["closing"] = _closing; state["failures"] = _failures.Count; state["traceFailures"] = _trace.FailureCount;
        state["pendingOperations"] = _operations.Count(task => !task.IsCompleted);
        state["active"] = _active; state["hidden"] = _hidden; state["language"] = _language.Language;
        state["mounted"] = _shell.XamlRoot is not null; state["dpiScale"] = _shell.XamlRoot?.RasterizationScale;
        var focused = _shell.XamlRoot is null ? null :
            Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(_shell.XamlRoot) as DependencyObject;
        state["focusedAutomationId"] = focused is null ? null : AutomationProperties.GetAutomationId(focused);
        state["graphicsLeases"] = _graphics.LeaseCount; state["nativeReleased"] = _nativeReleased;
        state["device"] = _graphics.Device?.Identity;
        state["signaledFence"] = _graphics.Device?.LastSignaledFence;
        state["completedFence"] = _graphics.Device?.LastCompletedFence;
        state["viewBounds"] = GetElementBounds(_view); state["controlsBounds"] = GetElementBounds(_controls);
        var rows = new JsonArray();
        if (Find<ComboBox>(_controls) is { } selector)
            foreach (var row in selector.Items.Cast<ComboBoxItem>())
                rows.Add(new JsonObject { ["id"] = RuntimeHelpers.GetHashCode(row), ["name"] = row.Content?.ToString(),
                    ["clip"] = (row.Tag as NativeSceneAnimationClip)?.ClipIndex,
                    ["interval"] = (row.Tag as NativeSceneAnimationClip)?.IntervalEndSeconds });
        state["rows"] = rows;
        var sources = new JsonArray();
        foreach (var source in _sources)
            sources.Add(new JsonObject { ["name"] = source.Name, ["acquisitions"] = source.Acquisitions,
                ["transferred"] = source.Transferred, ["released"] = source.Released });
        state["sources"] = sources;
        if (!_closing) _state.Text = state.ToJsonString();
        _trace.Write("state", state);
    }

    /// <summary>Reads actual shell-relative native bounds when the visual remains mounted.</summary>
    /// <param name="element">Retained scene view or control strip.</param>
    /// <returns>Actual logical bounds or null before mounting.</returns>
    private JsonObject? GetElementBounds(FrameworkElement element)
    {
        if (element.XamlRoot is null) return null;
        var bounds = element.TransformToVisual(_shell).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        return new JsonObject { ["x"] = bounds.X, ["y"] = bounds.Y, ["width"] = bounds.Width, ["height"] = bounds.Height };
    }

    /// <summary>Retains a real fixture or native failure before writing evidence; no swallowed observer can certify success.</summary>
    /// <param name="failure">The original exception.</param>
    private void ReportFailure(Exception failure)
    {
        _failures.Add(failure);
        _trace.Write("failure", new JsonObject { ["exception"] = failure.ToString() });
    }

    /// <summary>Starts the first owned source only after the real shell is loaded.</summary>
    /// <param name="sender">Owned shared shell.</param>
    /// <param name="args">Actual native mount.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _shell.Loaded -= OnLoaded;
        try { ReplaceSource(); }
        catch (Exception failure) { ReportFailure(failure); }
    }

    /// <summary>Requests existing cancelable pre-close cleanup while the native scene remains mounted.</summary>
    private void RequestClose() => _ = _lifetime.CloseAsync();

    /// <summary>Drains operations and native dependents before graphics, keeping uncertain prerequisites retained.</summary>
    /// <returns>Complete mounted cleanup, including independently collected failures.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true; _generation++;
        var failures = new List<Exception>();
        _trace.Write("shutdown-begin", new JsonObject { ["mounted"] = _shell.XamlRoot is not null });
        foreach (var token in _tokens)
            try { token.Cancel(); } catch (Exception failure) { failures.Add(failure); }
        _shell.Loaded -= OnLoaded;
        _shell.Navigation.SelectionChanged -= OnNavigationChanged;
        _view.StateChanged -= OnViewChanged;
        _controls.Loaded -= OnControlsLoaded;
        if (_observedSelector is not null) _observedSelector.SelectionChanged -= OnSelectionObserved;
        if (_observedPosition is not null) _observedPosition.ValueChanged -= OnPositionObserved;
        if (_observedSession is not null) _observedSession.Changed -= OnSessionChanged;
        _observedSession = null;
        try { _controls.Dispose(); } catch (Exception failure) { failures.Add(failure); }
        Task retirement;
        try { retirement = _view.DisposeAsync().AsTask(); }
        catch (Exception failure) { retirement = Task.FromException(failure); }
        foreach (var operation in _operations)
            try { await operation; } catch (Exception failure) { failures.Add(failure); }
        var viewReleased = false;
        try { await retirement; viewReleased = true; } catch (Exception failure) { failures.Add(failure); }
        if (viewReleased)
            try { _graphics.Dispose(); _nativeReleased = true; } catch (Exception failure) { failures.Add(failure); }
        foreach (var token in _tokens) token.Dispose();
        try { _localization.Dispose(); } catch (Exception failure) { failures.Add(failure); }
        try { _chrome.Dispose(); } catch (Exception failure) { failures.Add(failure); }
        ReadState();
        _trace.Write("shutdown-drained", new JsonObject { ["nativeReleased"] = _nativeReleased,
            ["failures"] = failures.Count, ["pendingOperations"] = _operations.Count(task => !task.IsCompleted),
            ["leases"] = _graphics.LeaseCount, ["allSourcesReleased"] = _sources.All(source => source.Released) });
        if (failures.Count != 0) throw new AggregateException("Native animation gallery cleanup was incomplete.", failures);
    }

    /// <summary>Records final native closure after pre-close cleanup; it does not start GPU release.</summary>
    /// <param name="sender">Owned native window.</param>
    /// <param name="args">Actual closure notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _trace.Write("closed", new JsonObject { ["failures"] = _failures.Count,
            ["traceFailures"] = _trace.FailureCount, ["nativeReleased"] = _nativeReleased });
        _trace.Dispose();
    }

    /// <summary>Reuses the same existing mounted shutdown task when application retirement is explicit.</summary>
    /// <returns>The complete WindowLifetime disposal operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
