using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Records per-item retirement without retaining a model document or owning the borrowed source.</summary>
internal sealed class ModelConversionTestCache : IModelReadCacheScope
{
    private readonly List<string> _events;
    private readonly string _name;

    /// <summary>Registers one newly created cache scope in the shared event trace.</summary>
    internal ModelConversionTestCache(string name, List<string> events)
    {
        _name = name;
        _events = events;
        events.Add("cache:" + name);
    }

    /// <summary>The number of attempted retirements, including a configured failure.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>An optional error raised after recording retirement.</summary>
    internal Exception? DisposeFailure { get; init; }

    /// <summary>Records exactly when the executor releases this item's temporary resources.</summary>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        _events.Add("dispose:" + _name);
        return DisposeFailure is null ? ValueTask.CompletedTask : ValueTask.FromException(DisposeFailure);
    }
}
