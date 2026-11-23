// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Suspends one preparation stack at charged work boundaries without replaying numerical operations.</summary>
/// <remarks>
///     One background worker retains the current phase, window, vertex and fixed scratch while an asynchronous
///     driver grants its next slice. Ordinary slices admit 16,384 visits. An existing indivisible charge may
///     request one exact larger grant, bounded by the original single-operation allowance; charges are never
///     prepaid across several grants. The caller owns the complete-write deadline and cancellation token.
/// </remarks>
internal sealed class BlendNativePreparationBatches
{
    /// <summary>Ordinary finite work admitted between automatic scheduling handoffs.</summary>
    internal const int DefaultSliceWork = SceneSourcePoseBounds.MaximumWorkItems / 64;

    private readonly Channel<TaskCompletionSource<int>> _requests =
        Channel.CreateBounded<TaskCompletionSource<int>>(new BoundedChannelOptions(1)
        {
            SingleReader = true,
            SingleWriter = true,
            AllowSynchronousContinuations = false
        });

    private readonly int _sliceWork;
    private int _requested;

    private BlendNativePreparationBatches(int sliceWork, CancellationToken token)
    {
        _sliceWork = sliceWork;
        RemainingWork = sliceWork;
        Token = token;
    }

    /// <summary>The complete-operation token, also interrupting a suspended stack.</summary>
    internal CancellationToken Token { get; }

    /// <summary>Unspent work in the current finite grant; completed grants are never refunded.</summary>
    internal int RemainingWork { get; private set; }

    /// <summary>Admits one atomic charge, suspending before work if a fresh finite grant is necessary.</summary>
    internal void Charge(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Token.ThrowIfCancellationRequested();
        if (count > SceneSourcePoseBounds.MaximumWorkItems)
        {
            throw SceneBoundResourceFailure.Create("One native preparation operation exceeds its bounded work grant.");
        }

        if (count > RemainingWork)
        {
            _requested = Math.Max(_sliceWork, count);
            var grant = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!_requests.Writer.TryWrite(grant))
            {
                throw new InvalidOperationException("Native preparation has more than one suspended continuation.");
            }

            // Waiting retains this exact CLR stack, including stack scratch. Cancellation unwinds it once.
            RemainingWork = grant.Task.WaitAsync(Token).GetAwaiter().GetResult();
            Token.ThrowIfCancellationRequested();
        }

