// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.ShaderPackTool;

/// <summary>Compiles the permutations of an inventory from the inventory alone: the one place a permutation meets a compiler.</summary>
/// <remarks>
///     Shader model 5.1 entries compile through <see cref="ShaderCompiler" /> (FXC) with the FXC flags of their options.
///     Entries at shader model 6.0 to 6.9 need DXC, which RC2 adds here; until then they are refused by name. The
///     Direct3D12 tests link this file, so the RC1 gate and the pack compile every entry the same way.
/// </remarks>
internal static class ShaderInventoryCompilation
{
    /// <summary>Compiles one permutation.</summary>
    /// <param name="inventory">The inventory whose sources the permutation names.</param>
    /// <param name="permutation">One of its permutations.</param>
    /// <param name="cancellationToken">Observed before and after the native compiler runs.</param>
    /// <returns>The bytecode.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="NotSupportedException">The permutation is compiled by DXC.</exception>
    /// <exception cref="InvalidOperationException">The compiler fails; its diagnostics are included.</exception>
    internal static byte[] Compile(ShaderInventory inventory, ShaderPermutation permutation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(permutation);
        if (permutation.Compiler != ShaderCompilerFamily.Fxc)
        {
            throw new NotSupportedException($"'{permutation.Key}' needs DXC, which the pack tool compiles from RC2.");
        }

        return ShaderCompiler.CompileSource(inventory.LoadRoot(permutation), permutation.EntryPoint,
            permutation.Profile, inventory.Sources, permutation.Definitions, permutation.Options.ToFxcFlags(),
            cancellationToken);
    }

    /// <summary>Compiles every permutation, a few at a time.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <param name="cancellationToken">Stops starting new compilations.</param>
    /// <returns>Key to bytecode, one entry per permutation.</returns>
    /// <exception cref="ArgumentNullException">The inventory is null.</exception>
    /// <exception cref="AggregateException">One or more permutations failed to compile; each failure is inside.</exception>
    /// <remarks>
    ///     At most a quarter of the processors, and never more than four, compile at once: FXC's working set for the
    ///     scene program is large, and the pack target runs inside a build that already uses the machine.
    /// </remarks>
    internal static Dictionary<string, byte[]> CompileAll(ShaderInventory inventory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var permutations = inventory.Permutations;
        var compiled = new byte[permutations.Count][];
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 4, 1, 4)
        };
        Parallel.For(0, compiled.Length, options,
            index => compiled[index] = Compile(inventory, permutations[index], cancellationToken));
        var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (var index = 0; index < compiled.Length; index++)
        {
            entries.Add(permutations[index].Key, compiled[index]);
        }

        return entries;
    }

    /// <summary>Reads the identity of each compiler the inventory's shader models need, for the pack's header.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <returns>One identity per compiler family the inventory uses.</returns>
    /// <exception cref="ArgumentNullException">The inventory is null.</exception>
    /// <exception cref="NotSupportedException">The inventory needs DXC.</exception>
    internal static ShaderCompilerIdentity[] ReadCompilers(ShaderInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var identities = new ShaderCompilerIdentity[inventory.Compilers.Count];
        for (var index = 0; index < identities.Length; index++)
        {
            identities[index] = inventory.Compilers[index] == ShaderCompilerFamily.Fxc
                ? ShaderCompilerIdentity.ReadFxc()
                : throw new NotSupportedException(
                    $"The inventory '{inventory.Identifier}' needs DXC, which the pack tool compiles from RC2.");
        }

        return identities;
    }
}
