// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Runs the test classes that create a D3D12 device one after another.</summary>
/// <remarks>
///     A process holds one WARP device. With two of these classes drawing on it at once, the software rasterizer
///     faulted while compiling a pixel shader for its first execution (an access violation in d3d10warp.dll at
///     <c>PixelJitProgram::ClassifyVars</c> + 0x223, WARP 10.0.26100.9818, named from Microsoft's public PDB; about one
///     run in three at four threads, December 3, 2026, with programs compiled by FXC). Run one class at a time, no run
///     faulted. The classes that prefer a hardware adapter belong here too: without one they draw on WARP. Every other
///     class still runs in parallel.
/// </remarks>
[CollectionDefinition(Name)]
public sealed class Direct3D12DeviceTestGroup
{
    /// <summary>The collection every class that creates a D3D12 device names in its <c>Collection</c> attribute.</summary>
    public const string Name = "Direct3D 12 device";
}
