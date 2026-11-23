using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains external writer memory observations separately from the host's model-processing counters.</summary>
/// <remarks>
///     Sampled process peaks are not allocation bounds. A job peak can include child processes;
///     unavailable counters remain null and are never substituted with a different measurement.
/// </remarks>
public sealed class ModelWriterMemoryUsage
{
    private readonly long? _minimumAvailableCommitBytes;
    private readonly long? _requiredAvailableCapacityBytes;

    /// <summary>Retains validated counters from a completed external writer invocation.</summary>
    /// <param name="peakPrivateBytes">Largest sampled private memory of the writer process, or null.</param>
    /// <param name="peakWorkingSetBytes">Largest sampled resident memory of the writer process, or null.</param>
    /// <param name="minimumAvailableBytes">Least observed available physical memory during the invocation, or null.</param>
    /// <param name="peakJobBytes">Operating-system job peak including descendants when available, or null.</param>
    /// <exception cref="ArgumentOutOfRangeException">An observed byte count is negative.</exception>
    public ModelWriterMemoryUsage(long? peakPrivateBytes, long? peakWorkingSetBytes,
        long? minimumAvailableBytes, long? peakJobBytes)
    {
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

        if (peakJobBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(peakJobBytes));
        }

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

    /// <summary>The last complete external-run system-capacity tuple, or its admission tuple before monitoring.</summary>
    public SystemMemoryCapacity? LastCapacity { get; init; }

    /// <summary>The exact capacity tuple that admitted the external process, or null when unavailable.</summary>
    public SystemMemoryCapacity? AdmissionCapacity { get; init; }

    /// <summary>The least observed Windows current commit headroom, including admission when observed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The supplied observation is negative.</exception>
    public long? MinimumAvailableCommitBytes
    {
        get => _minimumAvailableCommitBytes;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _minimumAvailableCommitBytes = value;
        }
    }

    /// <summary>The unchanged external process capacity threshold, or null when no requirement was retained.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A supplied requirement is nonpositive.</exception>
    public long? RequiredAvailableCapacityBytes
    {
        get => _requiredAvailableCapacityBytes;
        init
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _requiredAvailableCapacityBytes = value;
        }
    }

    /// <summary>The latest observed policy, or the retained admission policy before a monitor sample.</summary>
    public string? PolicyId => (LastCapacity ?? AdmissionCapacity)?.PolicyId;

    /// <summary>The physical requirement under the retained external-run policy, or null without sufficient evidence.</summary>
    public long? RequiredPhysicalBytes => RequiredAvailableCapacityBytes is { } required
        ? (LastCapacity ?? AdmissionCapacity)?.GetRequiredPhysicalBytes(required)
        : null;

    /// <summary>The Windows current-commit requirement, or null for physical-only or unknown evidence.</summary>
    public long? RequiredCommitBytes => (LastCapacity ?? AdmissionCapacity)?.UsesCommitHeadroom == true
        ? RequiredAvailableCapacityBytes
        : null;
}
