using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Concurrency;

/// <summary>
///     Serializes ownership of a shared operation surface. Beginning a new
///     operation cancels its predecessor and advances the generation, but the
///     predecessor keeps ownership of its cancellation source until its own
///     terminal path calls <see cref="OperationLease.Complete" />.
///     This coordinator owns cancellation intent and mutation identity, not worker tasks or source inputs.
///     Cancellation registrations run synchronously; mutation callbacks run under the coordinator lock.
/// </summary>
public sealed class OperationCoordinator : IDisposable
{
    private readonly Lock _sync = new();
    private OperationLease? _current;
    private bool _disposed;
    private long _latestGeneration;

    /// <summary>Closes admission, invalidates current mutations and requests cancellation without ending the active lease.</summary>
    /// <remarks>
    ///     Cancellation callbacks run synchronously outside the coordinator lock. The lease's caller must still
    ///     invoke Complete after its worker and callbacks drain; this method does not wait for processing.
    /// </remarks>
    /// <exception cref="AggregateException">One or more cancellation registrations throw after admission has closed.</exception>
    public void Dispose()
    {
        OperationLease? current;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _latestGeneration = unchecked(_latestGeneration + 1);
            current = _current;
            current?.MarkCancellationRequested();
            _current = null;
        }

        // Do not dispose the source here. The operation may still read its
        // Token while unwinding and will dispose the source from Complete().
        current?.DispatchCancellation();
    }

    /// <summary>
    ///     Installs a new current operation and requests cancellation of the
    ///     previous one without disposing resources that its worker still uses.
    /// </summary>
    /// <returns>The newly installed lease; its token remains usable until its own Complete call.</returns>
    /// <exception cref="ObjectDisposedException">The coordinator has closed admission.</exception>
    /// <exception cref="OverflowException">The next generation exceeds Int64.MaxValue.</exception>
    /// <exception cref="AggregateException">
    ///     A predecessor's cancellation registration throws; the unreturned replacement is
    ///     completed.
    /// </exception>
    /// <remarks>
    ///     If cancellation fails after admission, this method releases only its own unreturned lease.
    ///     A newer operation admitted by a cancellation callback retains its ownership.
    /// </remarks>
    public OperationLease Begin()
    {
        OperationLease? previous;
        OperationLease operation;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            operation = new OperationLease(this, checked(++_latestGeneration));
            previous = _current;
            previous?.MarkCancellationRequested();
            _current = operation;
        }

        try
        {
            previous?.DispatchCancellation();
        }
        catch
        {
            // No caller received this lease. Release it without disturbing a
            // newer operation admitted by a predecessor's cancellation callback.
            Complete(operation, null);
            throw;
        }

        return operation;
    }

    /// <summary>
    ///     Cancels exactly the operation that currently owns the shared surface.
    ///     The returned lease can be used to publish a cancellation message only
    ///     if it is still the latest generation.
    /// </summary>
    /// <returns>The captured active lease, or null when no operation owns the surface.</returns>
    /// <remarks>Cancellation intent is committed before registrations run; callbacks may replace the current lease.</remarks>
    /// <exception cref="AggregateException">One or more registrations on the captured lease throw.</exception>
    public OperationLease? CancelCurrent()
    {
        OperationLease? current;
        lock (_sync)
        {
            current = _current;
            current?.MarkCancellationRequested();
        }

        // Cancellation invokes registrations synchronously. Never run foreign
        // callbacks while holding the coordinator ownership lock.
        current?.DispatchCancellation();
        return current;
    }

    /// <summary>Runs one mutation atomically with checking the original lease and latest generation.</summary>
    /// <param name="operation">The existing lease requesting a surface update.</param>
    /// <param name="mutation">A short callback executed under the coordinator lock only while that lease is current.</param>
    /// <returns>Whether the callback ran; false after replacement, completion or coordinator disposal.</returns>
    /// <exception cref="ArgumentNullException">The mutation is null.</exception>
    /// <remarks>Callback exceptions propagate unchanged. Callbacks must not wait on work that needs this lock.</remarks>
    private bool TryApply(OperationLease operation, Action mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);

        lock (_sync)
        {
            if (_disposed
                || operation.Generation != _latestGeneration
                || !ReferenceEquals(_current, operation))
            {
                return false;
            }

            // Keep the ownership check and mutation atomic with respect to a
            // concurrent Begin. UI mutations passed here are intentionally
            // small and must not call back into long-running work.
            mutation();
            return true;
        }
    }

    /// <summary>Commits one lease's completion and releases its token source even if current-surface teardown fails.</summary>
    /// <param name="operation">The exact lease whose first completion is being attempted.</param>
    /// <param name="whenCurrent">Optional short teardown executed under the coordinator lock for the active lease.</param>
    /// <returns>True only for the first completion while the coordinator still recognizes this lease as current.</returns>
    /// <remarks>The active reference is cleared before teardown; callback exceptions propagate after token-source disposal.</remarks>
    private bool Complete(OperationLease operation, Action? whenCurrent)
    {
        if (!operation.TryBeginCompletion())
        {
            return false;
        }

        var wasCurrent = false;
        try
        {
            lock (_sync)
            {
                if (!_disposed && ReferenceEquals(_current, operation))
                {
                    wasCurrent = true;
                    _current = null;
                    whenCurrent?.Invoke();
                }
            }
        }
        finally
        {
            operation.DisposeSource();
        }

        return wasCurrent;
    }

    /// <summary>
    ///     Per-operation lifetime handle. The token source is intentionally
    ///     private: supersession may cancel it, but only Complete disposes it.
    /// </summary>
    [SuppressMessage("Reliability", "CA1001",
        Justification =
            "The token source is owned for the lease's lifetime and disposed by Complete() under " +
            "_sourceSync. The type is deliberately not IDisposable so a caller cannot dispose it " +
            "with `using` while the operation is still running.")]
    public sealed class OperationLease
    {
        private readonly OperationCoordinator _owner;
        private readonly CancellationTokenSource _source = new();
        private readonly Lock _sourceSync = new();
        private int _cancellationRequested;
        private int _completionStarted;
        private bool _sourceDisposed;

        /// <summary>Creates the caller-completed token lifetime for one admitted coordinator generation.</summary>
        /// <param name="owner">The existing coordinator retaining surface identity.</param>
        /// <param name="generation">The generation installed by Begin.</param>
        internal OperationLease(OperationCoordinator owner, long generation)
        {
            _owner = owner;
            Generation = generation;
        }

        /// <summary>Gets the immutable coordinator generation used to reject superseded mutations.</summary>
        public long Generation { get; }

        /// <summary>Gets this lease's original cancellation token, serializing the read with completion.</summary>
        /// <exception cref="ObjectDisposedException">The lease has completed and released its token source.</exception>
        public CancellationToken Token
        {
            get
            {
                lock (_sourceSync)
                {
                    return _source.Token;
                }
            }
        }

        /// <summary>
        ///     True as soon as the coordinator accepts cancellation intent,
        ///     before callbacks on the token source are dispatched.
        /// </summary>
        public bool CancellationRequested =>
            Volatile.Read(ref _cancellationRequested) != 0;

        /// <summary>
        ///     Applies a progress or status mutation only while this remains the
        ///     active operation in the newest generation. Dispatcher callbacks
        ///     arriving after completion are rejected even if no replacement ran.
        /// </summary>
        /// <param name="mutation">A short current-surface update; exceptions propagate unchanged.</param>
        /// <returns>Whether the current coordinator generation admitted the update.</returns>
        /// <exception cref="ArgumentNullException">The mutation is null.</exception>
        public bool TryApply(Action mutation)
        {
            return _owner.TryApply(this, mutation);
        }

        /// <summary>
        ///     Applies a successful terminal mutation only while this lease is
        ///     current and no cancellation intent has been accepted. Both
        ///     decisions are made while the coordinator ownership lock is held.
        /// </summary>
        /// <param name="mutation">A short successful-terminal update executed under the coordinator lock.</param>
        /// <returns>Whether the update ran before cancellation intent or loss of current ownership.</returns>
        /// <exception cref="ArgumentNullException">The mutation is null.</exception>
        public bool TryApplyUnlessCancellationRequested(Action mutation)
        {
            ArgumentNullException.ThrowIfNull(mutation);
            var applied = false;
            _owner.TryApply(this, () =>
            {
                if (CancellationRequested)
                {
                    return;
                }

                mutation();
                applied = true;
            });
            return applied;
        }

        /// <summary>
        ///     Ends this operation. The optional shared-surface teardown runs only
        ///     when this lease is still the active owner.
        /// </summary>
        /// <param name="whenCurrent">Optional short teardown; null still releases this lease's token source.</param>
        /// <returns>Whether this first completion removed the current active lease.</returns>
        /// <remarks>
        ///     Call after workers and token registrations finish using the token. Callback failures propagate
        ///     after token release; subsequent completion calls return false without rerunning teardown.
        /// </remarks>
        public bool Complete(Action? whenCurrent = null)
        {
            return _owner.Complete(this, whenCurrent);
        }

        /// <summary>Commits idempotent cancellation intent before registration dispatch can reenter the coordinator.</summary>
        internal void MarkCancellationRequested()
        {
            Interlocked.Exchange(ref _cancellationRequested, 1);
        }

        /// <summary>Runs cancellation registrations once while serializing with token-source disposal.</summary>
        /// <remarks>Intent is marked before taking the source lock. Completed or already canceled sources are skipped.</remarks>
        /// <exception cref="AggregateException">One or more registrations throw during synchronous cancellation.</exception>
        internal void DispatchCancellation()
        {
            // Callers mark intent while holding the coordinator lock. Repeat
            // the idempotent mark here so this source-level operation remains
            // safe if another internal caller is added later.
            MarkCancellationRequested();
            lock (_sourceSync)
            {
                if (_sourceDisposed || _source.IsCancellationRequested)
                {
                    return;
                }

                _source.Cancel();
            }
        }

        /// <summary>Claims the lease's only completion before any current-surface teardown or token release.</summary>
        /// <returns>True for the first caller; false for repeated completion.</returns>
        internal bool TryBeginCompletion()
        {
            return Interlocked.Exchange(ref _completionStarted, 1) == 0;
        }

        /// <summary>Releases the original token source once, serializing with registration dispatch and token reads.</summary>
        internal void DisposeSource()
        {
            lock (_sourceSync)
            {
                if (_sourceDisposed)
                {
                    return;
                }

                _sourceDisposed = true;
                _source.Dispose();
            }
        }
    }
}
