// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The shader, shader-pack and pipeline-library counts read together, so two readings tell what a span created.</summary>
/// <param name="ShaderCompilations">Native shader compilations in the process.</param>
/// <param name="ShaderCacheHits">Shader compile requests answered from the process cache.</param>
/// <param name="ShaderPacksRead">Shader packs read from the application's folder and accepted.</param>
/// <param name="ShaderPackEntriesServed">Bytecode requests answered from the application's shader packs.</param>
/// <param name="ShaderPackFailures">
///     Bytecode requests the application's shader packs failed: a pack missing or rejected, or a key absent.
/// </param>
/// <param name="PipelinesCreated">Pipelines the device's library keeps, each one created there.</param>
/// <param name="PipelinesReused">Pipeline requests the device's library answered with a kept pipeline.</param>
/// <remarks>
///     A reading holds running totals; the difference of two readings holds what happened between them. Shared's scene
///     passes and the routes that follow them read their bytecode from packs, so their requests count as pack entries
///     served, not as compilations or cache hits; routes that still compile at run time count as before.
/// </remarks>
internal readonly record struct NativeSceneResourceCounts(
    long ShaderCompilations,
    long ShaderCacheHits,
    long ShaderPacksRead,
    long ShaderPackEntriesServed,
    long ShaderPackFailures,
    long PipelinesCreated,
    long PipelinesReused)
{
    /// <summary>Reads the process shader counts, the application's pack counts and a device's pipeline counts now.</summary>
    /// <param name="library">The device's pipeline library, or null, which counts no pipelines.</param>
    /// <returns>The running totals.</returns>
    /// <remarks>
    ///     A device creates its one library when it initializes and keeps it for its whole life, so two readings of
    ///     one device compare the same library; a reading before the device initialized has no library.
    /// </remarks>
    internal static NativeSceneResourceCounts Read(ShaderPipelineLibrary? library)
    {
        return Read(library, ShaderPackFolder.Application);
    }

    /// <summary>Reads the process shader counts, a pack folder's counts and a device's pipeline counts now.</summary>
    /// <param name="library">The device's pipeline library, or null, which counts no pipelines.</param>
    /// <param name="packs">The pack folder the renderer reads, normally <see cref="ShaderPackFolder.Application" />.</param>
    /// <returns>The running totals.</returns>
    internal static NativeSceneResourceCounts Read(ShaderPipelineLibrary? library, ShaderPackFolder packs)
    {
        ArgumentNullException.ThrowIfNull(packs);
        var shaders = ShaderCompiler.CacheStatistics;
        var packed = packs.Statistics;
        var pipelines = library?.Statistics ?? default;
        return new NativeSceneResourceCounts(shaders.Compilations, shaders.Hits, packed.PacksRead,
            packed.EntriesServed, packed.Failures, pipelines.Pipelines, pipelines.PipelineHits);
    }

    /// <summary>Subtracts an earlier reading, never going below zero.</summary>
    /// <param name="earlier">A reading taken before this one.</param>
    /// <returns>What happened between the two readings.</returns>
    internal NativeSceneResourceCounts Since(NativeSceneResourceCounts earlier)
    {
        return new NativeSceneResourceCounts(Math.Max(0, ShaderCompilations - earlier.ShaderCompilations),
            Math.Max(0, ShaderCacheHits - earlier.ShaderCacheHits),
            Math.Max(0, ShaderPacksRead - earlier.ShaderPacksRead),
            Math.Max(0, ShaderPackEntriesServed - earlier.ShaderPackEntriesServed),
            Math.Max(0, ShaderPackFailures - earlier.ShaderPackFailures),
            Math.Max(0, PipelinesCreated - earlier.PipelinesCreated),
            Math.Max(0, PipelinesReused - earlier.PipelinesReused));
    }
}
