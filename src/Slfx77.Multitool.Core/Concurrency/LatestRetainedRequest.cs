// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.Core.Concurrency;

/// <summary>Separates a selection's cancellation lifetime from its accepted preparation and input release.</summary>
internal sealed class LatestRetainedRequest
{
    private readonly Lock _gate = new();
    private readonly TaskCompletionSource _preparation = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource? _cancellation;
    private Exception? _cleanupFailure;
    private TaskCompletionSource? _retirement;
    private CancellationTokenRegistration _sourceRegistration;

    /// <summary>Creates the token and optional ownership record before admission is published.</summary>
    /// <param name="inputOwner">An optional preparation input; ownership transfers only when admission is published.</param>
    internal LatestRetainedRequest(IAsyncDisposable? inputOwner)
    {
        if (inputOwner is not null)
        {
            Ownership = new RetainedAsyncDisposalAttempt(inputOwner);
        }
    }

    /// <summary>Gets the selection token source, retained after preparation until retirement drains.</summary>
    internal CancellationTokenSource Source { get; } = new();

    /// <summary>Gets the optional preparation input, whose lifetime ends independently of the selection token.</summary>
    internal RetainedAsyncDisposalAttempt? Ownership { get; }

    /// <summary>Gets a successful completion marker encompassing preparation, its input cleanup and slot release.</summary>
    internal Task Preparation => _preparation.Task;

    /// <summary>Links the source lifetime after the scheduler has published this request's ownership marker.</summary>
    /// <param name="sourceLifetime">A source lifetime whose cancellation begins the tracked callback dispatch.</param>
    /// <remarks>Unlike a linked token source, every callback dispatch is represented by the same drainable task.</remarks>
    internal void AttachSource(CancellationToken sourceLifetime)
    {
        _sourceRegistration = sourceLifetime.Register(static state =>
        {
            var request = (LatestRetainedRequest)state!;
            _ = request.CancelAsync();
        }, this);
    }

    /// <summary>Publishes a cancellation operation before dispatching callbacks that can reenter the scheduler.</summary>
    /// <returns>The same callback-drain task on every call, preserving any callback exception.</returns>
    internal Task CancelAsync()
    {
        lock (_gate)
        {
            if (_cancellation is not null)
            {
                return _cancellation.Task;
            }

            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _cancellation = completion;
            _ = CompleteCancellationAsync(completion);
            return completion.Task;
        }
    }

    /// <summary>Signals that preparation, its first input release attempt and its slot have all settled.</summary>
    /// <param name="cleanupFailure">The original failed input cleanup, or null when no ownership remains from this attempt.</param>
    internal void CompletePreparation(Exception? cleanupFailure)
    {
        lock (_gate)
        {
            _cleanupFailure = cleanupFailure;
            _preparation.SetResult();
        }
    }

    /// <summary>Starts one token retirement that includes callback drainage and all accepted preparation cleanup.</summary>
    /// <returns>A stable task reporting cancellation and initial input-cleanup failures after token disposal.</returns>
    internal Task RetireAsync()
    {
        lock (_gate)
        {
            if (_retirement is not null)
            {
                return _retirement.Task;
            }

            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _retirement = completion;
            _ = CompleteRetirementAsync(CancelAsync(), completion);
            return completion.Task;
        }
    }

    /// <summary>Dispatches token callbacks asynchronously and preserves their completion or failure identity.</summary>
    /// <param name="completion">The callback-drain marker published before dispatch.</param>
    /// <returns>Completion after every cancellation callback has returned.</returns>
    private async Task CompleteCancellationAsync(TaskCompletionSource completion)
    {
        try
        {
            await Source.CancelAsync().ConfigureAwait(false);
            completion.SetResult();
        }
        catch (Exception exception)
        {
            completion.SetException(exception);
        }
    }

    /// <summary>Disposes the selection token only after callbacks, preparation and its source registration settle.</summary>
    /// <param name="cancellation">The tracked dispatch whose failure must not bypass preparation drainage.</param>
    /// <param name="completion">The previously published retirement result.</param>
    /// <returns>Completion after publishing all cancellation and cleanup causes without replacing single exceptions.</returns>
    private async Task CompleteRetirementAsync(Task cancellation, TaskCompletionSource completion)
    {
        Exception? cancellationFailure = null;
        try
        {
            await cancellation.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            cancellationFailure = exception;
        }

        await Preparation.ConfigureAwait(false);
        await _sourceRegistration.DisposeAsync().ConfigureAwait(false);
        Source.Dispose();
        if (cancellationFailure is not null && _cleanupFailure is not null)
        {
            completion.SetException(new AggregateException(cancellationFailure, _cleanupFailure));
        }
        else if (cancellationFailure is not null)
        {
            completion.SetException(cancellationFailure);
        }
        else if (_cleanupFailure is not null)
        {
            completion.SetException(_cleanupFailure);
        }
        else
        {
            completion.SetResult();
        }
    }
}
