// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Reads and streams one exact source document within the existing read lifetime and memory policy.</summary>
/// <remarks>
///     Inspection requires pixel-free reading; Conversion may prepare image resources within the admitted reader.
///     No model export writer, external tool or application singleton is used.
///     The caller retains source and companion ownership through execution and any failed retirement handles.
/// </remarks>
public sealed class ModelDumpOperation : IExecutableOperation<ModelDumpRequest, ModelDumpResult>
{
    private readonly ModelMemoryGate _memory;
    private readonly ModelSourceRegistry _readers;
    private readonly TimeProvider _timeProvider;
    private readonly ConditionalWeakTable<IModelReadCacheScope, object> _usedCaches = new();
    private int _running;

    /// <summary>Composes content-based readers and the unchanged shared full-read memory policy.</summary>
    /// <param name="readers">The application's explicit source registrations.</param>
    /// <param name="memory">The source/companion admission and watchdog implementation.</param>
    /// <param name="timeProvider">Optional monotonic elapsed-time provider.</param>
    public ModelDumpOperation(ModelSourceRegistry readers, ModelMemoryGate memory, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(readers);
        ArgumentNullException.ThrowIfNull(memory);
        _readers = readers;
        _memory = memory;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Recognizes, reads, streams and retires one input on a worker without closing the borrowed destination.</summary>
    /// <param name="request">The retained input, exclusive output and owned options.</param>
    /// <param name="cancellationToken">Cancels recognition, admission, reading and JSON traversal.</param>
    /// <returns>Terminal accounting without the model graph or a whole-output buffer.</returns>
    /// <exception cref="InvalidOperationException">This operation already has an active input.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested before execution.</exception>
    public Task<ModelDumpResult> ExecuteAsync(ModelDumpRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            throw new InvalidOperationException("This model dump operation already has an active input.");
        }

        return Task.Run(async () =>
        {
            try
            {
                return await DumpAsync(request, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref _running, 0);
            }
        }, CancellationToken.None);
    }

    /// <summary>Recognizes bounded content before admitting the selected source read and JSON output.</summary>
    private async Task<ModelDumpResult> DumpAsync(ModelDumpRequest request, CancellationToken cancellationToken)
    {
        var started = _timeProvider.GetTimestamp();
        try
        {
            var candidate = await ModelSourceCandidate.CreateAsync(request.Input.Source, cancellationToken)
                .ConfigureAwait(false);
            var selection = _readers.Probe(candidate, cancellationToken);
            if (selection.Kind == ModelSourceSelectionKind.NotAModel)
            {
                return new ModelDumpResult(request.Input, ModelInfoStatus.NotAModel,
                    reason: "No registered reader recognized this content.",
                    elapsed: _timeProvider.GetElapsedTime(started));
            }

            if (selection.Kind == ModelSourceSelectionKind.Ambiguous)
            {
                return new ModelDumpResult(request.Input, ModelInfoStatus.Ambiguous,
                    reason: "Multiple readers recognized this content: " +
                            string.Join(", ", selection.Matches.Select(match => match.FormatId)),
                    elapsed: _timeProvider.GetElapsedTime(started));
            }

            if (selection.Kind == ModelSourceSelectionKind.Unsupported || selection.Reader is not { } reader ||
                (request.Purpose == ModelReadPurpose.Inspection && !reader.SupportsInspectionWithoutPixelDecoding))
            {
                return new ModelDumpResult(request.Input, ModelInfoStatus.Unsupported,
                    reason: selection.Kind == ModelSourceSelectionKind.Unsupported
                        ? selection.Matches[0].Result.Reason
                        : "This reader has not declared support for inspection without pixel decoding.",
                    elapsed: _timeProvider.GetElapsedTime(started));
            }

            cancellationToken.ThrowIfCancellationRequested();
            var estimate = request.EstimateMemory(request.Input) ??
                           throw new InvalidDataException("The adapter returned no memory estimate.");
            if (request.Input.Source.Length is { } length && estimate.SourceBytes < length)
            {
                throw new InvalidDataException("The model memory estimate is smaller than the declared source length.");
            }

            var run = await _memory.RunAsync(estimate,
                token => ReadAndWriteAsync(request, reader, token), cancellationToken).ConfigureAwait(false);
            return Complete(request, run, started);
        }
        catch (Exception error) when (IsOrdinaryFailure(error))
        {
            return new ModelDumpResult(request.Input,
                error is OperationCanceledException && cancellationToken.IsCancellationRequested
                    ? ModelInfoStatus.Canceled
                    : ModelInfoStatus.Failed,
                reason: error.Message, elapsed: _timeProvider.GetElapsedTime(started));
        }
    }

