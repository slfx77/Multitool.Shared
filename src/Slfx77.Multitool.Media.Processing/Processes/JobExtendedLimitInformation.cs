using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Native JOBOBJECT_EXTENDED_LIMIT_INFORMATION layout used for setting caps and querying job peaks.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct JobExtendedLimitInformation
{
    internal JobBasicLimitInformation BasicLimitInformation;
    internal JobIoCounters IoInfo;
    internal nuint ProcessMemoryLimit;
    internal nuint JobMemoryLimit;
    internal nuint PeakProcessMemoryUsed;
    internal nuint PeakJobMemoryUsed;
}
