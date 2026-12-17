using Slfx77.Multitool.Core.Models.Sources;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Executes shared model planning, serial reads/writes, memory admission and streaming result reporting.</summary>
/// <remarks>
///     Callers retain existing source and companion leases through completion. Any returned unretired handles
///     keep that requirement active until their caller resolves disposal. Successful outputs are never rolled back.
///     One instance rejects concurrent execution; GUI and CLI register the same operation implementation.
/// </remarks>
public sealed class ModelConvertOperation : IExecutableOperation<ModelConvertRequest, ModelConvertResult>
{
    private readonly ModelMemoryGate _memory;
    private readonly ModelOutputPlanner _planner;
    private readonly TimeProvider _timeProvider;
    private readonly ModelWriterRegistry _writers;
    private int _running;

    /// <summary>Composes the existing registries, complete planner and explicit shared memory policy.</summary>
    /// <param name="planner">The shared path/probe/preflight implementation.</param>
    /// <param name="writers">The same writer registry supplied to the planner.</param>
    /// <param name="memory">The shared gate with a real platform observation provider.</param>
    /// <param name="timeProvider">Optional monotonic elapsed-time source.</param>
    public ModelConvertOperation(ModelOutputPlanner planner, ModelWriterRegistry writers, ModelMemoryGate memory,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(planner);
        ArgumentNullException.ThrowIfNull(writers);
        ArgumentNullException.ThrowIfNull(memory);
        if (!ReferenceEquals(planner.WriterRegistry, writers))
        {
            throw new ArgumentException("Model planning and execution must use the same writer registry.",
                nameof(writers));
        }

        _planner = planner;
        _writers = writers;
        _memory = memory;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Plans before conversion and returns all per-item outcomes after execution and retirement.</summary>
    /// <param name="request">The existing source snapshot and exact adapter dependencies.</param>
    /// <param name="cancellationToken">Cancels planning or item work independently of navigation.</param>
    /// <returns>Compact terminal accounting, including committed outputs from canceled or partially failed runs.</returns>
    /// <remarks>
    ///     Cancellation during planning propagates before any conversion. After planning it becomes terminal
    ///     accounting. A requested report is finalized using an independent lifetime after item cancellation so partial
    ///     outcomes can still be published; report failures remain separate from model outputs.
    /// </remarks>
    /// <exception cref="InvalidOperationException">This operation instance already has a running batch.</exception>
    public Task<ModelConvertResult> ExecuteAsync(ModelConvertRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            throw new InvalidOperationException("This model conversion operation already has an active batch.");
        }

        return Task.Run(async () =>
        {
            try
            {
                return await ExecuteCoreAsync(request, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref _running, 0);
            }
        }, CancellationToken.None);
    }

