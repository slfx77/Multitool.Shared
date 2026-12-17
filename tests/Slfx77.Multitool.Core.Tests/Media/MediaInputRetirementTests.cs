using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Media;

/// <summary>Checks the public projection boundary while existing consumer tests retain marker-schema and retry coverage.</summary>
public sealed class MediaInputRetirementTests
{
    private const string CacheKey = "test.projected-retirement";
    private static readonly IReadOnlyList<IReadOnlyList<string>> MarkerStages = [["input"], ["snapshot"]];

    /// <summary>Intermediate publication retains its exact owners without caching a partial completed-failure projection.</summary>
    /// <returns>Completion after an enlarged failure graph retires both original resources exactly once.</returns>
    [Fact]
    public async Task IntermediateProjectionDoesNotCacheAnIncompleteFailureGraph()
    {
        var history = new List<string>();
        var first = new MediaInputLeaseTestResource("first", history);
        var second = new MediaInputLeaseTestResource("second", history);
        var failure = new IOException("An enclosing operation is still publishing ownership.");
        failure.Data["input"] = first;

        var partial = MediaInputRetirement.CreateRetirement(failure, MarkerStages, [],
            _ => throw new InvalidOperationException("These resources are asynchronous."));
        Assert.NotNull(partial);
        Assert.Single(failure.Data);
        Assert.Empty(history);
        failure.Data["input"] = new MediaInputOwner(partial, second);
        var completed = MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [],
            _ => throw new InvalidOperationException("These resources are asynchronous."));

        Assert.NotNull(completed);
        Assert.NotSame(partial, completed);
        Assert.Same(completed, MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [],
            _ => throw new InvalidOperationException("Cached lookup must not adapt.")));
        Assert.Empty(history);
        await completed.DisposeAsync();
        await completed.DisposeAsync();
        Assert.Equal(["first", "second"], history);
        Assert.Equal(1, first.Calls);
        Assert.Equal(1, second.Calls);
    }

    /// <summary>A required adapter is validated even when the completed failure has no recognized resources.</summary>
    [Fact]
    public void GetRetirementRejectsNullSynchronousAdapter()
    {
        var failure = new IOException("No owned resource is marked.");

        var actual = Assert.Throws<ArgumentNullException>(() => MediaInputRetirement.GetRetirement(
            failure, CacheKey, MarkerStages, [], null!));

        Assert.Equal("adaptSynchronous", actual.ParamName);
        Assert.Empty(failure.Data);
    }

    /// <summary>Each unique resource is adapted once; duplicate markers and dual interfaces retain synchronous precedence.</summary>
    [Fact]
    public async Task GetRetirementDeduplicatesAdaptationAndPreservesSynchronousPrecedence()
    {
        var history = new List<string>();
        var first = new MediaInputRetirementTestResource("first", history);
        var second = new MediaInputRetirementTestResource("second", history);
        var failure = new IOException("Two original resources require retirement.");
        var markers = new List<IDisposable> { first, first, second };
        failure.Data["input"] = markers;
        failure.Data["snapshot"] = first;
        var adapted = new List<IDisposable>();

        var owner = MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [], resource =>
        {
            adapted.Add(resource);
            return MediaInputRetirementTestResource.Adapt(resource);
        });

        Assert.NotNull(owner);
        Assert.Same(owner, MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [],
            _ => throw new InvalidOperationException("Cached lookup must not invoke the adapter again.")));
        Assert.Same(owner, failure.Data[CacheKey]);
        Assert.Equal<IDisposable>([first, second], adapted);
        Assert.Empty(history);
        Assert.Same(markers, failure.Data["input"]);

        await owner.DisposeAsync();
        await owner.DisposeAsync();

        Assert.Equal(["first:sync", "second:sync"], history);
        Assert.Equal(1, first.SynchronousCalls);
        Assert.Equal(1, second.SynchronousCalls);
        Assert.Equal(0, first.AsynchronousCalls);
        Assert.Equal(0, second.AsynchronousCalls);
    }

    /// <summary>Unknown values do not invoke adaptation, and an uncached empty projection can later admit a completed marker.</summary>
    [Fact]
    public async Task GetRetirementAdaptsOnlyRecognizedMarkersAndDefersResourceDisposal()
    {
        var history = new List<string>();
        var resource = new MediaInputRetirementTestResource("original", history);
        var failure = new IOException("No recognized owner exists yet.");
        failure.Data["unrelated"] = resource;
        failure.Data["input"] = "diagnostic only";
        var calls = 0;
        Func<IDisposable, IAsyncDisposable> adapt = original =>
        {
            calls++;
            Assert.Same(resource, original);
            return MediaInputRetirementTestResource.Adapt(original);
        };

        Assert.Null(MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [], adapt));
        Assert.Equal(0, calls);
        Assert.False(failure.Data.Contains(CacheKey));
        Assert.Empty(history);

        failure.Data["input"] = resource;
        var owner = MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [], adapt);

        Assert.NotNull(owner);
        Assert.Equal(1, calls);
        Assert.Empty(history);
        Assert.Equal(0, resource.SynchronousCalls);
        await owner.DisposeAsync();
        Assert.Equal(["original:sync"], history);
    }

    /// <summary>
    ///     An adapter exception leaves no partial cache and no resource closed; a later projection retries original
    ///     references.
    /// </summary>
    [Fact]
    public async Task GetRetirementAdapterFailureIsUncachedAndDoesNotDisposeInputs()
    {
        var history = new List<string>();
        var first = new MediaInputRetirementTestResource("first", history);
        var second = new MediaInputRetirementTestResource("second", history);
        var failure = new IOException("Original input preparation failed.");
        var markers = new List<IDisposable> { first, second };
        failure.Data["input"] = markers;
        var expected = new InvalidOperationException("Caller adapter failed.");
        var adapted = new List<IDisposable>();
        Func<IDisposable, IAsyncDisposable> adapt = resource =>
        {
            adapted.Add(resource);
            if (adapted.Count == 2)
            {
                throw expected;
            }

            return MediaInputRetirementTestResource.Adapt(resource);
        };

        var actual = Assert.Throws<InvalidOperationException>(() =>
            MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [], adapt));

        Assert.Same(expected, actual);
        Assert.False(failure.Data.Contains(CacheKey));
        Assert.Same(markers, failure.Data["input"]);
        Assert.Empty(history);
        Assert.Equal(0, first.SynchronousCalls);
        Assert.Equal(0, second.SynchronousCalls);
        var owner = MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [], adapt);
        Assert.NotNull(owner);
        Assert.Equal<IDisposable>([first, second, first, second], adapted);
        Assert.Empty(history);

        await owner.DisposeAsync();

        Assert.Equal(["first:sync", "second:sync"], history);
        Assert.Equal(1, first.SynchronousCalls);
        Assert.Equal(1, second.SynchronousCalls);
    }

    /// <summary>A native asynchronous owner is retained directly and never requires the caller's synchronous factory.</summary>
    [Fact]
    public async Task GetRetirementAsynchronousResourceBypassesSynchronousAdapter()
    {
        var history = new List<string>();
        var resource = new MediaInputLeaseTestResource("asynchronous", history);
        var failure = new IOException("An asynchronous reader remains live.");
        failure.Data["input"] = resource;

        var owner = MediaInputRetirement.GetRetirement(failure, CacheKey, MarkerStages, [],
            _ => throw new InvalidOperationException("A native asynchronous owner must not be adapted."));

        Assert.NotNull(owner);
        Assert.Empty(history);
        await owner.DisposeAsync();
        Assert.Equal(["asynchronous"], history);
        Assert.Equal(1, resource.Calls);
    }
}
