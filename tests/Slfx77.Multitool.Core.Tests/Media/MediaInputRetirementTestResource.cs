namespace Slfx77.Multitool.Core.Tests.Media;

/// <summary>Records both disposal routes and supplies a stateless synchronous adapter for projection boundary checks.</summary>
internal sealed class MediaInputRetirementTestResource : IDisposable, IAsyncDisposable
{
    private readonly IDisposable? _adaptedResource;
    private readonly IList<string>? _history;
    private readonly string? _name;

    /// <summary>Creates a counted resource implementing both disposal interfaces without starting retirement.</summary>
    /// <param name="name">The independently expected resource identity.</param>
    /// <param name="history">The observed retirement order and chosen interface.</param>
    internal MediaInputRetirementTestResource(string name, IList<string> history)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(history);
        _name = name;
        _history = history;
    }

    /// <summary>Creates a stateless adapter whose asynchronous entry point delegates synchronous retirement.</summary>
    /// <param name="resource">The unchanged original synchronous resource.</param>
    private MediaInputRetirementTestResource(IDisposable resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        _adaptedResource = resource;
    }

    /// <summary>Gets the number of original synchronous retirement calls.</summary>
    internal int SynchronousCalls { get; private set; }

    /// <summary>Gets the number of original asynchronous retirement calls.</summary>
    internal int AsynchronousCalls { get; private set; }

    /// <summary>Records original asynchronous retirement or performs the caller-requested synchronous adapter route.</summary>
    /// <returns>Immediate completion after the counted or adapted retirement call.</returns>
    public ValueTask DisposeAsync()
    {
        if (_adaptedResource is not null)
        {
            _adaptedResource.Dispose();
            return ValueTask.CompletedTask;
        }

        AsynchronousCalls++;
        _history!.Add(_name + ":async");
        return ValueTask.CompletedTask;
    }

    /// <summary>Records original synchronous retirement, or delegates the exact adapted resource's synchronous route.</summary>
    public void Dispose()
    {
        if (_adaptedResource is not null)
        {
            _adaptedResource.Dispose();
            return;
        }

        SynchronousCalls++;
        _history!.Add(_name + ":sync");
    }

    /// <summary>Constructs an adapter without closing, cloning or replacing the original resource.</summary>
    /// <param name="resource">The exact caller-supplied synchronous resource.</param>
    /// <returns>A stateless asynchronous adapter preserving that resource's synchronous disposal route.</returns>
    internal static IAsyncDisposable Adapt(IDisposable resource)
    {
        return new MediaInputRetirementTestResource(resource);
    }
}
