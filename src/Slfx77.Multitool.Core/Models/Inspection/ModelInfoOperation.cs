using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Inspects complete source geometry through the same read lifetime and memory policy as conversion.</summary>
/// <remarks>Only readers explicitly supporting pixel-free inspection are admitted. Writer discovery and planning
/// may inspect metadata but must not decode pixels or launch tools. No writer Write method is invoked.
/// Existing input/companion leases remain the caller's responsibility through any failed retirement handles.</remarks>
public sealed class ModelInfoOperation : IExecutableOperation<ModelInfoRequest, ModelInfoResult>
{
    private readonly ModelSourceRegistry _readers;
    private readonly ModelWriterRegistry _writers;
    private readonly ModelMemoryGate _memory;
    private readonly TimeProvider _timeProvider;
    private readonly ConditionalWeakTable<IModelReadCacheScope, object> _usedCaches = new();
    private int _running;

    /// <summary>Composes explicitly registered readers/writers and the shared platform-observed memory gate.</summary>
    /// <param name="readers">Content-based source recognition without application-singleton lookup.</param>
    /// <param name="writers">Implemented writers whose pure admission can be displayed.</param>
    /// <param name="memory">The shared full-read memory policy with a real observation provider.</param>
    /// <param name="timeProvider">Optional monotonic duration provider.</param>
    public ModelInfoOperation(ModelSourceRegistry readers, ModelWriterRegistry writers, ModelMemoryGate memory,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(readers); ArgumentNullException.ThrowIfNull(writers);
        ArgumentNullException.ThrowIfNull(memory);
        _readers = readers; _writers = writers; _memory = memory; _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Recognizes, reads and retires one model on a worker, returning only inspection metadata.</summary>
    /// <param name="request">The exact borrowed input, fresh cache factory and immutable options.</param>
    /// <param name="cancellationToken">Cancels recognition, admission, parsing, metadata traversal or writer planning.</param>
    /// <returns>Terminal accounting including partial evidence and explicit cleanup failures.</returns>
    /// <exception cref="InvalidOperationException">This operation already has an active inspection.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested before execution started.</exception>
    public Task<ModelInfoResult> ExecuteAsync(ModelInfoRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
            throw new InvalidOperationException("This model inspection operation already has an active input.");
        return Task.Run(async () =>
        {
            try { return await InspectAsync(request, cancellationToken).ConfigureAwait(false); }
            finally { Volatile.Write(ref _running, 0); }
        }, CancellationToken.None);
    }

    /// <summary>Runs bounded recognition before memory admission and preserves terminal evidence from the retired read.</summary>
    private async Task<ModelInfoResult> InspectAsync(ModelInfoRequest request, CancellationToken cancellationToken)
    {
        var started = _timeProvider.GetTimestamp();
        try
        {
            var candidate = await ModelSourceCandidate.CreateAsync(request.Input.Source, cancellationToken).ConfigureAwait(false);
            var selection = _readers.Probe(candidate, cancellationToken);
            if (selection.Kind == ModelSourceSelectionKind.NotAModel)
                return new(request.Input, ModelInfoStatus.NotAModel, "No registered reader recognized this content.",
                    elapsed: _timeProvider.GetElapsedTime(started));
            if (selection.Kind == ModelSourceSelectionKind.Ambiguous)
                return new(request.Input, ModelInfoStatus.Ambiguous,
                    "Multiple readers recognized this content: " + string.Join(", ", selection.Matches.Select(match => match.FormatId)),
                    elapsed: _timeProvider.GetElapsedTime(started));
            var match = selection.Matches[0];
            if (selection.Reader is not { } reader || !reader.SupportsInspectionWithoutPixelDecoding)
                return new(request.Input, ModelInfoStatus.Unsupported,
                    selection.Kind == ModelSourceSelectionKind.Unsupported ? match.Result.Reason :
                        "This reader has not declared support for inspection without pixel decoding.",
                    formatEvidence: match.Result.Evidence?.Description, elapsed: _timeProvider.GetElapsedTime(started));
            cancellationToken.ThrowIfCancellationRequested();
            var estimate = request.EstimateMemory(request.Input) ?? throw new InvalidDataException("The adapter returned no memory estimate.");
            if (request.Input.Source.Length is { } length && estimate.SourceBytes < length)
                throw new InvalidDataException("The model memory estimate is smaller than the declared source length.");
            var run = await _memory.RunAsync(estimate,
                token => ReadAsync(request, reader, match.Result.Evidence?.Description, token), cancellationToken).ConfigureAwait(false);
            var result = run.Result;
            var status = result?.Status ?? ModelInfoStatus.Failed;
            var reason = result?.Reason ?? run.Failure?.Message;
            if (run.Canceled) { status = ModelInfoStatus.Canceled; reason ??= "Inspection canceled."; }
            else if (!run.Admitted && run.MemoryPressure)
            { status = ModelInfoStatus.NotAttempted; reason = "Memory admission timed out before the full read."; }
            else if (run.MemoryPressure)
            { status = ModelInfoStatus.Failed; reason = "Memory watchdog stopped inspection."; }
            else if (run.Failure is not null)
            { status = ModelInfoStatus.Failed; reason = run.Failure.Message; }
            return new(request.Input, status, reason, result?.Document, result?.FormatEvidence, result?.Coverage,
                result?.Writers, run.Usage, _timeProvider.GetElapsedTime(started), result?.CleanupFailure,
                result?.UnretiredInput, result?.UnretiredCache);
        }
        catch (Exception error) when (IsOrdinaryFailure(error))
        {
            return new(request.Input, error is OperationCanceledException && cancellationToken.IsCancellationRequested
                ? ModelInfoStatus.Canceled : ModelInfoStatus.Failed, error.Message,
                elapsed: _timeProvider.GetElapsedTime(started));
        }
    }

    /// <summary>Uses the common full-read lifetime and runs only metadata summaries and pure writer plans.</summary>
    private async Task<ModelInfoResult> ReadAsync(ModelInfoRequest request, IModelSourceReader reader,
        string? evidence, CancellationToken cancellationToken)
    {
        var lifetime = new ModelReadLifetime();
        ModelInfoDocument? document = null;
        var writers = new List<ModelInfoWriterResult>();
        Exception? failure = null;
        try
        {
            var read = await lifetime.ReadAsync(request.Input.Source, reader, () => request.CreateCache(request.Input),
                cache => _usedCaches.TryAdd(cache, new object()), request.NativeDetail, request.AppOptions,
                request.CompanionResolver, ModelReadPurpose.Inspection, cancellationToken).ConfigureAwait(false);
            document = new ModelInfoDocument(read.Document, cancellationToken);
            var options = request.Writers ?? _writers.Writers.Select(writer => new ModelConvertOptions(writer.Format)).ToArray();
            long rowCount = 0;
            long textCharacters = 0;
            foreach (var option in options)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ModelWriterEnvironment? environment = null;
                try
                {
                    environment = await _writers.PreflightAsync(option, cancellationToken).ConfigureAwait(false);
                    var plan = _writers.Plan(read.Document, environment, option, cancellationToken);
                    // One inspection may show several writers; their aggregate report must also remain bounded.
                    rowCount += plan.Fidelity.Rows.Count;
                    foreach (var row in plan.Fidelity.Rows)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        textCharacters += row.FeatureId.Length + row.ReasonCode.Length + row.Description.Length +
                            (row.Bounds?.Domain.Length ?? 0) + (row.Bounds?.Unit.Length ?? 0);
                    }
                    if (rowCount > 65536 || textCharacters > 32L * 1024 * 1024)
                        throw new InvalidDataException("Combined inspection writer reports exceed their row or text budget.");
                    writers.Add(new(option.Format, plan.Fidelity, environment, null));
                }
                catch (Exception error) when (IsOrdinaryFailure(error) &&
                    !(error is OperationCanceledException && cancellationToken.IsCancellationRequested))
                { writers.Add(new(option.Format, null, environment, error.Message)); }
            }
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception error) when (IsOrdinaryFailure(error)) { failure = error; }
        finally { await lifetime.RetireAsync().ConfigureAwait(false); }
        var status = failure is null ? ModelInfoStatus.Completed :
            failure is OperationCanceledException && cancellationToken.IsCancellationRequested ? ModelInfoStatus.Canceled :
            failure is NotSupportedException ? ModelInfoStatus.Unsupported : ModelInfoStatus.Failed;
        return new(request.Input, status, failure?.Message, document, evidence, lifetime.Coverage,
            writers.AsReadOnly(), cleanupFailure: lifetime.CleanupFailure, unretiredInput: lifetime.UnretiredInput,
            unretiredCache: lifetime.UnretiredCache);
    }

    /// <summary>Leaves process-corrupting and exhausted-memory faults outside ordinary inspection accounting.</summary>
    private static bool IsOrdinaryFailure(Exception error) => error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
}
