using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Presents scene clips through retained native controls and the shared playback transport.</summary>
/// <remarks>
///     The window owns the view and source lifetime. Clear this binding before source replacement;
///     disposal only removes observers. Navigation must also publish the view's presentation activity.
/// </remarks>
public sealed class NativeSceneAnimationControls : UserControl, IDisposable
{
    private readonly Grid _clipCommands = new() { ColumnSpacing = 8 };
    private readonly ToggleButton _loop = new();
    private readonly Button _rest = new();
    private readonly ComboBox _selector = new() { MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    private readonly ExternalPlaybackTransport _transport = new()
        { AutomationPrefix = "SceneAnimation.Playback", ShowFractionalSeconds = true };

    private long _bindingGeneration;
    private bool _disposed;
    private ModelDocument? _document;
    private string? _error;
    private long _errorSampleRevision;
    private LocalizationController? _localization;
    private long _request;
    private int _scene;
    private NativeScenePlaybackSession? _session;
    private CancellationToken _sourceCancellation;
    private IStringCatalog _strings = SharedStrings.Create();
    private SceneAnimationTimeline? _timeline;
    private bool _updating;
    private NativeSceneView? _view;

    /// <summary>Creates native clip, rest and loop controls without acquiring a scene or creating a clock.</summary>
    public NativeSceneAnimationControls()
    {
        var commands = _clipCommands;
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        commands.Children.Add(_selector);
        Grid.SetColumn(_rest, 1);
        commands.Children.Add(_rest);
        Grid.SetColumn(_loop, 2);
        commands.Children.Add(_loop);
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(commands);
        panel.Children.Add(_transport);
        panel.Children.Add(_status);
        Content = panel;
        AutomationProperties.SetAutomationId(_selector, "SceneAnimation.Clip");
        AutomationProperties.SetAutomationId(_rest, "SceneAnimation.Rest");
        AutomationProperties.SetAutomationId(_loop, "SceneAnimation.Loop");
        AutomationProperties.SetAutomationId(_status, "SceneAnimation.Status");
        _selector.SelectionChanged += OnClipChanged;
        _rest.Click += OnRest;
        _loop.Click += OnLoop;
        Loaded += OnLoaded;
        RefreshCaptions();
        RefreshAvailability();
    }

    /// <summary>Gets the selected original-index descriptor without resolving a display name.</summary>
    private NativeSceneAnimationClip? SelectedClip =>
        (_selector.SelectedItem as ComboBoxItem)?.Tag as NativeSceneAnimationClip;

    /// <summary>Detaches all observers without retiring the borrowed view, renderer or source lease.</summary>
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
            _selector.SelectionChanged -= OnClipChanged;
            _rest.Click -= OnRest;
            _loop.Click -= OnLoop;
            if (_localization is not null)
            {
                _localization.Language.Changed -= OnLanguageChanged;
            }

            _localization = null;
            _transport.Dispose();
        }
    }

    /// <summary>Binds the shared transport to an already selected simultaneous timeline without changing its pose or clock.</summary>
    /// <param name="view">The owning window's native view.</param>
    /// <param name="timeline">The exact selected document and independently timed clips.</param>
    /// <param name="sourceCancellation">The same source lifetime used to open the view.</param>
    /// <exception cref="InvalidOperationException">The view has no usable current sample of this timeline.</exception>
    /// <exception cref="OperationCanceledException">The source or binding is replaced before publication.</exception>
    /// <remarks>
    ///     Per-clip intervals remain adapter policy. The single-clip selector and aggregate loop switch are
    ///     hidden; the existing transport observes continuous elapsed time without fabricating a total duration.
    /// </remarks>
    public void BindTimeline(NativeSceneView view, SceneAnimationTimeline timeline,
        CancellationToken sourceCancellation = default)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(timeline);
        sourceCancellation.ThrowIfCancellationRequested();
        var snapshot = view.Snapshot;
        if (!snapshot.IsSourceCurrent || !ReferenceEquals(snapshot.AnimationTimeline, timeline) ||
            !ReferenceEquals(snapshot.Document, timeline.Document) || snapshot.SceneIndex is not { } scene ||
            snapshot.State is not (NativeSceneViewState.Prepared or NativeSceneViewState.Presented))
        {
            throw new InvalidOperationException("Adopt and sample the exact timeline before binding its transport.");
        }

        var generation = ClearBindingCore();
        RequireGeneration(generation);
        _view = view;
        _document = timeline.Document;
        _request = snapshot.RequestIdentity;
        _scene = scene;
        _timeline = timeline;
        _sourceCancellation = sourceCancellation;
        _view.StateChanged += OnViewChanged;
        RequireBinding(generation, view);
        AttachSession(generation, view);
        RequireBinding(generation, view);
        RefreshCaptions();
    }

    /// <summary>Binds explicit clip intervals to an already adopted source without sampling or starting it.</summary>
    /// <param name="view">The window-owned native view.</param>
    /// <param name="clips">Original clip indices and authored or explicitly verified interval ends.</param>
    /// <param name="sourceCancellation">The same source lifetime supplied when the view was opened.</param>
    /// <exception cref="ArgumentException">An index is duplicated or absent from the exact document.</exception>
    /// <exception cref="InvalidOperationException">The view has no usable adopted source.</exception>
    public void Bind(NativeSceneView view, IEnumerable<NativeSceneAnimationClip> clips,
        CancellationToken sourceCancellation = default)
    {
        Bind(view, clips, null, sourceCancellation);
    }

    /// <summary>Binds explicit clip intervals with copied display labels while retaining original clip identities.</summary>
    /// <param name="view">The window-owned native view.</param>
    /// <param name="clips">Original clip indices and authored or explicitly verified interval ends.</param>
    /// <param name="animationLabels">Optional immutable labels in original document order; null retains authored names.</param>
    /// <param name="sourceCancellation">The same source lifetime supplied when the view was opened.</param>
    /// <exception cref="ArgumentException">
    ///     An index is duplicated or absent, or the label count differs from the exact
    ///     document.
    /// </exception>
    /// <exception cref="InvalidOperationException">The view has no usable adopted source.</exception>
    public void Bind(NativeSceneView view, IEnumerable<NativeSceneAnimationClip> clips,
        NativeSceneAnimationLabels? animationLabels, CancellationToken sourceCancellation)
    {
        VerifyAlive();
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(clips);
        sourceCancellation.ThrowIfCancellationRequested();
        var generation = checked(++_bindingGeneration);
        var snapshot = view.Snapshot;
        if (!snapshot.IsSourceCurrent || snapshot.Document is not { } document ||
            snapshot.SceneIndex is not { } scene ||
            snapshot.State is not (NativeSceneViewState.Prepared or NativeSceneViewState.Presented))
        {
            throw new InvalidOperationException("Adopt a usable scene before binding animation controls.");
        }

        if (snapshot.AnimationTimeline is not null)
        {
            throw new ArgumentException("Use timeline binding for an independently timed clip selection.",
                nameof(view));
        }

        animationLabels?.RequireClipCount(document.Animations.Count);
        var rows = clips.ToArray();
        var indices = new HashSet<int>();
        foreach (var clip in rows)
        {
            ArgumentNullException.ThrowIfNull(clip);
            if (clip.ClipIndex >= document.Animations.Count || !indices.Add(clip.ClipIndex))
            {
                throw new ArgumentException("Animation controls require distinct original document clip indices.",
                    nameof(clips));
            }

            if (clip.IntervalEndSeconds is > 0)
            {
                _ = NativeScenePlaybackSession.GetDuration(clip);
            }
        }

        RequireGeneration(generation);
        var current = view.Snapshot;
        if (!current.IsSourceCurrent || current.RequestIdentity != snapshot.RequestIdentity ||
            !ReferenceEquals(current.Document, document) || current.SceneIndex != scene)
        {
            throw new InvalidOperationException("The scene changed while animation descriptors were enumerated.");
        }

        sourceCancellation.ThrowIfCancellationRequested();
        snapshot = current;
        var selected = rows.FirstOrDefault(clip => clip.ClipIndex == snapshot.ClipIndex);
        if (snapshot.ClipIndex.HasValue && selected is null)
        {
            throw new ArgumentException("Include the currently selected clip when binding animation controls.",
                nameof(clips));
        }

        if (selected is not null && snapshot.PlaybackIntervalEndSeconds is { } configured &&
            selected.IntervalEndSeconds != configured)
        {
            throw new ArgumentException("The selected clip interval differs from the configured scene clock.",
                nameof(clips));
        }

        var items = rows.Select(clip => new ComboBoxItem
        {
            Tag = clip,
            Content = animationLabels?.GetDisplayName(clip.ClipIndex, document.Animations[clip.ClipIndex].Name)
                      ?? document.Animations[clip.ClipIndex].Name
        }).ToArray();
        RequireGeneration(generation);
        generation = ClearBindingCore();
        RequireGeneration(generation);
        _view = view;
        _document = document;
        _request = snapshot.RequestIdentity;
        _scene = scene;
        _sourceCancellation = sourceCancellation;
        _view.StateChanged += OnViewChanged;
        var wasUpdating = _updating;
        _updating = true;
        try
        {
            _selector.ItemsSource = items;
            RequireBinding(generation, view);
            SelectObservedClip(snapshot.ClipIndex);
            RequireBinding(generation, view);
            _loop.IsChecked = snapshot.PlaybackLoop ?? false;
        }
        finally
        {
            _updating = wasUpdating;
        }

        RequireBinding(generation, view);
        AttachSession(generation, view);
        RequireBinding(generation, view);
        RefreshCaptions();
        RefreshAvailability();
    }

    /// <summary>Detaches source-bound commands before replacement without disposing or stopping the borrowed view.</summary>
    public void ClearBinding()
    {
        VerifyAlive();
        ClearBindingCore();
    }

    /// <summary>Detaches one binding while allowing a newer reentrant binding to retain its own controls.</summary>
    /// <returns>The generation that began this clear operation.</returns>
    private long ClearBindingCore()
    {
        var generation = checked(++_bindingGeneration);
        if (_view is not null)
        {
            _view.StateChanged -= OnViewChanged;
        }

        _view = null;
        _document = null;
        _request = 0;
        _sourceCancellation = default;
        _timeline = null;
        try
        {
            DetachSession();
        }
        finally
        {
            if (generation == _bindingGeneration)
            {
                var wasUpdating = _updating;
                _updating = true;
                try
                {
                    _selector.ItemsSource = null;
                    if (generation == _bindingGeneration)
                    {
                        _loop.IsChecked = false;
                    }
                }
                finally
                {
                    _updating = wasUpdating;
                }

                if (generation == _bindingGeneration)
                {
                    _error = null;
                    RefreshAvailability();
                }
            }
        }

        return generation;
    }

    /// <summary>Changes retained display bindings without issuing scene or transport commands.</summary>
    /// <param name="localization">The containing window's display-language owner, or null to detach.</param>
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

        _transport.SetLocalization(localization);
        OnLanguageChanged(this, EventArgs.Empty);
    }

    /// <summary>Checks the actual view before commands, including the interval before a queued state event arrives.</summary>
    /// <returns>Whether the adopted source and its lifetime still match this binding.</returns>
    private bool IsCurrent()
    {
        if (_disposed || _view is null || _sourceCancellation.IsCancellationRequested)
        {
            return false;
        }

        var snapshot = _view.Snapshot;
        return snapshot.IsSourceCurrent && snapshot.RequestIdentity == _request &&
               ReferenceEquals(snapshot.Document, _document) &&
               ReferenceEquals(snapshot.AnimationTimeline, _timeline) &&
               snapshot.SceneIndex == _scene &&
               snapshot.State is NativeSceneViewState.Prepared or NativeSceneViewState.Presented;
    }

    /// <summary>Removes obsolete adapter commands before creating another borrowed session.</summary>
    private void DetachSession()
    {
        var previous = _session;
        _session = null;
        try
        {
            _transport.Session = null;
        }
        finally
        {
            previous?.Dispose();
        }
    }

    /// <summary>Attaches transport only to a successfully selected clip with an explicit playable interval.</summary>
    /// <param name="generation">The command's binding generation.</param>
    /// <param name="view">The command's exact borrowed view.</param>
    private void AttachSession(long generation, NativeSceneView view)
    {
        RequireBinding(generation, view);
        DetachSession();
        RequireBinding(generation, view);
        if (_timeline is { } timeline)
        {
            _session = new NativeScenePlaybackSession(view, _request, _document!, _scene, timeline,
                _sourceCancellation);
            _transport.Session = _session;
            return;
        }

        if (!IsCurrent() || SelectedClip is not { IntervalEndSeconds: > 0 } clip ||
            _view!.Snapshot.ClipIndex != clip.ClipIndex)
        {
            return;
        }

        _session = new NativeScenePlaybackSession(_view, _request, _document!, _scene, clip,
            _loop.IsChecked == true, _sourceCancellation);
        _transport.Session = _session;
    }

    /// <summary>Selects the original index in the existing row objects without invoking a user action.</summary>
    /// <param name="clipIndex">The observed selected clip, or null for rest.</param>
    private void SelectObservedClip(int? clipIndex)
    {
        _selector.SelectedItem = _selector.Items.Cast<ComboBoxItem>().FirstOrDefault(row =>
            row.Tag is NativeSceneAnimationClip clip && clip.ClipIndex == clipIndex);
    }

    /// <summary>Samples the newly selected clip at zero and leaves it paused.</summary>
    /// <param name="sender">The retained native selector.</param>
    /// <param name="args">The native selection change.</param>
    private void OnClipChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_updating || _disposed)
        {
            return;
        }

        RunSceneCommand((view, generation) =>
        {
            if (SelectedClip is not { } clip)
            {
                return;
            }

            var loop = _loop.IsChecked == true;
            DetachSession();
            RequireBinding(generation, view);
            view.Pause();
            if (clip.IntervalEndSeconds is > 0)
            {
                RequireSample(view, view.SeekPlayback(clip.ClipIndex, 0, clip.IntervalEndSeconds.Value,
                    loop, _sourceCancellation));
            }
            else
            {
                RequireSample(view, view.Seek(clip.ClipIndex, 0, _sourceCancellation));
            }

            RequireBinding(generation, view);
            AttachSession(generation, view);
        });
    }

    /// <summary>Displays rest after a successful sample, with no clip transport attached.</summary>
    /// <param name="sender">The retained rest button.</param>
    /// <param name="args">The native invocation.</param>
    private void OnRest(object sender, RoutedEventArgs args)
    {
        RunSceneCommand((view, generation) =>
        {
            RequireSample(view, view.SampleRest(_sourceCancellation));
            RequireBinding(generation, view);
            DetachSession();
            RequireBinding(generation, view);
            _updating = true;
            try
            {
                _selector.SelectedIndex = -1;
            }
            finally
            {
                _updating = false;
            }
        });
    }

    /// <summary>Changes loop policy explicitly paused at the existing sampled position.</summary>
    /// <param name="sender">The retained loop toggle.</param>
    /// <param name="args">The native invocation after its checked value changes.</param>
    private void OnLoop(object sender, RoutedEventArgs args)
    {
        RunSceneCommand((view, generation) =>
        {
            if (SelectedClip is not { IntervalEndSeconds: > 0 } clip)
            {
                return;
            }

            var loop = _loop.IsChecked == true;
            DetachSession();
            RequireBinding(generation, view);
            view.Pause();
            RequireSample(view, view.SeekPlayback(clip.ClipIndex, view.Snapshot.Position,
                clip.IntervalEndSeconds.Value, loop, _sourceCancellation));
            RequireBinding(generation, view);
            AttachSession(generation, view);
        });
    }

    /// <summary>Reports a failed complete sample instead of claiming that an unavailable command succeeded.</summary>
    /// <param name="view">The exact view whose command was invoked.</param>
    /// <param name="success">The actual view command result.</param>
    private static void RequireSample(NativeSceneView view, bool success)
    {
        if (!success)
        {
            throw view.Snapshot.Failure ?? new InvalidOperationException("The scene sample is unavailable.");
        }
    }

    /// <summary>Contains native event failures while keeping the controls aligned with the last actual scene sample.</summary>
    /// <param name="command">A synchronous command using only the current borrowed view.</param>
    private void RunSceneCommand(Action<NativeSceneView, long> command)
    {
        if (_disposed)
        {
            return;
        }

        if (!IsCurrent())
        {
            ClearBinding();
            return;
        }

        var generation = _bindingGeneration;
        var view = _view!;
        try
        {
            _sourceCancellation.ThrowIfCancellationRequested();
            _error = null;
            command(view, generation);
        }
        catch (Exception failure)
        {
            if (_disposed || generation != _bindingGeneration || !ReferenceEquals(view, _view))
            {
                return;
            }

            _error = failure.Message;
            _errorSampleRevision = view.Snapshot.SampleRevision;
            if (!IsCurrent())
            {
                ClearBinding();
                return;
            }

            try
            {
                var recovery = view.Snapshot;
                var wasUpdating = _updating;
                _updating = true;
                try
                {
                    SelectObservedClip(recovery.ClipIndex);
                    RequireBinding(generation, view);
                    _loop.IsChecked = recovery.PlaybackLoop ?? false;
                }
                finally
                {
                    _updating = wasUpdating;
                }

                AttachSession(generation, view);
            }
            catch (Exception recoveryFailure)
            {
                if (!_disposed && generation == _bindingGeneration)
                {
                    _error = recoveryFailure.Message;
                }
            }
        }

        if (_disposed || generation != _bindingGeneration)
        {
            return;
        }

        RefreshAvailability();
    }

    /// <summary>Rejects replaced or terminal sources without trusting delayed transport notifications.</summary>
    /// <param name="sender">The observed native view.</param>
    /// <param name="args">The queued state notification.</param>
    private void OnViewChanged(object? sender, EventArgs args)
    {
        if (!ReferenceEquals(sender, _view))
        {
            return;
        }

        if (!IsCurrent())
        {
            ClearBinding();
            return;
        }

        var snapshot = _view!.Snapshot;
        if (_error is not null && snapshot.Failure is null && snapshot.SampleRevision > _errorSampleRevision)
        {
            _error = null;
        }

        if (_timeline is null && (snapshot.ClipIndex != SelectedClip?.ClipIndex ||
                                  (snapshot.PlaybackIntervalEndSeconds is { } interval &&
                                   (SelectedClip?.IntervalEndSeconds != interval ||
                                    snapshot.PlaybackLoop != (_loop.IsChecked == true)))))
        {
            // An independent command owner selected another clip or interval policy. Require an explicit rebind.
            ClearBinding();
            return;
        }

        RefreshAvailability();
    }

    /// <summary>Updates supported actions and status without changing clip or playback state.</summary>
    private void RefreshAvailability()
    {
        var current = IsCurrent();
        _clipCommands.Visibility = _timeline is null ? Visibility.Visible : Visibility.Collapsed;
        _selector.IsEnabled = current && _selector.Items.Count > 0;
        _rest.IsEnabled = current;
        _loop.IsEnabled = current && SelectedClip?.IntervalEndSeconds is > 0;
        _transport.Visibility = _session is null ? Visibility.Collapsed : Visibility.Visible;
        _status.Text = _error is not null
            ? _strings.Format("Playback.Error", _error)
            : current && SelectedClip is { IntervalEndSeconds: null or 0 }
                ? _strings.GetString("SceneAnimation.NoInterval")
                : "";
        _status.Visibility = _status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Updates only generic captions; authored names and original-index row objects remain unchanged.</summary>
    private void RefreshCaptions()
    {
        _selector.PlaceholderText = _strings.GetString("SceneAnimation.Select");
        _rest.Content = _strings.GetString("SceneAnimation.Rest");
        _loop.Content = _strings.GetString("SceneAnimation.Loop");
        AutomationProperties.SetName(_selector, _selector.PlaceholderText);
        AutomationProperties.SetName(_rest, (string)_rest.Content);
        AutomationProperties.SetName(_loop, (string)_loop.Content);
        ToolTipService.SetToolTip(_loop, _strings.GetString("SceneAnimation.LoopHelp"));
        RefreshAvailability();
    }

    /// <summary>Refreshes common strings while retaining source, row, camera, session and playback identities.</summary>
    /// <param name="sender">The window display language.</param>
    /// <param name="args">The display-only change.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        RefreshCaptions();
    }

    /// <summary>Finds the retained window display context after native mounting.</summary>
    /// <param name="sender">This retained control.</param>
    /// <param name="args">The native loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        SetLocalization(Localization.Localization.GetContext(this));
    }

    /// <summary>Requires native UI access and a live presentation owner.</summary>
    private void VerifyAlive()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects an older operation after caller enumeration or a synchronous native callback.</summary>
    /// <param name="generation">The generation captured before invoking external code.</param>
    private void RequireGeneration(long generation)
    {
        VerifyAlive();
        if (generation != _bindingGeneration)
        {
            throw new OperationCanceledException("A newer animation binding superseded this operation.");
        }
    }

    /// <summary>Rechecks source and binding identity before resuming a command after observer callbacks.</summary>
    /// <param name="generation">The original command's binding generation.</param>
    /// <param name="view">The original command's exact borrowed view.</param>
    private void RequireBinding(long generation, NativeSceneView view)
    {
        RequireGeneration(generation);
        if (!ReferenceEquals(view, _view) || !IsCurrent())
        {
            throw new OperationCanceledException("The animation source changed during this operation.");
        }
    }

    /// <summary>Rejects commands from a non-owning thread before accessing native controls.</summary>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Scene animation controls require their owning UI thread.");
        }
    }
}
