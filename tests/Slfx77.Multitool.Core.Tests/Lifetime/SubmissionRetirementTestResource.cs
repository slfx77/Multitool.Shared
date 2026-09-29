// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Records actual release attempts and successful disposal without owning a native resource.</summary>
internal sealed class SubmissionRetirementTestResource : IDisposable
{
    private readonly Action<int>? _release;

    /// <summary>Creates an independently observable resource with optional controlled release behavior.</summary>
    /// <param name="release">Receives the one-based attempt number and may throw to keep retirement incomplete.</param>
    internal SubmissionRetirementTestResource(Action<int>? release = null)
    {
        _release = release;
    }

    /// <summary>Gets the number of actual calls to Dispose, including failed attempts.</summary>
    internal int Attempts { get; private set; }

    /// <summary>Gets the number of release calls that returned successfully.</summary>
    internal int SuccessfulReleases { get; private set; }

    /// <summary>Invokes the controlled release and marks success only when that operation returns.</summary>
    public void Dispose()
    {
        Attempts++;
        _release?.Invoke(Attempts);
        SuccessfulReleases++;
    }
}
