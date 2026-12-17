using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Records one explicit system-memory policy observation and optional process counters.</summary>
public sealed class ModelMemorySample
{
    /// <summary>Validates memory counters and explicitly retains the legacy physical-only policy.</summary>
    /// <param name="availablePhysicalBytes">The available physical memory reported by the operating system.</param>
    /// <param name="processPrivateBytes">Process-private committed bytes, or null when that counter is unavailable.</param>
    /// <param name="processWorkingSetBytes">Resident process bytes, or null when that counter is unavailable.</param>
    /// <exception cref="ArgumentOutOfRangeException">A supplied counter is negative.</exception>
    public ModelMemorySample(long availablePhysicalBytes, long? processPrivateBytes = null,
        long? processWorkingSetBytes = null)
        : this(new SystemMemoryCapacity(availablePhysicalBytes), processPrivateBytes, processWorkingSetBytes)
    {
    }

    /// <summary>Retains a measured system capacity without inferring missing platform counters.</summary>
    /// <param name="capacity">The explicit physical-only or Windows current-commit capacity.</param>
    /// <param name="processPrivateBytes">Process-private committed bytes, or null when unavailable.</param>
    /// <param name="processWorkingSetBytes">Resident process bytes, or null when unavailable.</param>
    /// <exception cref="ArgumentNullException">The required system capacity is unknown.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An optional process counter is negative.</exception>
    public ModelMemorySample(SystemMemoryCapacity capacity, long? processPrivateBytes = null,
        long? processWorkingSetBytes = null)
    {
        ArgumentNullException.ThrowIfNull(capacity);
        if (processPrivateBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(processPrivateBytes));
        }

        if (processWorkingSetBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(processWorkingSetBytes));
        }

        Capacity = capacity;
        ProcessPrivateBytes = processPrivateBytes;
        ProcessWorkingSetBytes = processWorkingSetBytes;
    }

    /// <summary>Available physical memory in bytes.</summary>
    public long AvailablePhysicalBytes => Capacity.AvailablePhysicalBytes;

    /// <summary>The measured capacity and its explicit admission policy; this value is never unknown.</summary>
    public SystemMemoryCapacity Capacity { get; }

    /// <summary>Process-private committed bytes, when available.</summary>
    public long? ProcessPrivateBytes { get; }

    /// <summary>Resident process bytes, when available.</summary>
    public long? ProcessWorkingSetBytes { get; }
}
