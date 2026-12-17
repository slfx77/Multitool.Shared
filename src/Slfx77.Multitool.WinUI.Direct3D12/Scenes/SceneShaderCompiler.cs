// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>States the default scene backend's embedded programs as the <c>neutral</c> inventory and serves its pack.</summary>
/// <remarks>
///     <para>
///         The <c>neutral</c> inventory (<see cref="CreateInventory" />) lists every request the scene, palette-light,
///         screen-background and PS1 GPU passes make, with the definitions they write in front of the source text. The passes take
///         their bytecode from the <c>neutral</c> pack beside the executable through the lookups here, which build each
///         request's permutation exactly as the inventory builds it; nothing compiles at run time.
///     </para>
///     <para>
///         The pack tool links this file and compiles the inventory at build time, so the inventory, the lookups and the
///         pack agree by construction. The compile path the passes used until RC1 part 2 is kept by the tests that prove
///         the pack's bytes equal it.
///     </para>
/// </remarks>
internal static class SceneShaderCompiler
{
    /// <summary>The exact manifest resource; no application asset path participates in loading.</summary>
    internal const string ResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.Scene.hlsl";

    /// <summary>The identifier of Shared's scene shader set, its inventory and its pack.</summary>
    internal const string InventoryIdentifier = "neutral";

    /// <summary>The names the five programs give their entry points: VS, PS or CS, then a capitalized word.</summary>
    internal const string EntryPointNames = "^(?:VS|PS|CS)[A-Z][A-Za-z0-9_]*$";

    /// <summary>The purpose of a lookup's permutation; the key, which is all a lookup uses, does not include it.</summary>
    private const string Request = "a call site's request";

    private static readonly Lazy<ShaderInventory> EmbeddedInventory = new(CreateEmbeddedInventory);

    /// <summary>Gets the manifest resources of the five programs the set ships.</summary>
    internal static IReadOnlyList<string> SourceNames { get; } =
    [
        ResourceName, ScenePaletteLightPipelines.ResourceName, SceneScreenBackgroundPipeline.ResourceName,
        ScenePs1GpuPipelines.ResourceName, ScenePs1GpuPipelines.DisplayResourceName
    ];

    /// <summary>Gets the <c>neutral</c> inventory over this assembly's embedded programs.</summary>
    internal static ShaderInventory Inventory => EmbeddedInventory.Value;

    /// <summary>Reads one of the set's complete programs embedded in this assembly.</summary>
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

    /// <summary>Serves a scene program entry from the <c>neutral</c> pack, as ScenePipelineResources asks for it.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="prepended">The definitions the request writes in front of the text, in its order.</param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the request.</exception>
    internal static ReadOnlyMemory<byte> SceneBytecode(ShaderPackFolder packs, string entryPoint, ShaderStage stage,
        params (string Name, string Value)[] prepended)
    {
        ArgumentNullException.ThrowIfNull(packs);
        return packs.GetBytecode(Inventory, ScenePermutation(entryPoint, stage, Request, prepended));
    }

    /// <summary>Serves a palette light entry from the <c>neutral</c> pack, as ScenePaletteLightRoute asks for it.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="signature">The input layout signature; pixel entries use signature 0.</param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the request.</exception>
    /// <remarks>Signatures that bind the same streams share one entry, because the key holds only the definitions.</remarks>
    internal static ReadOnlyMemory<byte> PaletteLightBytecode(ShaderPackFolder packs, string entryPoint,
        ShaderStage stage, int signature)
    {
        ArgumentNullException.ThrowIfNull(packs);
        return packs.GetBytecode(Inventory, PaletteLightPermutation(entryPoint, stage, signature, Request));
    }

    /// <summary>Serves a screen background entry from the <c>neutral</c> pack, as SceneScreenBackgroundPass asks for it.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the request.</exception>
    internal static ReadOnlyMemory<byte> ScreenBackgroundBytecode(ShaderPackFolder packs, string entryPoint,
        ShaderStage stage)
    {
        ArgumentNullException.ThrowIfNull(packs);
        return packs.GetBytecode(Inventory, ScreenBackgroundPermutation(entryPoint, stage, Request));
    }

    /// <summary>Serves a PS1 GPU entry from the <c>neutral</c> pack, as ScenePs1GpuRoute asks for it.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="ordering">Whether the pixel entry writes the ordering key as its depth; the vertex entry passes false.</param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the request.</exception>
    internal static ReadOnlyMemory<byte> Ps1GpuBytecode(ShaderPackFolder packs, string entryPoint, ShaderStage stage,
        bool ordering)
    {
        ArgumentNullException.ThrowIfNull(packs);
        return packs.GetBytecode(Inventory, Ps1GpuPermutation(entryPoint, stage, ordering, Request));
    }

