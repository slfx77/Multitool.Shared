// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>One request one of Shared's four call sites makes: the compile it made until RC1 part 2 and its pack lookup.</summary>
/// <param name="SourceName">The source name the call passes to the compiler.</param>
/// <param name="Text">The exact text the call compiles.</param>
/// <param name="EntryPoint">The entry point.</param>
/// <param name="Profile">The profile.</param>
/// <param name="Macros">The macros the call passes, in order.</param>
/// <param name="Flags">The flags the call passes.</param>
/// <param name="Site">The call site and branch, for failure messages.</param>
/// <param name="Compile">Compiles as the call site did until RC1 part 2 (<see cref="NeutralShaderCompile" />).</param>
/// <param name="Lookup">Asks a folder's <c>neutral</c> pack as the call site does now, with the same arguments.</param>
internal sealed record NeutralCallPathRequest(string SourceName, string Text, string EntryPoint, string Profile,
    IReadOnlyList<ShaderMacro> Macros, ShaderFlags Flags, string Site, Func<byte[]> Compile,
    Func<ShaderPackFolder, ReadOnlyMemory<byte>> Lookup)
{
    /// <summary>
    ///     Lists the requests of ScenePipelineResources (both admitted sample counts, every lazy family),
    ///     ScenePaletteLightRoute (every input signature a layout can produce) and SceneScreenBackgroundPass, with the text
    ///     each built, copied from the call sites' expressions before RC1 part 2, and the lookup each makes now, copied
    ///     from the call sites' expressions after it; and ScenePs1GpuRoute (the packet program unordered and ordered,
    ///     and the display program), which arrived after RC1 part 2 and whose compile is the strict compile of its text
    ///     with its definitions.
    /// </summary>
    /// <param name="read">Reads a program by its manifest name.</param>
    /// <returns>Every request, with repeats where a call site repeats one.</returns>
    internal static List<NeutralCallPathRequest> All(Func<string, string> read)
    {
        var requests = new List<NeutralCallPathRequest>();
        var source = read(SceneShaderCompiler.ResourceName);
        foreach (var sampleCount in (uint[])[1, 4])
        {
            var samples = "#define SCENE_SAMPLE_COUNT " + (sampleCount == 4 ? "4\n" : "1\n");
            var count = ("SCENE_SAMPLE_COUNT", SceneShaderCompiler.SampleCountDefinition(sampleCount));
            Scene(requests, source, "VSMain", "vs_5_1", "Initialize", ShaderStage.Vertex);
            Scene(requests, samples + source, "PSMain", "ps_5_1", "Initialize", ShaderStage.Pixel, count);
            Scene(requests, source, "VSSelection", "vs_5_1", "Initialize", ShaderStage.Vertex);
            Scene(requests, source, "PSSelection", "ps_5_1", "Initialize", ShaderStage.Pixel);
            Scene(requests, source, "VSFullscreen", "vs_5_1", "Initialize", ShaderStage.Vertex);
            Scene(requests, source, "PSDownsample", "ps_5_1", "Initialize", ShaderStage.Pixel);
            Scene(requests, source, "VSMain", "vs_5_1", "PrepareDisplayBlendPipelines", ShaderStage.Vertex);
            Scene(requests, "#define SCENE_DISPLAY_BLEND 1\n" + samples + source, "PSMain", "ps_5_1",
                "PrepareDisplayBlendPipelines", ShaderStage.Pixel, ("SCENE_DISPLAY_BLEND", "1"), count);
            if (sampleCount != 1)
            {
                Scene(requests, source, "VSMain", "vs_5_1", "PrepareTransmissionPipelines", ShaderStage.Vertex);
                Scene(requests, "#define SCENE_SAMPLE_COUNT 4\n#define SCENE_TRANSMISSION_SAMPLES 1\n" + source,
                    "PSMain", "ps_5_1", "PrepareTransmissionPipelines", ShaderStage.Pixel, ("SCENE_SAMPLE_COUNT", "4"),
                    ("SCENE_TRANSMISSION_SAMPLES", "1"));
            }

            Scene(requests, source, "VSMain", "vs_5_1", "PrepareViewDepthOffsetPipelines", ShaderStage.Vertex);
            Scene(requests, "#define SCENE_VIEW_DEPTH_OFFSET 1\n" + samples + source, "PSMain", "ps_5_1",
                "PrepareViewDepthOffsetPipelines", ShaderStage.Pixel, ("SCENE_VIEW_DEPTH_OFFSET", "1"), count);
            var depth = "#define SCENE_VIEW_DEPTH_OFFSET 1\n" + source;
            Scene(requests, depth, "VSMain", "vs_5_1", "InitializeViewDepthInspectionPipelines", ShaderStage.Vertex,
                ("SCENE_VIEW_DEPTH_OFFSET", "1"));
            Scene(requests, depth, "PSInspection", "ps_5_1", "InitializeViewDepthInspectionPipelines",
                ShaderStage.Pixel, ("SCENE_VIEW_DEPTH_OFFSET", "1"));
            Scene(requests, source, "VSMain", "vs_5_1", "InitializeInspectionPipelines", ShaderStage.Vertex);
            Scene(requests, source, "PSInspection", "ps_5_1", "InitializeInspectionPipelines", ShaderStage.Pixel);
        }

        var palette = read(ScenePaletteLightPipelines.ResourceName);
        foreach (var entry in (string[])[ScenePaletteLightPipelines.ColorEntry, ScenePaletteLightPipelines.InspectionEntry])
        {
            requests.Add(new NeutralCallPathRequest(ScenePaletteLightPipelines.ResourceName, palette, entry,
                ScenePaletteLightPipelines.PixelProfile, ScenePaletteLightPipelines.Macros(0),
                NeutralShaderCompile.Flags, "ScenePaletteLightRoute.Initialize",
                () => NeutralShaderCompile.PaletteLight(palette, entry, ScenePaletteLightPipelines.PixelProfile),
                packs => SceneShaderCompiler.PaletteLightBytecode(packs, entry, ShaderStage.Pixel, 0)));
        }

        for (var signature = 0; signature < 50; signature++)
        {
            var (first, second, _) = ScenePaletteLightInputLayout.Decode(signature);
            if (first == 0 && second > 0)
            {
                // ScenePaletteLightInputLayout.Create binds a second Int32 stream only after a first.
                continue;
            }

            var macros = ScenePaletteLightPipelines.Macros(signature);
            var bound = signature;
            requests.Add(new NeutralCallPathRequest(ScenePaletteLightPipelines.ResourceName, palette,
                ScenePaletteLightPipelines.VertexEntry, ScenePaletteLightPipelines.VertexProfile, macros,
                NeutralShaderCompile.Flags, $"ScenePaletteLightRoute.Initialize signature {signature}",
                () => NeutralShaderCompile.PaletteLight(palette, ScenePaletteLightPipelines.VertexEntry,
                    ScenePaletteLightPipelines.VertexProfile, macros),
                packs => SceneShaderCompiler.PaletteLightBytecode(packs, ScenePaletteLightPipelines.VertexEntry,
                    ShaderStage.Vertex, bound)));
        }

        var ps1 = read(ScenePs1GpuPipelines.ResourceName);
        foreach (var ordering in (bool[])[false, true])
        {
            (string Entry, string Profile, ShaderStage Stage, bool Ordering)[] ps1Entries =
            [
                (ScenePs1GpuPipelines.VertexEntry, ScenePs1GpuPipelines.VertexProfile, ShaderStage.Vertex, false),
                (ScenePs1GpuPipelines.CornerVertexEntry, ScenePs1GpuPipelines.VertexProfile, ShaderStage.Vertex,
                    false),
                (ScenePs1GpuPipelines.ColorEntry, ScenePs1GpuPipelines.PixelProfile, ShaderStage.Pixel, ordering),
                (ScenePs1GpuPipelines.InspectionEntry, ScenePs1GpuPipelines.PixelProfile, ShaderStage.Pixel, ordering)
            ];
            foreach (var (entry, profile, stage, defined) in ps1Entries)
            {
                var macros = ScenePs1GpuPipelines.Macros(defined);
                requests.Add(new NeutralCallPathRequest(ScenePs1GpuPipelines.ResourceName, ps1, entry, profile, macros,
                    NeutralShaderCompile.Flags, $"ScenePs1GpuRoute.Initialize ordering {ordering}",
                    () => ShaderCompiler.CompileSource(new ShaderSource(ScenePs1GpuPipelines.ResourceName, ps1), entry,
                        profile, macros: macros, flags: NeutralShaderCompile.Flags),
                    packs => ScenePs1GpuEntries.Bytecode(packs, ScenePs1GpuSurfaceKind.Packet, entry, stage,
                        defined)));
            }
        }

        var display = read(ScenePs1GpuPipelines.DisplayResourceName);
        (string Entry, string Profile, ShaderStage Stage)[] displayEntries =
        [
            (ScenePs1GpuPipelines.DisplayVertexEntry, ScenePs1GpuPipelines.VertexProfile, ShaderStage.Vertex),
            (ScenePs1GpuPipelines.DisplayCornerVertexEntry, ScenePs1GpuPipelines.VertexProfile, ShaderStage.Vertex),
            (ScenePs1GpuPipelines.DisplayColorEntry, ScenePs1GpuPipelines.PixelProfile, ShaderStage.Pixel),
            (ScenePs1GpuPipelines.DisplayInspectionEntry, ScenePs1GpuPipelines.PixelProfile, ShaderStage.Pixel)
        ];
        foreach (var (entry, profile, stage) in displayEntries)
        {
            requests.Add(new NeutralCallPathRequest(ScenePs1GpuPipelines.DisplayResourceName, display, entry, profile,
                [], NeutralShaderCompile.Flags, "ScenePs1GpuRoute.Initialize display",
                () => NeutralShaderCompile.Named(ScenePs1GpuPipelines.DisplayResourceName, display, entry, profile),
                packs => ScenePs1GpuEntries.Bytecode(packs, ScenePs1GpuSurfaceKind.Display, entry, stage, false)));
        }

        var background = read(SceneScreenBackgroundPipeline.ResourceName);
        (string Entry, string Profile, ShaderStage Stage)[] backgroundEntries =
        [
            (SceneScreenBackgroundPipeline.VertexEntry, SceneScreenBackgroundPipeline.VertexProfile,
                ShaderStage.Vertex),
            (SceneScreenBackgroundPipeline.PixelEntry, SceneScreenBackgroundPipeline.PixelProfile, ShaderStage.Pixel)
        ];
        foreach (var (entry, profile, stage) in backgroundEntries)
        {
            requests.Add(new NeutralCallPathRequest(SceneScreenBackgroundPipeline.ResourceName, background, entry,
                profile, [], NeutralShaderCompile.Flags, "SceneScreenBackgroundPass.Initialize",
                () => NeutralShaderCompile.Named(SceneScreenBackgroundPipeline.ResourceName, background, entry,
                    profile),
                packs => SceneShaderCompiler.ScreenBackgroundBytecode(packs, entry, stage)));
        }

        return requests;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Site}: {SourceName} [{EntryPoint}/{Profile}]";
    }

    /// <summary>Adds one request of ScenePipelineResources.</summary>
    /// <param name="requests">The list.</param>
    /// <param name="text">The text the call built.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="profile">The profile.</param>
    /// <param name="site">The method that makes the call.</param>
    /// <param name="stage">The stage the lookup names.</param>
    /// <param name="prepended">The definitions the lookup names, in the order the text wrote them.</param>
    private static void Scene(List<NeutralCallPathRequest> requests, string text, string entryPoint, string profile,
        string site, ShaderStage stage, params (string Name, string Value)[] prepended)
    {
        requests.Add(new NeutralCallPathRequest(SceneShaderCompiler.ResourceName, text, entryPoint, profile, [],
            NeutralShaderCompile.Flags, "ScenePipelineResources." + site,
            () => NeutralShaderCompile.Scene(text, entryPoint, profile),
            packs => SceneShaderCompiler.SceneBytecode(packs, entryPoint, stage, prepended)));
    }
}
