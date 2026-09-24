using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Native JOBOBJECT_BASIC_LIMIT_INFORMATION layout with SIZE_T and affinity fields sized to the process ABI.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct JobBasicLimitInformation
{
    internal long PerProcessUserTimeLimit;
    internal long PerJobUserTimeLimit;
    internal uint LimitFlags;
    internal nuint MinimumWorkingSetSize;
    internal nuint MaximumWorkingSetSize;
    internal uint ActiveProcessLimit;
    internal nuint Affinity;
    internal uint PriorityClass;
    internal uint SchedulingClass;
}
