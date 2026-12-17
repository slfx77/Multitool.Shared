// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Allows an observation at source retirement without changing the production dump lifetime.</summary>
/// <param name="onDispose">The synchronous callback used to observe or fail retirement.</param>
internal sealed class ModelDumpTestCache(Action onDispose) : IModelReadCacheScope
{
    /// <summary>The number of retirement attempts, including failures recovered by the caller.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>Records an attempt and invokes the configured bounded cancellation, failure or ownership assertion.</summary>
    /// <returns>Completion after the callback returns; its failure propagates to normal cleanup accounting.</returns>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        onDispose();
        return ValueTask.CompletedTask;
    }
}
