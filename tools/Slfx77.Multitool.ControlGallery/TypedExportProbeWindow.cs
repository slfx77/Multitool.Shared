using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Operations;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks typed export presentation on retained native controls with bounded, controlled operations.</summary>
/// <remarks>The opt-in launcher must enforce a process deadline if native window shutdown cannot drain.</remarks>
internal sealed class TypedExportProbeWindow : Window, IAsyncDisposable
{
    private const int BurstCount = 1024;
    private const string OpaqueError = "Adapter error {code}: [raw detail]";
    private readonly string _receipt;
    private readonly ContentControl _root = new();
    private readonly ProgressBar _progress = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _cancel = new() { Content = "Cancel" };
    private readonly LocalizationController _localization = new(new DisplayLanguage(GalleryStrings.Create, language: "en-US"));
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(40));
    private readonly List<IAsyncDisposable> _presenters = [];
    private readonly List<TypedExportProbeGate> _gates = [];
    private readonly List<TypedExportProbeOwner> _owners = [];
    private readonly List<(DependencyObject Target, DependencyProperty Property, long Token)> _observations = [];
    private readonly List<string> _failures = [];
    private readonly WindowLifetime _lifetime;
    private ExportJobPresenter<int, TypedExportProbeResult>? _presenter;
    private ExportProgressSummary? _latestSummary;
    private Action? _cancelAction;
    private Task? _run;
    private FrozenControls? _frozen;
    private int _frozenChanges;
    private int _classificationCalls;
    private int _progressFactoryCalls;
    private int _terminalFactoryCalls;
    private int _wrongFactoryThread;
    private int _valueChanges;
    private int _checks;
    private bool _completed;
    private bool _closing;
    private bool _released;

    /// <summary>Reserves new JSON-lines evidence and mounts the same native controls across all eight cases.</summary>
    /// <param name="receipt">A new JSON-lines file in an existing directory.</param>
    internal TypedExportProbeWindow(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        var layout = new StackPanel { Padding = new Thickness(24), Spacing = 16 };
        layout.Children.Add(new TextBlock { Text = "Typed export presentation probe" });
        layout.Children.Add(_progress);
        layout.Children.Add(_status);
        layout.Children.Add(_cancel);
        _root.Content = layout;
        Content = _root;
        Title = "Typed export presentation probe";
        AutomationProperties.SetAutomationId(_progress, "TypedExport.Progress");
        AutomationProperties.SetAutomationId(_status, "TypedExport.Status");
        AutomationProperties.SetAutomationId(_cancel, "TypedExport.Cancel");
        _cancel.Click += OnCancel;
        Observe(_progress, ProgressBar.ValueProperty);
        Observe(_progress, ProgressBar.MaximumProperty);
        Observe(_progress, UIElement.VisibilityProperty);
        Observe(_status, TextBlock.TextProperty);
        Observe(_cancel, UIElement.VisibilityProperty);
        AppWindow.Resize(new SizeInt32(780, 420));
        _lifetime = new(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Starts once after native mounting and closes through the production window lifetime.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">Its actual Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        if (_closing) return;
        Record("ready", true);
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Runs eight focused native assertions, retaining any failure before coordinated closure.</summary>
    /// <returns>Completion of the bounded observations.</returns>
    private async Task RunAsync()
    {
        try
        {
            await CheckRapidTypedAsync();
            await CheckCancellationAsync();
            await CheckClearAsync();
            await CheckDisposalAsync();
            await CheckBoolFacadeAsync();
            _completed = true;
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Observes admission, live localization, rapid coalescing and terminal opaque details.</summary>
    /// <returns>Completion after the rapid job and all native callbacks retire.</returns>
    private async Task CheckRapidTypedAsync()
    {
        await WaitForAsync(() => _progress.IsLoaded && _status.IsLoaded && _cancel.IsLoaded,
            "The retained export controls are mounted in native XAML.");
        var results = CreateResults(BurstCount);
        var first = CreateGate();
        var middle = CreateGate();
        var operation = new TypedExportProbeOperation(results, new Dictionary<int, TypedExportProbeGate>
            { [0] = first, [BurstCount / 2] = middle });
        var owner = CreateOwner();
        var presenter = CreatePresenter(operation);
        var valueChanges = _valueChanges;
        var execution = presenter.RunAsync(new(Enumerable.Range(0, BurstCount)), CreateStatusText(), owner, _shutdown.Token);
        Check("native-admission-and-preparing", DispatcherQueue.HasThreadAccess && _progress.IsLoaded &&
            _status.IsLoaded && _cancel.IsLoaded && _root.XamlRoot is not null && presenter.IsRunning &&
            _progress.Visibility == Visibility.Visible && _cancel.Visibility == Visibility.Visible &&
            _progress.Maximum == BurstCount && _progress.Value == 0 &&
            _status.Text == _localization.Language.Format("Gallery.Export.Preparing", BurstCount));

        first.Release();
        await AwaitAsync(middle.Entered.Task);
        await WaitForAsync(() => _latestSummary?.ConfirmedCount == BurstCount / 2, "The rapid midpoint reaches native progress.");
        var summary = _latestSummary!;
        var progressText = _status.Text;
        var progressCalls = _progressFactoryCalls;
        _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
        Check("live-progress-localizes-retained-counts", summary.PlannedCount == BurstCount &&
            summary.WrittenCount == results.Take(BurstCount / 2).Count(result => result.Error is null) &&
            _progress.Value == summary.ConfirmedCount && _status.Text != progressText &&
            _status.Text == ProgressText(summary).Resolve(_localization.Language.Catalog) &&
            _progressFactoryCalls == progressCalls && operation.Calls == BurstCount / 2 + 1);
        _localization.Language.SetLanguage("en-US");

        middle.Release();
        var presented = await AwaitAsync(execution);
        await DrainDispatcherAsync();
        Check("rapid-coalescing-keeps-all-typed-results", presented.Operation.Outcome == OperationJobOutcome.Completed &&
            HasOriginalResults(presented.Operation, results, BurstCount) && _classificationCalls == BurstCount &&
            _progressFactoryCalls > 0 && _progressFactoryCalls < BurstCount &&
            _valueChanges - valueChanges > 0 && _valueChanges - valueChanges < BurstCount &&
            owner.DisposeCalls == 1 && owner.CompletedReleases == 1 && !presenter.IsRunning &&
            HasNoFailures(presented) && _wrongFactoryThread == 0,
            new { confirmed = presented.Operation.Results.Count, progressFactoryCalls = _progressFactoryCalls,
                nativeValueChanges = _valueChanges - valueChanges, classificationCalls = _classificationCalls });

        var terminalText = _status.Text;
        var terminalCalls = _terminalFactoryCalls;
        _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
        Check("terminal-localization-retains-path-and-error", terminalText.Contains(results[^1].Path, StringComparison.Ordinal) &&
            terminalText.Contains(OpaqueError, StringComparison.Ordinal) && _status.Text != terminalText &&
            _status.Text.Contains(results[^1].Path, StringComparison.Ordinal) &&
            _status.Text.Contains(OpaqueError, StringComparison.Ordinal) && _terminalFactoryCalls == terminalCalls &&
            terminalCalls == 1 && operation.Calls == BurstCount && HasOriginalResults(presented.Operation, results, BurstCount) &&
            _progress.Visibility == Visibility.Collapsed && _cancel.Visibility == Visibility.Collapsed);
        _localization.Language.SetLanguage("en-US");
        await presenter.DisposeAsync();
    }

    /// <summary>Cancels through the real native button and distinguishes early results from pending input drain.</summary>
    /// <returns>Completion after the canceled job's one actual input release.</returns>
    private async Task CheckCancellationAsync()
    {
        var results = CreateResults(4);
        var item = CreateGate();
        var retirement = CreateGate();
        var operation = new TypedExportProbeOperation(results, new Dictionary<int, TypedExportProbeGate> { [2] = item });
        var owner = CreateOwner(retirement);
        var presenter = CreatePresenter(operation);
        var execution = presenter.RunAsync(new(Enumerable.Range(0, results.Length)), CreateStatusText(), owner, _shutdown.Token);
        await AwaitAsync(item.Entered.Task);
        ((IInvokeProvider)new ButtonAutomationPeer(_cancel).GetPattern(PatternInterface.Invoke)).Invoke();
        await AwaitAsync(retirement.Entered.Task);
        var heldWhileDraining = presenter.IsRunning && !execution.IsCompleted && owner.DisposeCalls == 1 &&
            owner.CompletedReleases == 0 && operation.Calls == 3;
        retirement.Release();
        var presented = await AwaitAsync(execution);
        Check("cancel-keeps-early-results-and-drains-owner-once", heldWhileDraining &&
            presented.Operation.Outcome == OperationJobOutcome.Canceled && presented.Operation.CancellationRequested &&
            HasOriginalResults(presented.Operation, results, 2) && owner.DisposeCalls == 1 &&
            owner.CompletedReleases == 1 && !presenter.IsRunning && HasNoFailures(presented));
        await presenter.DisposeAsync();
    }

    /// <summary>Clears presentation while processing is held, then observes actual late progress and completion.</summary>
    /// <returns>Completion after the unchanged typed job has retired without reviving the controls.</returns>
    private async Task CheckClearAsync()
    {
        var results = CreateResults(3);
        var item = CreateGate();
        var operation = new TypedExportProbeOperation(results, new Dictionary<int, TypedExportProbeGate> { [1] = item });
        var owner = CreateOwner();
        var presenter = CreatePresenter(operation);
        var execution = presenter.RunAsync(new(Enumerable.Range(0, results.Length)), CreateStatusText(), owner, _shutdown.Token);
        await AwaitAsync(item.Entered.Task);
        presenter.ClearPresentation();
        FreezeControls();
        var stillRunning = presenter.IsRunning && !execution.IsCompleted && owner.DisposeCalls == 0;
        item.Release();
        var presented = await AwaitAsync(execution);
        _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
        await DrainDispatcherAsync();
        Check("clear-rejects-late-progress-terminal-and-language", stillRunning && _frozenChanges == 0 &&
            _status.Text.Length == 0 && _progress.Value == 0 && _progress.Maximum == 1 &&
            _progress.Visibility == Visibility.Collapsed && _cancel.Visibility == Visibility.Collapsed &&
            presented.Operation.Outcome == OperationJobOutcome.Completed && !presented.Operation.CancellationRequested &&
            HasOriginalResults(presented.Operation, results, results.Length) && owner.DisposeCalls == 1 && HasNoFailures(presented));
        _frozen = null;
        _localization.Language.SetLanguage("en-US");
        await presenter.DisposeAsync();
    }

    /// <summary>Disposes while an adapter ignores cancellation long enough to return one actual late success.</summary>
    /// <returns>Completion after both the admitted result and the retained disposal task finish.</returns>
    private async Task CheckDisposalAsync()
    {
        var results = CreateResults(3);
        var item = CreateGate();
        var retirement = CreateGate();
        var operation = new TypedExportProbeOperation(results,
            new Dictionary<int, TypedExportProbeGate> { [1] = item }, observeCancellation: false);
        var owner = CreateOwner(retirement);
        var presenter = CreatePresenter(operation);
        var execution = presenter.RunAsync(new(Enumerable.Range(0, results.Length)), CreateStatusText(), owner, _shutdown.Token);
        await AwaitAsync(item.Entered.Task);
        var disposal = presenter.DisposeAsync().AsTask();
        var sameDisposal = ReferenceEquals(disposal, presenter.DisposeAsync().AsTask());
        FreezeControls();
        item.Release();
        await AwaitAsync(retirement.Entered.Task);
        var heldWhileDraining = !disposal.IsCompleted && !execution.IsCompleted && presenter.IsRunning && owner.DisposeCalls == 1;
        retirement.Release();
        var presented = await AwaitAsync(execution);
        await AwaitAsync(disposal);
        _localization.Language.SetLanguage(DisplayLanguage.PseudoLanguage);
        await DrainDispatcherAsync();
        Check("dispose-rejects-late-callbacks-and-drains-once", sameDisposal && heldWhileDraining &&
            _frozenChanges == 0 && _progress.Visibility == Visibility.Collapsed && _cancel.Visibility == Visibility.Collapsed &&
            presented.Operation.Outcome == OperationJobOutcome.Canceled && HasOriginalResults(presented.Operation, results, 2) &&
            owner.DisposeCalls == 1 && owner.CompletedReleases == 1 && operation.Calls == 2 &&
            !presenter.IsRunning && HasNoFailures(presented));
        _frozen = null;
        _localization.Language.SetLanguage("en-US");
    }

    /// <summary>Runs the existing bool API unchanged on the same retained native controls and shared captions.</summary>
    /// <returns>Completion after the compatibility facade returns its original bool results.</returns>
    private async Task CheckBoolFacadeAsync()
    {
        var owner = CreateOwner();
        var presenter = new ExportJobPresenter<int>(new TypedExportProbeBoolOperation(), _progress, _status, _cancel, _localization);
        _presenters.Add(presenter);
        _cancelAction = presenter.Cancel;
        var presented = await AwaitAsync(presenter.RunAsync(new([0, 1, 2]), inputOwner: owner, cancellationToken: _shutdown.Token));
        presented.ThrowIfUnreportedFailure();
        var expected = SharedStrings.Create(_localization.Language.Culture, false).Format("Operation.Export.Completed", 2, 3);
        var retainedResultAndCaption = presented.Operation.Outcome == OperationJobOutcome.Completed &&
            presented.Operation.Results.Select(item => item.Result).SequenceEqual([true, false, true]) && _status.Text == expected &&
            _progress.Visibility == Visibility.Collapsed && _cancel.Visibility == Visibility.Collapsed && !presenter.IsRunning &&
            owner.DisposeCalls == 1 && owner.CompletedReleases == 1 && presented.PresentationFailures.Count == 0;
        await presenter.DisposeAsync();
        var rejectedOwner = CreateOwner();
        var rejectedSynchronously = false;
        Task<ExportPresentationResult<int>>? rejectedTask = null;
        try { rejectedTask = presenter.RunAsync(new([0]), inputOwner: rejectedOwner); }
        catch (ObjectDisposedException) { rejectedSynchronously = true; }
        var callerRetainedOwner = rejectedOwner.DisposeCalls == 0;
        if (rejectedTask is not null) await AwaitAsync(rejectedTask);
        if (callerRetainedOwner) await rejectedOwner.DisposeAsync();
        Check("bool-facade-retains-results-caption-and-rejected-owner", retainedResultAndCaption &&
            rejectedSynchronously && rejectedTask is null && callerRetainedOwner &&
            rejectedOwner.DisposeCalls == 1 && rejectedOwner.CompletedReleases == 1);
    }

    /// <summary>Creates a fresh presenter after the preceding case has retired its own borrowed presentation.</summary>
    /// <param name="operation">The controlled opaque-result handler.</param>
    /// <returns>The independently owned typed presenter retained for window cleanup.</returns>
    private ExportJobPresenter<int, TypedExportProbeResult> CreatePresenter(TypedExportProbeOperation operation)
    {
        _presenter = new(operation, _progress, _status, _cancel, _localization, result =>
        {
            Interlocked.Increment(ref _classificationCalls);
            return result.Error is null;
        });
        _presenters.Add(_presenter);
        _cancelAction = _presenter.Cancel;
        return _presenter;
    }

    /// <summary>Supplies immutable display messages without reducing the retained typed result to a bool.</summary>
    /// <returns>Application-specific preparing, progress and terminal factories.</returns>
    private ExportStatusText<int, TypedExportProbeResult> CreateStatusText() => new(
        preparing: count =>
        {
            ObserveFactoryThread();
            return DocumentText.Resource("Gallery.Export.Preparing", count);
        },
        progress: summary =>
        {
            ObserveFactoryThread();
            _progressFactoryCalls++;
            _latestSummary = summary;
            return ProgressText(summary);
        },
        terminal: (result, planned) =>
        {
            ObserveFactoryThread();
            _terminalFactoryCalls++;
            var last = result.Results.Count == 0 ? null : result.Results[^1].Result;
            return DocumentText.Resource("Gallery.Export.Terminal", DocumentText.Raw(result.Outcome.ToString()),
                result.Results.Count(item => item.Result.Error is null), planned,
                DocumentText.Raw(last?.Path ?? ""), DocumentText.Raw(last?.Error ?? ""));
        });

    /// <summary>Retains all three progress counts as immutable resource substitutions.</summary>
    /// <param name="summary">The actual coalesced production progress summary.</param>
    /// <returns>The gallery-specific localized message.</returns>
    private static DocumentText ProgressText(ExportProgressSummary summary) => DocumentText.Resource(
        "Gallery.Export.Progress", summary.ConfirmedCount, summary.PlannedCount, summary.WrittenCount);

    /// <summary>Records whether every presentation factory runs on the native control owner.</summary>
    private void ObserveFactoryThread()
    {
        if (!DispatcherQueue.HasThreadAccess) Interlocked.Increment(ref _wrongFactoryThread);
    }

    /// <summary>Creates bounded opaque paths and expected errors whose formatting characters must remain literal.</summary>
    /// <param name="count">The captured synthetic plan length.</param>
    /// <returns>Distinct reference objects, including one final expected failure with raw details.</returns>
    private static TypedExportProbeResult[] CreateResults(int count) => Enumerable.Range(0, count)
        .Select(index => new TypedExportProbeResult($@"C:\synthetic\{{output}}\item-{index}.bin",
            index % 7 == 1 || index == count - 1 ? OpaqueError : null)).ToArray();

    /// <summary>Requires exact input occurrence, index and result identity for every expected confirmed return.</summary>
    /// <param name="operation">The original production terminal result.</param>
    /// <param name="results">The adapter's original result references.</param>
    /// <param name="count">The expected confirmed prefix length.</param>
    /// <returns>True only for the unchanged ordered prefix with no missing or duplicate returns.</returns>
    private static bool HasOriginalResults(OperationJobResult<int, TypedExportProbeResult> operation,
        TypedExportProbeResult[] results, int count) => operation.Results.Count == count &&
        operation.Results.Select((item, index) => item.Index == index && item.Input == index &&
            ReferenceEquals(item.Result, results[index])).All(match => match);

    /// <summary>Rejects all unexpected execution, ownership and native presentation failures.</summary>
    /// <param name="result">The actual admitted export result.</param>
    /// <returns>True when cooperative cancellation or success is the only terminal condition.</returns>
    private static bool HasNoFailures(ExportPresentationResult<int, TypedExportProbeResult> result) =>
        result.PresentationFailures.Count == 0 && result.Operation.PresentationFailures.Count == 0 &&
        result.Operation.ExecutionFailure is null && result.Operation.CancellationFailure is null &&
        result.Operation.CleanupFailure is null && result.Operation.FailedInputOwner is null;

    /// <summary>Retains every explicit boundary so interrupted window shutdown can release pending fixture work.</summary>
    /// <returns>A fresh held boundary.</returns>
    private TypedExportProbeGate CreateGate()
    {
        var gate = new TypedExportProbeGate();
        _gates.Add(gate);
        return gate;
    }

    /// <summary>Retains every transferred owner for terminal evidence of actual once-only retirement.</summary>
    /// <param name="gate">Optional held drain boundary.</param>
    /// <returns>A fresh owner whose release calls are never deduplicated by the fixture.</returns>
    private TypedExportProbeOwner CreateOwner(TypedExportProbeGate? gate = null)
    {
        var owner = new TypedExportProbeOwner(gate);
        _owners.Add(owner);
        return owner;
    }

    /// <summary>Routes native cancellation through the active presenter, just as a consuming pane does.</summary>
    /// <param name="sender">The real cancel button.</param>
    /// <param name="args">Its native click notification.</param>
    private void OnCancel(object sender, RoutedEventArgs args) => _cancelAction?.Invoke();

    /// <summary>Registers actual dependency-property observers to detect transient revival as well as final state.</summary>
    /// <param name="target">The retained native control.</param>
    /// <param name="property">The presentation property to observe.</param>
    private void Observe(DependencyObject target, DependencyProperty property) => _observations.Add(
        (target, property, target.RegisterPropertyChangedCallback(property, OnPropertyChanged)));

    /// <summary>Counts native progress writes and any departure from a cleared or disposed snapshot.</summary>
    /// <param name="sender">The control whose native property changed.</param>
    /// <param name="property">The changed dependency property.</param>
    private void OnPropertyChanged(DependencyObject sender, DependencyProperty property)
    {
        if (ReferenceEquals(sender, _progress) && property == ProgressBar.ValueProperty) _valueChanges++;
        if (_frozen is not null && _frozen != CaptureControls()) _frozenChanges++;
    }

    /// <summary>Starts observing every subsequent property notification against the current retired state.</summary>
    private void FreezeControls()
    {
        _frozen = CaptureControls();
        _frozenChanges = 0;
    }

    /// <summary>Captures only actual native presentation values on the owning UI thread.</summary>
    /// <returns>The retained controls' current display state.</returns>
    private FrozenControls CaptureControls() => new(_status.Text, _progress.Value, _progress.Maximum,
        _progress.Visibility, _cancel.Visibility);

    /// <summary>Bounds a controlled observation without substituting its timeout for input retirement.</summary>
    /// <param name="task">The actual execution or boundary task.</param>
    /// <returns>Completion after the task, cancellation or a bounded observation failure.</returns>
    private Task AwaitAsync(Task task) => task.WaitAsync(TimeSpan.FromSeconds(8), _shutdown.Token);

    /// <summary>Bounds a typed execution observation while preserving the original returned result.</summary>
    /// <typeparam name="T">The original result type.</typeparam>
    /// <param name="task">The actual execution task.</param>
    /// <returns>The unchanged result once its real completion boundary is reached.</returns>
    private Task<T> AwaitAsync<T>(Task<T> task) => task.WaitAsync(TimeSpan.FromSeconds(8), _shutdown.Token);

    /// <summary>Waits for native progress to consume the worker's actual midpoint summary.</summary>
    /// <param name="ready">A read-only native state predicate.</param>
    /// <param name="description">The invariant reported on timeout.</param>
    /// <returns>Completion when the real native state satisfies the predicate.</returns>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(8)) throw new TimeoutException(description);
            await Task.Delay(15, _shutdown.Token);
        }
    }

    /// <summary>Places an observation behind callbacks already submitted by the fully completed worker.</summary>
    /// <returns>Completion of a real native dispatcher callback.</returns>
    private Task DrainDispatcherAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(() => completion.TrySetResult()))
            throw new InvalidOperationException("The native probe dispatcher rejected its drain observation.");
        return AwaitAsync(completion.Task);
    }

    /// <summary>Records one focused invariant and stops on its first observed failure.</summary>
    /// <param name="name">Stable native assertion identifier.</param>
    /// <param name="passed">The actual observed condition.</param>
    /// <param name="detail">Optional bounded counters supporting the assertion.</param>
    private void Check(string name, bool passed, object? detail = null)
    {
        _checks++;
        Record(name, passed, detail);
        if (!passed) throw new InvalidOperationException("Typed export probe failed: " + name);
    }

    /// <summary>Appends evidence without replacing prior receipts or serializing the large synthetic result batch.</summary>
    /// <param name="name">The observation identifier.</param>
    /// <param name="passed">The observed success condition.</param>
    /// <param name="detail">Optional bounded diagnostic data.</param>
    private void Record(string name, bool passed, object? detail = null) => File.AppendAllText(_receipt,
        JsonSerializer.Serialize(new { probe = "typed-export", name, passed, detail, checks = _checks,
            processId = Environment.ProcessId, uiThread = DispatcherQueue.HasThreadAccess }) + Environment.NewLine);

    /// <summary>Retains unexpected runtime and cleanup failures in the terminal receipt.</summary>
    /// <param name="error">The original failure.</param>
    private void ReportFailure(Exception error)
    {
        _failures.Add(error.ToString());
        Record("failure", false, error.ToString());
    }

    /// <summary>Releases all controlled boundaries and drains every presenter before retiring localization and observers.</summary>
    /// <returns>Completion of actual owner cleanup while the native window remains mounted.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _root.Loaded -= OnLoaded;
        _shutdown.Cancel();
        foreach (var gate in _gates) gate.Release();
        if (_run is not null) await _run;
        _frozen = null;
        foreach (var presenter in _presenters)
        {
            try { await presenter.DisposeAsync(); }
            catch (Exception error) { ReportFailure(error); }
        }
        _cancel.Click -= OnCancel;
        _cancelAction = null;
        foreach (var (target, property, token) in _observations) target.UnregisterPropertyChangedCallback(property, token);
        _localization.Dispose();
        _shutdown.Dispose();
        _released = _owners.All(owner => owner.DisposeCalls == 1 && owner.CompletedReleases == 1);
    }

    /// <summary>Records final evidence only after actual native closure and complete owned-input retirement.</summary>
    /// <param name="sender">The native probe window.</param>
    /// <param name="args">Its actual final Closed notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        Record("completed", _completed && _released && _checks == 8 && _failures.Count == 0,
            new { completed = _completed, released = _released, windowClosed = true, checks = _checks,
                owners = _owners.Select(owner => new { owner.DisposeCalls, owner.CompletedReleases }).ToArray(), failures = _failures });
    }

    /// <summary>Uses the same production window retirement for explicit application disposal.</summary>
    /// <returns>The retained asynchronous native-window cleanup.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();

    /// <summary>Holds a value snapshot used only to detect actual native property changes after invalidation.</summary>
    /// <param name="Text">The exact status text.</param>
    /// <param name="Value">The determinate progress value.</param>
    /// <param name="Maximum">The captured plan range.</param>
    /// <param name="ProgressVisibility">The progress control's actual visibility.</param>
    /// <param name="CancelVisibility">The cancel control's actual visibility.</param>
    private sealed record FrozenControls(string Text, double Value, double Maximum,
        Visibility ProgressVisibility, Visibility CancelVisibility);
}
