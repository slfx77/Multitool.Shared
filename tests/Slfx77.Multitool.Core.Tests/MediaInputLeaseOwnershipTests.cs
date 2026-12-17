// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exclusive optional-input ownership without exposing or separately retiring an extra root.</summary>
public sealed class MediaInputLeaseOwnershipTests
{
    /// <summary>Construction borrows no cleanup time, and repeated release joins the same unfinished original resource.</summary>
    /// <returns>Completion after the actual asynchronous source cleanup finishes once.</returns>
    [Fact]
    public async Task OwnedInputRetiresOnlyWhenItsLeaseIsReleasedAndSharesActiveCleanup()
    {
        var history = new List<string>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var input = new MediaInputLeaseTestResource("input", history, _ =>
        {
            entered.TrySetResult();
            return new ValueTask(release.Task);
        });
        var lease = MediaInputLease.Own(input);
        Assert.Equal(0, input.Calls);
        Assert.Empty(history);
        var first = BeginDisposal(lease);
        try
        {
            Assert.False(first.IsCompleted);
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(1, input.Calls);
            Assert.Same(first, BeginDisposal(lease));
        }
        finally
        {
            release.TrySetResult();
        }

        await first.WaitAsync(TestContext.Current.CancellationToken);
        await BeginDisposal(lease);
        Assert.Equal(1, input.Calls);
    }

    /// <summary>A failed final-reference release retries only the unfinished stage and preserves its original exception.</summary>
    /// <returns>Completion after source-last cleanup resumes without redoing a successfully released prerequisite.</returns>
    [Fact]
    public async Task OwnedInputRetriesFailedStageWithoutRepeatingReleasedPrerequisites()
    {
        var history = new List<string>();
        var failure = new IOException("The original source is still in use.");
        var before = new MediaInputLeaseTestResource("before", history);
        var blocked = new MediaInputLeaseTestResource("blocked", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var after = new MediaInputLeaseTestResource("after", history);
        var input = new MediaInputOwner(before, blocked, after);
        var lease = MediaInputLease.Own(input);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => BeginDisposal(lease)));
        Assert.Equal(1, before.Calls);
        Assert.Equal(1, blocked.Calls);
        Assert.Equal(0, after.Calls);
        await BeginDisposal(lease);
        await BeginDisposal(lease);
        Assert.Equal(1, before.Calls);
        Assert.Equal(2, blocked.Calls);
        Assert.Equal(1, after.Calls);
        Assert.Equal(4, history.Count);
        Assert.Equal("before", history[0]);
        Assert.Equal("blocked", history[1]);
        Assert.Equal("blocked", history[2]);
        Assert.Equal("after", history[3]);
    }

    /// <summary>Optional borrowed inputs have independent lifetime and cannot release another owned source.</summary>
    /// <returns>Completion after both empty leases and a separate original source are explicitly retired.</returns>
    [Fact]
    public async Task EmptyBorrowedLeasesRemainIndependentOfOtherOwnedInputs()
    {
        var history = new List<string>();
        var input = new MediaInputLeaseTestResource("input", history);
        var first = MediaInputLease.Own();
        var second = MediaInputLease.Own();
        var owned = MediaInputLease.Own(input);
        Assert.NotSame(first, second);
        await BeginDisposal(first);
        await BeginDisposal(second);
        await BeginDisposal(first);
        Assert.Equal(0, input.Calls);
        await BeginDisposal(owned);
        Assert.Equal(1, input.Calls);
    }

    /// <summary>Converts one fresh disposal attempt to a task without consuming the returned value task again.</summary>
    /// <param name="owner">The original owner whose current or retried retirement attempt is requested.</param>
    /// <returns>The same underlying task when repeated requests join an active retirement attempt.</returns>
    private static Task BeginDisposal(MediaInputLease owner)
    {
        return owner.DisposeAsync().AsTask();
    }
}
