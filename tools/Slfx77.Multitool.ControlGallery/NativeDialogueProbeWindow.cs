using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks the shared dialogue surface through real native playback and counted prepared-file ownership.</summary>
/// <remarks>The launcher must enforce a process deadline if native shutdown cannot drain.</remarks>
internal sealed class NativeDialogueProbeWindow : Window, IAsyncDisposable
{
    private const string Prefix = "Probe.Dialogue";
    private const string FirstPath = "dialogue/source {0}/first.wav";
    private const string CurrentPath = "dialogue/source {1}/current.wav";
    private const string ExpectedFailure = "Deliberate stale dialogue preparation failure.";
    private static readonly DocumentText Heading = DocumentText.Resource("Gallery.Waveform");
    private static readonly DocumentText Status = DocumentText.Resource("Gallery.AudioGroups.RowSummary",
        DocumentText.Raw("00:30"), DocumentText.Resource("Gallery.Waveform.Signal"));
    private readonly string _receipt;
    private readonly NativeDialoguePreview _control = new();
    private readonly DisplayLanguage _language = new(GalleryStrings.Create, language: "en-US");
    private readonly LocalizationController _localization;
    private readonly TextBlock _borrowedTarget = new();
    private readonly ContentControl _root = new()
    {
        Padding = new Thickness(24), HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Top
    };
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(45));
    private readonly List<TrackedInput> _inputs = [];
    private readonly List<PreparationGate> _gates = [];
    private readonly List<string> _failures = [];
    private readonly WindowLifetime _lifetime;
    private Task? _run;
    private int _checks;
    private bool _completed;
    private bool _released;
    private bool _closing;

    /// <summary>Reserves new JSON-lines evidence and mounts the production control with a borrowed display owner.</summary>
    /// <param name="receipt">A new output path in an existing directory.</param>
    internal NativeDialogueProbeWindow(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _localization = new(_language);
        _localization.Bind(_borrowedTarget, TextBlock.TextProperty, "Gallery.Title");
        _control.Initialize(_localization, Heading, Prefix);
        _control.ShowStatus(Status, FirstPath);
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(_borrowedTarget);
        panel.Children.Add(_control);
        _root.Content = panel;
        Content = _root;
        Title = "Native dialogue ownership probe";
        AppWindow.Resize(new SizeInt32(800, 540));
        _lifetime = new(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
        Record("started", true, new
        {
            processId = Environment.ProcessId,
            galleryAssembly = AssemblyIdentity(typeof(NativeDialogueProbeWindow)),
            sharedAssembly = AssemblyIdentity(typeof(NativeDialoguePreview)),
            nativeOwnerAssembly = AssemblyIdentity(typeof(NativeMediaSession)),
            nativePlayerAssembly = AssemblyIdentity(typeof(MediaPlayer))
        });
    }

    /// <summary>Starts once after native mounting and requests normal coordinated closure after the observations finish.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The real Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        if (_closing) return;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Exercises twelve native display, localization, preparation and retirement invariants.</summary>
    /// <returns>Completion of the bounded probe observations.</returns>
    private async Task RunAsync()
    {
        try
        {
            _root.UpdateLayout();
            var status = Find<TextBlock>("AudioStatus");
            var heading = Find<TextBlock>("Heading");
            var path = Find<TextBlock>("AudioPath");
            var playback = Find<NativeMediaPreview>("Playback");
            Check("mounted-layout-selectable-path-and-identities", _control.IsLoaded && _control.XamlRoot is not null
                && AutomationProperties.GetAutomationId(_control) == Prefix
                && status.IsLoaded && path.IsLoaded && status.ActualWidth > 0 && status.ActualHeight > 0
                && heading.ActualHeight > 0 && Top(heading) < Top(status) && Top(status) < Top(path)
                && path.ActualWidth > 0 && path.ActualHeight > 0 && !status.IsTextSelectionEnabled
                && path.IsTextSelectionEnabled && status.Text == Status.Resolve(_language)
                && heading.Text == Heading.Resolve(_language) && path.Text == FirstPath
                && ReferenceEquals(playback, _control.Playback));
            Check("audio-defaults", playback.IsAudioOnly && playback.ShowAudioWaveform
                && playback.Volume == 0.8 && playback.NativeElement.AutoPlay == false && _control.Player is null);

            var first = NewInput();
            await _control.ReplaceAsync(first.PrepareAsync, _shutdown.Token);
            await WaitForAsync(IsOpenWithWaveform, "Prepared tone opens with its real waveform");
            _root.UpdateLayout();
            var retainedPlayer = _control.Player!;
            Check("prepared-tone-is-native-paused", retainedPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
                && retainedPlayer.PlaybackSession.Position == TimeSpan.Zero && retainedPlayer.Volume == 0.8
                && playback.Visibility == Visibility.Visible && playback.ActualHeight > 0
                && Top(path) + path.ActualHeight <= Top(playback)
                && playback.AudioWaveform.Visibility == Visibility.Visible && first.DisposeCalls == 0);

            retainedPlayer.PlaybackSession.Position = TimeSpan.FromSeconds(2);
            await WaitForAsync(() => Math.Abs((retainedPlayer.PlaybackSession.Position - TimeSpan.FromSeconds(2)).TotalMilliseconds) <= 100,
                "Native paused seek");
            playback.Volume = 0.37;
            var retainedPosition = retainedPlayer.PlaybackSession.Position;
            var retainedEnvelope = playback.AudioWaveform.Envelope;
            var retainedElement = playback.NativeElement;
            var retainedTransport = playback.TransportControls;
            _language.SetLanguage(DisplayLanguage.PseudoLanguage);
            Check("localized-document-retains-playback", status.Text == Status.Resolve(_language)
                && heading.Text == Heading.Resolve(_language) && status.Text.Contains("[", StringComparison.Ordinal)
                && path.Text == FirstPath && ReferenceEquals(retainedPlayer, _control.Player)
                && ReferenceEquals(status, Find<TextBlock>("AudioStatus"))
                && ReferenceEquals(path, Find<TextBlock>("AudioPath"))
                && ReferenceEquals(retainedEnvelope, playback.AudioWaveform.Envelope)
                && ReferenceEquals(retainedElement, playback.NativeElement)
                && ReferenceEquals(retainedTransport, playback.TransportControls)
                && retainedPlayer.PlaybackSession.Position == retainedPosition && retainedPlayer.Volume == 0.37
                && retainedPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Paused);

            const string rawStatus = "Raw dialogue {0}\nsecond line";
            _control.SetStatus(DocumentText.Raw(rawStatus));
            _language.SetLanguage("en-US");
            Check("raw-status-retains-playback", status.Text == rawStatus && heading.Text == Heading.Resolve(_language)
                && path.Text == FirstPath && ReferenceEquals(retainedPlayer, _control.Player)
                && retainedPlayer.PlaybackSession.Position == retainedPosition && retainedPlayer.Volume == 0.37);

            var staleInput = NewInput();
            var replacementGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Held old row"), FirstPath);
            var staleReplacement = _control.ReplaceAsync(token => PrepareHeldAsync(staleInput, replacementGate, token), _shutdown.Token);
            await replacementGate.Entered.Task.WaitAsync(_shutdown.Token);
            _control.ShowStatus(DocumentText.Raw("Current row"), CurrentPath);
            var currentInput = NewInput();
            await _control.ReplaceAsync(currentInput.PrepareAsync, _shutdown.Token);
            await WaitForAsync(IsOpenWithWaveform, "New row opens while its predecessor is held");
            var currentPlayer = _control.Player;
            replacementGate.Release.TrySetResult();
            await staleReplacement;
            Check("held-replacement-retires-once", replacementGate.Cancellation.IsCancellationRequested
                && first.DisposeCalls == 1 && staleInput.DisposeCalls == 1 && currentInput.DisposeCalls == 0
                && !File.Exists(staleInput.FilePath) && ReferenceEquals(currentPlayer, _control.Player)
                && status.Text == "Current row" && path.Text == CurrentPath && playback.Visibility == Visibility.Visible);

            var activeClear = _control.ClearAsync();
            var activeClearedSynchronously = IsCleared(status, path);
            await activeClear;
            var clearInput = NewInput();
            var clearGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Held clear row"), FirstPath);
            var pendingClear = _control.ReplaceAsync(token => PrepareHeldAsync(clearInput, clearGate, token), _shutdown.Token);
            await clearGate.Entered.Task.WaitAsync(_shutdown.Token);
            var clear = _control.ClearAsync();
            Check("clear-synchronously-hides-and-clears", activeClearedSynchronously && IsCleared(status, path)
                && clearGate.Cancellation.IsCancellationRequested && currentInput.DisposeCalls == 1);
            clearGate.Release.TrySetResult();
            await clear;
            await pendingClear;
            Check("held-clear-cannot-resurrect", IsCleared(status, path) && clearInput.DisposeCalls == 1
                && !File.Exists(clearInput.FilePath));

            var failureGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Failing old row"), FirstPath);
            var staleFailure = _control.ReplaceAsync(token => PrepareFailureAsync(failureGate, token), _shutdown.Token);
            await failureGate.Entered.Task.WaitAsync(_shutdown.Token);
            _control.ShowStatus(DocumentText.Raw("Successful new row"), CurrentPath);
            var finalInput = NewInput();
            await _control.ReplaceAsync(finalInput.PrepareAsync, _shutdown.Token);
            await WaitForAsync(IsOpenWithWaveform, "Successful row opens before a stale failure");
            currentPlayer = _control.Player;
            failureGate.Release.TrySetResult();
            await staleFailure;
            Check("stale-failure-cannot-clobber-current-row", failureGate.Cancellation.IsCancellationRequested
                && ReferenceEquals(currentPlayer, _control.Player) && status.Text == "Successful new row"
                && path.Text == CurrentPath && finalInput.DisposeCalls == 0);

            var disposeInput = NewInput();
            var disposeGate = NewGate();
            _control.ShowStatus(DocumentText.Raw("Held shutdown row"), FirstPath);
            var pendingDispose = _control.ReplaceAsync(token => PrepareHeldAsync(disposeInput, disposeGate, token), _shutdown.Token);
            await disposeGate.Entered.Task.WaitAsync(_shutdown.Token);
            var disposal = _control.DisposeAsync().AsTask();
            Check("dispose-detaches-before-held-preparation-drains", _control.Player is null
                && disposeGate.Cancellation.IsCancellationRequested && !disposal.IsCompleted && finalInput.DisposeCalls == 1);
            disposeGate.Release.TrySetResult();
            await pendingDispose;
            await disposal;
            await _control.DisposeAsync();
            Check("every-owned-input-retires-exactly-once", _inputs.Count == 6 && _inputs.All(input =>
                input.PrepareCalls == 1 && input.DisposeCalls == 1 && !File.Exists(input.FilePath)) && _control.Player is null);

            var retiredStatus = status.Text;
            var retiredHeading = heading.Text;
            var retiredPath = path.Text;
            _language.SetLanguage(DisplayLanguage.PseudoLanguage);
            var afterRetirement = new TextBlock();
            _localization.Bind(afterRetirement, TextBlock.TextProperty, "Gallery.Waveform");
            Check("borrowed-localization-survives-disposal", _borrowedTarget.Text == _language.GetString("Gallery.Title")
                && afterRetirement.Text == Heading.Resolve(_language) && status.Text == retiredStatus
                && heading.Text == retiredHeading && path.Text == retiredPath && _control.Player is null);
            _completed = true;
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Allocates one counted file owner using the gallery's existing PCM fixture.</summary>
    /// <returns>The owner whose preparation and native-session retirement are recorded.</returns>
    private TrackedInput NewInput()
    {
        var input = new TrackedInput();
        _inputs.Add(input);
        return input;
    }

    /// <summary>Retains a controlled preparation gate so window shutdown can always release it.</summary>
    /// <returns>A gate with asynchronous continuations on its entered and release notifications.</returns>
    private PreparationGate NewGate()
    {
        var gate = new PreparationGate();
        _gates.Add(gate);
        return gate;
    }

    /// <summary>Returns a real prepared input after its source was invalidated, deliberately ignoring factory cancellation.</summary>
    /// <param name="input">The exact counted file owner transferred by this factory.</param>
    /// <param name="gate">Controls the adversarial late completion.</param>
    /// <param name="cancellationToken">The actual native session's cancellation token, retained for observation.</param>
    /// <returns>The independently owned prepared input.</returns>
    private static async Task<PreparedMediaInput> PrepareHeldAsync(TrackedInput input, PreparationGate gate,
        CancellationToken cancellationToken)
    {
        gate.Cancellation = cancellationToken;
        var prepared = await input.PrepareAsync(CancellationToken.None);
        gate.Entered.TrySetResult();
        await gate.Release.Task;
        return prepared;
    }

    /// <summary>Throws a controlled old factory failure only after a later row can become current.</summary>
    /// <param name="gate">The entered and release notifications for this preparation.</param>
    /// <param name="cancellationToken">The native session's cancellation token observed after replacement.</param>
    /// <returns>A task faulted with the deliberate stale failure.</returns>
    private static async Task<PreparedMediaInput> PrepareFailureAsync(PreparationGate gate, CancellationToken cancellationToken)
    {
        gate.Cancellation = cancellationToken;
        gate.Entered.TrySetResult();
        await gate.Release.Task;
        throw new InvalidOperationException(ExpectedFailure);
    }

    /// <summary>Reads real native metadata and the envelope produced by the existing gallery PCM decoder.</summary>
    /// <returns>True only after the current native player and its waveform are ready.</returns>
    private bool IsOpenWithWaveform() => _control.Player is { } player && player.PlaybackSession.CanSeek
        && player.PlaybackSession.NaturalDuration == TimeSpan.FromSeconds(30)
        && player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused
        && _control.Playback.AudioWaveform.Envelope is { BinCount: > 0 };

    /// <summary>Checks immediate native detachment and caption retirement without waiting for layout or preparation.</summary>
    /// <param name="status">The retained native status target.</param>
    /// <param name="path">The retained native source-path target.</param>
    /// <returns>True when the previous row cannot remain presented.</returns>
    private bool IsCleared(TextBlock status, TextBlock path) => _control.Player is null
        && _control.Playback.Visibility == Visibility.Collapsed && status.Text.Length == 0 && path.Text.Length == 0;

    /// <summary>Reads a realized descendant's position in the actual dialogue layout.</summary>
    /// <param name="element">A mounted caption or the native playback control.</param>
    /// <returns>The top edge in dialogue-relative device-independent pixels.</returns>
    private double Top(UIElement element) => element.TransformToVisual(_control)
        .TransformPoint(new Windows.Foundation.Point(0, 0)).Y;

    /// <summary>Waits on actual native state, using a bounded event-loop poll without inventing playback time.</summary>
    /// <param name="ready">A read-only native-state predicate.</param>
    /// <param name="description">The requested condition recorded on timeout.</param>
    /// <returns>Completion when the real state satisfies the condition.</returns>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException($"{description}; state={_control.Player?.PlaybackSession.PlaybackState}, " +
                    $"duration={_control.Player?.PlaybackSession.NaturalDuration}, position={_control.Player?.PlaybackSession.Position}");
            await Task.Delay(25, _shutdown.Token);
        }
        _shutdown.Token.ThrowIfCancellationRequested();
    }

    /// <summary>Finds the production descendant through its public automation identity.</summary>
    /// <typeparam name="T">The expected native control type.</typeparam>
    /// <param name="suffix">One documented dialogue automation suffix.</param>
    /// <returns>The actual descendant in the mounted XAML tree.</returns>
    /// <exception cref="InvalidOperationException">The expected native descendant is absent.</exception>
    private T Find<T>(string suffix) where T : FrameworkElement
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(_control);
        while (pending.TryPop(out var node))
        {
            if (node is T target && AutomationProperties.GetAutomationId(target) == Prefix + "." + suffix) return target;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }
        throw new InvalidOperationException("Missing native dialogue descendant: " + suffix);
    }

    /// <summary>Records and enforces one focused observation with the real native position and owner counts.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">Whether the observed invariant holds.</param>
    private void Check(string name, bool passed)
    {
        _checks++;
        Record(name, passed, new { positionTicks = _control.Player?.PlaybackSession.Position.Ticks,
            inputRetirements = _inputs.Select(input => input.DisposeCalls).ToArray() });
        if (!passed) throw new InvalidOperationException("Native dialogue probe failed: " + name);
    }

    /// <summary>Retains the exact unexpected failure and marks the process unsuccessful without bypassing cleanup.</summary>
    /// <param name="error">The observed assertion, native-state or cleanup failure.</param>
    private void ReportFailure(Exception error)
    {
        Environment.ExitCode = 1;
        _failures.Add(error.ToString());
        Record("failure", false, error.ToString());
    }

    /// <summary>Appends evidence to the receipt reserved for this run without replacing earlier check records.</summary>
    /// <param name="name">The check or lifecycle stage.</param>
    /// <param name="passed">The observed outcome.</param>
    /// <param name="detail">Optional bounded diagnostic or assembly evidence.</param>
    private void Record(string name, bool passed, object? detail = null) => File.AppendAllText(_receipt,
        JsonSerializer.Serialize(new { probe = "native-dialogue", name, passed, detail }) + Environment.NewLine);

    /// <summary>Identifies the actual loaded binary, including its module identity and physical location.</summary>
    /// <param name="type">A type used by the mounted native probe.</param>
    /// <returns>Assembly evidence for the receipt.</returns>
    private static object AssemblyIdentity(Type type) => new
    {
        name = type.Assembly.FullName, location = type.Assembly.Location,
        moduleVersionId = type.Assembly.ManifestModule.ModuleVersionId
    };

    /// <summary>Releases all held factories and drains the dialogue owner before disposing its borrowed localization service.</summary>
    /// <returns>Completion of native shutdown with every independent cleanup attempted.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _root.Loaded -= OnLoaded;
        _shutdown.Cancel();
        foreach (var gate in _gates) gate.Release.TrySetResult();
        if (_run is not null) await _run;
        List<Exception> errors = [];
        try { await _control.DisposeAsync(); }
        catch (Exception error) { errors.Add(error); }
        try { _localization.Dispose(); }
        catch (Exception error) { errors.Add(error); }
        try { _root.Content = null; }
        catch (Exception error) { errors.Add(error); }
        _shutdown.Dispose();
        _released = errors.Count == 0;
        if (!_completed) errors.Add(new InvalidOperationException("Native dialogue probe closed before all checks completed."));
        if (errors.Count > 0) throw new AggregateException(errors);
    }

    /// <summary>Records terminal success only after the actual native window closes following ownership drain.</summary>
    /// <param name="sender">The native probe window.</param>
    /// <param name="args">Its final close notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        Record("completed", _completed && _released && _failures.Count == 0 && _checks == 12,
            new { checks = _checks, completed = _completed, released = _released, windowClosed = true, failures = _failures });
    }

    /// <summary>Uses the same idempotent production window lifetime for explicit application disposal.</summary>
    /// <returns>The coordinated native ownership drain.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();

    /// <summary>Controls only factory completion; playback and position remain exclusively native.</summary>
    private sealed class PreparationGate
    {
        /// <summary>Signals that the real input exists, or that the controlled failure factory has started.</summary>
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        /// <summary>Releases the late result or failure, including during normal window shutdown.</summary>
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        /// <summary>The real source token supplied by the shared native owner.</summary>
        internal CancellationToken Cancellation { get; set; }
    }

    /// <summary>Counts native prepared-input retirement while delegating exact file deletion to the existing gallery owner.</summary>
    private sealed class TrackedInput : IAsyncDisposable
    {
        private readonly WaveformGalleryFile _file;
        private int _disposeCalls;

        /// <summary>Allocates one unique fixture path without opening any application source.</summary>
        internal TrackedInput()
        {
            FilePath = Path.Combine(Path.GetTempPath(), "Multitool.NativeDialogueProbe." + Guid.NewGuid().ToString("N") + ".wav");
            _file = new(FilePath);
        }

        /// <summary>The exact generated path owned by the prepared native source.</summary>
        internal string FilePath { get; }
        /// <summary>The number of real factory invocations for this owner.</summary>
        internal int PrepareCalls { get; private set; }
        /// <summary>The number of retirement calls made by the production prepared-input owner.</summary>
        internal int DisposeCalls => Volatile.Read(ref _disposeCalls);

        /// <summary>Exports the existing bounded gallery PCM source and transfers this counted file owner to native playback.</summary>
        /// <param name="cancellationToken">Cancels only actual file preparation before ownership transfer.</param>
        /// <returns>An input with the same independent waveform decoder as its generated native WAVE bytes.</returns>
        internal async Task<PreparedMediaInput> PrepareAsync(CancellationToken cancellationToken)
        {
            PrepareCalls++;
            PreparedMediaInput? prepared = null;
            try
            {
                await Task.Run(async () =>
                {
                    await using var source = new WaveformGallerySource(false, false, false);
                    await using var output = new FileStream(FilePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                        65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    await WaveExporter.ExportAsync(source, output, cancellationToken).ConfigureAwait(false);
                }, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                prepared = PreparedMediaInput.FromFile(FilePath, this);
                return prepared.WithWaveformSource(_ => ValueTask.FromResult<IAudioSource>(new WaveformGallerySource(false, false, false)));
            }
            catch
            {
                if (prepared is not null) await prepared.DisposeAsync();
                else await DisposeAsync();
                throw;
            }
        }

        /// <summary>Counts every owner release so a repeated retirement cannot be hidden by the fixture itself.</summary>
        /// <returns>Completion of deletion of this owner's exact generated file.</returns>
        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref _disposeCalls);
            return _file.DisposeAsync();
        }
    }
}
