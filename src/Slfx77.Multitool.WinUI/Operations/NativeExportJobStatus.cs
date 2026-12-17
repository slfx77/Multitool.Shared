// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Presents application-owned export counts without owning execution, cancellation, inputs or results.</summary>
/// <remarks>
///     Begin, Complete, Clear and Dispose run on the controls' UI thread. Report may run on worker threads.
///     A display revision is not a job owner: callers retain their scheduler, cancellation and complete resource drain.
///     Pending progress occupies one replaceable slot; stale and out-of-order updates cannot revive or regress a display.
/// </remarks>
public sealed class NativeExportJobStatus : IDisposable
{
    private readonly Button? _cancel;
    private readonly DispatcherQueue _dispatcher;
    private readonly object _gate = new();
    private readonly LocalizationController _localization;
    private readonly ProgressBar _progress;
    private readonly TextBlock _status;
    private bool _cancelRetired;
    private bool _captionRetired;
    private int _confirmedCount;
    private Func<DocumentText, Func<IStringCatalog, bool, string>>? _createRenderer;
    private bool _dispatchQueued;
    private bool _disposed;
    private ExportProgressSummary? _pending;
    private double _pendingValue;
    private int _plannedCount;
    private double _progressMaximum;
    private bool _progressRetired;
    private Func<ExportProgressSummary, DocumentText>? _progressText;
    private Action<Exception>? _reportFailure;
    private bool _retiring;
    private long _revision;
    private bool _terminal;
    private int _writtenCount;

