using Slfx77.Multitool.Core.Concurrency;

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
        : this(estimate, peakPrivateBytes, peakWorkingSetBytes, minimumAvailableBytes, admissionWait, null, null)
    {
    }

    /// <summary>Retains physical and commit evidence without substituting one counter for another.</summary>
    /// <param name="estimate">The unchanged estimate used for admission.</param>
    /// <param name="peakPrivateBytes">The greatest observed process-private byte count, or null.</param>
    /// <param name="peakWorkingSetBytes">The greatest observed resident-process byte count, or null.</param>
    /// <param name="minimumAvailableBytes">The least observed physical availability, or null.</param>
    /// <param name="admissionWait">Elapsed monotonic time spent waiting for admission.</param>
    /// <param name="lastCapacity">The latest actual capacity tuple, or null without a complete observation.</param>
    /// <param name="minimumAvailableCommitBytes">The least observed current commit headroom, or null.</param>
    /// <exception cref="ArgumentNullException">The estimate is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An observed count or elapsed duration is negative.</exception>
    public ModelMemoryUsage(ModelMemoryEstimate estimate, long? peakPrivateBytes, long? peakWorkingSetBytes,
        long? minimumAvailableBytes, TimeSpan admissionWait, SystemMemoryCapacity? lastCapacity,
        long? minimumAvailableCommitBytes)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        if (peakPrivateBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(peakPrivateBytes));
        }

        if (peakWorkingSetBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(peakWorkingSetBytes));
        }

        if (minimumAvailableBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumAvailableBytes));
        }

        if (minimumAvailableCommitBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumAvailableCommitBytes));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(admissionWait, TimeSpan.Zero);
        Estimate = estimate;
        PeakPrivateBytes = peakPrivateBytes;
        PeakWorkingSetBytes = peakWorkingSetBytes;
        MinimumAvailableBytes = minimumAvailableBytes;
        AdmissionWait = admissionWait;
        LastCapacity = lastCapacity;
        MinimumAvailableCommitBytes = minimumAvailableCommitBytes;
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

    /// <summary>The latest complete observed tuple, retained independently of aggregate physical and commit minima.</summary>
    public SystemMemoryCapacity? LastCapacity { get; }

    /// <summary>The actual tuple that admitted execution, or null when the attempt never admitted.</summary>
    public SystemMemoryCapacity? AdmissionCapacity { get; init; }

    /// <summary>The minimum observed Windows current commit headroom, or null when unavailable.</summary>
    public long? MinimumAvailableCommitBytes { get; }

    /// <summary>The latest observed capacity policy, or null when no complete observation is retained.</summary>
    public string? PolicyId => LastCapacity?.PolicyId;

    /// <summary>The physical requirement under the observed policy, without relabeling the available-capacity estimate.</summary>
    public long? RequiredPhysicalBytes => LastCapacity?.GetRequiredPhysicalBytes(Estimate.RequiredAvailableBytes);

    /// <summary>The admission commit requirement for the Windows policy, or null for physical-only or unknown evidence.</summary>
    public long? RequiredCommitBytes =>
        LastCapacity?.UsesCommitHeadroom == true ? Estimate.RequiredAvailableBytes : null;
}
