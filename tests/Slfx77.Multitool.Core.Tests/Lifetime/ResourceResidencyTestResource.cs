// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Observes actual cache release attempts and supports a controlled retryable failure.</summary>
internal sealed class ResourceResidencyTestResource : IDisposable
{
    private readonly Action<int>? _release;

    /// <summary>Creates a resource whose release can be observed independently of cache bookkeeping.</summary>
    /// <param name="release">Optional action receiving the one-based release attempt, which may throw.</param>
    internal ResourceResidencyTestResource(Action<int>? release = null)
    {
        _release = release;
    }

    /// <summary>Gets the number of calls to Dispose, including failed attempts.</summary>
    internal int Attempts { get; private set; }

    /// <summary>Gets the number of successful disposal calls.</summary>
    internal int SuccessfulReleases { get; private set; }

    /// <summary>Records an attempt and acknowledges success only after the controlled release returns.</summary>
    public void Dispose()
    {
        Attempts++;
        _release?.Invoke(Attempts);
        SuccessfulReleases++;
    }
}
