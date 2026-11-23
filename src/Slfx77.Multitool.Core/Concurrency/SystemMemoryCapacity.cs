// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Concurrency;

/// <summary>Retains measured system capacity and its explicit portable admission policy.</summary>
/// <remarks>
///     Observations do not reserve memory. Windows capacity uses the current commit limit,
///     not configured pagefile growth. Pageable model preparation and bounded media processes do not require
///     their committed pages to remain resident; physical availability is retained as telemetry, not a second
///     capacity veto. This policy does not admit GPU allocations, locked pages or other nonpageable memory.
///     Physical-only observations retain their original interpretation.
/// </remarks>
public sealed record SystemMemoryCapacity
{
    /// <summary>No independent resident-memory floor is imposed on validated Windows pageable capacity.</summary>
    /// <remarks>The existing member remains available; physical-only workloads still require their complete estimate.</remarks>
    public const long WindowsMinimumPhysicalBytes = 0;

    /// <summary>Creates an explicitly physical-only observation, including a known zero.</summary>
    /// <param name="availablePhysicalBytes">Measured reusable physical bytes.</param>
    /// <exception cref="ArgumentOutOfRangeException">The observation is negative.</exception>
    public SystemMemoryCapacity(long availablePhysicalBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(availablePhysicalBytes);
        AvailablePhysicalBytes = availablePhysicalBytes;
    }

    /// <summary>Creates a Windows observation with known current system commit counters.</summary>
    /// <param name="availablePhysicalBytes">Measured reusable physical bytes.</param>
    /// <param name="committedBytes">Current system commitment, not process-private bytes.</param>
    /// <param name="commitLimitBytes">Current system commit limit before any future pagefile growth.</param>
    /// <exception cref="ArgumentOutOfRangeException">Counters are negative, the limit is zero, or commitment exceeds it.</exception>
    public SystemMemoryCapacity(long availablePhysicalBytes, long committedBytes, long commitLimitBytes)
        : this(availablePhysicalBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(committedBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(commitLimitBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(committedBytes, commitLimitBytes);
        UsesCommitHeadroom = true;
        CommittedBytes = committedBytes;
        CommitLimitBytes = commitLimitBytes;
        AvailableCommitBytes = commitLimitBytes - committedBytes;
    }

    /// <summary>Immediately reusable physical bytes; a measured zero does not imply exhausted Windows commit capacity.</summary>
    public long AvailablePhysicalBytes { get; }

    /// <summary>Whether validated Windows commit counters select commit-aware admission.</summary>
    public bool UsesCommitHeadroom { get; }

    /// <summary>Current system commitment, or null for the explicit physical-only policy.</summary>
    public long? CommittedBytes { get; }

    /// <summary>Current system commit limit, or null for the explicit physical-only policy.</summary>
    public long? CommitLimitBytes { get; }

    /// <summary>Current uncommitted capacity, or null when the policy does not use commit counters.</summary>
    public long? AvailableCommitBytes { get; }

    /// <summary>The invariant identifier used in operation evidence.</summary>
    public string PolicyId => UsesCommitHeadroom ? "windows-current-commit" : "physical";

    /// <summary>Checks an unchanged capacity estimate or execution reserve against this observation.</summary>
    /// <param name="requiredAvailableBytes">Positive capacity required by the existing operation policy.</param>
    /// <returns>True only when every applicable threshold is met, including equality.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requirement is nonpositive.</exception>
    /// <remarks>Runs in constant time and space without querying the OS or changing its settings.</remarks>
    public bool MeetsRequirement(long requiredAvailableBytes)
    {
        return AvailablePhysicalBytes >= GetRequiredPhysicalBytes(requiredAvailableBytes) &&
               (!UsesCommitHeadroom || AvailableCommitBytes >= requiredAvailableBytes);
    }

    /// <summary>Returns the physical threshold without reinterpreting the operation's capacity requirement.</summary>
    /// <param name="requiredAvailableBytes">Positive required capacity.</param>
    /// <returns>Zero for validated Windows pageable capacity, or the original physical-only requirement.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requirement is nonpositive.</exception>
    public long GetRequiredPhysicalBytes(long requiredAvailableBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requiredAvailableBytes);
        return UsesCommitHeadroom ? WindowsMinimumPhysicalBytes : requiredAvailableBytes;
    }
}
