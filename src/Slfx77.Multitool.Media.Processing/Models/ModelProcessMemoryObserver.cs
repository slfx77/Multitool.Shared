using System.Diagnostics;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Processing.Models;

/// <summary>Connects the portable model executor to the existing platform memory observations without launching a tool.</summary>
public static class ModelProcessMemoryObserver
{
    /// <summary>Creates the shared model gate with real current-process and available-physical-memory observations.</summary>
    /// <param name="timeProvider">Optional clock used by the shared admission and watchdog scheduling.</param>
    /// <returns>A gate retaining the fixed four-GiB admission floor and two-GiB watchdog floor.</returns>
    public static ModelMemoryGate CreateGate(TimeProvider? timeProvider = null)
    {
        return new ModelMemoryGate(Capture, timeProvider);
    }

    /// <summary>Reads the same platform counters used by bounded external execution and releases its process-query handle.</summary>
    /// <returns>A validated observation; unavailable private bytes remain null on platforms without that counter.</returns>
    /// <remarks>These are process observations, not isolated allocations of the current item or totals of child processes.</remarks>
    public static ModelMemorySample Capture()
    {
        using var process = Process.GetCurrentProcess();
        var sample = ProcessMemorySnapshot.Capture(process);
        return new ModelMemorySample(sample.AvailablePhysicalMemoryBytes, sample.PrivateMemoryBytes,
            sample.WorkingSetBytes);
    }
}
