using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Blittable Win32 job declarations; pointer-sized limits preserve the native ABI.</summary>
/// <remarks>The partial declarations are required by the LibraryImport source generator.</remarks>
internal static partial class WindowsJobNativeMethods
{
    internal const int BasicAccountingInformation = 1;
    internal const int ExtendedLimitInformation = 9;
    internal const uint ProcessMemory = 0x00000100;
    internal const uint JobMemory = 0x00000200;
    internal const uint DieOnUnhandledException = 0x00000400;
    internal const uint KillOnJobClose = 0x00002000;

    /// <summary>Creates an unnamed, noninherited job when both pointer arguments are null.</summary>
    /// <param name="securityAttributes">Optional SECURITY_ATTRIBUTES pointer.</param>
    /// <param name="name">Optional UTF-16 job name pointer.</param>
    /// <returns>An owned job handle, invalid on failure.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial SafeJobObjectHandle CreateJobObject(nint securityAttributes, nint name);

    /// <summary>Applies extended process and aggregate job limits.</summary>
    /// <param name="job">Owned job handle.</param>
    /// <param name="informationClass">Native information discriminator.</param>
    /// <param name="information">Blittable limit structure.</param>
    /// <param name="informationLength">Native structure size.</param>
    /// <returns>Whether Windows accepted the limits.</returns>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetInformationJobObject(SafeJobObjectHandle job, int informationClass,
        in JobExtendedLimitInformation information, uint informationLength);

    /// <summary>Reads extended limits and aggregate peak memory.</summary>
    /// <param name="job">Owned job handle.</param>
    /// <param name="informationClass">Native information discriminator.</param>
    /// <param name="information">Returned limits and statistics.</param>
    /// <param name="informationLength">Native structure size.</param>
    /// <param name="returnLength">Optional native returned-size pointer.</param>
    /// <returns>Whether Windows returned statistics.</returns>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryInformationJobObject(SafeJobObjectHandle job, int informationClass,
        out JobExtendedLimitInformation information, uint informationLength, nint returnLength);

    /// <summary>Reads native accounting while the assigned job remains open.</summary>
    /// <param name="job">The retained job handle.</param>
    /// <param name="informationClass">The basic-accounting discriminator.</param>
    /// <param name="information">Returned time and process counters.</param>
    /// <param name="informationLength">The exact native structure size.</param>
    /// <param name="returnLength">Optional native returned-size pointer.</param>
    /// <returns>Whether Windows returned accounting for the owned job.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "QueryInformationJobObject", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryBasicAccountingInformation(SafeJobObjectHandle job, int informationClass,
        out JobBasicAccountingInformation information, uint informationLength, nint returnLength);

    /// <summary>Associates the exact owned process with the configured job.</summary>
    /// <param name="job">Owned job handle.</param>
    /// <param name="process">Borrowed exact process handle.</param>
    /// <returns>Whether Windows assigned the process.</returns>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AssignProcessToJobObject(SafeJobObjectHandle job, SafeProcessHandle process);

    /// <summary>Terminates all processes associated with the job.</summary>
    /// <param name="job">Owned job handle.</param>
    /// <param name="exitCode">Forced exit status.</param>
    /// <returns>Whether Windows accepted termination.</returns>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TerminateJobObject(SafeJobObjectHandle job, uint exitCode);

    /// <summary>Closes a native job handle during SafeHandle release.</summary>
    /// <param name="handle">Handle being retired.</param>
    /// <returns>Whether the handle closed.</returns>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);
}
