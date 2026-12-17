using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Accumulates bounded per-run observations on the admission worker and then its single monitor.</summary>
internal sealed class ModelMemoryRunState
{
    /// <summary>The highest observed private-process bytes.</summary>
    internal long? PeakPrivate { get; private set; }

    /// <summary>The highest observed resident-process bytes.</summary>
    internal long? PeakWorkingSet { get; private set; }

    /// <summary>The lowest observed physical availability.</summary>
    internal long? MinimumAvailable { get; private set; }

    /// <summary>The least observed Windows current commit headroom, or null without that policy.</summary>
    internal long? MinimumAvailableCommit { get; private set; }

    /// <summary>The latest complete observed system-capacity tuple.</summary>
    internal SystemMemoryCapacity? LastCapacity { get; private set; }

    /// <summary>The exact observation that admitted execution, or null when admission never succeeded.</summary>
    internal SystemMemoryCapacity? AdmissionCapacity { get; set; }

    /// <summary>The monitor's observation or callback fault, if any.</summary>
    internal Exception? Failure { get; set; }

    /// <summary>Whether a system-capacity stop was observed.</summary>
    internal bool MemoryPressure { get; set; }

    /// <summary>Adds a valid sample without retaining an unbounded sample history.</summary>
    /// <param name="sample">The next explicit system-capacity and optional process observation.</param>
    /// <exception cref="IOException">The observer changes its system-capacity policy during this run.</exception>
    internal void Observe(ModelMemorySample sample)
    {
        if (LastCapacity is { } previousCapacity &&
            !StringComparer.Ordinal.Equals(previousCapacity.PolicyId, sample.Capacity.PolicyId))
        {
            throw new IOException(
                "The model memory observer returned a different system-capacity policy during one run.");
        }

        LastCapacity = sample.Capacity;
        MinimumAvailable = MinimumAvailable is { } previous
            ? Math.Min(previous, sample.AvailablePhysicalBytes)
            : sample.AvailablePhysicalBytes;
        if (sample.Capacity.AvailableCommitBytes is { } commitBytes)
        {
            MinimumAvailableCommit = MinimumAvailableCommit is { } previousCommit
                ? Math.Min(previousCommit, commitBytes)
                : commitBytes;
        }

        if (sample.ProcessPrivateBytes is { } privateBytes)
        {
            PeakPrivate = Math.Max(PeakPrivate ?? 0, privateBytes);
        }

        if (sample.ProcessWorkingSetBytes is { } residentBytes)
        {
            PeakWorkingSet = Math.Max(PeakWorkingSet ?? 0, residentBytes);
        }
    }

    /// <summary>Freezes the observed bounds after the monitor has retired.</summary>
    internal ModelMemoryUsage Snapshot(ModelMemoryEstimate estimate, TimeSpan admissionWait)
    {
        return new ModelMemoryUsage(estimate, PeakPrivate, PeakWorkingSet, MinimumAvailable, admissionWait,
            LastCapacity, MinimumAvailableCommit) { AdmissionCapacity = AdmissionCapacity };
    }
}
