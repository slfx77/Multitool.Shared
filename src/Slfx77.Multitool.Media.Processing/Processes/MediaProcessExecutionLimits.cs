namespace Slfx77.Multitool.Media.Processes;

/// <summary>Opt-in deadline, memory admission and monitoring policy for one bounded external operation.</summary>
/// <remarks>
///     Windows also enforces the committed-memory ceiling on the owned job. Other platforms use sampled
///     parent-process observations, not an operating-system limit on descendants.
/// </remarks>
public sealed class MediaProcessExecutionLimits
{
    /// <summary>The capacity admission floor; callers cannot lower it.</summary>
    public const long MinimumAdmissionBytes = 4L * 1024 * 1024 * 1024;

    /// <summary>Creates a bounded policy without launching a process or reserving memory.</summary>
    /// <param name="deadline">Whole-run deadline including output completion; null means ten minutes.</param>
    /// <param name="maximumMemoryBytes">Per-process and Windows job ceiling; null disables the ceiling.</param>
    /// <param name="minimumAvailablePhysicalMemoryBytes">
    ///     Execution reserve: current commit headroom on Windows, available physical memory elsewhere.
    ///     The parameter name is retained for source compatibility.
    /// </param>
    /// <param name="memoryPollInterval">
    ///     Observation interval from ten milliseconds through five seconds; null means five
    ///     seconds.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A supplied limit is nonpositive, overflows admission, or a time is
    ///     unsupported.
    /// </exception>
    public MediaProcessExecutionLimits(TimeSpan? deadline = null, long? maximumMemoryBytes = MinimumAdmissionBytes,
        long minimumAvailablePhysicalMemoryBytes = 2L * 1024 * 1024 * 1024, TimeSpan? memoryPollInterval = null)
    {
        var effectiveDeadline = deadline ?? TimeSpan.FromMinutes(10);
        var effectivePoll = memoryPollInterval ?? TimeSpan.FromSeconds(5);
        if (effectiveDeadline <= TimeSpan.Zero || effectiveDeadline.TotalMilliseconds > uint.MaxValue - 1d)
        {
            throw new ArgumentOutOfRangeException(nameof(deadline));
        }

        if (effectivePoll < TimeSpan.FromMilliseconds(10) || effectivePoll > TimeSpan.FromSeconds(5))
        {
            throw new ArgumentOutOfRangeException(nameof(memoryPollInterval));
        }

        if (maximumMemoryBytes is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumMemoryBytes));
        }

        if (minimumAvailablePhysicalMemoryBytes <= 0 ||
            minimumAvailablePhysicalMemoryBytes > long.MaxValue - (maximumMemoryBytes ?? 0))
        {
            throw new ArgumentOutOfRangeException(nameof(minimumAvailablePhysicalMemoryBytes));
        }

        Deadline = effectiveDeadline;
        MaximumMemoryBytes = maximumMemoryBytes;
        MinimumAvailablePhysicalMemoryBytes = minimumAvailablePhysicalMemoryBytes;
        MemoryPollInterval = effectivePoll;
        RequiredAvailablePhysicalMemoryBytes = Math.Max(MinimumAdmissionBytes,
            (maximumMemoryBytes ?? 0) + minimumAvailablePhysicalMemoryBytes);
    }

    /// <summary>The maximum wall-clock time from admission to completed output.</summary>
    public TimeSpan Deadline { get; }

    /// <summary>The optional memory ceiling, in bytes.</summary>
    public long? MaximumMemoryBytes { get; }

    /// <summary>The execution reserve in bytes, retaining the original physical-only property name.</summary>
    /// <remarks>
    ///     Windows applies this reserve to current commit headroom. Physical availability is telemetry for
    ///     these pageable workloads; the process and aggregate job ceilings remain independent limits.
    /// </remarks>
    public long MinimumAvailablePhysicalMemoryBytes { get; }

    /// <summary>The capacity reserve required throughout execution, independently of the process memory ceiling.</summary>
    public long MinimumAvailableCapacityBytes => MinimumAvailablePhysicalMemoryBytes;

    /// <summary>The interval between memory observations.</summary>
    public TimeSpan MemoryPollInterval { get; }

    /// <summary>The fixed admission floor or ceiling plus reserve, retaining the original physical-only property name.</summary>
    /// <remarks>Windows applies this requirement to current commit headroom, not to available physical bytes.</remarks>
    public long RequiredAvailablePhysicalMemoryBytes { get; }

    /// <summary>The fixed capacity floor or process ceiling plus reserve, whichever is greater.</summary>
    public long RequiredAvailableCapacityBytes => RequiredAvailablePhysicalMemoryBytes;
}
