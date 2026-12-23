// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Puts this test process on the Direct3D 12 runtime that the applications ship.</summary>
internal static class ShippedRuntime
{
    /// <summary>Runs before any test, because the first device decides the process's runtime.</summary>
    [ModuleInitializer]
    internal static void Use()
    {
        Direct3D12Runtime.UseShipped();
    }
}
