using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises capture ownership when retirement or staged disposal cannot finish immediately.</summary>
public sealed class NativeSceneCaptureResourcesTests
{
    private static readonly string[] RetiredOrder = ["proof", "readback", "renderer", "source"];
    private static readonly string[] PartialOrder = ["proof", "readback", "sibling"];

    private static readonly string[] RetriedOrder =
        ["proof", "readback", "sibling", "readback", "target", "renderer", "source"];

    /// <summary>An uncertain fence retains both native readers and source until a later proof succeeds.</summary>
    [Fact]
    public async Task UncertainRetirementReleasesNothingAndCanBeRetried()
    {
        var releases = new List<string>();
        var source = new NativeSceneCaptureResourceProbe(releaseAsync: () =>
        {
            releases.Add("source");
            return ValueTask.CompletedTask;
        });
        var resources = new NativeSceneCaptureResources(source);
        resources.Own(new NativeSceneCaptureResourceProbe(() => releases.Add("readback")), 0);
        resources.Own(new NativeSceneCaptureResourceProbe(() => releases.Add("renderer")), 1);
        var uncertain = new InvalidOperationException("Fence completion is uncertain.");

        Assert.Same(uncertain, Assert.Throws<InvalidOperationException>(() =>
            resources.ReleaseNative(() => throw uncertain)));
        Assert.Throws<InvalidOperationException>(() => { _ = resources.ReleaseSourceAsync(); });
        Assert.Empty(releases);
        Assert.Equal(0, source.AsyncReleaseCount);

        resources.ReleaseNative(() => releases.Add("proof"));
        await resources.ReleaseSourceAsync();

        Assert.Equal(RetiredOrder, releases.ToArray());
        Assert.Equal(1, source.AsyncReleaseCount);
    }

    /// <summary>A failed reader blocks prerequisites, while successful siblings are not released twice.</summary>
    [Fact]
    public async Task PartialReadbackFailureRetainsDependenciesAndRetriesOnlyFailedOwners()
    {
        var releases = new List<string>();
        var source = new NativeSceneCaptureResourceProbe(releaseAsync: () =>
        {
            releases.Add("source");
            return ValueTask.CompletedTask;
        });
        var resources = new NativeSceneCaptureResources(source);
        var failReadback = true;
        var readback = resources.Own(new NativeSceneCaptureResourceProbe(() =>
        {
            releases.Add("readback");
            if (failReadback)
            {
                throw new InvalidOperationException("Readback release failed.");
            }
        }), 0);
        var sibling = resources.Own(new NativeSceneCaptureResourceProbe(() => releases.Add("sibling")), 0);
        var target = resources.Own(new NativeSceneCaptureResourceProbe(() => releases.Add("target")), 1);
        var renderer = resources.Own(new NativeSceneCaptureResourceProbe(() => releases.Add("renderer")), 2);

        Assert.Throws<AggregateException>(() => resources.ReleaseNative(() => releases.Add("proof")));
        Assert.Throws<InvalidOperationException>(() => { _ = resources.ReleaseSourceAsync(); });
        Assert.Equal(PartialOrder, releases.ToArray());
        Assert.Equal(0, target.ReleaseCount);
        Assert.Equal(0, renderer.ReleaseCount);
        Assert.Equal(0, source.AsyncReleaseCount);

        failReadback = false;
        resources.ReleaseNative(() => throw new InvalidOperationException("Retirement was already proven."));
        await resources.ReleaseSourceAsync();
        resources.ReleaseNative(() => throw new InvalidOperationException("Retirement was already proven."));
        await resources.ReleaseSourceAsync();

        Assert.Equal(RetriedOrder, releases.ToArray());
        Assert.Equal(2, readback.ReleaseCount);
        Assert.Equal(1, sibling.ReleaseCount);
        Assert.Equal(1, target.ReleaseCount);
        Assert.Equal(1, renderer.ReleaseCount);
        Assert.Equal(1, source.AsyncReleaseCount);
    }

    /// <summary>Preparation canceled before native allocation can release its source without a GPU fence.</summary>
    [Fact]
    public async Task CancellationBeforeNativeAllocationDoesNotRequireGpuRetirement()
    {
        var source = new NativeSceneCaptureResourceProbe();
        var resources = new NativeSceneCaptureResources(source);

        resources.ReleaseNative(() => throw new InvalidOperationException("No GPU work was submitted."));
        await resources.ReleaseSourceAsync();

        Assert.Equal(1, source.AsyncReleaseCount);
    }

    /// <summary>Callers share the asynchronous source release and cannot observe completion before it finishes.</summary>
    [Fact]
    public async Task AsynchronousSourceReleaseIsAwaitedAndSharedByDuplicateCalls()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new NativeSceneCaptureResourceProbe(releaseAsync: () => new ValueTask(completion.Task));
        var resources = new NativeSceneCaptureResources(source);
        resources.ReleaseNative(() => throw new InvalidOperationException("There are no native readers."));

