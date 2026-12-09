// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Compiles every permutation of an inventory as the pack tool will: from the inventory alone.</summary>
/// <remarks>
///     The pack tool and its library are not written yet; this is the mapping they will hold, kept in the tests until
///     then. FXC entries compile through <see cref="ShaderCompiler" />; DXC entries need the tool library of RC2.
/// </remarks>
internal static class ShaderInventoryCompilation
{
    /// <summary>Compiles every permutation.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <param name="cancellationToken">Observed between compilations.</param>
    /// <returns>Key to bytecode.</returns>
    /// <exception cref="NotSupportedException">A permutation is compiled by DXC.</exception>
    internal static Dictionary<string, byte[]> CompileAll(ShaderInventory inventory,
        CancellationToken cancellationToken)
    {
        var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var permutation in inventory.Permutations)
        {
            if (permutation.Compiler != ShaderCompilerFamily.Fxc)
            {
                throw new NotSupportedException($"'{permutation.Key}' needs DXC, which the tests do not load yet.");
            }

            entries.Add(permutation.Key, ShaderCompiler.CompileSource(inventory.LoadRoot(permutation),
                permutation.EntryPoint, permutation.Profile, inventory.Sources, permutation.Definitions,
                permutation.Options.ToFxcFlags(), cancellationToken));
        }

        return entries;
    }
}
