using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks claimant-authorized source retries without changing public disposal or requiring a native device.</summary>
public sealed class NativeSceneInputRetryTests
{
    /// <summary>A root retry preserves completed stages and retains the source until the failed prerequisite drains.</summary>
    [Fact]
    [SuppressMessage("Reliability", "S5034:ValueTask should be consumed correctly",
        Justification =
            "Each release call returns a fresh Task-backed ValueTask consumed once. Identity assertions and repeated observations use its reusable Task.")]
    public async Task ClaimedRootRetriesOnlyUnfinishedPrerequisitesBeforeReleasingSource()
    {
        var token = TestContext.Current.CancellationToken;
        var history = new List<string>();
        var failure = new IOException("The prepared input has not drained.");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var decoder = new NativeSceneInputRetryOwner("decoder", history);
        var prepared = new NativeSceneInputRetryOwner("prepared", history, attempt =>
        {
            if (attempt == 1)
            {
                return ValueTask.FromException(failure);
            }

            entered.SetResult();
            return new ValueTask(drain.Task);
        });
        var source = new NativeSceneInputRetryOwner("source", history);
        var owner = new MediaInputOwner(decoder, prepared, source);
        var input = new NativeSceneInput(Document(), 0, owner);
        input.Claim();

        var first = input.ReleaseAsync().AsTask();
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first);
        Assert.Same(failure, original.CleanupFailure);
        Assert.Same(input, original.FailedInput);
        Assert.Same(owner, original.SourceOwner);
        Assert.Same(owner, input.RetainedSourceOwner);
        Assert.Equal(["decoder", "prepared"], history);
        Assert.Equal(0, source.Calls);
        await input.DisposeAsync();
        Assert.Equal(1, prepared.Calls);

        var retry = input.ReleaseAsync().AsTask();
        try
        {
            await entered.Task.WaitAsync(token);
            Assert.NotSame(first, retry);
            Assert.False(retry.IsCompleted);
            Assert.Equal(1, decoder.Calls);
            Assert.Equal(2, prepared.Calls);
            Assert.Equal(0, source.Calls);
            Assert.Same(owner, input.RetainedSourceOwner);
            var publicDispose = input.DisposeAsync();
            Assert.True(publicDispose.IsCompletedSuccessfully);
            await publicDispose;
            Assert.Same(retry, input.ReleaseAsync().AsTask());
            Assert.Equal(2, prepared.Calls);
            Assert.Equal(0, source.Calls);
        }
        finally
        {
            drain.TrySetResult();
        }

