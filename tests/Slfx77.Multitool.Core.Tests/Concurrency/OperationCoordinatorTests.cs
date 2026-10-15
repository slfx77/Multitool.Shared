using Slfx77.Multitool.Core.Concurrency;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Concurrency;

/// <summary>Checks the extracted coordinator's generation, cancellation and caller-completed token lifetime.</summary>
public sealed class OperationCoordinatorTests
{
    /// <summary>A replacement rejects all late predecessor mutations while preserving its own terminal update.</summary>
    [Fact]
    public void ReplacementRejectsLatePredecessorProgressStatusAndEnd()
    {
        using var coordinator = new OperationCoordinator();
        var mutations = new List<string>();
        var first = coordinator.Begin();

        Assert.True(first.TryApply(() => mutations.Add("A start")));

        var replacement = coordinator.Begin();

        Assert.True(first.Token.IsCancellationRequested);
        Assert.False(first.TryApply(() => mutations.Add("A late progress")));
        Assert.False(first.TryApply(() => mutations.Add("A late status")));
        Assert.False(first.Complete(() => mutations.Add("A late end")));

        Assert.True(replacement.TryApply(() => mutations.Add("B progress")));
        Assert.True(replacement.Complete(() => mutations.Add("B end")));
        Assert.Equal(["A start", "B progress", "B end"], mutations);
    }

    /// <summary>A superseded lease keeps token access and late registration available until its caller completes it.</summary>
    [Fact]
    public void SupersededOperationCanStillReadAndRegisterItsTokenUntilCompletion()
    {
        using var coordinator = new OperationCoordinator();
        var first = coordinator.Begin();
        var replacement = coordinator.Begin();

        CancellationToken lateToken = CancellationToken.None;
        var accessException = Record.Exception(() => lateToken = first.Token);

        Assert.Null(accessException);
        Assert.True(lateToken.IsCancellationRequested);

        var callbackCount = 0;
        var registrationException = Record.Exception(() =>
        {
            using var registration = lateToken.Register(() => callbackCount++);
        });

        Assert.Null(registrationException);
        Assert.Equal(1, callbackCount);
        Assert.False(first.Complete());
        Assert.Throws<ObjectDisposedException>(() => _ = first.Token);
        Assert.True(replacement.Complete());
    }

    /// <summary>A completed current lease rejects later queued progress and status mutations.</summary>
    [Fact]
    public void CompletedLatestOperationRejectsQueuedMutation()
    {
        using var coordinator = new OperationCoordinator();
        var mutations = new List<string>();
        var operation = coordinator.Begin();

        Assert.True(operation.Complete(() => mutations.Add("end")));
        Assert.False(operation.TryApply(() => mutations.Add("late progress")));
        Assert.False(operation.TryApply(() => mutations.Add("late status")));
        Assert.Equal(["end"], mutations);
    }

    /// <summary>Canceling the current operation targets only the newest lease without changing predecessor completion.</summary>
    [Fact]
    public void CancelCurrentTargetsOnlyNewestActiveOperation()
    {
        using var coordinator = new OperationCoordinator();
        var firstCancellationCount = 0;
        var replacementCancellationCount = 0;
        var first = coordinator.Begin();
        using var firstRegistration = first.Token.Register(() => firstCancellationCount++);
        var replacement = coordinator.Begin();
        using var replacementRegistration = replacement.Token.Register(() => replacementCancellationCount++);

        var cancelled = coordinator.CancelCurrent();

        Assert.Same(replacement, cancelled);
        Assert.Equal(1, firstCancellationCount);
        Assert.Equal(1, replacementCancellationCount);
        Assert.True(first.Token.IsCancellationRequested);
        Assert.True(replacement.Token.IsCancellationRequested);
        Assert.False(first.Complete());
        Assert.True(replacement.Complete());
    }

    /// <summary>Accepted cancellation intent rejects successful terminal mutations while still permitting cancel status.</summary>
    [Fact]
    public void AcceptedCancellationIntentBlocksSuccessfulTerminalMutation()
    {
        using var coordinator = new OperationCoordinator();
        var operation = coordinator.Begin();
        var mutations = new List<string>();

        Assert.True(operation.TryApplyUnlessCancellationRequested(() => mutations.Add("before cancel")));
        Assert.Same(operation, coordinator.CancelCurrent());
        Assert.True(operation.CancellationRequested);
        Assert.False(operation.TryApplyUnlessCancellationRequested(() => mutations.Add("success after cancel")));
        Assert.True(operation.TryApply(() => mutations.Add("cancel status")));

        Assert.Equal(["before cancel", "cancel status"], mutations);
        Assert.True(operation.Complete());
    }

    /// <summary>A failed predecessor cancellation releases the replacement that Begin could not return.</summary>
    [Fact]
    public void FailedReplacementAdmissionReleasesItsUnreturnedLease()
    {
        using var coordinator = new OperationCoordinator();
        var first = coordinator.Begin();
        OperationCoordinator.OperationLease? unreturned = null;
        var failure = new IOException("Cancellation callback failed.");
        using var registration = first.Token.Register(() =>
        {
            unreturned = coordinator.CancelCurrent();
            throw failure;
        });

        var error = Assert.Throws<AggregateException>(() => coordinator.Begin());

        Assert.Same(failure, Assert.Single(error.InnerExceptions));
        Assert.NotNull(unreturned);
        Assert.Throws<ObjectDisposedException>(() => _ = unreturned.Token);
        Assert.Null(coordinator.CancelCurrent());
        Assert.False(first.Complete());
    }

    /// <summary>Failure cleanup releases its unreturned lease while preserving a callback's newer replacement.</summary>
    [Fact]
    public void FailedReplacementAdmissionPreservesReentrantSuccessor()
    {
        using var coordinator = new OperationCoordinator();
        var first = coordinator.Begin();
        OperationCoordinator.OperationLease? unreturned = null;
        OperationCoordinator.OperationLease? successor = null;
        var failure = new IOException("Cancellation callback failed after replacement.");
        using var registration = first.Token.Register(() =>
        {
            unreturned = coordinator.CancelCurrent();
            successor = coordinator.Begin();
            throw failure;
        });

        var error = Assert.Throws<AggregateException>(() => coordinator.Begin());

        Assert.Same(failure, Assert.Single(error.InnerExceptions));
        Assert.NotNull(unreturned);
        Assert.NotNull(successor);
        Assert.Throws<ObjectDisposedException>(() => _ = unreturned.Token);
        var mutations = 0;
        Assert.True(successor.TryApply(() => mutations++));
        Assert.Equal(1, mutations);
        Assert.False(first.Complete());
        Assert.True(successor.Complete());
    }
}
