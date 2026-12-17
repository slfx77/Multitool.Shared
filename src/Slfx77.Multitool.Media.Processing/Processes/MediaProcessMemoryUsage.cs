using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Retains sampled parent-process memory and optional Windows job peak after a bounded operation.</summary>
/// <param name="PeakPrivateMemoryBytes">
///     Largest observed parent private memory; null if unavailable or it exited before a
///     sample.
/// </param>
/// <param name="PeakWorkingSetBytes">Largest observed parent resident memory; null if it exited before a sample.</param>
/// <param name="MinimumAvailablePhysicalMemoryBytes">Smallest observed system availability; null if no sample completed.</param>
/// <param name="PeakJobMemoryBytes">Windows job peak committed memory, including descendants; null on other platforms.</param>
public sealed record MediaProcessMemoryUsage(
    long? PeakPrivateMemoryBytes,
    long? PeakWorkingSetBytes,
    long? MinimumAvailablePhysicalMemoryBytes,
    long? PeakJobMemoryBytes)
{
    private readonly long? _minimumAvailableCommitBytes;
    private readonly long? _requiredAvailableCapacityBytes;

    /// <summary>The actual system capacity observation that admitted this process, when retained by the runner.</summary>
    public SystemMemoryCapacity? AdmissionCapacity { get; init; }

    /// <summary>The final watchdog capacity observation, or the admission observation if the child exited before sampling.</summary>
    public SystemMemoryCapacity? LastCapacity { get; init; }

    /// <summary>The least observed current commit headroom, including admission; null for physical-only observations.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The observed headroom is negative.</exception>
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

    /// <summary>The exact calculated capacity requirement used for admission, including the original reserve.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A supplied requirement is nonpositive.</exception>
    public long? RequiredAvailableCapacityBytes
    {
        get => _requiredAvailableCapacityBytes;
        init
        {
            if (value is <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _requiredAvailableCapacityBytes = value;
        }
    }

    /// <summary>The observed platform policy, or null for a legacy result without system-capacity evidence.</summary>
    public string? PolicyId => AdmissionCapacity?.PolicyId ?? LastCapacity?.PolicyId;

    /// <summary>The physical threshold applied at admission, or null when the legacy result lacks that evidence.</summary>
    public long? RequiredPhysicalBytes =>
        AdmissionCapacity is { } capacity && RequiredAvailableCapacityBytes is { } required
            ? capacity.GetRequiredPhysicalBytes(required)
            : null;

    /// <summary>The current commit headroom required at admission, or null for physical-only or legacy results.</summary>
    public long? RequiredCommitBytes => AdmissionCapacity is { UsesCommitHeadroom: true }
        ? RequiredAvailableCapacityBytes
        : null;
}
