using System.Diagnostics;
using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>One observation of OS availability and the exact owned process's private and resident bytes.</summary>
/// <remarks>
///     The counters are collected consecutively, not atomically. They never represent process-tree totals.
///     Private bytes are explicitly unavailable on macOS, whose .NET 10 process API does not report that counter.
/// </remarks>
public readonly record struct ProcessMemorySnapshot
{
    /// <summary>Creates an observation, rejecting unknown or negative process measurements.</summary>
    /// <param name="availablePhysicalMemoryBytes">Nonnegative available physical bytes; zero is valid exhaustion.</param>
    /// <param name="privateMemoryBytes">Positive process-private bytes, or null when unavailable on this platform.</param>
    /// <param name="workingSetBytes">Positive resident process bytes.</param>
    public ProcessMemorySnapshot(long availablePhysicalMemoryBytes, long? privateMemoryBytes, long workingSetBytes)
        : this(new SystemMemoryCapacity(availablePhysicalMemoryBytes), privateMemoryBytes, workingSetBytes)
    {
    }

    /// <summary>Retains a complete system capacity observation and the exact process's measured counters.</summary>
    /// <param name="capacity">Validated physical-only or Windows current-commit observation.</param>
    /// <param name="privateMemoryBytes">Positive process-private bytes, or null where unavailable.</param>
    /// <param name="workingSetBytes">Positive resident process bytes.</param>
    /// <exception cref="ArgumentNullException">The system observation is missing.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A supplied process counter is nonpositive.</exception>
    public ProcessMemorySnapshot(SystemMemoryCapacity capacity, long? privateMemoryBytes, long workingSetBytes)
    {
        ArgumentNullException.ThrowIfNull(capacity);
        if (privateMemoryBytes is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(privateMemoryBytes));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(workingSetBytes);
        Capacity = capacity;
        AvailablePhysicalMemoryBytes = capacity.AvailablePhysicalBytes;
        PrivateMemoryBytes = privateMemoryBytes;
        WorkingSetBytes = workingSetBytes;
    }

    /// <summary>Gets the available physical bytes reported by the OS.</summary>
    public long AvailablePhysicalMemoryBytes { get; }

    /// <summary>The explicit system admission policy and measured capacity.</summary>
    public SystemMemoryCapacity Capacity { get; }

    /// <summary>Gets private bytes reported by the exact process, or null when the OS has no available counter.</summary>
    public long? PrivateMemoryBytes { get; }

    /// <summary>Gets resident bytes reported by the exact process.</summary>
    public long WorkingSetBytes { get; }

    /// <summary>Refreshes and captures counters from the exact supplied process and current system.</summary>
    /// <param name="process">A live process owned by the caller.</param>
    /// <returns>A validated memory observation.</returns>
    /// <exception cref="IOException">A live process did not provide positive memory counters.</exception>
    public static ProcessMemorySnapshot Capture(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        var capacity = SystemAvailableMemory.CaptureCapacity();
        process.Refresh();
        long? privateBytes = OperatingSystem.IsMacOS() ? null : process.PrivateMemorySize64;
        var residentBytes = process.WorkingSet64;
        if (privateBytes is <= 0 || residentBytes <= 0)
        {
            throw new IOException("The owned process did not provide a positive required memory counter.");
        }

        return new ProcessMemorySnapshot(capacity, privateBytes, residentBytes);
    }
}