    /// <summary>Preserves a fully emitted document when cancellation or monitoring fails during subsequent retirement.</summary>
    private ModelDumpResult Complete(ModelDumpRequest request, ModelMemoryRunResult<ModelDumpResult> run, long started)
    {
        var result = run.Result;
        var status = result?.Status ?? (run.Canceled ? ModelInfoStatus.Canceled : ModelInfoStatus.Failed);
        var reason = result?.Reason ?? run.Failure?.Message;
        var cleanup = result?.CleanupFailure;
        if (result?.OutputComplete == true)
        {
            status = ModelInfoStatus.Completed;
            if (run.Failure is not null)
            {
                cleanup = Combine(cleanup, run.Failure.Message);
            }
        }
        else if (!run.Admitted && run.MemoryPressure)
        {
            status = ModelInfoStatus.NotAttempted;
            reason = "Memory admission timed out before the full read.";
        }
        else if (run.MemoryPressure)
        {
            status = ModelInfoStatus.Failed;
            reason = "Memory watchdog stopped the model dump.";
        }
        else if (run.Failure is not null)
        {
            status = ModelInfoStatus.Failed;
            reason = Combine(reason, run.Failure.Message);
        }

        reason ??= status == ModelInfoStatus.Canceled ? "Model dump canceled." :
            result is null ? "The model dump returned no result." : null;
        return new ModelDumpResult(request.Input, status, result?.OutputComplete == true, reason, result?.Coverage,
            run.Usage, _timeProvider.GetElapsedTime(started), cleanup, result?.UnretiredInput, result?.UnretiredCache);
    }

    /// <summary>Keeps source preparation, exact serialization and source retirement within one admitted read lifetime.</summary>
    private async Task<ModelDumpResult> ReadAndWriteAsync(ModelDumpRequest request, IModelSourceReader reader,
        CancellationToken cancellationToken)
    {
        var lifetime = new ModelReadLifetime();
        Exception? failure = null;
        var complete = false;
        try
        {
            var read = await lifetime.ReadAsync(request.Input.Source, reader, () => request.CreateCache(request.Input),
                cache => _usedCaches.TryAdd(cache, new object()), request.NativeDetail, request.AppOptions,
                request.CompanionResolver, request.Purpose, cancellationToken).ConfigureAwait(false);
            ModelDocumentJsonWriter.Write(request.Output, read.Document, cancellationToken);
            complete = true;
        }
        catch (Exception error) when (IsOrdinaryFailure(error))
        {
            failure = error;
        }
        finally
        {
            await lifetime.RetireAsync().ConfigureAwait(false);
        }

        var status = complete
            ? ModelInfoStatus.Completed
            : failure is OperationCanceledException && cancellationToken.IsCancellationRequested
                ? ModelInfoStatus.Canceled
                : failure is NotSupportedException
                    ? ModelInfoStatus.Unsupported
                    : ModelInfoStatus.Failed;
        return new ModelDumpResult(request.Input, status, complete, failure?.Message, lifetime.Coverage,
            cleanupFailure: lifetime.CleanupFailure, unretiredInput: lifetime.UnretiredInput,
            unretiredCache: lifetime.UnretiredCache);
    }

    /// <summary>Combines independent bounded diagnostics without retaining exception objects.</summary>
    private static string? Combine(string? first, string? second)
    {
        return ModelInfoResult.Bound(
            first is null ? second : second is null ? first : first + "; " + second);
    }

    /// <summary>Leaves exhausted-memory and process-corrupting faults outside ordinary item accounting.</summary>
    private static bool IsOrdinaryFailure(Exception error)
    {
        return error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
    }
}