    /// <summary>Serves a PS1 GPU display entry from the <c>neutral</c> pack, as ScenePs1GpuRoute asks for one.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the request.</exception>
    internal static ReadOnlyMemory<byte> Ps1GpuDisplayBytecode(ShaderPackFolder packs, string entryPoint,
        ShaderStage stage)
    {
        ArgumentNullException.ThrowIfNull(packs);
        return packs.GetBytecode(Inventory, Ps1GpuDisplayPermutation(entryPoint, stage, Request));
    }

    /// <summary>The value of SCENE_SAMPLE_COUNT for an admitted sample count.</summary>
    /// <param name="sampleCount">One or four.</param>
    /// <returns>"4" for four samples, otherwise "1".</returns>
    internal static string SampleCountDefinition(uint sampleCount)
    {
        return sampleCount == 4 ? "4" : "1";
    }

    /// <summary>Creates the <c>neutral</c> inventory over a provider of the five programs.</summary>
    /// <param name="sources">Resolves <see cref="SourceNames" /> to the programs' texts.</param>
    /// <returns>
    ///     Thirty-five permutations: fifteen of the scene program, eight of palette light, two of the background, six
    ///     of the PS1 GPU route's packet program and four of its display program.
    /// </returns>
    /// <remarks>
    ///     The scene's variants keep the definitions their call sites write in front of the text, in the same order; they
    ///     become ordinary definitions when the set moves to shader model 6.0. Palette light passes its definitions as
    ///     macros: the three of <see cref="ScenePaletteLightPipelines.Macros" />, which depend only on whether the first
    ///     and second Int32 streams and the position stream are bound. A second Int32 stream is bound only after a first,
    ///     so six of the eight combinations occur, and both pixel entries compile with the definitions of signature 0.
    ///     The PS1 GPU route's two vertex entries take no definition and its two pixel entries take PS1_ORDERING for an
    ///     ordered document (<see cref="ScenePs1GpuPipelines.Macros" />), whose pixels write their key as depth. The
    ///     display program's four entries take no definition: a Display document is never ordered.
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

