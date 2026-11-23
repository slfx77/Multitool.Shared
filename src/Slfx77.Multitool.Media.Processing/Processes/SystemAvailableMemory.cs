using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Reads available physical memory without launching another executable.</summary>
/// <remarks>
///     Windows uses GlobalMemoryStatusEx, Linux uses the kernel's MemAvailable estimate, and macOS uses
///     free plus inactive pages from host_statistics. The macOS estimate counts speculative pages only once;
///     it does not count swap or compressed pages as available physical memory. Measurement failures are errors.
///     Partial declarations are required by the LibraryImport source generator.
/// </remarks>
public static partial class SystemAvailableMemory
{
    /// <summary>Reads the applicable system capacity without launching a helper or starting WSL.</summary>
    /// <returns>Windows current commit and physical capacity, or the existing non-Windows physical observation.</returns>
    /// <exception cref="Win32Exception">Windows rejected the current system performance query.</exception>
    /// <exception cref="IOException">A required native counter is missing, inconsistent or cannot fit in bytes.</exception>
    /// <exception cref="PlatformNotSupportedException">This OS has no implemented memory observation.</exception>
    public static SystemMemoryCapacity CaptureCapacity()
    {
        if (!OperatingSystem.IsWindows())
        {
            return new SystemMemoryCapacity(GetAvailablePhysicalMemoryBytes());
        }

        var size = (uint)Marshal.SizeOf<WindowsPerformanceInformation>();
        if (!GetPerformanceInfo(out var information, size))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not read current Windows memory capacity.");
        }

        if (information.Size != size)
        {
            throw new IOException("Windows returned an incomplete memory-capacity observation.");
        }

