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
    long? PeakJobMemoryBytes);
