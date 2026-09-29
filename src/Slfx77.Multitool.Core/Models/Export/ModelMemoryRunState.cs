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

    /// <summary>The monitor's observation or callback fault, if any.</summary>
    internal Exception? Failure { get; set; }

    /// <summary>Whether a physical-memory stop was observed.</summary>
    internal bool MemoryPressure { get; set; }

    /// <summary>Adds a valid sample without retaining an unbounded sample history.</summary>
    /// <param name="sample">The next physical and optional process observation.</param>
    internal void Observe(ModelMemorySample sample)
    {
        MinimumAvailable = MinimumAvailable is { } previous
            ? Math.Min(previous, sample.AvailablePhysicalBytes)
            : sample.AvailablePhysicalBytes;
        if (sample.ProcessPrivateBytes is { } privateBytes)
            PeakPrivate = Math.Max(PeakPrivate ?? 0, privateBytes);
        if (sample.ProcessWorkingSetBytes is { } residentBytes)
            PeakWorkingSet = Math.Max(PeakWorkingSet ?? 0, residentBytes);
    }

    /// <summary>Freezes the observed bounds after the monitor has retired.</summary>
    internal ModelMemoryUsage Snapshot(ModelMemoryEstimate estimate, TimeSpan admissionWait)
    {
        return new ModelMemoryUsage(estimate, PeakPrivate, PeakWorkingSet, MinimumAvailable, admissionWait);
    }
}
