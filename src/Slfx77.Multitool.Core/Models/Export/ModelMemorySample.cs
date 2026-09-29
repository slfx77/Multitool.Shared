namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Records one physical-memory observation without substituting invented values for unavailable process counters.</summary>
public sealed class ModelMemorySample
{
    /// <summary>Validates and retains memory counters measured in bytes.</summary>
    /// <param name="availablePhysicalBytes">The available physical memory reported by the operating system.</param>
    /// <param name="processPrivateBytes">Process-private committed bytes, or null when that counter is unavailable.</param>
    /// <param name="processWorkingSetBytes">Resident process bytes, or null when that counter is unavailable.</param>
    /// <exception cref="ArgumentOutOfRangeException">A supplied counter is negative.</exception>
    public ModelMemorySample(long availablePhysicalBytes, long? processPrivateBytes = null,
        long? processWorkingSetBytes = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(availablePhysicalBytes);
        if (processPrivateBytes < 0) throw new ArgumentOutOfRangeException(nameof(processPrivateBytes));
        if (processWorkingSetBytes < 0) throw new ArgumentOutOfRangeException(nameof(processWorkingSetBytes));
        AvailablePhysicalBytes = availablePhysicalBytes;
        ProcessPrivateBytes = processPrivateBytes;
        ProcessWorkingSetBytes = processWorkingSetBytes;
    }

    /// <summary>Available physical memory in bytes.</summary>
    public long AvailablePhysicalBytes { get; }

    /// <summary>Process-private committed bytes, when available.</summary>
    public long? ProcessPrivateBytes { get; }

    /// <summary>Resident process bytes, when available.</summary>
    public long? ProcessWorkingSetBytes { get; }
}