    /// <summary>
    ///     Streams detailed results to independent optional file and caller-owned destinations without repeating
    ///     conversion.
    /// </summary>
    private async Task<ModelConvertResult> ExecuteCoreAsync(ModelConvertRequest request,
        CancellationToken cancellationToken)
    {
        var plan = await _planner.PlanAsync(request.Output, cancellationToken).ConfigureAwait(false);
        var state = new ModelConvertRunState(plan);
        var started = _timeProvider.GetTimestamp();
        string? reportPath = null;
        var borrowed = request.ReportStream is { } output
            ? new ModelConvertReportSink(output, plan,
                failure => state.ReportFailure = Combine(state.ReportFailure, "Stream report: " + failure))
            : null;
        try
        {
            if (plan.Report is { } reportPlan)
            {
                string? fileFailure = null;
                try
                {
                    reportPath = await reportPlan.PublishAsync(async (stream, _) =>
                    {
                        var report = new ModelConvertReportSink(stream, plan,
                            failure =>
                            {
                                fileFailure = failure;
                                state.ReportFailure = Combine(state.ReportFailure, failure);
                            });
                        try
                        {
                            await RunItemsAsync(request, plan, state, report, borrowed, cancellationToken)
                                .ConfigureAwait(false);
                            await report.CompleteAsync(CreateResult(plan, state, started, null)).ConfigureAwait(false);
                        }
                        finally
                        {
                            await report.DisposeAsync().ConfigureAwait(false);
                        }

                        if (report.Failure is not null)
                        {
                            throw new IOException(report.Failure);
                        }
                    }, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception error) when (IsItemFailure(error))
                {
                    if (fileFailure is null)
                    {
                        state.ReportFailure = Combine(state.ReportFailure, error.Message);
                    }
                }
            }

            if (!state.Started)
            {
                await RunItemsAsync(request, plan, state, null, borrowed, cancellationToken).ConfigureAwait(false);
            }

            if (borrowed is not null)
            {
                await borrowed.CompleteAsync(CreateResult(plan, state, started, reportPath)).ConfigureAwait(false);
            }
        }
        finally
        {
            if (borrowed is not null)
            {
                await borrowed.DisposeAsync().ConfigureAwait(false);
            }
        }

        return CreateResult(plan, state, started, reportPath);
    }

    /// <summary>Executes at most one document at a time and flushes detailed rows before releasing each result.</summary>
    private async Task RunItemsAsync(ModelConvertRequest request, ModelOutputPlan plan, ModelConvertRunState state,
        ModelConvertReportSink? report, ModelConvertReportSink? borrowedReport, CancellationToken cancellationToken)
    {
        state.Started = true;
        foreach (var item in plan.Items)
        {
            state.Canceled |= cancellationToken.IsCancellationRequested;
            ModelConversionDetail detail;
            if (item.Outcome is { } terminal)
            {
                detail = new ModelConversionDetail(new ModelConversionItemResult(item, terminal, item.Reason));
            }
            else if (!plan.CanExecute)
            {
                detail = new ModelConversionDetail(new ModelConversionItemResult(item, ModelItemOutcome.NotAttempted,
                    "Global model planning failed."));
            }
            else if (state.Canceled)
            {
                detail = new ModelConversionDetail(new ModelConversionItemResult(item, ModelItemOutcome.Canceled,
                    "Conversion canceled before this item."));
            }
            else if (state.MemoryStopped || state.RetirementStopped)
            {
                detail = new ModelConversionDetail(new ModelConversionItemResult(item, ModelItemOutcome.NotAttempted,
                    state.MemoryStopped
                        ? "Memory admission or observation stopped the batch."
                        : "A previous item's resources did not retire."));
            }
            else
            {
                detail = await RunItemAsync(request, plan, item, state, cancellationToken).ConfigureAwait(false);
            }

            state.Items.Add(detail.Result);
            if (report is not null)
            {
                await report.WriteItemAsync(detail).ConfigureAwait(false);
            }

            if (borrowedReport is not null)
            {
                await borrowedReport.WriteItemAsync(detail).ConfigureAwait(false);
            }

            try
            {
                request.Progress?.Report(detail.Result);
            }
            catch (Exception error) when (IsItemFailure(error))
            {
                state.ObserverFailure ??= Bound(error.Message);
            }
        }

        state.Canceled |= cancellationToken.IsCancellationRequested;
    }

    /// <summary>Applies memory policy around the full read/write/retirement boundary and preserves late committed results.</summary>
    private async Task<ModelConversionDetail> RunItemAsync(ModelConvertRequest request, ModelOutputPlan plan,
        ModelOutputItem item, ModelConvertRunState state, CancellationToken cancellationToken, long? retryStarted = null,
        Action<ModelReadContext>? prepareRetry = null)
    {
        var started = retryStarted ?? _timeProvider.GetTimestamp();
        var lifetime = new ModelReadLifetime();
        ModelReadContext? prepared = null;
        ModelMemoryEstimate conservative;
        ModelMemoryEstimate estimate;
        try
        {
            // A destination can appear after the probe. Recheck before cache creation or a full source read.
            if (!plan.Request.Options.Overwrite && File.Exists(item.OutputPath))
            {
                return new ModelConversionDetail(new ModelConversionItemResult(item, ModelItemOutcome.Skipped,
                    "appeared during run"));
            }

            conservative = request.EstimateMemory(item.Input) ??
                       throw new InvalidDataException("The adapter returned no memory estimate.");
            estimate = conservative;
            if (retryStarted is null && request.MemoryPreflight is { } preflight)
            {
                var options = request.ReaderOptionsFor(item.Input);
                if (preflight.Applies(item, options))
                {
                    prepared = await lifetime.OpenAsync(item.Input.Source, item.Selection!.Reader!,
                        () => request.CreateCache(item.Input), state.TryAcquireCache, request.NativeDetail,
                        options, request.CompanionResolver, ModelReadPurpose.Conversion, cancellationToken).ConfigureAwait(false);
                    estimate = await preflight.PrepareAsync(prepared, conservative, cancellationToken).ConfigureAwait(false) ??
                               throw new InvalidDataException("The adapter returned no preflight memory estimate.");
                }
            }
            if (item.Input.Source.Length is { } length && estimate.SourceBytes < length)
            {
                throw new InvalidDataException("The model memory estimate is smaller than the declared source length.");
            }
        }
        catch (Exception error) when (IsItemFailure(error))
        {
            await lifetime.RetireAsync().ConfigureAwait(false);
            state.RetirementStopped |= lifetime.CleanupFailure is not null;
            state.Canceled |= cancellationToken.IsCancellationRequested;
            var outcome = state.Canceled ? ModelItemOutcome.Canceled :
                prepared is not null && error is NotSupportedException ? ModelItemOutcome.Unsupported : ModelItemOutcome.Failed;
            return new ModelConversionDetail(new ModelConversionItemResult(item, outcome, error.Message,
                cleanupFailure: lifetime.CleanupFailure, unretiredInput: lifetime.UnretiredInput,
                unretiredCache: lifetime.UnretiredCache));
        }

        var entered = false;
        ModelMemoryRunResult<ModelConversionDetail> run;
        try
        {
            run = await _memory.RunAsync(estimate, token =>
                {
                    entered = true;
                    return ConvertItemAsync(request, plan, item, state, lifetime, prepared, prepareRetry, token);
                }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (!entered)
            {
                await lifetime.RetireAsync().ConfigureAwait(false);
            }
        }
        if (run.Result?.PrepareRetry is { } retry && run.Failure is null &&
            estimate.RequiredAvailableBytes < conservative.RequiredAvailableBytes && !run.MemoryPressure &&
            !run.Canceled && !cancellationToken.IsCancellationRequested && lifetime.CleanupFailure is null)
        {
            // The bounded reader retired before any writer ran. Reopen with a fresh cache under the original allowance.
            return await RunItemAsync(request, plan, item, state, cancellationToken, started, retry).ConfigureAwait(false);
        }
        state.Canceled |= run.Canceled;
        state.MemoryStopped |= run.MemoryPressure || (run.Failure is not null && !run.Canceled);
        var detail = run.Result;
        if (detail is null)
        {
            var outcome = run.Canceled
                ? ModelItemOutcome.Canceled
                : !run.Admitted && run.MemoryPressure
                    ? ModelItemOutcome.NotAttempted
                    : ModelItemOutcome.Failed;
            detail = new ModelConversionDetail(new ModelConversionItemResult(item, outcome,
                run.Failure?.Message ?? (run.MemoryPressure
                    ? "Memory policy stopped this item."
                    : "Conversion returned no result.")));
        }

        var result = detail.Result;
        if (run.Admitted && run.MemoryPressure &&
            result.Outcome is not (ModelItemOutcome.Converted or ModelItemOutcome.Skipped))
        {
            result = Copy(result, ModelItemOutcome.Failed, "Memory watchdog stopped this item.");
        }
        else if (run.Failure is not null && result.Outcome is ModelItemOutcome.Converted or ModelItemOutcome.Skipped)
        {
            // The writer may already have committed while a monitor or cancellation callback failed.
            result = Copy(result, result.Outcome, result.Reason, Combine(result.CleanupFailure, run.Failure.Message));
            state.RetirementStopped = true;
        }

        var retirement = result.CleanupFailure ?? lifetime.CleanupFailure;
        state.RetirementStopped |= retirement is not null;
        result = new ModelConversionItemResult(item, result.Outcome, result.Reason, result.BytesWritten,
            result.Coverage, result.Fidelity, run.Usage, _timeProvider.GetElapsedTime(started), retirement,
            lifetime.UnretiredInput, lifetime.UnretiredCache, result.WriterMemory, result.DiagnosticSnapshot);
        return detail with { Result = result };
    }

    /// <summary>Reads one source into one document, invokes one writer, then drains input and per-item cache ownership.</summary>
    private async Task<ModelConversionDetail> ConvertItemAsync(ModelConvertRequest request, ModelOutputPlan plan,
        ModelOutputItem item, ModelConvertRunState state, ModelReadLifetime lifetime, ModelReadContext? prepared,
        Action<ModelReadContext>? prepareRetry, CancellationToken cancellationToken)
    {
        ModelFidelityReport? fidelity = null;
        ModelWriteResult? written = null;
        var diagnostics = ModelSourceDiagnosticSnapshot.Empty;
        Exception? failure = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!plan.Request.Options.Overwrite && File.Exists(item.OutputPath))
            {
                return new ModelConversionDetail(new ModelConversionItemResult(item, ModelItemOutcome.Skipped,
                    "appeared during run"));
            }

            if (prepared is null && prepareRetry is null)
            {
                RemoveObservedStages(item, plan.Request.Options.Overwrite, cancellationToken);
            }
            var reader = item.Selection!.Reader!;
            var context = prepared ?? await lifetime.OpenAsync(item.Input.Source, reader,
                () => request.CreateCache(item.Input), state.TryAcquireCache, request.NativeDetail,
                request.ReaderOptionsFor(item.Input), request.CompanionResolver, ModelReadPurpose.Conversion,
                cancellationToken).ConfigureAwait(false);
            prepareRetry?.Invoke(context);
            var read = lifetime.ReadPrepared(reader, context, cancellationToken);
            diagnostics = ModelSourceDiagnosticSnapshot.Capture(read.Document.Diagnostics, cancellationToken);
            var writePlan = _writers.Plan(read.Document, plan.Environment!, plan.Request.Options, cancellationToken);
            fidelity = writePlan.Fidelity;
            if (prepared is not null || prepareRetry is not null)
            {
                RemoveObservedStages(item, plan.Request.Options.Overwrite, cancellationToken);
            }
            written = await _writers.WriteAsync(new ModelWriteRequest(writePlan, item.OutputPath!), cancellationToken)
                .ConfigureAwait(false);
            fidelity = written.Fidelity;
        }
        catch (Exception error) when (IsItemFailure(error))
        {
            failure = error;
        }
        finally
        {
            await lifetime.RetireAsync().ConfigureAwait(false);
        }

        var coverage = lifetime.Coverage;
        var outcome = written?.Outcome ??
                      (failure is OperationCanceledException && cancellationToken.IsCancellationRequested
                          ? ModelItemOutcome.Canceled
                          : failure is NotSupportedException
                              ? ModelItemOutcome.Unsupported
                              : ModelItemOutcome.Failed);
        var result = new ModelConversionItemResult(item, outcome, written?.Reason ?? failure?.Message,
            written?.BytesWritten ?? 0, coverage is null ? null : new ModelCoverageSummary(coverage),
            fidelity is null ? null : new ModelFidelitySummary(fidelity), cleanupFailure: lifetime.CleanupFailure,
            unretiredInput: lifetime.UnretiredInput, unretiredCache: lifetime.UnretiredCache,
            writerMemory: written?.WriterMemory, sourceDiagnostics: diagnostics);
        var retry = prepared is not null && coverage is null ? (failure as ModelConversionMemoryBudgetException)?.PrepareRetry : null;
        return new ModelConversionDetail(result, coverage, fidelity, retry);
    }

