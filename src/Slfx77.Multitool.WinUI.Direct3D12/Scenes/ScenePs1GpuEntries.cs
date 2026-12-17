// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     The program a PS1 GPU surface kind draws with: its manifest resource, its four entries and their bytecode.
/// </summary>
/// <remarks>
///     ScenePs1GpuRoute takes the entries from the <c>neutral</c> pack through <see cref="Bytecode" />; the D3D12
///     tests' WARP harness compiles the same entries from the same resource, so the choice lives here once. A
///     <see cref="ScenePs1GpuSurfaceKind.Packet" /> surface draws ScenePs1Gpu.hlsl, whose pixel entries take the
///     ordering definition; a <see cref="ScenePs1GpuSurfaceKind.Display" /> surface draws ScenePs1GpuDisplay.hlsl,
///     whose entries take none.
/// </remarks>
internal static class ScenePs1GpuEntries
{
    /// <summary>Names the program a surface kind draws with.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The manifest resource and the vertex, corner vertex, colour and inspection entries.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is undefined.</exception>
    internal static (string Resource, string Vertex, string CornerVertex, string Color, string Inspection) For(
        ScenePs1GpuSurfaceKind kind)
    {
        return kind switch
        {
            ScenePs1GpuSurfaceKind.Packet => (ScenePs1GpuPipelines.ResourceName, ScenePs1GpuPipelines.VertexEntry,
                ScenePs1GpuPipelines.CornerVertexEntry, ScenePs1GpuPipelines.ColorEntry,
                ScenePs1GpuPipelines.InspectionEntry),
            ScenePs1GpuSurfaceKind.Display => (ScenePs1GpuPipelines.DisplayResourceName,
                ScenePs1GpuPipelines.DisplayVertexEntry, ScenePs1GpuPipelines.DisplayCornerVertexEntry,
                ScenePs1GpuPipelines.DisplayColorEntry, ScenePs1GpuPipelines.DisplayInspectionEntry),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The PS1 GPU surface kind is undefined.")
        };
    }

    /// <summary>Takes one entry of a kind's program from the <c>neutral</c> pack.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="kind">The kind whose program holds the entry.</param>
    /// <param name="entryPoint">One of the entries <see cref="For" /> names for the kind.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="ordering">
    ///     Whether a packet pixel entry writes the ordering key as its depth; a display entry has no such variant.
    /// </param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ArgumentNullException">The packs are null.</exception>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the entry.</exception>
    internal static ReadOnlyMemory<byte> Bytecode(ShaderPackFolder packs, ScenePs1GpuSurfaceKind kind,
        string entryPoint, ShaderStage stage, bool ordering)
    {
        return kind == ScenePs1GpuSurfaceKind.Display
            ? SceneShaderCompiler.Ps1GpuDisplayBytecode(packs, entryPoint, stage)
            : SceneShaderCompiler.Ps1GpuBytecode(packs, entryPoint, stage, ordering);
    }
}
