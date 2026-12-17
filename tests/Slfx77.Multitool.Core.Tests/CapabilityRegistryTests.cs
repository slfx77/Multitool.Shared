using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises actual typed dispatch while preserving the descriptor-only registry contract.</summary>
public sealed class CapabilityRegistryTests
{
    /// <summary>Descriptions remain discoverable without being misrepresented as executable implementations.</summary>
    [Fact]
    public async Task DescriptorOnlyRegistrationCannotExecute()
    {
        var registry = new CapabilityRegistry();
        var descriptor = Capability("asset.describe");
        registry.Register(descriptor);
        Assert.Same(descriptor, registry.Find(descriptor.Id));
        Assert.Equal([descriptor], registry.List());
        Assert.Empty(registry.ListExecutable());
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            registry.ExecuteAsync<object, object>(descriptor.Id, new object(), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            registry.ExecuteAsync<object, object>("absent", new object(), TestContext.Current.CancellationToken));
    }

    /// <summary>Dispatch preserves the request, result, token and returned task without adding a browser lifetime.</summary>
    [Fact]
    public async Task ExecutesRegisteredHandlerWithOriginalInputsAndTask()
    {
        var registry = new CapabilityRegistry();
        var request = new object();
        var result = new object();
        var completion = Task.FromResult(result);
        using var cancellation = new CancellationTokenSource();
        var handler = new ExecutableRegistryTestOperation((input, token) =>
        {
            Assert.Same(request, input);
            Assert.Equal(cancellation.Token, token);
            return completion;
        });
        registry.Register<object, object>(Capability("asset.export"), handler);
        var task = registry.ExecuteAsync<object, object>("asset.export", request, cancellation.Token);
        Assert.Same(completion, task);
        Assert.Same(result, await task);
        Assert.Equal(1, handler.Calls);
    }

    /// <summary>A handler's extra interface does not authorize dispatch through an unregistered contract.</summary>
    [Fact]
    public async Task RejectsWrongRequestAndResultTypesBeforeCallingHandler()
    {
        var registry = new CapabilityRegistry();
        var handler = Echo();
        registry.Register<object, object>(Capability("asset.export"), handler);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            registry.ExecuteAsync<string, int>("asset.export", "alternate", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            registry.ExecuteAsync<object, string>("asset.export", new object(), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            registry.ExecuteAsync<string, object>("asset.export", "request", TestContext.Current.CancellationToken));
        Assert.Equal(0, handler.Calls);
        Assert.Equal(0, handler.AlternateCalls);
    }

    /// <summary>Duplicate registration cannot replace the original descriptor or executable.</summary>
    [Fact]
    public async Task DuplicateRegistrationPreservesOriginalOperation()
    {
        var registry = new CapabilityRegistry();
        var original = Echo();
        var other = Echo();
        var descriptor = Capability("asset.export");
        registry.Register<object, object>(descriptor, original);
        Assert.Throws<ArgumentException>(() => registry.Register<object, object>(Capability(descriptor.Id), other));
        Assert.Throws<ArgumentException>(() => registry.Register(Capability(descriptor.Id)));
        await registry.ExecuteAsync<object, object>(descriptor.Id, new object(), TestContext.Current.CancellationToken);
        Assert.Same(descriptor, registry.Find(descriptor.Id));
        Assert.Equal(1, original.Calls);
        Assert.Equal(0, other.Calls);
    }

    /// <summary>A null handler is rejected without leaving a descriptor that appears partially registered.</summary>
    [Fact]
    public void NullHandlerDoesNotMutateRegistry()
    {
        var registry = new CapabilityRegistry();
        Assert.Throws<ArgumentNullException>(() =>
            registry.Register<object, object>(Capability("asset.export"), null!));
        Assert.Empty(registry.List());
        Assert.Empty(registry.ListExecutable());
        Assert.Null(registry.Find("asset.export"));
    }

    /// <summary>Executable and descriptor snapshots remain sorted and independent of subsequent registrations.</summary>
    [Fact]
    public void ListingsPreserveOrdinalOrderAndSnapshotMembership()
    {
        var registry = new CapabilityRegistry();
        registry.Register<object, object>(Capability("z"), Echo());
        registry.Register(Capability("a"));
        registry.Register<object, object>(Capability("A"), Echo());
        var all = registry.List();
        var executable = registry.ListExecutable();
        registry.Register<object, object>(Capability("b"), Echo());
        Assert.Equal(["A", "a", "z"], all.Select(item => item.Id));
        Assert.Equal(["A", "z"], executable.Select(item => item.Id));
        Assert.Equal(["A", "b", "z"], registry.ListExecutable().Select(item => item.Id));
    }

    /// <summary>Operation cancellation is propagated with the supplied token rather than translated to success.</summary>
    [Fact]
    public async Task PreservesOperationCancellation()
    {
        var registry = new CapabilityRegistry();
        var token = new CancellationToken(true);
        registry.Register<object, object>(Capability("cancel"), new ExecutableRegistryTestOperation((_, supplied) =>
            Task.FromCanceled<object>(supplied)));
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            registry.ExecuteAsync<object, object>("cancel", new object(), token));
        Assert.Equal(token, error.CancellationToken);
    }

    /// <summary>A handler failure is not swallowed, wrapped or replaced by the registry.</summary>
    [Fact]
    public async Task PreservesOperationFailure()
    {
        var registry = new CapabilityRegistry();
        var failure = new IOException("Retained operation failure.");
        registry.Register<object, object>(Capability("fail"), new ExecutableRegistryTestOperation((_, _) =>
            Task.FromException<object>(failure)));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
            registry.ExecuteAsync<object, object>("fail", new object(), TestContext.Current.CancellationToken)));
    }

    /// <summary>Builds a small portable descriptor without introducing serialized or application-specific data.</summary>
    /// <param name="id">The exact identifier used for a registration or lookup.</param>
    /// <returns>A descriptor with stable fixture requirements.</returns>
    private static OperationCapability Capability(string id)
    {
        return new OperationCapability(id, "Export.Original", ["asset"], ["Windows", "Linux"], []);
    }

    /// <summary>Creates an observable operation that returns its exact input object.</summary>
    /// <returns>A fresh handler with independent invocation counters.</returns>
    private static ExecutableRegistryTestOperation Echo()
    {
        return new ExecutableRegistryTestOperation((request, _) => Task.FromResult(request));
    }
}
