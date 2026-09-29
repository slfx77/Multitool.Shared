namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains external writer memory observations separately from the host's model-processing counters.</summary>
/// <remarks>
///     Sampled process peaks are not allocation bounds. A job peak can include child processes;
///     unavailable counters remain null and are never substituted with a different measurement.
/// </remarks>
public sealed class ModelWriterMemoryUsage
{
    /// <summary>Retains validated counters from a completed external writer invocation.</summary>
    /// <param name="peakPrivateBytes">Largest sampled private memory of the writer process, or null.</param>
    /// <param name="peakWorkingSetBytes">Largest sampled resident memory of the writer process, or null.</param>
    /// <param name="minimumAvailableBytes">Least observed available physical memory during the invocation, or null.</param>
    /// <param name="peakJobBytes">Operating-system job peak including descendants when available, or null.</param>
    /// <exception cref="ArgumentOutOfRangeException">An observed byte count is negative.</exception>
    public ModelWriterMemoryUsage(long? peakPrivateBytes, long? peakWorkingSetBytes,
        long? minimumAvailableBytes, long? peakJobBytes)
    {
        if (peakPrivateBytes < 0) throw new ArgumentOutOfRangeException(nameof(peakPrivateBytes));
        if (peakWorkingSetBytes < 0) throw new ArgumentOutOfRangeException(nameof(peakWorkingSetBytes));
        if (minimumAvailableBytes < 0) throw new ArgumentOutOfRangeException(nameof(minimumAvailableBytes));
        if (peakJobBytes < 0) throw new ArgumentOutOfRangeException(nameof(peakJobBytes));
        PeakPrivateBytes = peakPrivateBytes;
        PeakWorkingSetBytes = peakWorkingSetBytes;
        MinimumAvailableBytes = minimumAvailableBytes;
        PeakJobBytes = peakJobBytes;
    }

    /// <summary>The largest sampled private memory of the writer process.</summary>
    public long? PeakPrivateBytes { get; }

    /// <summary>The largest sampled resident memory of the writer process.</summary>
    public long? PeakWorkingSetBytes { get; }

    /// <summary>The least observed available physical memory during the writer invocation.</summary>
    public long? MinimumAvailableBytes { get; }

    /// <summary>The operating-system job peak, including descendants, when that facility is available.</summary>
    public long? PeakJobBytes { get; }
}
