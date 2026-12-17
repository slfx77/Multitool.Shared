using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Native IO_COUNTERS layout embedded in extended job information.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct JobIoCounters
{
    internal ulong ReadOperationCount;
    internal ulong WriteOperationCount;
    internal ulong OtherOperationCount;
    internal ulong ReadTransferCount;
    internal ulong WriteTransferCount;
    internal ulong OtherTransferCount;
}
