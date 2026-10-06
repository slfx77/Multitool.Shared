// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Native PERFORMANCE_INFORMATION layout; size-dependent fields are page counts except PageSize.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WindowsPerformanceInformation
{
    internal uint Size;
    internal nuint CommitTotal;
    internal nuint CommitLimit;
    internal nuint CommitPeak;
    internal nuint PhysicalTotal;
    internal nuint PhysicalAvailable;
    internal nuint SystemCache;
    internal nuint KernelTotal;
    internal nuint KernelPaged;
    internal nuint KernelNonpaged;
    internal nuint PageSize;
    internal uint HandleCount;
    internal uint ProcessCount;
    internal uint ThreadCount;
}
