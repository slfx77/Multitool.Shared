using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies the order, discarding and aging of a ranked worker, and plain order without a rank.</summary>
public sealed class NewestFirstWorkerRankTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     A full ranked queue discards the worst-ranked waiting work first and then a newcomer that ranks below all of
    ///     it, so work in view is never discarded while other work waits; the work in view is then served by rank.
    /// </summary>
    /// <remarks>The rank is the request: 1 to 4 stand for tiles in view, 101 to 103 for kept-ready tiles.</remarks>
    [Fact]
    public async Task FullRankedQueueNeverDiscardsWorkInViewWhileOtherWorkWaits()
    {
        var discarded = new ConcurrentQueue<int>();
        var (served, _, _) = await ServeAsync(static item => item, 5, worker =>
        {
            Assert.True(worker.Enqueue(1));
            Assert.True(worker.Enqueue(2));
            Assert.True(worker.Enqueue(101));
            Assert.True(worker.Enqueue(102));
            Assert.Empty(discarded);

            Assert.True(worker.Enqueue(3));
            Assert.True(worker.Enqueue(4));
            // Accepted and discarded at once: every waiting request ranks before it.
            Assert.True(worker.Enqueue(103));
            Assert.Equal(4, worker.PendingCount);
            Assert.Equal([102, 101, 103], discarded.ToArray());
        }, 4, discarded.Enqueue);

        Assert.Equal([0, 1, 2, 3, 4], served);
    }

    /// <summary>A kept-ready request behind a long run of work in view is served on its first due aging turn.</summary>
    [Fact]
    public async Task KeptReadyWorkIsEventuallyServed()
    {
        const int keptReady = 1000;
        Assert.Equal(8, NewestFirstWorker<int>.AgingInterval);
        Assert.Equal(64, NewestFirstWorker<int>.AgingPatience);
        var (served, _, _) = await ServeAsync(static item => item, 102, worker =>
        {
            Assert.True(worker.Enqueue(keptReady));
            for (var item = 1; item <= 100; item++)
            {
                Assert.True(worker.Enqueue(item));
            }
        });

        // Turn 1 serves the held request, and every other request arrives during it. Turn 72 is the first multiple of
        // 8 on which the oldest request has waited more than 64 turns; turns 2 to 71 serve the best ranks, 1 to 70.
        int[] expected = [0, .. Enumerable.Range(1, 70), keptReady, .. Enumerable.Range(71, 30)];
        Assert.Equal(expected, served);
    }

    /// <summary>A worker without a rank keeps plain newest-first order, with no aging, past the patience.</summary>
    [Fact]
    public async Task WorkerWithoutRankKeepsPlainNewestFirstOrder()
    {
        var (served, failures, _) = await ServeAsync(null, 101, worker =>
        {
            for (var item = 1; item <= 100; item++)
            {
                Assert.True(worker.Enqueue(item));
            }
        });

        int[] expected = [0, .. Enumerable.Range(1, 100).Select(static item => 101 - item)];
        Assert.Equal(expected, served);
        Assert.Equal(0, failures);
    }

    /// <summary>A throwing rank is recorded on each read and ranks its request last; the queue goes on.</summary>
    [Fact]
    public async Task ThrowingRankIsRecordedAndServedLast()
    {
        var (served, failures, lastError) = await ServeAsync(
            static item => item == 1 ? throw new InvalidOperationException("rank") : item, 4, worker =>
            {
                Assert.True(worker.Enqueue(1));
                Assert.True(worker.Enqueue(2));
                Assert.True(worker.Enqueue(3));
            });

        Assert.Equal([0, 2, 3, 1], served);
        // Read once on each of the three turns it waited through: two that chose another request, then its own.
        Assert.Equal(3, failures);
        Assert.Equal("rank", lastError);
    }

    /// <summary>Holds the worker in request 0 while the scenario queues more, then records the service order.</summary>
    /// <param name="rank">The worker's rank, or null for plain newest-first order.</param>
    /// <param name="count">The number of requests expected to be served, including the held request 0.</param>
    /// <param name="whileHeld">Queues the scenario's requests while request 0 holds the worker.</param>
    /// <param name="capacity">The worker's limit of waiting requests.</param>
    /// <param name="discard">Observes requests discarded before processing.</param>
    /// <returns>The service order and the worker's recorded callback failures.</returns>
    private static async Task<(int[] Served, long Failures, string? LastError)> ServeAsync(Func<int, long>? rank,
        int count, Action<NewestFirstWorker<int>> whileHeld, int capacity = 256, Action<int>? discard = null)
    {
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var served = new ConcurrentQueue<int>();
        await using var worker = new NewestFirstWorker<int>((item, token) =>
        {
            if (item == 0)
            {
                entered.TrySetResult();
                if (!release.Wait(WaitLimit, token))
                {
                    throw new TimeoutException("The fixture did not release the held request.");
                }
            }

            served.Enqueue(item);
            if (served.Count == count)
            {
                finished.TrySetResult();
            }
        }, capacity, discard, rank);
        Assert.True(worker.Enqueue(0));
        await entered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        try
        {
            whileHeld(worker);
        }
        finally
        {
            // Release the held request even when a scenario assertion fails.
            release.Set();
        }

        await finished.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        return (served.ToArray(), worker.Failures, worker.LastError);
    }
}
