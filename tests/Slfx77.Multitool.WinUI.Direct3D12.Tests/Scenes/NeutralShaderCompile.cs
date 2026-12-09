// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>The compile path Shared's three passes used until RC1 part 2, kept for the tests that compile their programs.</summary>
/// <remarks>
///     The passes take their bytecode from the <c>neutral</c> pack now. The GPU and compile tests still compile the
///     checkout's programs, including input signatures the inventory folds into one entry, through this copy of the
///     helpers the passes called: the same source names, flags and default macros. The gate holds the pack's bytes to
///     these compilations.
/// </remarks>
internal static class NeutralShaderCompile
{
    /// <summary>The flags the passes compiled with: the scene's strict policy.</summary>
    internal const ShaderFlags Flags = ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                                       ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors;

    /// <summary>Compiles a scene program entry as ScenePipelineResources did.</summary>
    /// <param name="source">Complete text, with any definitions the call wrote in front of it.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="profile">The profile, such as vs_5_1.</param>
    /// <returns>The bytecode.</returns>
    internal static byte[] Scene(string source, string entryPoint, string profile)
    {
        return Named(SceneShaderCompiler.ResourceName, source, entryPoint, profile);
    }

    /// <summary>Compiles an entry of a named program as SceneScreenBackgroundPass did.</summary>
    /// <param name="resourceName">The program's manifest resource name, which the compiler receives as its name.</param>
    /// <param name="source">Complete text.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="profile">The profile.</param>
    /// <returns>The bytecode.</returns>
    internal static byte[] Named(string resourceName, string source, string entryPoint, string profile)
    {
        return ShaderCompiler.CompileSource(new ShaderSource(resourceName, source), entryPoint, profile,
            flags: Flags);
    }

    /// <summary>Compiles a palette light entry as ScenePaletteLightRoute did.</summary>
    /// <param name="source">The program text.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="profile">The profile.</param>
    /// <param name="macros">The definitions, or null for those of signature 0.</param>
    /// <returns>The bytecode.</returns>
    internal static byte[] PaletteLight(string source, string entryPoint, string profile,
        IReadOnlyList<ShaderMacro>? macros = null)
    {
        return ShaderCompiler.CompileSource(new ShaderSource(ScenePaletteLightPipelines.ResourceName, source),
            entryPoint, profile, macros: macros ?? ScenePaletteLightPipelines.Macros(0), flags: Flags);
    }
}