    /// <summary>
    ///     Lists the requests of ScenePipelineResources, ScenePaletteLightRoute, SceneScreenBackgroundPass and
    ///     ScenePs1GpuRoute.
    /// </summary>
    /// <returns>Every distinct request, each once.</returns>
    private static IEnumerable<ShaderPermutation> Permutations()
    {
        yield return ScenePermutation("VSMain", ShaderStage.Vertex, "vertex program of every scene family");
        yield return ScenePermutation("VSSelection", ShaderStage.Vertex, "selection outline");
        yield return ScenePermutation("PSSelection", ShaderStage.Pixel, "selection outline");
        yield return ScenePermutation("VSFullscreen", ShaderStage.Vertex, "opaque-scene downsample");
        yield return ScenePermutation("PSDownsample", ShaderStage.Pixel, "opaque-scene downsample");
        yield return ScenePermutation("PSInspection", ShaderStage.Pixel, "surface inspection");
        foreach (var samples in (string[])["1", "4"])
        {
            yield return ScenePermutation("PSMain", ShaderStage.Pixel, $"ordinary materials at {samples} sample(s)",
                ("SCENE_SAMPLE_COUNT", samples));
            yield return ScenePermutation("PSMain", ShaderStage.Pixel, $"stock display blend at {samples} sample(s)",
                ("SCENE_DISPLAY_BLEND", "1"), ("SCENE_SAMPLE_COUNT", samples));
            yield return ScenePermutation("PSMain", ShaderStage.Pixel, $"view-depth offset at {samples} sample(s)",
                ("SCENE_VIEW_DEPTH_OFFSET", "1"), ("SCENE_SAMPLE_COUNT", samples));
        }

        yield return ScenePermutation("PSMain", ShaderStage.Pixel, "sample-frequency transmission at four samples",
            ("SCENE_SAMPLE_COUNT", "4"), ("SCENE_TRANSMISSION_SAMPLES", "1"));
        yield return ScenePermutation("VSMain", ShaderStage.Vertex, "view-depth inspection",
            ("SCENE_VIEW_DEPTH_OFFSET", "1"));
        yield return ScenePermutation("PSInspection", ShaderStage.Pixel, "view-depth inspection",
            ("SCENE_VIEW_DEPTH_OFFSET", "1"));

        yield return PaletteLightPermutation(ScenePaletteLightPipelines.ColorEntry, ShaderStage.Pixel, 0,
            "palette light color pass");
        yield return PaletteLightPermutation(ScenePaletteLightPipelines.InspectionEntry, ShaderStage.Pixel, 0,
            "palette light inspection pass");
        foreach (var signature in (int[])[0, 1, 1 + 5, 25, 1 + 25, 1 + 5 + 25])
        {
            yield return PaletteLightPermutation(ScenePaletteLightPipelines.VertexEntry, ShaderStage.Vertex, signature,
                "palette light vertex program of every input signature that binds the same streams as signature " +
                signature.ToString(CultureInfo.InvariantCulture));
        }

        yield return ScreenBackgroundPermutation(SceneScreenBackgroundPipeline.VertexEntry, ShaderStage.Vertex,
            "screen background");
        yield return ScreenBackgroundPermutation(SceneScreenBackgroundPipeline.PixelEntry, ShaderStage.Pixel,
            "screen background");

        yield return Ps1GpuPermutation(ScenePs1GpuPipelines.VertexEntry, ShaderStage.Vertex, false,
            "PS1 GPU vertex program");
        yield return Ps1GpuPermutation(ScenePs1GpuPipelines.CornerVertexEntry, ShaderStage.Vertex, false,
            "PS1 GPU vertex program of primitives a corner source touches");
        foreach (var ordering in (bool[])[false, true])
        {
            var depth = ordering ? " writing the ordering key as depth" : string.Empty;
            yield return Ps1GpuPermutation(ScenePs1GpuPipelines.ColorEntry, ShaderStage.Pixel, ordering,
                "PS1 GPU color pass" + depth);
            yield return Ps1GpuPermutation(ScenePs1GpuPipelines.InspectionEntry, ShaderStage.Pixel, ordering,
                "PS1 GPU inspection pass" + depth);
        }

        yield return Ps1GpuDisplayPermutation(ScenePs1GpuPipelines.DisplayVertexEntry, ShaderStage.Vertex,
            "PS1 GPU display vertex program");
        yield return Ps1GpuDisplayPermutation(ScenePs1GpuPipelines.DisplayCornerVertexEntry, ShaderStage.Vertex,
            "PS1 GPU display vertex program of primitives a corner source touches");
        yield return Ps1GpuDisplayPermutation(ScenePs1GpuPipelines.DisplayColorEntry, ShaderStage.Pixel,
            "PS1 GPU display color pass");
        yield return Ps1GpuDisplayPermutation(ScenePs1GpuPipelines.DisplayInspectionEntry, ShaderStage.Pixel,
            "PS1 GPU display inspection pass");
    }

    /// <summary>Describes one request of the scene program.</summary>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="purpose">Why the request exists.</param>
    /// <param name="prepended">The definitions the call site writes in front of the text, in its order.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation ScenePermutation(string entryPoint, ShaderStage stage, string purpose,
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
    private static ShaderPermutation PaletteLightPermutation(string entryPoint, ShaderStage stage, int signature,
        string purpose)
    {
        return new ShaderPermutation(ScenePaletteLightPipelines.ResourceName, entryPoint, stage, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, purpose, ScenePaletteLightPipelines.Macros(signature));
    }

    /// <summary>Describes one request of the PS1 GPU program.</summary>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="ordering">Whether the call site passes PS1_ORDERING.</param>
    /// <param name="purpose">Why the request exists.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation Ps1GpuPermutation(string entryPoint, ShaderStage stage, bool ordering,
        string purpose)
    {
        return new ShaderPermutation(ScenePs1GpuPipelines.ResourceName, entryPoint, stage, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, purpose, ScenePs1GpuPipelines.Macros(ordering));
    }

    /// <summary>Describes one request of the PS1 GPU display program; its entries take no definition.</summary>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="purpose">Why the request exists.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation Ps1GpuDisplayPermutation(string entryPoint, ShaderStage stage, string purpose)
    {
        return new ShaderPermutation(ScenePs1GpuPipelines.DisplayResourceName, entryPoint, stage, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, purpose);
    }

    /// <summary>Describes one request of the screen background program.</summary>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="purpose">Why the request exists.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation ScreenBackgroundPermutation(string entryPoint, ShaderStage stage, string purpose)
    {
        return new ShaderPermutation(SceneScreenBackgroundPipeline.ResourceName, entryPoint, stage,
            ShaderModel.Model5_1, ShaderCompileOptions.Strict, purpose);
    }
}
