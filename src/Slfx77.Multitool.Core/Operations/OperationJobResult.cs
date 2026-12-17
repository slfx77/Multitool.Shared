namespace Slfx77.Multitool.Core.Operations;

/// <summary>Retains an admitted job's confirmed results and distinct execution, cancellation, and cleanup failures.</summary>
/// <typeparam name="TInput">The captured input and output-plan type.</typeparam>
/// <typeparam name="TResult">The adapter's unchanged result type.</typeparam>
/// <remarks>
///     Collections are independent, read-only snapshots. Referenced inputs, results, exceptions, and a returned
///     failed owner are not deep-copied. A failed input owner transfers back to the caller; this job never retries it.
/// </remarks>
public sealed class OperationJobResult<TInput, TResult>
{
    /// <summary>Freezes accounting after all execution and cancellation callbacks and the input release attempt.</summary>
    /// <param name="jobId">The admitted job identity.</param>
    /// <param name="outcome">The final execution and retirement outcome.</param>
    /// <param name="results">Confirmed returns, including those preceding cancellation or an observer failure.</param>
    /// <param name="cancellationRequested">Whether cancellation was requested before retirement closed admission.</param>
    /// <param name="executionFailure">An execution or request-observer fault; cooperative cancellation is not stored here.</param>
    /// <param name="cancellationFailure">A cancellation callback, registration-disposal, or token-source disposal failure.</param>
    /// <param name="cleanupFailure">The optional transferred input owner's release failure.</param>
    /// <param name="presentationFailures">Contained progress-listener failures, which do not stop processing.</param>
    /// <param name="failedInputOwner">The owner returned to the caller when its release throws.</param>
    internal OperationJobResult(long jobId, OperationJobOutcome outcome,
        IReadOnlyList<SequentialOperationItemResult<TInput, TResult>> results, bool cancellationRequested,
        Exception? executionFailure, Exception? cancellationFailure, Exception? cleanupFailure,
        IReadOnlyList<Exception> presentationFailures, IAsyncDisposable? failedInputOwner)
    {
        JobId = jobId;
        Outcome = outcome;
        Results = Array.AsReadOnly(results.ToArray());
        CancellationRequested = cancellationRequested;
        ExecutionFailure = executionFailure;
        CancellationFailure = cancellationFailure;
        CleanupFailure = cleanupFailure;
        PresentationFailures = Array.AsReadOnly(presentationFailures.ToArray());
        FailedInputOwner = failedInputOwner;
    }

    /// <summary>Gets the controller's monotonic admitted identity.</summary>
    public long JobId { get; }

    /// <summary>Gets the final execution and retirement outcome.</summary>
    public OperationJobOutcome Outcome { get; }

    /// <summary>Gets normally returned results in their original occurrence order, without deduplication.</summary>
    public IReadOnlyList<SequentialOperationItemResult<TInput, TResult>> Results { get; }

    /// <summary>Gets whether cancellation was requested before retirement closed cancellation admission.</summary>
    public bool CancellationRequested { get; }

    /// <summary>Gets the original execution or request-observer fault, excluding cooperative job cancellation.</summary>
    public Exception? ExecutionFailure { get; }

    /// <summary>Gets cancellation dispatch or cancellation-registration retirement failures.</summary>
    public Exception? CancellationFailure { get; }

    /// <summary>Gets the transferred input owner's release failure, if any.</summary>
    public Exception? CleanupFailure { get; }

    /// <summary>Gets contained progress-listener failures in observed order.</summary>
    public IReadOnlyList<Exception> PresentationFailures { get; }

    /// <summary>Gets the input owner transferred back to the caller after failed release, without an automatic retry.</summary>
    public IAsyncDisposable? FailedInputOwner { get; }
}
