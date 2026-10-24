using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks request-owned input retirement using actual inputs, ordered media owners and final leases.</summary>
public sealed class NativeSceneInputRetirementTests
{
    /// <summary>Returned-result cleanup transfers to the typed scene holder, without a second retry by preparation.</summary>
    [Fact]
    public async Task StaleResultHandoffRetriesEachInputOnlyOncePerExplicitRetirement()
    {
        var history = new List<string>();
        var failure = new IOException("Prepared input remains busy.");
        var prerequisite = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt <= 2 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var source = new NativeSceneInputRetryOwner("source", history);
        var input = Input(new MediaInputOwner(prerequisite, source));
        input.Claim();
        var retirement = new NativeSceneInputRetirement();
        var preparation = new OwnedPreparation<NativeSceneInputRetryOwner>((_, error) => retirement.Retain(error));
        // PreparedScene uses this exact claimant release, which is portable independently of its sample/image work.
        var result = new NativeSceneInputRetryOwner("result", history, _ => input.ReleaseAsync());
        var returned = new TaskCompletionSource<NativeSceneInputRetryOwner>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = preparation.RunAsync(_ => returned.Task, _ => throw new InvalidOperationException("Must not adopt."),
            TestContext.Current.CancellationToken);
        var drainage = preparation.DisposeAsync().AsTask();
        returned.SetResult(result);
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => pending);
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => drainage));
        Assert.Same(original, Assert.Single(retirement.SnapshotFailures()));
        Assert.Equal(1, prerequisite.Calls);

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        Assert.Equal(2, prerequisite.Calls);
        Assert.Equal(0, source.Calls);
        Assert.True(retirement.HasPendingInputs);
        Assert.Same(drainage, preparation.DisposeAsync().AsTask());
        Assert.Equal(1, result.Calls);
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        Assert.Equal(3, prerequisite.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Equal(1, result.Calls);
        Assert.False(retirement.HasPendingInputs);
        Assert.True(NativeSceneInputRetirement.IsResolvedFailure(original));
    }

    /// <summary>Either missing lifecycle proof refuses input release before any retry can reach its owner.</summary>
    /// <param name="preparationDrained">Whether the caller proves complete preparation drainage.</param>
    /// <param name="nativeRetired">Whether the caller proves complete native retirement.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task MissingRetirementProofRefusesWithoutInvokingInput(bool preparationDrained, bool nativeRetired)
    {
        var history = new List<string>();
        var failure = new IOException("The prepared input is still busy.");
        var prepared = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var input = Input(new MediaInputOwner(prepared));
        var original = await InitialFailureAsync(input);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            retirement.ReleasePendingAsync(preparationDrained, nativeRetired));

        Assert.Equal(1, prepared.Calls);
        Assert.Equal(1, retirement.FailureCount);
        Assert.True(retirement.HasPendingInputs);
        Assert.True(retirement.Contains(input));
        Assert.Same(original, Assert.Single(retirement.SnapshotFailures()));
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        Assert.Equal(2, prepared.Calls);
        Assert.False(retirement.HasPendingInputs);
    }

    /// <summary>Repeated typed failures and nested aggregates retain one exact input and perform one retry per attempt.</summary>
    [Fact]
    public async Task DuplicateTypedAndAggregateRegistrationRetainsOneInput()
    {
        var history = new List<string>();
        var failure = new IOException("Prepared input close failed.");
        var prepared = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var input = Input(new MediaInputOwner(prepared));
        var original = await InitialFailureAsync(input);
        var replacement = new NativeSceneCleanupException(input, original);
        var aggregate = new AggregateException(original, new AggregateException(original, replacement));
        var retirement = new NativeSceneInputRetirement();
        var registrations = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            retirement.Retain(aggregate), TestContext.Current.CancellationToken));
        await Task.WhenAll(registrations);
        retirement.Retain(replacement);

        Assert.Equal(1, retirement.FailureCount);
        Assert.Same(replacement, Assert.Single(retirement.SnapshotFailures()));
        Assert.Equal(1, prepared.Calls);
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.Equal(2, prepared.Calls);
        Assert.Equal(0, retirement.FailureCount);
        Assert.False(retirement.Contains(input));
        Assert.Empty(retirement.SnapshotFailures());
        Assert.Same(failure, original.CleanupFailure);
    }

    /// <summary>Earlier preparation context remains diagnostic until the exact input actually drains, then clears with its wrapper.</summary>
    [Fact]
    public async Task PreparationWrapperClearsOnlyAfterActualInputRelease()
    {
        var token = TestContext.Current.CancellationToken;
        var history = new List<string>();
        var failure = new IOException("The source release failed.");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var prepared = new NativeSceneInputRetryOwner("prepared", history, attempt =>
        {
            if (attempt == 1) return ValueTask.FromException(failure);
            entered.SetResult();
            return new ValueTask(drain.Task);
        });
        var source = new NativeSceneInputRetryOwner("source", history);
        var input = Input(new MediaInputOwner(prepared, source));
        var original = await InitialFailureAsync(input);
        var preparation = new InvalidDataException("Preparation failed before cleanup.");
        var wrapper = new NativeSceneCleanupException(input, original, preparation);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(wrapper);
        var pending = retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        try
        {
            await entered.Task.WaitAsync(token);
            Assert.False(pending.IsCompleted);
            Assert.Equal(1, retirement.FailureCount);
            Assert.Same(wrapper, Assert.Single(retirement.SnapshotFailures()));
            Assert.True(retirement.Contains(input));
            Assert.Same(preparation, wrapper.PreparationFailure);
            Assert.Equal(0, source.Calls);
        }
        finally
        {
            drain.TrySetResult();
        }
        await pending.WaitAsync(token);

        Assert.Equal(0, retirement.FailureCount);
        Assert.False(retirement.HasPendingInputs);
        Assert.Empty(retirement.SnapshotFailures());
        Assert.Equal(1, source.Calls);
        Assert.Null(input.RetainedSourceOwner);
    }

    /// <summary>A failed helper attempt retains the input while later retry resumes only unfinished prerequisites before its source.</summary>
    [Fact]
    public async Task OrderedRetryPreservesSuccessfulStagesAndReleasesSourceLast()
    {
        var history = new List<string>();
        var failure = new IOException("The prepared input has not drained.");
        var decoder = new NativeSceneInputRetryOwner("decoder", history);
        var prepared = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt <= 2 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var source = new NativeSceneInputRetryOwner("source", history);
        var input = Input(new MediaInputOwner(decoder, prepared, source));
        var original = await InitialFailureAsync(input);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.Equal(1, retirement.FailureCount);
        Assert.True(retirement.Contains(input));
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(2, prepared.Calls);
        Assert.Equal(0, source.Calls);
        var repeated = Assert.IsType<NativeSceneCleanupException>(Assert.Single(retirement.SnapshotFailures()));
        Assert.Same(input, repeated.FailedInput);
        Assert.Same(failure, repeated.CleanupFailure);
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.Equal(["decoder", "prepared", "prepared", "prepared", "source"], history);
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Equal(0, retirement.FailureCount);
        Assert.Null(input.RetainedSourceOwner);
        Assert.Same(failure, original.CleanupFailure);
    }

    /// <summary>The input's final media lease retains retry authority while previously released root and sibling references remain inert.</summary>
    [Fact]
    public async Task FinalLeaseAuthorityIsPreservedAcrossHelperRetry()
    {
        var history = new List<string>();
        var failure = new IOException("The final lease retains its prepared input.");
        var prepared = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var source = new NativeSceneInputRetryOwner("source", history);
        var owner = new MediaInputOwner(prepared, source);
        var priorLease = owner.AcquireLease();
        var finalLease = owner.AcquireLease();
        var input = Input(finalLease);
        await owner.DisposeAsync();
        await priorLease.DisposeAsync();
        var original = await InitialFailureAsync(input);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);
        await owner.DisposeAsync();
        await priorLease.DisposeAsync();
        await input.DisposeAsync();
        Assert.Equal(1, prepared.Calls);
        Assert.Equal(0, source.Calls);

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        await owner.DisposeAsync();
        await priorLease.DisposeAsync();

        Assert.Equal(["prepared", "prepared", "source"], history);
        Assert.Equal(2, prepared.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Null(input.RetainedSourceOwner);
        Assert.Equal(0, retirement.FailureCount);
        Assert.Same(finalLease, original.SourceOwner);
        Assert.Throws<ObjectDisposedException>(() => owner.AcquireLease());
    }

    /// <summary>Input recovery cannot erase unrelated leaves, empty aggregates or ordinary wrappers around an input failure.</summary>
    [Fact]
    public async Task MixedFailuresKeepUnmappedBlockersAfterMappedInputRecovers()
    {
        var history = new List<string>();
        var failure = new IOException("The input remains retained.");
        var prepared = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var input = Input(new MediaInputOwner(prepared));
        var original = await InitialFailureAsync(input);
        var unrelated = new IOException("Native retirement failed independently.");
        var empty = new AggregateException();
        var opaque = new InvalidOperationException("Ordinary wrapper is not an input retirement contract.", original);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(new AggregateException(original, new AggregateException(original, unrelated), empty, opaque));
        retirement.Retain(unrelated);
        Assert.Equal(4, retirement.FailureCount);
        var snapshot = retirement.SnapshotFailures();
        snapshot[0] = new IOException("An external snapshot cannot alter the registry.");

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.False(retirement.HasPendingInputs);
        Assert.False(retirement.Contains(input));
        Assert.Equal(3, retirement.FailureCount);
        var blockers = retirement.SnapshotFailures();
        Assert.Contains(unrelated, blockers);
        Assert.Contains(empty, blockers);
        Assert.Contains(opaque, blockers);
        Assert.DoesNotContain(original, blockers);
        Assert.Equal(2, prepared.Calls);
    }

    /// <summary>Neither arbitrary owners nor unclaimed public inputs gain retry authority from helper retention.</summary>
    /// <param name="unclaimedMediaOwner">Whether public unclaimed disposal failed on an otherwise retryable media owner.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnersWithoutClaimantRetryAuthorityKeepExactFailure(bool unclaimedMediaOwner)
    {
        var history = new List<string>();
        var failure = new IOException("This input has no claimant-authorized source retry.");
        var prerequisite = new NativeSceneInputRetryOwner("source", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        IAsyncDisposable owner = unclaimedMediaOwner ? new MediaInputOwner(prerequisite) : prerequisite;
        var input = Input(owner);
        var original = unclaimedMediaOwner
            ? await Assert.ThrowsAsync<NativeSceneCleanupException>(async () => await input.DisposeAsync())
            : await InitialFailureAsync(input);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.Equal(1, prerequisite.Calls);
        Assert.Equal(["source"], history);
        Assert.True(retirement.Contains(input));
        Assert.Equal(1, retirement.FailureCount);
        Assert.Same(original, Assert.Single(retirement.SnapshotFailures()));
        Assert.Same(failure, original.CleanupFailure);
        Assert.Same(owner, input.RetainedSourceOwner);
        if (unclaimedMediaOwner)
        {
            Assert.Same(original,
                await Assert.ThrowsAsync<NativeSceneCleanupException>(async () => await input.DisposeAsync()));
            Assert.Equal(1, prerequisite.Calls);
        }
    }

    /// <summary>One unrecovered input does not prevent a different captured input from draining in the same helper attempt.</summary>
    [Fact]
    public async Task EveryRetainedInputIsAttemptedOnceWithoutShortCircuiting()
    {
        var history = new List<string>();
        var firstFailure = new IOException("The first input needs another retry.");
        var secondFailure = new IOException("The second input can now recover.");
        var firstOwner = new NativeSceneInputRetryOwner("first", history,
            attempt => attempt <= 2 ? ValueTask.FromException(firstFailure) : ValueTask.CompletedTask);
        var secondOwner = new NativeSceneInputRetryOwner("second", history,
            attempt => attempt == 1 ? ValueTask.FromException(secondFailure) : ValueTask.CompletedTask);
        var first = Input(new MediaInputOwner(firstOwner));
        var second = Input(new MediaInputOwner(secondOwner));
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(await InitialFailureAsync(first));
        retirement.Retain(await InitialFailureAsync(second));

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.Equal(2, firstOwner.Calls);
        Assert.Equal(2, secondOwner.Calls);
        Assert.True(retirement.Contains(first));
        Assert.False(retirement.Contains(second));
        Assert.Equal(1, retirement.FailureCount);
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        Assert.Equal(3, firstOwner.Calls);
        Assert.Equal(2, secondOwner.Calls);
        Assert.Equal(0, retirement.FailureCount);
    }

    /// <summary>Successful authorized release resolves the old wrapper without changing its original faulted task or error.</summary>
    [Fact]
    public async Task ResolvedClassificationPreservesOriginalFaultedTaskAndFailure()
    {
        var history = new List<string>();
        var failure = new IOException("Original source cleanup failed.");
        var prerequisite = new NativeSceneInputRetryOwner("source", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var input = Input(new MediaInputOwner(prerequisite));
        Assert.False(input.IsSourceReleaseComplete);
        input.Claim();
        var originalAttempt = ObserveClaimantReleaseAsync(input);
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => originalAttempt);
        Assert.False(input.IsSourceReleaseComplete);
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(original));
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.True(input.IsSourceReleaseComplete);
        Assert.True(NativeSceneInputRetirement.IsResolvedFailure(original));
        Assert.True(originalAttempt.IsFaulted);
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => originalAttempt));
        Assert.Same(failure, original.CleanupFailure);
        Assert.Equal(2, prerequisite.Calls);
    }

    /// <summary>A historical cleanup failure remains unresolved until the paused retry's actual source release completes.</summary>
    [Fact]
    public async Task PausedSourceRetryCannotBeClassifiedAsResolvedEarly()
    {
        var token = TestContext.Current.CancellationToken;
        var history = new List<string>();
        var failure = new IOException("Source retirement is pending.");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new NativeSceneInputRetryOwner("source", history, attempt =>
        {
            if (attempt == 1) return ValueTask.FromException(failure);
            entered.SetResult();
            return new ValueTask(drain.Task);
        });
        var input = Input(new MediaInputOwner(source));
        var original = await InitialFailureAsync(input);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);
        var pending = retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        try
        {
            await entered.Task.WaitAsync(token);
            Assert.False(pending.IsCompleted);
            Assert.False(input.IsSourceReleaseComplete);
            Assert.False(NativeSceneInputRetirement.IsResolvedFailure(original));
            Assert.True(retirement.Contains(input));
        }
        finally
        {
            drain.TrySetResult();
        }
        await pending.WaitAsync(token);

        Assert.True(input.IsSourceReleaseComplete);
        Assert.True(NativeSceneInputRetirement.IsResolvedFailure(original));
        Assert.Equal(2, source.Calls);
    }

    /// <summary>A nested aggregate of exact input failures resolves only after every distinct input actually completes release.</summary>
    [Fact]
    public async Task AggregateClassificationWaitsForEveryExactInput()
    {
        var history = new List<string>();
        var firstOwner = new NativeSceneInputRetryOwner("first", history,
            attempt => attempt == 1 ? ValueTask.FromException(new IOException("First release failed.")) : ValueTask.CompletedTask);
        var secondOwner = new NativeSceneInputRetryOwner("second", history,
            attempt => attempt == 1 ? ValueTask.FromException(new IOException("Second release failed.")) : ValueTask.CompletedTask);
        var first = Input(new MediaInputOwner(firstOwner));
        var second = Input(new MediaInputOwner(secondOwner));
        var firstFailure = await InitialFailureAsync(first);
        var secondFailure = await InitialFailureAsync(second);
        var aggregate = new AggregateException(firstFailure, new AggregateException(secondFailure, firstFailure));
        var firstRetirement = new NativeSceneInputRetirement();
        var secondRetirement = new NativeSceneInputRetirement();
        firstRetirement.Retain(firstFailure);
        secondRetirement.Retain(secondFailure);
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(aggregate));

        await firstRetirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.True(NativeSceneInputRetirement.IsResolvedFailure(firstFailure));
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(secondFailure));
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(aggregate));
        await secondRetirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        Assert.True(NativeSceneInputRetirement.IsResolvedFailure(aggregate));
        Assert.Equal(2, firstOwner.Calls);
        Assert.Equal(2, secondOwner.Calls);
    }

    /// <summary>Resolved input identity cannot classify mixed, empty, ordinary or canceled errors as successful source cleanup.</summary>
    [Fact]
    public async Task UnrelatedAndOpaqueErrorsRemainUnresolvedAfterInputRecovery()
    {
        var history = new List<string>();
        var owner = new NativeSceneInputRetryOwner("source", history,
            attempt => attempt == 1 ? ValueTask.FromException(new IOException("Source release failed.")) : ValueTask.CompletedTask);
        var input = Input(new MediaInputOwner(owner));
        var original = await InitialFailureAsync(input);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);
        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);
        Assert.True(NativeSceneInputRetirement.IsResolvedFailure(original));
        var unrelated = new IOException("An independent native cleanup failure remains.");
        var empty = new AggregateException();
        Exception[] unknown =
        [
            unrelated,
            empty,
            new AggregateException(original, unrelated),
            new InvalidOperationException("Ordinary wrapper", original),
            new OperationCanceledException(),
            new AggregateException(new AggregateException(original), empty)
        ];

        Assert.All(unknown, failure => Assert.False(NativeSceneInputRetirement.IsResolvedFailure(failure)));
        Assert.Throws<ArgumentNullException>(() => NativeSceneInputRetirement.IsResolvedFailure(null!));
        Assert.Equal(2, owner.Calls);
    }

    /// <summary>Preparation context inside the typed wrapper does not become an independent source-release obligation.</summary>
    /// <param name="canceledPreparation">Whether the earlier diagnostic is cancellation rather than malformed preparation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TypedPreparationContextResolvesWithItsExactInput(bool canceledPreparation)
    {
        var history = new List<string>();
        var owner = new NativeSceneInputRetryOwner("source", history,
            attempt => attempt == 1 ? ValueTask.FromException(new IOException("Source release failed.")) : ValueTask.CompletedTask);
        var input = Input(new MediaInputOwner(owner));
        var original = await InitialFailureAsync(input);
        Exception preparation = canceledPreparation
            ? new OperationCanceledException("Preparation was canceled.")
            : new InvalidDataException("Preparation did not complete.");
        var contextual = new NativeSceneCleanupException(input, original, preparation);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(contextual);
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(contextual));
        Assert.Equal(1, retirement.FailureCount);

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.True(NativeSceneInputRetirement.IsResolvedFailure(contextual));
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(contextual.InnerException!));
        Assert.Same(preparation, contextual.PreparationFailure);
        Assert.Same(original.CleanupFailure, contextual.CleanupFailure);
        Assert.Equal(0, retirement.FailureCount);
    }

    /// <summary>Classification cannot manufacture completion or retry authority for arbitrary owners or public unclaimed inputs.</summary>
    /// <param name="unclaimedMediaOwner">Whether an otherwise retryable owner failed through public unclaimed disposal.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnersWithoutRetryAuthorityCannotBecomeResolved(bool unclaimedMediaOwner)
    {
        var history = new List<string>();
        var source = new NativeSceneInputRetryOwner("source", history,
            attempt => attempt == 1 ? ValueTask.FromException(new IOException("Source release failed.")) : ValueTask.CompletedTask);
        IAsyncDisposable owner = unclaimedMediaOwner ? new MediaInputOwner(source) : source;
        var input = Input(owner);
        var original = unclaimedMediaOwner
            ? await Assert.ThrowsAsync<NativeSceneCleanupException>(async () => await input.DisposeAsync())
            : await InitialFailureAsync(input);
        var retirement = new NativeSceneInputRetirement();
        retirement.Retain(original);
        Assert.False(input.IsSourceReleaseComplete);
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(original));

        await retirement.ReleasePendingAsync(preparationDrained: true, nativeRetired: true);

        Assert.False(input.IsSourceReleaseComplete);
        Assert.False(NativeSceneInputRetirement.IsResolvedFailure(original));
        Assert.Equal(1, source.Calls);
        Assert.Same(original, Assert.Single(retirement.SnapshotFailures()));
    }

    /// <summary>Observes one claimant release through a reusable Task while consuming its actual ValueTask exactly once.</summary>
    /// <param name="input">The already claimed input retaining the real source owner.</param>
    /// <returns>The immutable observation of this release attempt, including its original failure.</returns>
    private static async Task ObserveClaimantReleaseAsync(NativeSceneInput input)
        => await input.ReleaseAsync();

    /// <summary>Creates a validated source-owning input without invoking any evaluator, renderer or native resources.</summary>
    /// <param name="owner">The exact ordered media owner, lease or deliberately arbitrary source owner.</param>
    /// <returns>An input with one empty scene used only for ownership admission.</returns>
    private static NativeSceneInput Input(IAsyncDisposable owner)
        => new(new ModelDocument("test", "retirement", [new SceneDefinition("scene", [])], [], []), 0, owner);

    /// <summary>Claims the actual input and observes its original failed source release exactly once.</summary>
    /// <param name="input">The new input whose owner is configured to fail its initial release.</param>
    /// <returns>The actual retained cleanup wrapper from that input's claimant route.</returns>
    private static async Task<NativeSceneCleanupException> InitialFailureAsync(NativeSceneInput input)
    {
        input.Claim();
        return await Assert.ThrowsAsync<NativeSceneCleanupException>(async () => await input.ReleaseAsync());
    }
}