    /// <summary>Removes only observed exact staging matches when the user selected overwrite.</summary>
    private static void RemoveObservedStages(ModelOutputItem item, bool overwrite, CancellationToken cancellationToken)
    {
        if (!overwrite || item.OutputPath is null)
        {
            return;
        }

        var parent = Path.GetDirectoryName(item.OutputPath);
        var name = Path.GetFileName(item.OutputPath);
        foreach (var stage in item.OrphanedStages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ModelPathPolicy.Comparer.Equals(Path.GetDirectoryName(stage), parent) ||
                !ModelOutputPlanner.TryStageOutputName(Path.GetFileName(stage), out var outputName) ||
                !ModelPathPolicy.Comparer.Equals(outputName, name))
            {
                throw new InvalidDataException("An observed model staging file no longer matches its planned output.");
            }

            File.Delete(stage);
        }
    }

    /// <summary>Copies compact accounting while preserving already committed bytes and outstanding ownership.</summary>
    private static ModelConversionItemResult Copy(ModelConversionItemResult result, ModelItemOutcome outcome,
        string? reason, string? cleanupFailure = null)
    {
        return new ModelConversionItemResult(result.Item, outcome, reason, result.BytesWritten,
            result.Coverage, result.Fidelity, result.Memory, result.Elapsed, cleanupFailure ?? result.CleanupFailure,
            result.UnretiredInput, result.UnretiredCache, result.WriterMemory, result.DiagnosticSnapshot);
    }

    /// <summary>Builds the terminal result without copying detailed tables or decoded model content.</summary>
    private ModelConvertResult CreateResult(ModelOutputPlan plan, ModelConvertRunState state, long started,
        string? reportPath)
    {
        return new ModelConvertResult(plan, state.Items, state.Canceled, state.MemoryStopped,
            _timeProvider.GetElapsedTime(started),
            reportPath, state.ReportFailure, state.ObserverFailure);
    }

    /// <summary>Combines bounded failure text without retaining exception graphs across batch items.</summary>
    private static string Combine(string? first, string second)
    {
        return Bound(first is null ? second : first + "; " + second);
    }

    /// <summary>Retains a bounded actionable prefix of application or OS diagnostics.</summary>
    private static string Bound(string message)
    {
        return message.Length <= 2048 ? message : message[..2048] + " [truncated]";
    }

    /// <summary>Allows ordinary per-item failures while propagating process-corrupting or memory-exhaustion faults.</summary>
    private static bool IsItemFailure(Exception error)
    {
        return error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
    }
}
