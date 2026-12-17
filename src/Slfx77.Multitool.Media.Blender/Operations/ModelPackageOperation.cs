// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Core.Models.Sources;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Media.Blender.Operations;

/// <summary>Reads one model under the shared lifetime and memory policy, then atomically publishes its Blender package.</summary>
/// <remarks>
///     Package preflight never discovers or runs Blender. Source and companion owners remain borrowed;
///     parsing, source-image preparation, package writing and ordered retirement share one admitted lifetime.
/// </remarks>
public sealed class ModelPackageOperation : IExecutableOperation<ModelPackageRequest, ModelPackageResult>
{
    private readonly ModelMemoryGate _memory;
    private readonly ModelSourceRegistry _readers;
    private readonly TimeProvider _timeProvider;
    private readonly ConditionalWeakTable<IModelReadCacheScope, object> _usedCaches = new();
    private readonly ModelBlendWriter _writer = new();
    private int _running;

    /// <summary>Composes explicit source registrations and the unchanged shared memory admission policy.</summary>
    /// <param name="readers">The application's bounded, content-based reader registry.</param>
    /// <param name="memory">The full-read memory gate with a physical-memory observation provider.</param>
    /// <param name="timeProvider">Optional monotonic elapsed-time provider.</param>
    public ModelPackageOperation(ModelSourceRegistry readers, ModelMemoryGate memory, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(readers);
        ArgumentNullException.ThrowIfNull(memory);
        _readers = readers;
        _memory = memory;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Recognizes, reads, packages and retires one source on a worker.</summary>
    /// <param name="request">The exact source, safe destination and owned options.</param>
    /// <param name="cancellationToken">Cancels work before publication; a committed package survives a late request.</param>
    /// <returns>Publication evidence and independent source, memory and cleanup accounting.</returns>
    /// <exception cref="InvalidOperationException">This operation already has an active input.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested before execution began.</exception>
    public Task<ModelPackageResult> ExecuteAsync(ModelPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            throw new InvalidOperationException("This model package operation already has an active input.");
        }

        return Task.Run(async () =>
        {
            try
            {
                return await PackageAsync(request, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref _running, 0);
            }
        }, CancellationToken.None);
    }

