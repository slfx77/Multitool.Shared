// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>One compile request one of today's three call sites makes, and the call that makes it.</summary>
/// <param name="SourceName">The source name the call passes to the compiler.</param>
/// <param name="Text">The exact text the call compiles.</param>
/// <param name="EntryPoint">The entry point.</param>
/// <param name="Profile">The profile.</param>
/// <param name="Macros">The macros the call passes, in order.</param>
/// <param name="Flags">The flags the call passes.</param>
/// <param name="Site">The call site and branch, for failure messages.</param>
/// <param name="Compile">Compiles through the same helper the call site uses.</param>
internal sealed record NeutralCallPathRequest(string SourceName, string Text, string EntryPoint, string Profile,
    IReadOnlyList<ShaderMacro> Macros, ShaderFlags Flags, string Site, Func<byte[]> Compile)
{
    /// <summary>The flags of SceneShaderCompiler, written out as the call sites have them.</summary>
    private const ShaderFlags SceneFlags = ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                                           ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors;

    /// <summary>
    ///     Lists the requests of ScenePipelineResources (both admitted sample counts, every lazy family),
    ///     ScenePaletteLightRoute (every input signature a layout can produce) and SceneScreenBackgroundPass, with the text
    ///     each builds, copied from the call sites' expressions.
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
            Scene(requests, source, "VSMain", "vs_5_1", "Initialize");
            Scene(requests, samples + source, "PSMain", "ps_5_1", "Initialize");
            Scene(requests, source, "VSSelection", "vs_5_1", "Initialize");
            Scene(requests, source, "PSSelection", "ps_5_1", "Initialize");
            Scene(requests, source, "VSFullscreen", "vs_5_1", "Initialize");
            Scene(requests, source, "PSDownsample", "ps_5_1", "Initialize");
            Scene(requests, source, "VSMain", "vs_5_1", "PrepareDisplayBlendPipelines");
            Scene(requests, "#define SCENE_DISPLAY_BLEND 1\n" + samples + source, "PSMain", "ps_5_1",
                "PrepareDisplayBlendPipelines");
            if (sampleCount != 1)
            {
                Scene(requests, source, "VSMain", "vs_5_1", "PrepareTransmissionPipelines");
                Scene(requests, "#define SCENE_SAMPLE_COUNT 4\n#define SCENE_TRANSMISSION_SAMPLES 1\n" + source,
                    "PSMain", "ps_5_1", "PrepareTransmissionPipelines");
            }

            Scene(requests, source, "VSMain", "vs_5_1", "PrepareViewDepthOffsetPipelines");
            Scene(requests, "#define SCENE_VIEW_DEPTH_OFFSET 1\n" + samples + source, "PSMain", "ps_5_1",
                "PrepareViewDepthOffsetPipelines");
            var depth = "#define SCENE_VIEW_DEPTH_OFFSET 1\n" + source;
            Scene(requests, depth, "VSMain", "vs_5_1", "InitializeViewDepthInspectionPipelines");
            Scene(requests, depth, "PSInspection", "ps_5_1", "InitializeViewDepthInspectionPipelines");
            Scene(requests, source, "VSMain", "vs_5_1", "InitializeInspectionPipelines");
            Scene(requests, source, "PSInspection", "ps_5_1", "InitializeInspectionPipelines");
        }

        var palette = read(ScenePaletteLightPipelines.ResourceName);
        foreach (var entry in (string[])[ScenePaletteLightPipelines.ColorEntry, ScenePaletteLightPipelines.InspectionEntry])
        {
            requests.Add(new NeutralCallPathRequest(ScenePaletteLightPipelines.ResourceName, palette, entry,
                ScenePaletteLightPipelines.PixelProfile, ScenePaletteLightPipelines.Macros(0),
                ScenePaletteLightPipelines.Flags, "ScenePaletteLightRoute.Initialize",
                () => ScenePaletteLightPipelines.Compile(palette, entry, ScenePaletteLightPipelines.PixelProfile)));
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
            requests.Add(new NeutralCallPathRequest(ScenePaletteLightPipelines.ResourceName, palette,
                ScenePaletteLightPipelines.VertexEntry, ScenePaletteLightPipelines.VertexProfile, macros,
                ScenePaletteLightPipelines.Flags, $"ScenePaletteLightRoute.Initialize signature {signature}",
                () => ScenePaletteLightPipelines.Compile(palette, ScenePaletteLightPipelines.VertexEntry,
                    ScenePaletteLightPipelines.VertexProfile, macros)));
        }

        var background = read(SceneScreenBackgroundPipeline.ResourceName);
        (string Entry, string Profile)[] backgroundEntries =
        [
            (SceneScreenBackgroundPipeline.VertexEntry, SceneScreenBackgroundPipeline.VertexProfile),
            (SceneScreenBackgroundPipeline.PixelEntry, SceneScreenBackgroundPipeline.PixelProfile)
        ];
        foreach (var (entry, profile) in backgroundEntries)
        {
            requests.Add(new NeutralCallPathRequest(SceneScreenBackgroundPipeline.ResourceName, background, entry,
                profile, [], SceneFlags, "SceneScreenBackgroundPass.Initialize",
                () => SceneShaderCompiler.Compile(SceneScreenBackgroundPipeline.ResourceName, background, entry,
                    profile)));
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
    /// <param name="text">The text the call builds.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="profile">The profile.</param>
    /// <param name="site">The method that makes the call.</param>
    private static void Scene(List<NeutralCallPathRequest> requests, string text, string entryPoint, string profile,
        string site)
    {
        requests.Add(new NeutralCallPathRequest(SceneShaderCompiler.ResourceName, text, entryPoint, profile, [],
            SceneFlags, "ScenePipelineResources." + site,
            () => SceneShaderCompiler.Compile(text, entryPoint, profile)));
    }
}
