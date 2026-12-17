// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Tracks per-read scope retirement without retaining document or source ownership.</summary>
internal sealed class ModelPackageTestCache : IModelReadCacheScope
{
    private readonly List<string> _events;

    /// <summary>Creates one fresh item scope in the shared ownership trace.</summary>
    internal ModelPackageTestCache(List<string> events)
    {
        _events = events;
        events.Add("cache");
    }

    /// <summary>The number of retirement attempts, including failures.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>An optional action executed at retirement, after the input has retired.</summary>
    internal Action? OnDispose { get; set; }

    /// <summary>An optional recoverable retirement failure.</summary>
    internal Exception? DisposeFailure { get; set; }

    /// <summary>Records scope retirement before returning the configured result.</summary>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        _events.Add("cache-dispose");
        OnDispose?.Invoke();
        return DisposeFailure is null ? ValueTask.CompletedTask : ValueTask.FromException(DisposeFailure);
    }
}