        await retry.WaitAsync(token);
        Assert.Equal(["decoder", "prepared", "prepared", "source"], history);
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Null(input.RetainedSourceOwner);
        Assert.Same(retry, input.ReleaseAsync().AsTask());
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first));
        await input.DisposeAsync();
        Assert.Equal(2, prepared.Calls);
    }

    /// <summary>The native claimant can retry its final media lease while previously released references remain inert.</summary>
    [Fact]
    public async Task ClaimedFinalLeaseRetainsItsAuthorityAcrossRetry()
    {
        var history = new List<string>();
        var failure = new IOException("The final lease retains its prepared input.");
        var decoder = new NativeSceneInputRetryOwner("decoder", history);
        var prepared = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var source = new NativeSceneInputRetryOwner("source", history);
        var owner = new MediaInputOwner(decoder, prepared, source);
        var priorLease = owner.AcquireLease();
        var finalLease = owner.AcquireLease();
        var input = new NativeSceneInput(Document(), 0, finalLease);
        input.Claim();
        await owner.DisposeAsync();
        await priorLease.DisposeAsync();
        Assert.Empty(history);

        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => input.ReleaseAsync().AsTask());
        Assert.Same(failure, original.CleanupFailure);
        Assert.Same(finalLease, original.SourceOwner);
        Assert.Same(finalLease, input.RetainedSourceOwner);
        Assert.Equal(["decoder", "prepared"], history);
        await owner.DisposeAsync();
        await priorLease.DisposeAsync();
        await input.DisposeAsync();
        Assert.Equal(1, prepared.Calls);
        Assert.Equal(0, source.Calls);
        Assert.Throws<ObjectDisposedException>(() => owner.AcquireLease());

        await input.ReleaseAsync();
        await input.ReleaseAsync();
        await owner.DisposeAsync();
        await priorLease.DisposeAsync();
        Assert.Equal(["decoder", "prepared", "prepared", "source"], history);
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(2, prepared.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Null(input.RetainedSourceOwner);
    }

    /// <summary>Retention of an arbitrary disposable never authorizes a second release or substitutes its original failure.</summary>
    [Fact]
    [SuppressMessage("Reliability", "S5034:ValueTask should be consumed correctly",
        Justification =
            "Each release call returns a fresh Task-backed ValueTask consumed once. Identity assertions and repeated observations use its reusable Task.")]
    public async Task ArbitraryClaimedOwnerRetainsTheExactOriginalFailureWithoutRetry()
    {
        var history = new List<string>();
        var failure = new IOException("This owner has no retry contract.");
        var owner = new NativeSceneInputRetryOwner("source", history, _ => ValueTask.FromException(failure));
        var input = new NativeSceneInput(Document(), 0, owner);
        input.Claim();
        var first = input.ReleaseAsync().AsTask();
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first);

        var repeated = input.ReleaseAsync().AsTask();
        Assert.Same(first, repeated);
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => repeated));
        Assert.Same(failure, original.CleanupFailure);
        Assert.Same(owner, original.SourceOwner);
        Assert.Same(owner, input.RetainedSourceOwner);
        await input.DisposeAsync();
        Assert.Equal(1, owner.Calls);
        Assert.Equal(["source"], history);
    }

    /// <summary>Concurrent and reentrant claimant calls share the published attempt until the actual prerequisite drains.</summary>
    [Fact]
    [SuppressMessage("Reliability", "S5034:ValueTask should be consumed correctly",
        Justification =
            "Each release call returns a fresh Task-backed ValueTask consumed once. Identity assertions and repeated observations use its reusable Task.")]
    public async Task ConcurrentAndReentrantReleasesShareOnePendingAttempt()
    {
        var token = TestContext.Current.CancellationToken;
        var history = new List<string>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        NativeSceneInput? input = null;
        Task? reentrant = null;
        var prerequisite = new NativeSceneInputRetryOwner("prepared", history, _ =>
        {
            reentrant = input!.ReleaseAsync().AsTask();
            entered.SetResult();
            return new ValueTask(drain.Task);
        });
        var owner = new MediaInputOwner(prerequisite);
        input = new NativeSceneInput(Document(), 0, owner);
        input.Claim();
        var release = input.ReleaseAsync().AsTask();

        try
        {
            await entered.Task.WaitAsync(token);
            Assert.Same(release, reentrant);
            var concurrent = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
                Assert.Same(release, input.ReleaseAsync().AsTask()), token));
            await Task.WhenAll(concurrent).WaitAsync(token);
            Assert.False(release.IsCompleted);
            Assert.Same(owner, input.RetainedSourceOwner);
            Assert.Equal(1, prerequisite.Calls);
            await input.DisposeAsync();
            Assert.Equal(1, prerequisite.Calls);
        }
        finally
        {
            drain.TrySetResult();
        }

        await release.WaitAsync(token);
        Assert.Same(release, input.ReleaseAsync().AsTask());
        Assert.Equal(["prepared"], history);
        Assert.Null(input.RetainedSourceOwner);
    }

    /// <summary>Public disposal remains one-shot even when the unclaimed source explicitly supports owner retries.</summary>
    /// <param name="useFinalLease">Whether the input retains the root or its final media lease.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [SuppressMessage("Reliability", "S5034:ValueTask should be consumed correctly",
        Justification =
            "Each disposal call returns a fresh Task-backed ValueTask consumed once. Identity assertions and repeated observations use its reusable Task.")]
    public async Task PublicUnclaimedDisposalDoesNotRetryKnownOwners(bool useFinalLease)
    {
        var history = new List<string>();
        var failure = new IOException("Public disposal must retain this failed attempt.");
        var prerequisite = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var owner = new MediaInputOwner(prerequisite);
        IAsyncDisposable retainedOwner = useFinalLease ? owner.AcquireLease() : owner;
        if (useFinalLease)
        {
            await owner.DisposeAsync();
        }

        var input = new NativeSceneInput(Document(), 0, retainedOwner);
        var first = input.DisposeAsync().AsTask();
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first);

        var repeated = input.DisposeAsync().AsTask();
        Assert.Same(first, repeated);
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => repeated));
        Assert.Same(failure, original.CleanupFailure);
        Assert.Same(retainedOwner, original.SourceOwner);
        Assert.Same(retainedOwner, input.RetainedSourceOwner);
        Assert.Equal(1, prerequisite.Calls);
        Assert.Throws<ObjectDisposedException>(input.Claim);

        Assert.Same(first, input.DisposeAsync().AsTask());
    }

    /// <summary>A canceled known prerequisite can be retried by the claimant without prematurely releasing its source.</summary>
    /// <param name="useFinalLease">Whether the input retains the root or its final media lease.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [SuppressMessage("Reliability", "S5034:ValueTask should be consumed correctly",
        Justification =
            "Each release call returns a fresh Task-backed ValueTask consumed once. Identity assertions and repeated observations use its reusable Task.")]
    public async Task ClaimantCanRetryCanceledKnownOwner(bool useFinalLease)
    {
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var history = new List<string>();
        var prerequisite = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromCanceled(canceled.Token) : ValueTask.CompletedTask);
        var source = new NativeSceneInputRetryOwner("source", history);
        var owner = new MediaInputOwner(prerequisite, source);
        IAsyncDisposable retainedOwner = useFinalLease ? owner.AcquireLease() : owner;
        if (useFinalLease)
        {
            await owner.DisposeAsync();
        }

        var input = new NativeSceneInput(Document(), 0, retainedOwner);
        input.Claim();
        var first = input.ReleaseAsync().AsTask();
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first);

        var cancellation = Assert.IsAssignableFrom<OperationCanceledException>(original.CleanupFailure);
        Assert.Equal(canceled.Token, cancellation.CancellationToken);
        Assert.Same(retainedOwner, input.RetainedSourceOwner);
        Assert.Equal(["prepared"], history);
        Assert.Equal(0, source.Calls);
        await input.DisposeAsync();
        Assert.Equal(1, prerequisite.Calls);

        var retry = input.ReleaseAsync().AsTask();
        Assert.NotSame(first, retry);
        await retry;
        Assert.Equal(["prepared", "prepared", "source"], history);
        Assert.Equal(2, prerequisite.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Null(input.RetainedSourceOwner);
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first));
        Assert.Same(retry, input.ReleaseAsync().AsTask());
    }

    /// <summary>Creates the smallest accepted scene without a renderer, shader or borrowed source payload.</summary>
    /// <returns>A single-scene triangle used only to admit the source-owning handle.</returns>
    internal static ModelDocument Document()
    {
        return new ModelDocument("test", "retry", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", [
                        new SceneVertex(Vector3.Zero, Vector3.UnitY, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitY, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitZ, Vector3.UnitY, Vector4.One, Vector2.Zero)
                    ], [0, 1, 2], 0)
                ])
            ], [new SceneMaterial("material", Vector4.One)]);
    }
}