        RemainingWork -= count;
    }

    /// <summary>Automatically grants bounded slices and awaits the sole worker's retirement on every exit.</summary>
    /// <typeparam name="T">The complete prepared result; no partial result is returned at a handoff.</typeparam>
    /// <param name="prepare">The complete synchronous managed preparation, executed exactly once.</param>
    /// <param name="token">The caller's unchanged whole-write cancellation/deadline.</param>
    /// <param name="sliceWork">Ordinary scheduling allowance, bounded by one existing native operation.</param>
    /// <param name="beforeGrant">Optional internal scheduling observer; it cannot grant or prepay work.</param>
    internal static async Task<T> RunAsync<T>(Func<BlendNativePreparationBatches, T> prepare,
        CancellationToken token, int sliceWork = DefaultSliceWork,
        Func<int, CancellationToken, ValueTask>? beforeGrant = null)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentOutOfRangeException.ThrowIfLessThan(sliceWork, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sliceWork, SceneSourcePoseBounds.MaximumWorkItems);
        token.ThrowIfCancellationRequested();
        using var retirement = CancellationTokenSource.CreateLinkedTokenSource(token);
        var batches = new BlendNativePreparationBatches(sliceWork, retirement.Token);
        var worker = Task.Factory.StartNew(() =>
        {
            try
            {
                batches.Token.ThrowIfCancellationRequested();
                var result = prepare(batches);
                batches.Token.ThrowIfCancellationRequested();
                return result;
            }
            finally
            {
                batches._requests.Writer.TryComplete();
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Exception? driverFailure = null;
        try
        {
            await foreach (var request in batches._requests.Reader.ReadAllAsync(CancellationToken.None)
                               .ConfigureAwait(false))
            {
                // An already queued handoff can be read synchronously on a GUI caller's thread.
                // Schedule the grant on the thread pool even in that case.
                await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
                // Let cancellation unwind the worker and carry its diagnostic/retirement exception out.
                // A driver-created cancellation here could discard that original exception's Data.
                if (batches.Token.IsCancellationRequested)
                {
                    continue;
                }

                var grant = batches._requested;
                if (beforeGrant is not null)
                {
                    await beforeGrant(grant, batches.Token).ConfigureAwait(false);
                }

                if (batches.Token.IsCancellationRequested)
                {
                    continue;
                }

                request.SetResult(grant);
            }
        }
        catch (Exception failure)
        {
            driverFailure = failure;
        }

        Exception? cancellationFailure = null;
        if (driverFailure is not null && !worker.IsCompleted)
        {
            try
            {
                await retirement.CancelAsync().ConfigureAwait(false);
            }
            catch (Exception failure)
            {
                cancellationFailure = failure;
            }
        }

        // Join on every exit, including failed cancellation callbacks. Do not suppress a worker's
        // distinct failure or retained ownership data merely because the scheduling observer failed.
        T result = default!;
        Exception? workerFailure = null;
        try
        {
            result = await worker.ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            workerFailure = failure;
        }

        var terminalFailure = CombineFailures(driverFailure, cancellationFailure, workerFailure, token, batches.Token);
        if (terminalFailure is not null)
        {
            ExceptionDispatchInfo.Capture(terminalFailure).Throw();
        }

        return result;
    }

    /// <summary>Preserves terminal failures while keeping caller cancellation recognizable after the worker joins.</summary>
    private static Exception? CombineFailures(Exception? driver, Exception? cancellation, Exception? worker,
        CancellationToken callerToken, CancellationToken workerToken)
    {
        if (cancellation is null && callerToken.IsCancellationRequested &&
            driver is OperationCanceledException driverCanceled &&
            (driverCanceled.CancellationToken == callerToken || driverCanceled.CancellationToken == workerToken) &&
            worker is OperationCanceledException workerCanceled && workerCanceled.CancellationToken == workerToken)
        {
            // A canceled observer must not replace the unwound worker's ownership data. Keep both
            // original exceptions, including conflicting Data entries, under the caller-token result.
            var combined = new OperationCanceledException(workerCanceled.Message,
                new AggregateException(driverCanceled, workerCanceled), callerToken);
            CopyFailureData(workerCanceled, combined);
            CopyFailureData(driverCanceled, combined);
            return combined;
        }

        if (driver is not null && worker is OperationCanceledException canceled &&
            canceled.CancellationToken == workerToken && workerToken.IsCancellationRequested && worker.Data.Count == 0)
        {
            // This empty cancellation is the expected consequence of retiring the failed driver's worker.
            worker = null;
        }

        List<Exception> failures = [];
        foreach (var failure in new[] { driver, cancellation, worker })
        {
            if (failure is null || failures.Contains(failure))
            {
                continue;
            }

            if (callerToken.IsCancellationRequested && failure is OperationCanceledException operationCanceled &&
                operationCanceled.CancellationToken == workerToken)
            {
                var translated = new OperationCanceledException(failure.Message, failure, callerToken);
                CopyFailureData(failure, translated);
                failures.Add(translated);
            }
            else
            {
                failures.Add(failure);
            }
        }

        return failures.Count switch
        {
            0 => null,
            1 => failures[0],
            _ => new AggregateException("Native preparation and its retirement failed.", failures)
        };
    }

    /// <summary>Copies retained ownership without replacing another failure's entry with the same key.</summary>
    private static void CopyFailureData(Exception source, Exception destination)
    {
        foreach (System.Collections.DictionaryEntry entry in source.Data)
        {
            if (!destination.Data.Contains(entry.Key))
            {
                destination.Data[entry.Key] = entry.Value;
            }
        }
    }
}
