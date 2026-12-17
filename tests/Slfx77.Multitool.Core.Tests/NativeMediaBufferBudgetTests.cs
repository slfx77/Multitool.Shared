using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises the native bridge's actual count and byte backpressure without a media player.</summary>
public sealed class NativeMediaBufferBudgetTests
{
    /// <summary>A producer needs both a free sample slot and enough bytes, independent of another smaller waiter.</summary>
    [Fact]
    public async Task AdmissionEnforcesSampleCountAndRetainedBytesTogether()
    {
        var token = TestContext.Current.CancellationToken;
        var budget = new NativeMediaBufferBudget(2, 10);
        using var six = await budget.AcquireAsync(6, token);
        var fivePending = budget.AcquireAsync(5, token).AsTask();
        Assert.False(fivePending.IsCompleted);
        using var four = await budget.AcquireAsync(4, token);
        var onePending = budget.AcquireAsync(1, token).AsTask();
        Assert.False(onePending.IsCompleted);

        four.Dispose();
        using var one = await onePending.WaitAsync(TimeSpan.FromSeconds(5), token);
        Assert.False(fivePending.IsCompleted);
        one.Dispose();
        six.Dispose();
        using var five = await fivePending.WaitAsync(TimeSpan.FromSeconds(5), token);
        using var remaining = await budget.AcquireAsync(5, token);
    }

    /// <summary>Canceling a queued request consumes neither bytes nor a sample slot after capacity becomes available.</summary>
    [Fact]
    public async Task CancelingQueuedAdmissionDoesNotLeakCapacity()
    {
        var token = TestContext.Current.CancellationToken;
        var budget = new NativeMediaBufferBudget(1, 8);
        using var held = await budget.AcquireAsync(8, token);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var obsolete = budget.AcquireAsync(8, canceled.Token).AsTask();
        Assert.False(obsolete.IsCompleted);
        await canceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => obsolete);

        var current = budget.AcquireAsync(8, token).AsTask();
        Assert.False(current.IsCompleted);
        held.Dispose();
        using var admitted = await current.WaitAsync(TimeSpan.FromSeconds(5), token);
    }

    /// <summary>A released reservation wakes its successor once; repeated release cannot create extra count or bytes.</summary>
    [Fact]
    public async Task RepeatedReleaseCannotOverAdmitWaitingSamples()
    {
        var token = TestContext.Current.CancellationToken;
        var budget = new NativeMediaBufferBudget(1, 8);
        using var first = await budget.AcquireAsync(8, token);
        var secondPending = budget.AcquireAsync(8, token).AsTask();
        first.Dispose();
        using var second = await secondPending.WaitAsync(TimeSpan.FromSeconds(5), token);
        first.Dispose();
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var thirdPending = budget.AcquireAsync(1, canceled.Token).AsTask();
        Assert.False(thirdPending.IsCompleted);
        second.Dispose();
        using var third = await thirdPending.WaitAsync(TimeSpan.FromSeconds(5), token);
        second.Dispose();
        var fourthPending = budget.AcquireAsync(1, canceled.Token).AsTask();
        Assert.False(fourthPending.IsCompleted);
        await canceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fourthPending);
    }

    /// <summary>An impossible sample fails immediately and leaves full capacity available for a valid sample.</summary>
    [Fact]
    public async Task OversizedSampleFailsWithoutWaitingOrReserving()
    {
        var token = TestContext.Current.CancellationToken;
        var budget = new NativeMediaBufferBudget(1, 8);
        await Assert.ThrowsAsync<InvalidDataException>(() => budget.AcquireAsync(9, token).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => budget.AcquireAsync(0, token).AsTask());
        using var admitted = await budget.AcquireAsync(8, token);
    }
}