        var release = resources.ReleaseSourceAsync();
        Assert.Same(release, resources.ReleaseSourceAsync());
        Assert.False(release.IsCompleted);
        Assert.Equal(1, source.AsyncReleaseCount);

        completion.SetResult();
        await release;

        Assert.True(release.IsCompletedSuccessfully);
        Assert.Same(release, resources.ReleaseSourceAsync());
        Assert.Equal(1, source.AsyncReleaseCount);
    }

    /// <summary>A failed arbitrary source disposal retains its original completion instead of invoking disposal again.</summary>
    [Fact]
    public async Task SourceFailureIsCachedWithoutRepeatingItsPotentialSideEffects()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new NativeSceneCaptureResourceProbe(releaseAsync: () => new ValueTask(completion.Task));
        var resources = new NativeSceneCaptureResources(source);
        resources.ReleaseNative(() => throw new InvalidOperationException("There are no native readers."));
        var release = resources.ReleaseSourceAsync();
        var failure = new InvalidOperationException("Source disposal failed after partial cleanup.");

        completion.SetException(failure);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => release));
        var retry = resources.ReleaseSourceAsync();

        Assert.Same(release, retry);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => retry));
        Assert.Equal(1, source.AsyncReleaseCount);
    }

    /// <summary>
    ///     An authorized claimant wrapper retries only its known unfinished media prerequisite after the original native
    ///     proof.
    /// </summary>
    /// <param name="useFinalLease">Whether the claimed input owns the ordered root or its final lease.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClaimedInputRetriesKnownSourceWithoutRepeatingNativeRetirement(bool useFinalLease)
    {
        var history = new List<string>();
        var failure = new IOException("The ordered capture prerequisite did not retire.");
        var prerequisite = new NativeSceneInputRetryOwner("prepared", history,
            attempt => attempt == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask);
        var source = new NativeSceneInputRetryOwner("source", history);
        var owner = new MediaInputOwner(prerequisite, source);
        IAsyncDisposable inputOwner = useFinalLease ? owner.AcquireLease() : owner;
        if (useFinalLease)
        {
            await owner.DisposeAsync();
        }

        var input = new NativeSceneInput(NativeSceneInputRetryTests.Document(), 0, inputOwner);
        input.Claim();
        var claimant = new NativeSceneCaptureResourceProbe(releaseAsync: input.ReleaseAsync);
        var resources = new NativeSceneCaptureResources(claimant, true);
        var reader = resources.Own(new NativeSceneCaptureResourceProbe(() => history.Add("reader")), 0);
        resources.ReleaseNative(() => history.Add("proof"));

        var first = resources.ReleaseSourceAsync();
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first);

        Assert.Same(failure, original.CleanupFailure);
        Assert.Equal(["proof", "reader", "prepared"], history);
        Assert.Equal(0, source.Calls);
        Assert.Same(inputOwner, input.RetainedSourceOwner);
        var retry = resources.ReleaseSourceAsync();
        Assert.NotSame(first, retry);
        await retry;

        resources.ReleaseNative(() => throw new InvalidOperationException("The completed proof must not repeat."));
        Assert.Same(retry, resources.ReleaseSourceAsync());
        Assert.Equal(["proof", "reader", "prepared", "prepared", "source"], history);
        Assert.Equal(1, reader.ReleaseCount);
        Assert.Equal(2, prerequisite.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Null(input.RetainedSourceOwner);
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first));
    }

    /// <summary>A claimant wrapper cannot grant retry authority to an arbitrary underlying owner or replace its failed task.</summary>
    /// <param name="retrySourceCleanup">Whether the wrapper explicitly requests the guarded claimant route.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClaimantWrapperWithArbitrarySourceRetainsItsOriginalFailure(bool retrySourceCleanup)
    {
        var failure = new IOException("The arbitrary source may not be invoked twice.");
        var source = new NativeSceneCaptureResourceProbe(releaseAsync: () => ValueTask.FromException(failure));
        var input = new NativeSceneInput(NativeSceneInputRetryTests.Document(), 0, source);
        input.Claim();
        var claimant = new NativeSceneCaptureResourceProbe(releaseAsync: input.ReleaseAsync);
        var resources = new NativeSceneCaptureResources(claimant, retrySourceCleanup);
        resources.ReleaseNative(() => throw new InvalidOperationException("No GPU readers were created."));

        var first = resources.ReleaseSourceAsync();
        var original = await Assert.ThrowsAsync<NativeSceneCleanupException>(() => first);
        var repeated = resources.ReleaseSourceAsync();

        Assert.Same(first, repeated);
        Assert.Same(original, await Assert.ThrowsAsync<NativeSceneCleanupException>(() => repeated));
        Assert.Same(failure, original.CleanupFailure);
        Assert.Equal(1, claimant.AsyncReleaseCount);
        Assert.Equal(1, source.AsyncReleaseCount);
        Assert.Same(source, input.RetainedSourceOwner);
    }
}