        return FromWindowsCounters(information.PageSize, information.PhysicalTotal, information.PhysicalAvailable,
            information.CommitTotal, information.CommitLimit);
    }

    /// <summary>Validates complete native page counters before converting them to signed byte counts.</summary>
    /// <param name="pageSize">The native page size in bytes.</param>
    /// <param name="totalPhysicalPages">Current physical capacity in pages.</param>
    /// <param name="availablePhysicalPages">Immediately reusable physical pages.</param>
    /// <param name="committedPages">Current system commitment in pages.</param>
    /// <param name="commitLimitPages">Current commit limit, excluding hypothetical future pagefile growth.</param>
    /// <returns>A complete commit-aware observation; zero headroom remains valid exhaustion.</returns>
    /// <exception cref="IOException">Native counters are missing, inconsistent or overflow supported byte counts.</exception>
    /// <remarks>Uses constant time and space. No physical-only fallback can conceal a failed Windows observation.</remarks>
    internal static SystemMemoryCapacity FromWindowsCounters(ulong pageSize, ulong totalPhysicalPages,
        ulong availablePhysicalPages, ulong committedPages, ulong commitLimitPages)
    {
        if (pageSize == 0 || pageSize > long.MaxValue || totalPhysicalPages == 0 || commitLimitPages == 0 ||
            availablePhysicalPages > totalPhysicalPages || committedPages > commitLimitPages ||
            totalPhysicalPages > long.MaxValue / pageSize || commitLimitPages > long.MaxValue / pageSize)
        {
            throw new IOException("Windows returned invalid or overflowing system memory counters.");
        }

        return new SystemMemoryCapacity((long)(availablePhysicalPages * pageSize),
            (long)(committedPages * pageSize), (long)(commitLimitPages * pageSize));
    }

    /// <summary>Reads the OS observation of available physical bytes; zero means actual memory exhaustion.</summary>
    /// <returns>A nonnegative observation in bytes.</returns>
    /// <exception cref="PlatformNotSupportedException">This OS has no implemented physical-memory observation.</exception>
    /// <exception cref="IOException">The OS observation is missing or malformed.</exception>
    /// <exception cref="Win32Exception">Windows rejected the memory query.</exception>
    public static long GetAvailablePhysicalMemoryBytes()
    {
        if (OperatingSystem.IsWindows())
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (!GlobalMemoryStatusEx(ref status))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not read available physical memory.");
            }

            if (status.TotalPhysical == 0 || status.AvailablePhysical > status.TotalPhysical ||
                status.AvailablePhysical > long.MaxValue)
            {
                throw new IOException("Windows returned invalid physical-memory counters.");
            }

            return (long)status.AvailablePhysical;
        }

        if (OperatingSystem.IsLinux())
        {
            using var reader = File.OpenText("/proc/meminfo");
            return ReadLinuxMemAvailable(reader);
        }

        if (OperatingSystem.IsMacOS())
        {
            return ReadMacAvailableBytes();
        }

        throw new PlatformNotSupportedException("Available physical memory is supported on Windows, Linux and macOS.");
    }

    /// <summary>Reads the kernel's available-memory estimate with checked kibibyte conversion.</summary>
    /// <param name="reader">Borrowed /proc/meminfo text reader.</param>
    /// <returns>Nonnegative available physical bytes.</returns>
    internal static long ReadLinuxMemAvailable(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        // /proc/meminfo is a small kernel-generated file. Bound even a substituted input.
        for (var count = 0; count < 256; count++)
        {
            var line = reader.ReadLine();
            if (line is null)
            {
                break;
            }

            if (!line.StartsWith("MemAvailable:", StringComparison.Ordinal))
            {
                continue;
            }

            var value = line.AsSpan("MemAvailable:".Length).Trim();
            if (!value.EndsWith("kB", StringComparison.Ordinal))
            {
                break;
            }

            value = value[..^2].TrimEnd();
            if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var kibibytes) ||
                kibibytes < 0 || kibibytes > long.MaxValue / 1024)
            {
                break;
            }

            return kibibytes * 1024;
        }

        throw new IOException("The kernel did not provide a valid MemAvailable counter in /proc/meminfo.");
    }

    /// <summary>Reads native free and inactive pages and releases both acquired Mach send rights.</summary>
    /// <returns>Nonnegative available physical bytes using the kernel page size.</returns>
    private static long ReadMacAvailableBytes()
    {
        var task = TaskSelfTrap();
        if (task == 0)
        {
            throw new IOException("macOS did not provide a task port for the memory query.");
        }

        try
        {
            var host = MachHostSelf();
            if (host == 0)
            {
                throw new IOException("macOS did not provide a host memory-query port.");
            }

            try
            {
                var count = (uint)Marshal.SizeOf<MacVmStatistics>() / sizeof(uint);
                var status = HostStatistics(host, 2 /* HOST_VM_INFO */, out var statistics, ref count);
                if (status != 0 || count < 4)
                {
                    throw new IOException($"macOS host_statistics failed to read physical memory (status {status}).");
                }

                if (HostPageSize(host, out var pageSize) != 0 || pageSize == 0 || pageSize > long.MaxValue)
                {
                    throw new IOException("macOS did not provide a valid kernel page size.");
                }

                return checked(((long)statistics.FreeCount + statistics.InactiveCount) * (long)pageSize);
            }
            finally
            {
                _ = MachPortDeallocate(task, host);
            }
        }
        finally
        {
            // task_self_trap also acquires a send right; do not accumulate references across observations.
            _ = MachPortDeallocate(task, task);
        }
    }

    /// <summary>Reads current Windows system page counters through the supported Kernel32 export.</summary>
    /// <param name="information">The complete native performance structure.</param>
    /// <param name="size">The native structure size in bytes.</param>
    /// <returns>Whether the observation succeeded.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "K32GetPerformanceInfo", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetPerformanceInfo(out WindowsPerformanceInformation information, uint size);

    /// <summary>Reads Windows physical and virtual memory counters.</summary>
    /// <param name="status">Length-initialized native counter structure.</param>
    /// <returns>Whether the query succeeded.</returns>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);

    /// <summary>Acquires a Mach host send right.</summary>
    /// <returns>The host port name, or zero on failure.</returns>
    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "mach_host_self")]
    private static partial uint MachHostSelf();

    /// <summary>Acquires a send right for the current task.</summary>
    /// <returns>The task port name, or zero on failure.</returns>
    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "task_self_trap")]
    private static partial uint TaskSelfTrap();

    /// <summary>Releases one acquired Mach send right.</summary>
    /// <param name="task">The owning task port.</param>
    /// <param name="port">The send right being released.</param>
    /// <returns>The native status, zero on success.</returns>
    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "mach_port_deallocate")]
    private static partial int MachPortDeallocate(uint task, uint port);

    /// <summary>Reads host VM counters in the original 15-natural_t structure.</summary>
    /// <param name="host">Borrowed host port.</param>
    /// <param name="flavor">HOST_VM_INFO discriminator.</param>
    /// <param name="statistics">Returned native counters.</param>
    /// <param name="count">Input capacity and returned count of natural_t values.</param>
    /// <returns>The native status, zero on success.</returns>
    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "host_statistics")]
    private static partial int HostStatistics(uint host, int flavor, out MacVmStatistics statistics, ref uint count);

    /// <summary>Reads the kernel page size, which may differ from the emulated process page size.</summary>
    /// <param name="host">Borrowed host port.</param>
    /// <param name="pageSize">Native kernel page size.</param>
    /// <returns>The native status, zero on success.</returns>
    [LibraryImport("/usr/lib/libSystem.B.dylib", EntryPoint = "host_page_size")]
    private static partial int HostPageSize(uint host, out nuint pageSize);

    /// <summary>Native MEMORYSTATUSEX layout, including required size and unused counters.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        internal uint Length;
        internal uint MemoryLoad;
        internal ulong TotalPhysical;
        internal ulong AvailablePhysical;
        internal ulong TotalPageFile;
        internal ulong AvailablePageFile;
        internal ulong TotalVirtual;
        internal ulong AvailableVirtual;
        internal ulong AvailableExtendedVirtual;
    }

    /// <summary>Native vm_statistics_data_t layout; all fields are natural_t, including the counters unused here.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MacVmStatistics
    {
        internal uint FreeCount;
        internal uint ActiveCount;
        internal uint InactiveCount;
        internal uint WireCount;
        internal uint ZeroFillCount;
        internal uint Reactivations;
        internal uint PageIns;
        internal uint PageOuts;
        internal uint Faults;
        internal uint CopyOnWriteFaults;
        internal uint Lookups;
        internal uint Hits;
        internal uint PurgeableCount;
        internal uint Purges;
        internal uint SpeculativeCount;
    }
}
