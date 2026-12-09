using System.Globalization;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Supplies the default scene backend's embedded programs and exact policy to the shared shader compiler.</summary>
/// <remarks>
///     The <c>neutral</c> inventory (<see cref="CreateInventory" />) lists every request the scene, palette-light and
///     screen-background passes make of the compiler, with the definitions they write in front of the source text, so the
///     bytes a pack serves are the bytes these call paths compile.
/// </remarks>
internal static class SceneShaderCompiler
{
    /// <summary>The exact manifest resource; no application asset path participates in loading.</summary>
    internal const string ResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.Scene.hlsl";

    /// <summary>The identifier of Shared's scene shader set, its inventory and its pack.</summary>
    internal const string InventoryIdentifier = "neutral";

    /// <summary>The names the three programs give their entry points: VS, PS or CS, then a capitalized word.</summary>
    internal const string EntryPointNames = "^(?:VS|PS|CS)[A-Z][A-Za-z0-9_]*$";

    private static readonly Lazy<ShaderInventory> EmbeddedInventory = new(CreateEmbeddedInventory);

    /// <summary>Gets the manifest resources of the three programs the set ships.</summary>
    internal static IReadOnlyList<string> SourceNames { get; } =
        [ResourceName, ScenePaletteLightPipelines.ResourceName, SceneScreenBackgroundPipeline.ResourceName];

    /// <summary>Gets the <c>neutral</c> inventory over this assembly's embedded programs.</summary>
    internal static ShaderInventory Inventory => EmbeddedInventory.Value;

    /// <summary>Reads the complete owned shader text from this optional renderer assembly.</summary>
    /// <returns>The embedded HLSL source as managed text.</returns>
    /// <exception cref="InvalidOperationException">The compiled assembly lacks its required shader resource.</exception>
    internal static string ReadSource()
    {
        return ReadSource(ResourceName);
    }

