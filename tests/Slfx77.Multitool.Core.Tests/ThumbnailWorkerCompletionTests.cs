using System.Threading.Tasks.Sources;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the worker's ownership of a source-backed callback that finishes after dequeue.</summary>
public sealed class ThumbnailWorkerCompletionTests
{
    /// <summary>Retiring a session must keep the decoder alive until the pending operation has been consumed once.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetirementWaitsForPendingCallback(bool dedicatedThread)
    {
        var work = new PendingWork();
        var session = new ThumbnailSession<int>(static (_, _, _) => default,
            (_, _) => work.Operation, dedicatedThread, CancellationToken.None, 2, 256, null);
        Task? retirement = null;
        try
        {
            Assert.True(session.Enqueue(new ThumbnailCacheTestItem { Reference = 1, DisplayName = "pending" }));
            var registered = await work.Observed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.True(registered, "The callback was consumed before it registered for completion.");
            retirement = session.DisposeAsync().AsTask();
            Assert.False(retirement.IsCompleted);
            Assert.Equal(0, work.Consumptions);
        }
        finally
        {
            work.Complete();
            await (retirement ?? session.DisposeAsync().AsTask()).WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
        }

        Assert.Equal(1, work.Consumptions);
    }

    private sealed class PendingWork : IValueTaskSource
    {
        private ManualResetValueTaskSourceCore<bool> _completion = new() { RunContinuationsAsynchronously = true };
        private int _consumptions;

        internal TaskCompletionSource<bool> Observed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal ValueTask Operation => new(this, _completion.Version);
        internal int Consumptions => Volatile.Read(ref _consumptions);

        internal void Complete() => _completion.SetResult(true);

        ValueTaskSourceStatus IValueTaskSource.GetStatus(short token) => _completion.GetStatus(token);

        void IValueTaskSource.OnCompleted(Action<object?> continuation, object? state, short token,
            ValueTaskSourceOnCompletedFlags flags)
        {
            _completion.OnCompleted(continuation, state, token, flags);
            Observed.TrySetResult(true);
        }

        void IValueTaskSource.GetResult(short token)
        {
            Interlocked.Increment(ref _consumptions);
            Observed.TrySetResult(false);
            _completion.GetResult(token);
        }
    }
}