    /// <summary>Validates tool-free options and recognizes content before admitting the complete read.</summary>
    private async Task<ModelPackageResult> PackageAsync(ModelPackageRequest request,
        CancellationToken cancellationToken)
    {
        var started = _timeProvider.GetTimestamp();
        try
        {
            request.ValidateSourceSnapshotOutput();
            var environment = ModelBlendWriter.PreflightPackage(request.Options.WriterOptions, cancellationToken);
            if (Directory.Exists(request.OutputPath))
            {
                throw new IOException("The model package destination is an existing directory.");
            }

            if (!request.Options.Overwrite && File.Exists(request.OutputPath))
            {
                return new ModelPackageResult(request.Input, ModelItemOutcome.Skipped, request.OutputPath,
                    elapsed: _timeProvider.GetElapsedTime(started), reason: "The planned output already exists.");
            }

            var candidate = await ModelSourceCandidate.CreateAsync(request.Input.Source, cancellationToken)
                .ConfigureAwait(false);
            var selection = _readers.Probe(candidate, cancellationToken);
            if (selection.Kind == ModelSourceSelectionKind.NotAModel)
            {
                return new ModelPackageResult(request.Input, ModelItemOutcome.NotAModel, request.OutputPath,
                    elapsed: _timeProvider.GetElapsedTime(started),
                    reason: "No registered reader recognized this content.");
            }

            if (selection.Kind == ModelSourceSelectionKind.Ambiguous)
            {
                return new ModelPackageResult(request.Input, ModelItemOutcome.Failed, request.OutputPath,
                    elapsed: _timeProvider.GetElapsedTime(started),
                    reason: "Multiple readers recognized this content: " +
                            string.Join(", ", selection.Matches.Select(match => match.FormatId)));
            }

            if (selection.Kind == ModelSourceSelectionKind.Unsupported || selection.Reader is not { } reader)
            {
                return new ModelPackageResult(request.Input, ModelItemOutcome.Unsupported, request.OutputPath,
                    elapsed: _timeProvider.GetElapsedTime(started), reason: selection.Matches[0].Result.Reason);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var estimate = request.EstimateMemory(request.Input) ??
                           throw new InvalidDataException("The adapter returned no memory estimate.");
            if (request.Input.Source.Length is { } length && estimate.SourceBytes < length)
            {
                throw new InvalidDataException("The model memory estimate is smaller than the declared source length.");
            }

            var run = await _memory.RunAsync(estimate,
                    token => ReadAndPackageAsync(request, reader, environment, token), cancellationToken)
                .ConfigureAwait(false);
            return Complete(request, run, started);
        }
        catch (Exception error) when (IsOrdinaryFailure(error))
        {
            return new ModelPackageResult(request.Input,
                error is OperationCanceledException && cancellationToken.IsCancellationRequested
                    ? ModelItemOutcome.Canceled
                    : error is NotSupportedException
                        ? ModelItemOutcome.Unsupported
                        : ModelItemOutcome.Failed,
                request.OutputPath, elapsed: _timeProvider.GetElapsedTime(started), reason: error.Message);
        }
    }

    /// <summary>Preserves published output when cancellation, watchdog pressure or monitor failure arrives during retirement.</summary>
    private ModelPackageResult Complete(ModelPackageRequest request, ModelMemoryRunResult<ModelPackageResult> run,
        long started)
    {
        var result = run.Result;
        var outcome = result?.Outcome ?? (run.Canceled ? ModelItemOutcome.Canceled :
            !run.Admitted && run.MemoryPressure ? ModelItemOutcome.NotAttempted : ModelItemOutcome.Failed);
        var reason = result?.Reason;
        var cleanup = result?.CleanupFailure;
        if (outcome is ModelItemOutcome.Converted or ModelItemOutcome.Skipped)
        {
            if (run.Failure is not null)
            {
                cleanup = Combine(cleanup, run.Failure.Message);
            }
        }
        else if (!run.Admitted && run.MemoryPressure)
        {
            reason = "Memory admission timed out before the full read.";
        }
        else if (run.Admitted && run.MemoryPressure)
        {
            outcome = ModelItemOutcome.Failed;
            reason = "Memory watchdog stopped packaging.";
        }
        else if (run.Failure is not null)
        {
            outcome = ModelItemOutcome.Failed;
            reason = Combine(reason, run.Failure.Message);
        }

        reason ??= outcome == ModelItemOutcome.Canceled ? "Packaging canceled." :
            result is null ? "Packaging returned no result." : null;
        return new ModelPackageResult(request.Input, outcome, request.OutputPath, result?.BytesWritten ?? 0,
            result?.PlannedFidelity, result?.Coverage, run.Usage, _timeProvider.GetElapsedTime(started), reason,
            cleanup, result?.UnretiredInput, result?.UnretiredCache);
    }

    /// <summary>Keeps source preparation, the exact writer plan and package publication inside one shared read lifetime.</summary>
    private async Task<ModelPackageResult> ReadAndPackageAsync(ModelPackageRequest request, IModelSourceReader reader,
        ModelWriterEnvironment environment, CancellationToken cancellationToken)
    {
        var lifetime = new ModelReadLifetime();
        ModelFidelityReport? fidelity = null;
        Exception? failure = null;
        string? attemptedPath = null;
        string? stagedPath = null;
        string? stageCleanup = null;
        var outcome = ModelItemOutcome.Failed;
        string? reason = null;
        long bytesWritten = 0;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!request.Options.Overwrite && File.Exists(request.OutputPath))
            {
                return new ModelPackageResult(request.Input, ModelItemOutcome.Skipped, request.OutputPath,
                    reason: BlendOutputCommit.AppearedDuringRun);
            }

            var read = await lifetime.ReadAsync(request.Input.Source, reader, () => request.CreateCache(request.Input),
                cache => _usedCaches.TryAdd(cache, new object()), request.NativeDetail, request.AppOptions,
                request.CompanionResolver, ModelReadPurpose.Conversion, cancellationToken).ConfigureAwait(false);
            if (request.SourceSnapshotOutput is { } sourceOutput)
            {
                if (ReferenceEquals(sourceOutput, lifetime.UnretiredInput))
                {
                    throw new ArgumentException("The original source snapshot destination aliases the opened input.",
                        nameof(request));
                }

                ModelDocumentJsonWriter.Write(sourceOutput, read.Document, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }

            var plan = _writer.Plan(read.Document, environment, request.Options, cancellationToken);
            fidelity = plan.Fidelity;
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
            attemptedPath = BlendOutputCommit.CreateStagedPath(request.OutputPath);
            await ModelBlendWriter.WritePackageAsync(plan, attemptedPath, cancellationToken).ConfigureAwait(false);
            // The serializer owns partial-file cleanup. Only a completed package transfers staging ownership here.
            stagedPath = attemptedPath;
            attemptedPath = null;
            var packageBytes = new FileInfo(stagedPath).Length;
            request.Progress?.Report(new ModelWriteProgress("package", "bytes", packageBytes, packageBytes));
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Move(stagedPath, request.OutputPath, request.Options.Overwrite);
                stagedPath = null;
                bytesWritten = packageBytes;
                outcome = ModelItemOutcome.Converted;
            }
            catch (IOException error) when (ModelCommitClassifier.IsAppearedDuringCommit(error,
                                                request.Options.Overwrite))
            {
                outcome = ModelItemOutcome.Skipped;
                reason = BlendOutputCommit.AppearedDuringRun;
            }
        }
        catch (Exception error) when (IsOrdinaryFailure(error))
        {
            failure = error;
        }
        finally
        {
            if (stagedPath is not null)
            {
                try
                {
                    File.Delete(stagedPath);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    stageCleanup = "Could not retire package stage '" + stagedPath + "': " + error.Message;
                }
            }
            else if (attemptedPath is not null && File.Exists(attemptedPath))
            {
                // CreateNew may have collided, so an unsuccessful serializer cannot transfer deletion ownership.
                stageCleanup = "A package stage remains after failure at '" + attemptedPath +
                               "'; it was not removed because ownership was not confirmed.";
            }

            await lifetime.RetireAsync().ConfigureAwait(false);
        }

        if (failure is not null)
        {
            outcome = failure is OperationCanceledException && cancellationToken.IsCancellationRequested
                ? ModelItemOutcome.Canceled
                : failure is NotSupportedException
                    ? ModelItemOutcome.Unsupported
                    : ModelItemOutcome.Failed;
            reason = failure.Message;
        }

        return new ModelPackageResult(request.Input, outcome, request.OutputPath, bytesWritten, fidelity,
            lifetime.Coverage,
            reason: reason, cleanupFailure: Combine(stageCleanup, lifetime.CleanupFailure),
            unretiredInput: lifetime.UnretiredInput, unretiredCache: lifetime.UnretiredCache);
    }

    /// <summary>Combines independent bounded failures without retaining exception objects.</summary>
    private static string? Combine(string? first, string? second)
    {
        return ModelPackageResult.Bound(
            first is null ? second : second is null ? first : first + "; " + second);
    }

    /// <summary>Leaves exhausted-memory and process-corrupting faults outside ordinary package accounting.</summary>
    private static bool IsOrdinaryFailure(Exception error)
    {
        return error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
    }
}