    /// <summary>Borrows native controls and the window's existing display localization owner.</summary>
    /// <param name="progress">The retained determinate progress bar.</param>
    /// <param name="status">The retained wrapping caption field.</param>
    /// <param name="localization">The same window's localization controller.</param>
    /// <param name="cancel">Optional visibility-only cancellation control; its behavior stays with the caller.</param>
    /// <exception cref="ArgumentNullException">A required borrowed dependency is null.</exception>
    /// <exception cref="InvalidOperationException">Construction occurs outside the owning UI thread.</exception>
    public NativeExportJobStatus(ProgressBar progress, TextBlock status, LocalizationController localization,
        Button? cancel = null)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(localization);
        _progress = progress;
        _status = status;
        _localization = localization;
        _cancel = cancel;
        _dispatcher = progress.DispatcherQueue;
        VerifyAccess();
    }

    /// <summary>Retires borrowed display mutations and caption ownership only; callers still own and drain all work.</summary>
    /// <remarks>
    ///     Admission closes before native cleanup. Each retirement is attempted independently; a later Dispose
    ///     retries only failed steps, while recursive disposal returns to the active caller. A single native failure retains
    ///     its original type and stack; multiple failures are retained together. The window localization owner retains
    ///     its existing property observer until window shutdown.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Disposal occurs outside the owning UI thread.</exception>
    /// <exception cref="AggregateException">Several independent native retirements failed.</exception>
    public void Dispose()
    {
        DisposeCore();
    }

    /// <summary>Starts only a new display using Shared's localized preparing, progress and terminal captions.</summary>
    /// <param name="plannedCount">The captured number of input occurrences, not output textures or samples.</param>
    /// <param name="reportFailure">Retains this display's original native failures on the UI thread; should not throw.</param>
    /// <returns>The display revision passed back with progress and completion.</returns>
    /// <remarks>
    ///     The observer never changes job ownership. If it throws, both the original native failure and the observer
    ///     failure are reported through <see cref="Trace.TraceError(string, object[])" /> instead of silently dropping either.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The planned count is negative.</exception>
    /// <exception cref="ArgumentNullException">The failure observer is null.</exception>
    /// <exception cref="ObjectDisposedException">The borrowed display has retired.</exception>
    /// <exception cref="InvalidOperationException">Admission occurs outside the owning UI thread.</exception>
    /// <exception cref="OverflowException">Display revisions are exhausted.</exception>
    public long Begin(int plannedCount, Action<Exception> reportFailure)
    {
        return Begin(plannedCount, reportFailure, null, null, null);
    }

    /// <summary>Starts a non-owning display with captured captions and a scale independent of occurrence counts.</summary>
    /// <param name="plannedCount">The original input occurrences, including known skipped entries.</param>
    /// <param name="reportFailure">The original display's UI-thread native-failure observer; should not throw.</param>
    /// <param name="progressMaximum">A positive finite bar maximum, such as 100 for an existing percentage.</param>
    /// <param name="preparing">Optional pure preparing-caption factory; null retains Shared's export caption.</param>
    /// <param name="progress">Optional pure processed-caption factory; null retains Shared's export caption.</param>
    /// <returns>The display revision used by the existing caller's reports and completion.</returns>
    /// <remarks>Factories execute on the UI thread and must not schedule work or mutate source ownership.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative or the maximum is not positive and finite.</exception>
    /// <exception cref="ArgumentNullException">The failure observer is null.</exception>
    /// <exception cref="ObjectDisposedException">The display has retired.</exception>
    /// <exception cref="InvalidOperationException">Admission occurs outside the owning UI thread.</exception>
    /// <exception cref="OverflowException">Display revisions are exhausted.</exception>
    public long Begin(int plannedCount, Action<Exception> reportFailure, double progressMaximum,
        Func<int, DocumentText>? preparing, Func<ExportProgressSummary, DocumentText>? progress)
    {
        return Begin(plannedCount, reportFailure, preparing, progress, null, progressMaximum);
    }

    /// <summary>Starts the existing semantic display using a caller's captured application catalog policy.</summary>
    /// <param name="plannedCount">The original input occurrences.</param>
    /// <param name="reportFailure">The original display's UI-thread native-failure observer.</param>
    /// <param name="progressMaximum">The positive finite independent bar maximum.</param>
    /// <param name="preparing">Optional pure preparing-caption factory.</param>
    /// <param name="progress">Optional pure processed-caption factory.</param>
    /// <param name="createRenderer">The existing caption renderer over the window's live catalog; null uses Shared's catalog.</param>
    /// <returns>The independently invalidatable display revision, without creating any work owner.</returns>
    /// <remarks>Factories remain outside the display lock and retain existing reentry fences and localization ownership.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative or the maximum is not positive and finite.</exception>
    /// <exception cref="ArgumentNullException">The failure observer is null.</exception>
    /// <exception cref="ObjectDisposedException">The borrowed display has retired.</exception>
    /// <exception cref="InvalidOperationException">Admission occurs outside the owning UI thread.</exception>
    /// <exception cref="OverflowException">Display revisions are exhausted.</exception>
    public long Begin(int plannedCount, Action<Exception> reportFailure, double progressMaximum,
        Func<int, DocumentText>? preparing, Func<ExportProgressSummary, DocumentText>? progress,
        Func<DocumentText, Func<IStringCatalog, bool, string>>? createRenderer)
    {
        return Begin(plannedCount, reportFailure, preparing, progress, createRenderer, progressMaximum);
    }

    /// <summary>Reuses the existing typed presenter's captured caption factories and renderer without owning its job.</summary>
    /// <param name="plannedCount">The original plan length.</param>
    /// <param name="reportFailure">The original admission's native-failure collector.</param>
    /// <param name="preparing">Optional existing preparing-caption factory.</param>
    /// <param name="progress">Optional existing progress-caption factory.</param>
    /// <param name="createRenderer">Existing caption catalog policy; null uses Shared's catalog.</param>
    /// <param name="progressMaximum">Optional independent scale; null retains the original occurrence-count scale.</param>
    /// <returns>The independently invalidatable native display revision.</returns>
    internal long Begin(int plannedCount, Action<Exception> reportFailure, Func<int, DocumentText>? preparing,
        Func<ExportProgressSummary, DocumentText>? progress,
        Func<DocumentText, Func<IStringCatalog, bool, string>>? createRenderer,
        double? progressMaximum = null)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNegative(plannedCount);
        ArgumentNullException.ThrowIfNull(reportFailure);
        var maximum = progressMaximum ?? Math.Max(plannedCount, 1);
        if (!double.IsFinite(maximum) || maximum <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(progressMaximum));
        }

        long revision;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            revision = checked(_revision + 1);
            _revision = revision;
            _plannedCount = plannedCount;
            _progressMaximum = maximum;
            _confirmedCount = _writtenCount = 0;
            _terminal = false;
            _pending = null;
            _pendingValue = 0;
            _reportFailure = reportFailure;
            _progressText = progress;
            _createRenderer = createRenderer;
        }

        if (!Apply(revision, () => _progress.Maximum = maximum, reportFailure, true))
        {
            return revision;
        }

        if (!Apply(revision, () => _progress.Value = 0, reportFailure, true))
        {
            return revision;
        }

        if (!Apply(revision, () => _progress.Visibility = Visibility.Visible, reportFailure, true))
        {
            return revision;
        }

        if (_cancel is not null &&
            !Apply(revision, () => _cancel.Visibility = Visibility.Visible, reportFailure, true))
        {
            return revision;
        }

        Apply(revision, () => Bind(revision,
            preparing is null
                ? DocumentText.Resource("Operation.Export.Preparing", plannedCount)
                : preparing(plannedCount),
            createRenderer, true), reportFailure, true);
        return revision;
    }

    /// <summary>Coalesces confirmed occurrence counts without scheduling or changing any application work.</summary>
    /// <param name="revision">The original display revision; cleared or completed revisions are ignored.</param>
    /// <param name="confirmedCount">The cumulative number of completed occurrence callbacks.</param>
    /// <exception cref="ArgumentOutOfRangeException">An active display's count lies outside its captured plan.</exception>
    public void Report(long revision, int confirmedCount)
    {
        Report(revision, confirmedCount, 0);
    }

    /// <summary>Coalesces one explicit bar value atomically with the original processed-occurrence counts.</summary>
    /// <param name="revision">The original display revision; cleared and completed displays ignore reports.</param>
    /// <param name="confirmedCount">The cumulative processed occurrences within the captured plan.</param>
    /// <param name="progressValue">A finite value within the maximum captured by Begin.</param>
    /// <remarks>
    ///     Lower occurrence counts are ignored. Equal counts may have a lower value when a format changes its total.
    ///     No percentage high-water mark is invented, and reporting never owns processing or cancellation.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">An active count or explicit value is outside its captured bounds.</exception>
    public void Report(long revision, int confirmedCount, double progressValue)
    {
        ReportCore(revision, confirmedCount, 0, progressValue);
    }

    /// <summary>Coalesces a growing discovered plan and its explicit value without replacing the caller's display or job.</summary>
    /// <param name="revision">The original display revision.</param>
    /// <param name="plannedCount">The currently discovered input occurrences; valid older smaller plans are ignored.</param>
    /// <param name="confirmedCount">Processed occurrences within that discovered plan; lower progress counts are ignored.</param>
    /// <param name="progressValue">A finite value within Begin's independent maximum; it may decrease as the plan grows.</param>
    /// <remarks>Only presentation totals grow. No input, output plan, worker, scheduler or cancellation ownership changes.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">An active plan, count or explicit value is outside its bounds.</exception>
    public void Report(long revision, int plannedCount, int confirmedCount, double progressValue)
    {
        ReportCore(revision, confirmedCount, 0, progressValue, plannedCount);
    }

    /// <summary>Preserves the typed presenter's written-count caption policy before coalescing native progress.</summary>
    /// <param name="revision">The original display revision.</param>
    /// <param name="confirmedCount">Confirmed input occurrences.</param>
    /// <param name="writtenCount">Confirmed occurrences classified as written, never a count of child outputs.</param>
    internal void Report(long revision, int confirmedCount, int writtenCount)
    {
        ReportCore(revision, confirmedCount, writtenCount, null);
    }

    /// <summary>Retains counts and their optional independent value in the existing single pending slot.</summary>
    /// <param name="revision">The admitted display identity.</param>
    /// <param name="confirmedCount">The cumulative completed input occurrences.</param>
    /// <param name="writtenCount">The existing typed caller's written-occurrence classification.</param>
    /// <param name="progressValue">An independent bar value, or null for the unchanged confirmed-count value.</param>
    /// <param name="plannedCount">An optional growing discovered plan; null retains the original fixed-plan behavior.</param>
    private void ReportCore(long revision, int confirmedCount, int writtenCount, double? progressValue,
        int? plannedCount = null)
    {
        lock (_gate)
        {
            if (_disposed || _terminal || revision != _revision)
            {
                return;
            }

            var planned = plannedCount ?? _plannedCount;
            ArgumentOutOfRangeException.ThrowIfNegative(planned);
            ValidateCounts(planned, confirmedCount, writtenCount);
            if (progressValue is { } value && (!double.IsFinite(value) || value < 0 || value > _progressMaximum))
            {
                throw new ArgumentOutOfRangeException(nameof(progressValue));
            }

            if ((plannedCount.HasValue && planned < _plannedCount) ||
                (progressValue.HasValue && confirmedCount < _confirmedCount))
            {
                return;
            }

            _plannedCount = planned;
            _confirmedCount = Math.Max(_confirmedCount, confirmedCount);
            _writtenCount = Math.Max(_writtenCount, writtenCount);
            _pending = new ExportProgressSummary(_plannedCount, _confirmedCount, _writtenCount);
            _pendingValue = progressValue ?? _confirmedCount;
            if (_dispatchQueued)
            {
                return;
            }

            _dispatchQueued = true;
        }

        if (_dispatcher.TryEnqueue(FlushProgress))
        {
            return;
        }

        lock (_gate)
        {
            // As in the existing presenter, a closed native queue cannot publish progress.
            // Do not invoke an application UI failure observer from this worker thread.
            _pending = null;
            _pendingValue = 0;
            _dispatchQueued = false;
        }
    }

    /// <summary>Freezes a caller's terminal caption after its own workers and input cleanup have drained.</summary>
    /// <param name="revision">The display revision begun for the original job.</param>
    /// <param name="confirmedCount">Completed input occurrences, including known skipped or failed items.</param>
    /// <param name="writtenCount">Input occurrences classified as successfully written.</param>
    /// <param name="outcome">The caller's existing terminal outcome.</param>
    /// <param name="error">An optional original failure message, retained as untranslated diagnostic data.</param>
    /// <remarks>The bar is collapsed, matching the existing presenter; a caller may restore its own terminal percentage.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">An active display's counts or outcome are invalid.</exception>
    /// <exception cref="InvalidOperationException">Completion occurs outside the owning UI thread.</exception>
    public void Complete(long revision, int confirmedCount, int writtenCount, OperationJobOutcome outcome,
        string? error = null)
    {
        Complete(revision, confirmedCount, writtenCount, outcome, error, null, null);
    }

    /// <summary>Freezes an explicit neutral terminal caption without classifying processed occurrences as written files.</summary>
    /// <param name="revision">The original display revision.</param>
    /// <param name="confirmedCount">Processed occurrences, including known skipped entries.</param>
    /// <param name="outcome">The caller's unchanged completed, canceled or faulted outcome.</param>
    /// <param name="terminal">Captured immutable caption data resolved through Begin's catalog policy, Shared by default.</param>
    /// <remarks>
    ///     Fences presentation at the caller's existing terminal-display boundary without asserting that input cleanup
    ///     has completed. The caller retains its job until all work and cleanup drain. The bar collapses as before;
    ///     its historical terminal value may be restored independently.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The captured caption is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An active count or outcome is invalid.</exception>
    /// <exception cref="InvalidOperationException">Completion occurs outside the owning UI thread.</exception>
    public void Complete(long revision, int confirmedCount, OperationJobOutcome outcome, DocumentText terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        Complete(revision, confirmedCount, 0, outcome, null, () => terminal, null);
    }

    /// <summary>Freezes a growing-plan caption with the actual terminal count, independently of progress high-water marks.</summary>
    /// <param name="revision">The original display revision.</param>
    /// <param name="confirmedCount">
    ///     Actual processed occurrences after terminal replay; this may be lower on interrupted
    ///     retries.
    /// </param>
    /// <param name="outcome">The caller's original terminal outcome.</param>
    /// <param name="terminal">Captured caption data resolved through Begin's existing catalog policy.</param>
    /// <param name="plannedCount">The final discovered plan, including rows whose progress callbacks never ran.</param>
    /// <remarks>
    ///     The caller retains processing and cleanup ownership. Terminal counts do not recompute its historical
    ///     percentage.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The caption is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An active plan, terminal count or outcome is invalid.</exception>
    /// <exception cref="InvalidOperationException">Completion occurs outside the owning UI thread.</exception>
    public void Complete(long revision, int confirmedCount, OperationJobOutcome outcome, DocumentText terminal,
        int plannedCount)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        Complete(revision, confirmedCount, 0, outcome, null, () => terminal, null, plannedCount);
    }

    /// <summary>Shares terminal controls and localization while retaining an existing typed caption factory.</summary>
    /// <param name="revision">The originating display revision.</param>
    /// <param name="confirmedCount">Original confirmed occurrences.</param>
    /// <param name="writtenCount">Original written occurrences.</param>
    /// <param name="outcome">The retired job's unchanged outcome.</param>
    /// <param name="error">The unchanged first diagnostic message, if any.</param>
    /// <param name="terminal">Optional original typed terminal-caption factory.</param>
    /// <param name="countWritten">Optional typed result classification, evaluated only after progress is fenced.</param>
    /// <param name="plannedCount">Optional final discovered plan; null preserves fixed-plan completion.</param>
    internal void Complete(long revision, int confirmedCount, int writtenCount, OperationJobOutcome outcome,
        string? error, Func<DocumentText>? terminal, Func<int>? countWritten, int? plannedCount = null)
    {
        VerifyAccess();
        Action<Exception>? reportFailure;
        Func<DocumentText, Func<IStringCatalog, bool, string>>? renderer;
        int planned;
        lock (_gate)
        {
            if (_disposed || _terminal || revision != _revision)
            {
                return;
            }

            var finalPlan = plannedCount ?? _plannedCount;
            ArgumentOutOfRangeException.ThrowIfNegative(finalPlan);
            ValidateCounts(finalPlan, confirmedCount, writtenCount);
            if (plannedCount.HasValue && finalPlan < _plannedCount)
            {
                throw new ArgumentOutOfRangeException(nameof(plannedCount));
            }

            if (outcome is not (OperationJobOutcome.Completed or OperationJobOutcome.Canceled
                or OperationJobOutcome.Faulted))
            {
                throw new ArgumentOutOfRangeException(nameof(outcome));
            }

            _terminal = true;
            _pending = null;
            _pendingValue = 0;
            _plannedCount = finalPlan;
            planned = finalPlan;
            reportFailure = _reportFailure;
            renderer = _createRenderer;
            _reportFailure = null;
            _progressText = null;
            _createRenderer = null;
        }

        if (!Apply(revision, () => _progress.Visibility = Visibility.Collapsed, reportFailure!))
        {
            return;
        }

        if (_cancel is not null &&
            !Apply(revision, () => _cancel.Visibility = Visibility.Collapsed, reportFailure!))
        {
            return;
        }

        Apply(revision, () =>
        {
            var written = countWritten?.Invoke() ?? writtenCount;
            ValidateCounts(planned, confirmedCount, written);
            var text = terminal is not null
                ? terminal()
                : outcome switch
                {
                    OperationJobOutcome.Faulted => DocumentText.Resource("Operation.Export.Failed", written, planned,
                        error ?? ""),
                    OperationJobOutcome.Canceled =>
                        DocumentText.Resource("Operation.Export.Canceled", written, planned),
                    _ => DocumentText.Resource("Operation.Export.Completed", written, planned)
                };
            Bind(revision, text, renderer);
        }, reportFailure!);
    }

    /// <summary>Invalidates queued, reentrant and live-localized updates without canceling application work.</summary>
    /// <exception cref="InvalidOperationException">Clearing occurs outside the owning UI thread.</exception>
    /// <exception cref="OverflowException">Display revisions are exhausted.</exception>
    /// <exception cref="AggregateException">One or more native controls failed to clear.</exception>
    public void Clear()
    {
        ClearCore();
    }

    /// <summary>Consumes one replaceable progress slot on its original UI context.</summary>
    private void FlushProgress()
    {
        ExportProgressSummary? summary;
        Action<Exception>? failure;
        Func<ExportProgressSummary, DocumentText>? progress;
        Func<DocumentText, Func<IStringCatalog, bool, string>>? renderer;
        long revision;
        double progressValue;
        lock (_gate)
        {
            _dispatchQueued = false;
            summary = _pending;
            progressValue = _pendingValue;
            _pending = null;
            _pendingValue = 0;
            if (_disposed || _terminal || summary is null)
            {
                return;
            }

            revision = _revision;
            failure = _reportFailure;
            progress = _progressText;
            renderer = _createRenderer;
        }

        if (!Apply(revision, () => _progress.Value = progressValue, failure!, true))
        {
            return;
        }

        if (IsProgressCurrent(revision))
        {
            Apply(revision, () => Bind(revision, progress is null
                ? DocumentText.Resource("Operation.Export.Progress", summary.ConfirmedCount, summary.PlannedCount)
                : progress(summary), renderer, true), failure!, true);
        }
    }

    /// <summary>Retains only immutable caption data in the existing window localization controller.</summary>
    /// <param name="revision">The display that invoked any caption factory.</param>
    /// <param name="text">Captured caption data; resource arguments retain raw diagnostic strings.</param>
    /// <param name="createRenderer">The existing typed catalog renderer, or Shared's default policy.</param>
    /// <param name="progressOnly">Rejects a preparing/progress caption superseded by reentrant completion.</param>
    private void Bind(long revision, DocumentText text,
        Func<DocumentText, Func<IStringCatalog, bool, string>>? createRenderer, bool progressOnly = false)
    {
        if (progressOnly ? !IsProgressCurrent(revision) : !IsCurrent(revision))
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(text);
        var render = createRenderer?.Invoke(text);
        var language = _localization.Language;
        if (progressOnly ? IsProgressCurrent(revision) : IsCurrent(revision))
        {
            _localization.Bind(_status, TextBlock.TextProperty, catalog => render is null
                ? text.Resolve(SharedStrings.Create(catalog.Culture, language.IsPseudoLocalized))
                : render(catalog, language.IsPseudoLocalized));
        }
    }

    /// <summary>Fences each native property mutation independently and reports errors to the original display only.</summary>
    /// <param name="revision">The display that requested the property update.</param>
    /// <param name="mutation">One native write or guarded caption factory/binding.</param>
    /// <param name="reportFailure">The original UI-thread failure observer.</param>
    /// <param name="progressOnly">Rejects preparing/progress mutation after terminal publication.</param>
    /// <returns>Whether the mutation completed, retaining the existing presenter's stop-on-first-native-failure boundary.</returns>
    private bool Apply(long revision, Action mutation, Action<Exception> reportFailure, bool progressOnly = false)
    {
        if (progressOnly ? !IsProgressCurrent(revision) : !IsCurrent(revision))
        {
            return false;
        }

        try
        {
            mutation();
            return true;
        }
        catch (Exception error)
        {
            try
            {
                reportFailure(error);
            }
            catch (Exception observerError)
            {
                Trace.TraceError("Export display failure: {0}; observer failure: {1}", error, observerError);
            }

            return false;
        }
    }

    /// <summary>Invalidates reusable display state and attempts each native clear while preserving all failures.</summary>
    private void ClearCore()
    {
        VerifyAccess();
        long revision;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            revision = checked(_revision + 1);
            _revision = revision;
            _terminal = true;
            _pending = null;
            _pendingValue = 0;
            _reportFailure = null;
            _progressText = null;
            _createRenderer = null;
        }

        List<Exception> failures = [];
        ClearProperty(revision, () => _progress.Visibility = Visibility.Collapsed, failures);
        if (_cancel is not null)
        {
            ClearProperty(revision, () => _cancel.Visibility = Visibility.Collapsed, failures);
        }

        ClearProperty(revision, () => _progress.Value = 0, failures);
        ClearProperty(revision, () => _progress.Maximum = 1, failures);
        ClearProperty(revision, () => _localization.SetRaw(_status, TextBlock.TextProperty, ""), failures);
        if (failures.Count > 0)
        {
            throw new AggregateException("Export presentation could not be cleared.", failures);
        }
    }

    /// <summary>Closes display admission, independently retires native state, and retains failed steps for an explicit retry.</summary>
    /// <remarks>Successful steps are never replayed; this does not schedule cleanup, retry jobs, or acquire control ownership.</remarks>
    private void DisposeCore()
    {
        VerifyAccess();
        List<Exception> failures = [];
        lock (_gate)
        {
            if (_retiring || (_disposed && _progressRetired && (_cancel is null || _cancelRetired) && _captionRetired))
            {
                return;
            }

            _disposed = true;
            _terminal = true;
            _pending = null;
            _pendingValue = 0;
            _reportFailure = null;
            _progressText = null;
            _createRenderer = null;
            _retiring = true;
        }

        try
        {
            RetireProperty(ref _progressRetired, () => _progress.Visibility = Visibility.Collapsed, failures);
            if (_cancel is not null)
            {
                RetireProperty(ref _cancelRetired, () => _cancel.Visibility = Visibility.Collapsed, failures);
            }

            RetireProperty(ref _captionRetired,
                () => _localization.SetRaw(_status, TextBlock.TextProperty, _status.Text), failures);
        }
        finally
        {
            lock (_gate)
            {
                _retiring = false;
            }
        }

        if (failures.Count > 0)
        {
            var failure = failures[0];
            if (failures.Count > 1)
            {
                failure = new AggregateException("Export presentation could not be retired.", failures);
            }

            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>Attempts one unfinished UI-thread retirement and records success only after its native mutation returns.</summary>
    /// <param name="retired">The retained success flag, unchanged when the mutation fails.</param>
    /// <param name="mutation">One original native collapse or caption-ownership release.</param>
    /// <param name="failures">Collects each original failure without preventing another independent retirement.</param>
    private static void RetireProperty(ref bool retired, Action mutation, List<Exception> failures)
    {
        if (retired)
        {
            return;
        }

        try
        {
            mutation();
            retired = true;
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }
    }

    /// <summary>Checks reusable-clear reentry between independent cleanup property writes.</summary>
    /// <param name="revision">The reusable-clear revision.</param>
    /// <param name="mutation">One native cleanup mutation.</param>
    /// <param name="failures">The current caller's retained original native failures.</param>
    private void ClearProperty(long revision, Action mutation, List<Exception> failures)
    {
        lock (_gate)
        {
            if (revision != _revision || _disposed)
            {
                return;
            }
        }

        try
        {
            mutation();
        }
        catch (Exception error)
        {
            failures.Add(error);
        }
    }

    /// <summary>Checks only display identity; it never inspects or cancels application work.</summary>
    /// <param name="revision">The originating display revision.</param>
    /// <returns>Whether the display still owns native mutation.</returns>
    private bool IsCurrent(long revision)
    {
        lock (_gate)
        {
            return !_disposed && revision == _revision;
        }
    }

    /// <summary>Rejects progress that became terminal during a reentrant native write.</summary>
    /// <param name="revision">The originating display revision.</param>
    /// <returns>Whether progress still owns this display.</returns>
    private bool IsProgressCurrent(long revision)
    {
        lock (_gate)
        {
            return !_disposed && !_terminal && revision == _revision;
        }
    }

    /// <summary>Validates occurrence units before a display retains counts.</summary>
    /// <param name="planned">The captured plan length.</param>
    /// <param name="confirmed">Completed input occurrences.</param>
    /// <param name="written">Successful input occurrences.</param>
    private static void ValidateCounts(int planned, int confirmed, int written)
    {
        if (confirmed < 0 || confirmed > planned)
        {
            throw new ArgumentOutOfRangeException(nameof(confirmed));
        }

        if (written < 0 || written > confirmed)
        {
            throw new ArgumentOutOfRangeException(nameof(written));
        }
    }

    /// <summary>Rejects native control operations on another thread.</summary>
    private void VerifyAccess()
    {
        if (!_dispatcher.HasThreadAccess)
        {
            throw new InvalidOperationException("Export presentation requires the owning UI thread.");
        }
    }
}