    /// <summary>Reads another complete owned program embedded beside the scene shader.</summary>
    /// <param name="resourceName">The exact manifest resource name of the program.</param>
    /// <returns>The embedded HLSL source as managed text.</returns>
    /// <exception cref="InvalidOperationException">The compiled assembly lacks the named shader resource.</exception>
    internal static string ReadSource(string resourceName)
    {
        using var stream = typeof(SceneShaderCompiler).Assembly.GetManifestResourceStream(resourceName)
                           ?? throw new InvalidOperationException("The native scene shader resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Compiles a default scene entry with its existing strict IEEE, optimization and warning policy.</summary>
    /// <param name="source">Complete shader text; includes are deliberately unsupported.</param>
    /// <param name="entryPoint">Exact vertex or pixel shader entry point.</param>
    /// <param name="profile">Explicit shader-model target, such as vs_5_1 or ps_5_1.</param>
    /// <returns>Owned managed bytecode with no remaining compiler blob dependency.</returns>
    /// <exception cref="ArgumentNullException">A compiler input is null.</exception>
    /// <exception cref="InvalidOperationException">Compilation fails or returns no bytecode; native diagnostics are included.</exception>
    internal static byte[] Compile(string source, string entryPoint, string profile)
    {
        return Compile(ResourceName, source, entryPoint, profile);
    }

    /// <summary>Compiles an entry of another embedded program under the same strict policy and its own diagnostic name.</summary>
    /// <param name="resourceName">The program's manifest resource name, reported by compiler diagnostics.</param>
    /// <param name="source">Complete shader text; includes are deliberately unsupported.</param>
    /// <param name="entryPoint">Exact vertex or pixel shader entry point.</param>
    /// <param name="profile">Explicit shader-model target, such as vs_5_1 or ps_5_1.</param>
    /// <returns>Owned managed bytecode with no remaining compiler blob dependency.</returns>
    /// <exception cref="ArgumentNullException">A compiler input is null.</exception>
    /// <exception cref="InvalidOperationException">Compilation fails or returns no bytecode; native diagnostics are included.</exception>
    internal static byte[] Compile(string resourceName, string source, string entryPoint, string profile)
    {
        return ShaderCompiler.CompileSource(new ShaderSource(resourceName, source), entryPoint, profile,
            flags: ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                   ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors);
    }

    /// <summary>Creates the <c>neutral</c> inventory over a provider of the three programs.</summary>
    /// <param name="sources">Resolves <see cref="SourceNames" /> to the programs' texts.</param>
    /// <returns>Twenty-five permutations: fifteen of the scene program, eight of palette light, two of the background.</returns>
    /// <remarks>
    ///     The scene's variants keep the definitions their call sites write in front of the text, in the same order; they
    ///     become ordinary definitions when the set moves to shader model 6.0. Palette light passes its definitions as
    ///     macros: the three of <see cref="ScenePaletteLightPipelines.Macros" />, which depend only on whether the first
    ///     and second Int32 streams and the position stream are bound. A second Int32 stream is bound only after a first,
    ///     so six of the eight combinations occur, and both pixel entries compile with the definitions of signature 0.
    /// </remarks>
    internal static ShaderInventory CreateInventory(IShaderSourceProvider sources)
    {
        return new ShaderInventory(InventoryIdentifier, sources, Permutations());
    }

    /// <summary>Creates the <c>neutral</c> inventory over this assembly's embedded programs.</summary>
    /// <returns>The inventory.</returns>
    private static ShaderInventory CreateEmbeddedInventory()
    {
        return CreateInventory(new ShaderSourceTable(SourceNames, ReadSource));
    }

    /// <summary>Lists the requests of ScenePipelineResources, ScenePaletteLightRoute and SceneScreenBackgroundPass.</summary>
    /// <returns>Every distinct request, each once.</returns>
    private static IEnumerable<ShaderPermutation> Permutations()
    {
        yield return Scene("VSMain", ShaderStage.Vertex, "vertex program of every scene family");
        yield return Scene("VSSelection", ShaderStage.Vertex, "selection outline");
        yield return Scene("PSSelection", ShaderStage.Pixel, "selection outline");
        yield return Scene("VSFullscreen", ShaderStage.Vertex, "opaque-scene downsample");
        yield return Scene("PSDownsample", ShaderStage.Pixel, "opaque-scene downsample");
        yield return Scene("PSInspection", ShaderStage.Pixel, "surface inspection");
        foreach (var samples in (string[])["1", "4"])
        {
            yield return Scene("PSMain", ShaderStage.Pixel, $"ordinary materials at {samples} sample(s)",
                ("SCENE_SAMPLE_COUNT", samples));
            yield return Scene("PSMain", ShaderStage.Pixel, $"stock display blend at {samples} sample(s)",
                ("SCENE_DISPLAY_BLEND", "1"), ("SCENE_SAMPLE_COUNT", samples));
            yield return Scene("PSMain", ShaderStage.Pixel, $"view-depth offset at {samples} sample(s)",
                ("SCENE_VIEW_DEPTH_OFFSET", "1"), ("SCENE_SAMPLE_COUNT", samples));
        }

        yield return Scene("PSMain", ShaderStage.Pixel, "sample-frequency transmission at four samples",
            ("SCENE_SAMPLE_COUNT", "4"), ("SCENE_TRANSMISSION_SAMPLES", "1"));
        yield return Scene("VSMain", ShaderStage.Vertex, "view-depth inspection", ("SCENE_VIEW_DEPTH_OFFSET", "1"));
        yield return Scene("PSInspection", ShaderStage.Pixel, "view-depth inspection", ("SCENE_VIEW_DEPTH_OFFSET", "1"));

        yield return PaletteLight(ScenePaletteLightPipelines.ColorEntry, ShaderStage.Pixel, 0, "palette light color pass");
        yield return PaletteLight(ScenePaletteLightPipelines.InspectionEntry, ShaderStage.Pixel, 0,
            "palette light inspection pass");
        foreach (var signature in (int[])[0, 1, 1 + 5, 25, 1 + 25, 1 + 5 + 25])
        {
            yield return PaletteLight(ScenePaletteLightPipelines.VertexEntry, ShaderStage.Vertex, signature,
                "palette light vertex program of every input signature that binds the same streams as signature " +
                signature.ToString(CultureInfo.InvariantCulture));
        }

        yield return new ShaderPermutation(SceneScreenBackgroundPipeline.ResourceName,
            SceneScreenBackgroundPipeline.VertexEntry, ShaderStage.Vertex, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "screen background");
        yield return new ShaderPermutation(SceneScreenBackgroundPipeline.ResourceName,
            SceneScreenBackgroundPipeline.PixelEntry, ShaderStage.Pixel, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "screen background");
    }

    /// <summary>Describes one request of the scene program.</summary>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="purpose">Why the request exists.</param>
    /// <param name="prepended">The definitions the call site writes in front of the text, in its order.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation Scene(string entryPoint, ShaderStage stage, string purpose,
        params (string Name, string Value)[] prepended)
    {
        return new ShaderPermutation(ResourceName, entryPoint, stage, ShaderModel.Model5_1, ShaderCompileOptions.Strict,
            purpose, prependedDefinitions: prepended.Select(static pair => new ShaderMacro(pair.Name, pair.Value)));
    }

    /// <summary>Describes one request of the palette light program.</summary>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="signature">The input signature whose definitions the call site passes.</param>
    /// <param name="purpose">Why the request exists.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation PaletteLight(string entryPoint, ShaderStage stage, int signature,
        string purpose)
    {
        return new ShaderPermutation(ScenePaletteLightPipelines.ResourceName, entryPoint, stage, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, purpose, ScenePaletteLightPipelines.Macros(signature));
    }
}
