using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Native JOBOBJECT_BASIC_ACCOUNTING_INFORMATION layout, including currently associated process count.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct JobBasicAccountingInformation
{
    internal long TotalUserTime;
    internal long TotalKernelTime;
    internal long ThisPeriodTotalUserTime;
    internal long ThisPeriodTotalKernelTime;
    internal uint TotalPageFaultCount;
    internal uint TotalProcesses;
    internal uint ActiveProcesses;
    internal uint TotalTerminatedProcesses;
}
