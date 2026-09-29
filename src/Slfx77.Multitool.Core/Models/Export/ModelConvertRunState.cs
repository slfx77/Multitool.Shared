using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains only compact batch results and bounded failure text while one item is being executed.</summary>
internal sealed class ModelConvertRunState
{
    private readonly ConditionalWeakTable<IModelReadCacheScope, object> _usedCaches = new();

    /// <summary>Creates one private accounting scope after output planning.</summary>
    internal ModelConvertRunState(ModelOutputPlan plan)
    {
        Items = new List<ModelConversionItemResult>(plan.Items.Count);
    }

    /// <summary>Compact results in deterministic plan order.</summary>
    internal List<ModelConversionItemResult> Items { get; }

    /// <summary>Whether the item loop has started, used to recover from report staging failures.</summary>
    internal bool Started { get; set; }

    /// <summary>Whether caller cancellation stopped or raced completed work.</summary>
    internal bool Canceled { get; set; }

    /// <summary>Whether failed memory observation or policy stopped the batch.</summary>
    internal bool MemoryStopped { get; set; }

    /// <summary>Whether a failed retirement prevents starting another item.</summary>
    internal bool RetirementStopped { get; set; }

    /// <summary>The first bounded report failure, if any.</summary>
    internal string? ReportFailure { get; set; }

    /// <summary>The first bounded presentation failure, if any.</summary>
    internal string? ObserverFailure { get; set; }

    /// <summary>Rejects a reused cache identity without keeping disposed caches or decoded content alive.</summary>
    /// <param name="cache">The scope just returned by the application factory.</param>
    /// <returns>Whether this is the first item to acquire this exact scope.</returns>
    internal bool TryAcquireCache(IModelReadCacheScope cache)
    {
        return _usedCaches.TryAdd(cache, new object());
    }
}
