namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Freezes sampled memory evidence for one admission attempt and its optional model execution.</summary>
public sealed class ModelMemoryUsage
{
    /// <summary>Retains validated observation bounds; null counters mean that no corresponding observation was available.</summary>
    /// <param name="estimate">The exact estimate used for admission.</param>
    /// <param name="peakPrivateBytes">The greatest observed process-private byte count.</param>
    /// <param name="peakWorkingSetBytes">The greatest observed resident-process byte count.</param>
    /// <param name="minimumAvailableBytes">The least observed available physical memory, including admission waits.</param>
    /// <param name="admissionWait">Elapsed monotonic time spent waiting for admission.</param>
    /// <exception cref="ArgumentNullException">The estimate is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An observed count or elapsed duration is negative.</exception>
    public ModelMemoryUsage(ModelMemoryEstimate estimate, long? peakPrivateBytes, long? peakWorkingSetBytes,
        long? minimumAvailableBytes, TimeSpan admissionWait)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        if (peakPrivateBytes < 0) throw new ArgumentOutOfRangeException(nameof(peakPrivateBytes));
        if (peakWorkingSetBytes < 0) throw new ArgumentOutOfRangeException(nameof(peakWorkingSetBytes));
        if (minimumAvailableBytes < 0) throw new ArgumentOutOfRangeException(nameof(minimumAvailableBytes));
        if (admissionWait < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(admissionWait));
        Estimate = estimate;
        PeakPrivateBytes = peakPrivateBytes;
        PeakWorkingSetBytes = peakWorkingSetBytes;
        MinimumAvailableBytes = minimumAvailableBytes;
        AdmissionWait = admissionWait;
    }

    /// <summary>The estimate used by this attempt.</summary>
    public ModelMemoryEstimate Estimate { get; }
    /// <summary>The sampled peak private bytes; sampling does not establish an absolute allocation bound.</summary>
    public long? PeakPrivateBytes { get; }
    /// <summary>The sampled peak resident bytes.</summary>
    public long? PeakWorkingSetBytes { get; }
    /// <summary>The minimum observed physical availability, or null when observation failed before producing a sample.</summary>
    public long? MinimumAvailableBytes { get; }
    /// <summary>Elapsed monotonic time before admission or before the unsuccessful attempt ended.</summary>
    public TimeSpan AdmissionWait { get; }
}
