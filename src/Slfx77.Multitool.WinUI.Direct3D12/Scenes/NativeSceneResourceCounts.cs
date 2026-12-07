// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The shader-cache and pipeline-library counts read together, so two readings tell what a span created.</summary>
/// <param name="ShaderCompilations">Native shader compilations in the process.</param>
/// <param name="ShaderCacheHits">Shader requests answered from the process cache.</param>
/// <param name="PipelinesCreated">Pipelines the device's library keeps, each one created there.</param>
/// <param name="PipelinesReused">Pipeline requests the device's library answered with a kept pipeline.</param>
/// <remarks>A reading holds running totals; the difference of two readings holds what happened between them.</remarks>
internal readonly record struct NativeSceneResourceCounts(
    long ShaderCompilations,
    long ShaderCacheHits,
    long PipelinesCreated,
    long PipelinesReused)
{
    /// <summary>Reads the process shader-cache counts and a device's pipeline-library counts now.</summary>
    /// <param name="library">The device's pipeline library, or null, which counts no pipelines.</param>
    /// <returns>The running totals.</returns>
    /// <remarks>
    ///     A device creates its one library when it initializes and keeps it for its whole life, so two readings of
    ///     one device compare the same library; a reading before the device initialized has no library.
    /// </remarks>
    internal static NativeSceneResourceCounts Read(ShaderPipelineLibrary? library)
    {
        var shaders = ShaderCompiler.CacheStatistics;
        var pipelines = library?.Statistics ?? default;
        return new NativeSceneResourceCounts(shaders.Compilations, shaders.Hits, pipelines.Pipelines,
            pipelines.PipelineHits);
    }

    /// <summary>Subtracts an earlier reading, never going below zero.</summary>
    /// <param name="earlier">A reading taken before this one.</param>
    /// <returns>What happened between the two readings.</returns>
    internal NativeSceneResourceCounts Since(NativeSceneResourceCounts earlier)
    {
        return new NativeSceneResourceCounts(Math.Max(0, ShaderCompilations - earlier.ShaderCompilations),
            Math.Max(0, ShaderCacheHits - earlier.ShaderCacheHits),
            Math.Max(0, PipelinesCreated - earlier.PipelinesCreated),
            Math.Max(0, PipelinesReused - earlier.PipelinesReused));
    }
}
