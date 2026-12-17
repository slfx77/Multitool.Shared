// SPDX-License-Identifier: 0BSD

using System.Text.RegularExpressions;
using Slfx77.Multitool.ShaderPackTool;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Holds the <c>neutral</c> inventory to the set rules and, request by request, to its four call sites: the scene
///     pipelines, the palette light route, the screen background pass and the PS1 GPU route (its packet program,
///     unordered and ordered, and its display program).
/// </summary>
public sealed class NeutralShaderInventoryTests
{
    /// <summary>Whether the native Windows shader compiler is available on this host.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Every HLSL file of the renderer project is embedded, and every embedded program is one of the set's.</summary>
    [Fact]
    public void EveryProgramOnDiskIsEmbeddedAndShipped()
    {
        var embedded = NeutralShaderCheckout.EmbeddedPrograms;
        Assert.Equal(NeutralShaderCheckout.ProgramsOnDisk().Order(StringComparer.OrdinalIgnoreCase),
            embedded.Values.Order(StringComparer.OrdinalIgnoreCase));
        Assert.Equal(SceneShaderCompiler.SourceNames.Order(StringComparer.Ordinal), embedded.Keys);
    }

    /// <summary>The set reaches every program and entry point, and its sources resolve.</summary>
    [Fact]
    public void NeutralInventoryHoldsEverySetRule()
    {
        var inventory = NeutralShaderCheckout.CreateInventory();
        var entryPoints = new Regex(SceneShaderCompiler.EntryPointNames, RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
        Assert.Empty(ShaderInventoryValidation.Validate(inventory, NeutralShaderCheckout.EmbeddedPrograms.Keys,
            entryPoints));
        Assert.Equal(5, inventory.LoadSourceTexts().Count);
    }

    /// <summary>
    ///     Thirty-five FXC entries under the strict options: fifteen scene, eight palette light, two background, six PS1
    ///     GPU packet and four PS1 GPU display, which take no definition.
    /// </summary>
    [Fact]
    public void NeutralInventoryHasItsThirtyFiveEntries()
    {
        var inventory = NeutralShaderCheckout.CreateInventory();
        Assert.Equal(SceneShaderCompiler.InventoryIdentifier, inventory.Identifier);
        Assert.Equal(35, inventory.Permutations.Count);
        Assert.Equal(15, inventory.Permutations.Count(static p => p.SourceName == SceneShaderCompiler.ResourceName));
        Assert.Equal(8,
            inventory.Permutations.Count(static p => p.SourceName == ScenePaletteLightPipelines.ResourceName));
        Assert.Equal(2,
            inventory.Permutations.Count(static p => p.SourceName == SceneScreenBackgroundPipeline.ResourceName));
        Assert.Equal(6, inventory.Permutations.Count(static p => p.SourceName == ScenePs1GpuPipelines.ResourceName));
        var display = inventory.Permutations
            .Where(static p => p.SourceName == ScenePs1GpuPipelines.DisplayResourceName).ToArray();
        Assert.Equal(4, display.Length);
        Assert.All(display, static permutation => Assert.Empty(permutation.Definitions));
        Assert.All(inventory.Permutations, static permutation =>
        {
            Assert.Equal(ShaderModel.Model5_1, permutation.ShaderModel);
            Assert.Same(ShaderCompileOptions.Strict, permutation.Options);
        });
        Assert.Equal(NeutralShaderCompile.Flags, ShaderCompileOptions.Strict.ToFxcFlags());
    }

    /// <summary>
    ///     Every request the call sites made until RC1 part 2 has exactly one entry with the same text, name, entry point,
    ///     profile, macros and flags, and every entry is some call site's request: the inventory neither misses nor adds
    ///     one.
    /// </summary>
    [Fact]
    public void InventoryIsExactlyTodaysRequests()
    {
        var inventory = NeutralShaderCheckout.CreateInventory();
        var roots = Roots(inventory);
        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var request in NeutralCallPathRequest.All(NeutralShaderCheckout.ReadProgram))
        {
            matched.Add(Match(roots, request).Key);
        }

        Assert.Equal(inventory.Permutations.Select(static permutation => permutation.Key), matched.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     The RC1 gate: for every entry, the pack's bytes equal the bytes the call path of the passes until RC1 part 2
    ///     produces on this machine. The pack is compiled from the inventory alone by the pack tool's compilation,
    ///     written in format 2, read back and served by the cache.
    /// </summary>
    /// <remarks>
    ///     <see cref="ShaderCompiler" /> keeps its compilations for the process, so a call-path compile identical to an
    ///     inventory compile is answered from that memory; such a hit is itself the proof that the two requests are the
    ///     same in every input the compiler reads. Keep this test until the set moves to shader model 6.0.
    /// </remarks>
    [Fact(Skip = "Requires the Windows HLSL compiler.", SkipUnless = nameof(IsWindows))]
    public void PackBytesEqualTheBytesOfTodaysCallPath()
    {
        var inventory = NeutralShaderCheckout.CreateInventory();
        var entries = ShaderInventoryCompilation.CompileAll(inventory, TestContext.Current.CancellationToken);
        var fxc = ShaderCompilerIdentity.ReadFxc();
        Assert.Matches(@"^d3dcompiler_47\.dll \d+\.\d+\.\d+\.\d+$", fxc.Text);
        using var pack = new MemoryStream();
        ShaderInventoryPack.Write(pack, inventory, [fxc], entries);
        pack.Position = 0;
        var cache = new ShaderPackCache([ShaderInventoryPack.Read(pack, inventory, "neutral.shaderpack (memory)")]);
        var roots = Roots(inventory);
        foreach (var request in NeutralCallPathRequest.All(NeutralShaderCheckout.ReadProgram))
        {
            var permutation = Match(roots, request);
            var served = cache.GetBytecode(inventory, permutation);
            Assert.True(served.Span.SequenceEqual(request.Compile()), $"{request} differs from '{permutation.Key}'.");
        }

        Assert.Equal(inventory.Permutations.Count, cache.Statistics.KeysInUse);
    }

    /// <summary>Loads every entry's composed root once.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <returns>Each entry with the name and text the compiler receives for it.</returns>
    private static (ShaderPermutation Permutation, ShaderSource Root)[] Roots(ShaderInventory inventory)
    {
        return [.. inventory.Permutations.Select(permutation => (permutation, inventory.LoadRoot(permutation)))];
    }

    /// <summary>Finds the one entry whose compiled request equals a call site's.</summary>
    /// <param name="roots">Every entry with its composed root.</param>
    /// <param name="request">The call site's request.</param>
    /// <returns>The entry.</returns>
    private static ShaderPermutation Match((ShaderPermutation Permutation, ShaderSource Root)[] roots,
        NeutralCallPathRequest request)
    {
        var matches = roots.Where(pair =>
        {
            var (permutation, root) = pair;
            return root.Name == request.SourceName && root.Text == request.Text &&
                   permutation.EntryPoint == request.EntryPoint && permutation.Profile == request.Profile &&
                   permutation.Options.ToFxcFlags() == request.Flags &&
                   permutation.Definitions.Select(static macro => (macro.Name, macro.Definition))
                       .SequenceEqual(request.Macros.Select(static macro => (macro.Name, macro.Definition)));
        }).ToArray();
        Assert.True(matches.Length == 1, $"{request} matches {matches.Length} entries.");
        return matches[0].Permutation;
    }
}
