// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Holds Shared's three call sites to the <c>neutral</c> pack: the pack the target writes, their keys and their failures.</summary>
/// <remarks>
///     The renderer's passes are not loaded here; their lookups are, through <see cref="NeutralCallPathRequest.Lookup" />,
///     which copies each call site's expression. The test project imports the pack target, so on Windows the pack the
///     target wrote lies beside these tests, as it lies beside an application.
/// </remarks>
public sealed class NeutralShaderPackTests
{
    private static readonly ShaderCompilerIdentity[] FixtureCompilers =
    [
        new(ShaderCompilerFamily.Fxc, "d3dcompiler_47.dll 10.0.26100.1")
    ];

    /// <summary>Whether the native Windows shader compiler is available on this host.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>The programs embedded in these tests are the checkout's, so the embedded inventory is the renderer's.</summary>
    [Fact]
    public void EmbeddedProgramsAreTheCheckoutsPrograms()
    {
        foreach (var name in SceneShaderCompiler.SourceNames)
        {
            Assert.Equal(NeutralShaderCheckout.ReadProgram(name), SceneShaderCompiler.ReadSource(name));
        }
    }

    /// <summary>
    ///     Every lookup a call site makes names the one entry whose text, name, entry point, profile, macros and flags are
    ///     those of the compile the call site made before, and together the lookups reach every entry.
    /// </summary>
    [Fact]
    public void EveryCallSiteLookupNamesTheEntryOfItsFormerCompile()
    {
        var inventory = SceneShaderCompiler.Inventory;
        var folder = Directory.CreateTempSubdirectory("multitool-neutral-pack-");
        try
        {
            WriteFixturePack(folder.FullName, inventory);
            var packs = new ShaderPackFolder(folder.FullName);
            var reached = new HashSet<string>(StringComparer.Ordinal);
            foreach (var request in NeutralCallPathRequest.All(SceneShaderCompiler.ReadSource))
            {
                var key = Encoding.UTF8.GetString(request.Lookup(packs).Span[4..]);
                Assert.True(inventory.TryGetPermutation(key, out var permutation), $"{request} asks for '{key}'.");
                var root = inventory.LoadRoot(permutation);
                Assert.True(root.Name == request.SourceName && root.Text == request.Text &&
                            permutation.EntryPoint == request.EntryPoint && permutation.Profile == request.Profile &&
                            permutation.Options.ToFxcFlags() == request.Flags &&
                            permutation.Definitions.Select(static macro => (macro.Name, macro.Definition))
                                .SequenceEqual(request.Macros.Select(static macro => (macro.Name, macro.Definition))),
                    $"{request} asks for '{key}', which compiles another request.");
                reached.Add(key);
            }

            Assert.Equal(inventory.Permutations.Select(static permutation => permutation.Key),
                reached.Order(StringComparer.Ordinal));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    /// <summary>A missing pack stops the first lookup with the pack file, the key and the reason.</summary>
    [Fact]
    public void AMissingPackNamesTheFileTheKeyAndTheReason()
    {
        var packs = new ShaderPackFolder(Path.Combine(Path.GetTempPath(), $"multitool-absent-{Guid.NewGuid():N}"));
        var failure = Assert.Throws<ShaderPackException>(() =>
            SceneShaderCompiler.SceneBytecode(packs, "VSMain", ShaderStage.Vertex));
        var path = Path.Combine(packs.FolderPath, "neutral.shaderpack");
        var key = SceneShaderCompiler.Inventory.Permutations
            .Single(static permutation => permutation is
            {
                SourceName: SceneShaderCompiler.ResourceName, EntryPoint: "VSMain", PrependedDefinitions.Count: 0
            }).Key;
        Assert.Equal(SceneShaderCompiler.InventoryIdentifier, failure.InventoryIdentifier);
        Assert.Equal(path, failure.PackPath);
        Assert.Equal(key, failure.Key);
        Assert.Equal("the pack file is missing", failure.Reason);
        Assert.Contains(path, failure.Message, StringComparison.Ordinal);
        Assert.Contains(key, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A request the pack does not hold, and a damaged pack, fail with the file, the key and the reason.</summary>
    [Fact]
    public void AMissingKeyAndADamagedPackNameTheFileTheKeyAndTheReason()
    {
        var folder = Directory.CreateTempSubdirectory("multitool-neutral-pack-");
        var damaged = Directory.CreateTempSubdirectory("multitool-neutral-pack-");
        try
        {
            var path = WriteFixturePack(folder.FullName, SceneShaderCompiler.Inventory);
            var packs = new ShaderPackFolder(folder.FullName);
            var missing = Assert.Throws<ShaderPackException>(() => SceneShaderCompiler.SceneBytecode(packs, "PSMain",
                ShaderStage.Pixel, ("SCENE_SAMPLE_COUNT", "2")));
            Assert.Equal(path, missing.PackPath);
            Assert.NotNull(missing.Key);
            Assert.Contains("SCENE_SAMPLE_COUNT=2", missing.Key, StringComparison.Ordinal);
            Assert.StartsWith("the pack does not hold this key", missing.Reason, StringComparison.Ordinal);
            Assert.Contains(path, missing.Message, StringComparison.Ordinal);
            Assert.Contains(missing.Key, missing.Message, StringComparison.Ordinal);

            var damagedPath = Path.Combine(damaged.FullName, "neutral.shaderpack");
            File.WriteAllBytes(damagedPath, "NOTAPACK"u8.ToArray());
            var rejected = Assert.Throws<ShaderPackException>(() => SceneShaderCompiler.ScreenBackgroundBytecode(
                new ShaderPackFolder(damaged.FullName), SceneScreenBackgroundPipeline.PixelEntry, ShaderStage.Pixel));
            Assert.Equal(damagedPath, rejected.PackPath);
            Assert.NotNull(rejected.Key);
            Assert.Contains(SceneScreenBackgroundPipeline.PixelEntry, rejected.Key, StringComparison.Ordinal);
            Assert.Contains("wrong magic", rejected.Reason, StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(true);
            damaged.Delete(true);
        }
    }

    /// <summary>
    ///     The pack the target wrote beside these tests holds all twenty-five entries, compiled by this machine's FXC, and
    ///     serves every call site's lookup with exactly the bytes of the compile that call site made before.
    /// </summary>
    [Fact(Skip = "Requires the Windows HLSL compiler and the pack target.", SkipUnless = nameof(IsWindows))]
    public void TheTargetsPackServesEveryCallSiteTheBytesOfItsFormerCompile()
    {
        var inventory = SceneShaderCompiler.Inventory;
        var path = Path.Combine(AppContext.BaseDirectory, ShaderInventoryPack.GetFileName(inventory.Identifier));
        var pack = ShaderInventoryPack.ReadFile(path, inventory);
        Assert.Equal(25, pack.Count);
        Assert.Equal(ShaderCompilerIdentity.ReadFxc().Text, Assert.Single(pack.Compilers).Text);
        var cache = new ShaderPackCache([pack]);
        foreach (var permutation in inventory.Permutations)
        {
            Assert.False(cache.GetBytecode(inventory, permutation).IsEmpty);
        }

        Assert.Equal(25, cache.Statistics.KeysInUse);
        foreach (var request in NeutralCallPathRequest.All(SceneShaderCompiler.ReadSource))
        {
            Assert.True(request.Lookup(ShaderPackFolder.Application).Span.SequenceEqual(request.Compile()),
                $"{request}: the pack's bytes differ from the former compile.");
        }
    }

    /// <summary>Writes a pack of the inventory whose bytecode spells each entry's key, as the cache tests' fixtures do.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="inventory">The inventory.</param>
    /// <returns>The pack's path.</returns>
    private static string WriteFixturePack(string folder, ShaderInventory inventory)
    {
        var path = Path.Combine(folder, ShaderInventoryPack.GetFileName(inventory.Identifier));
        File.WriteAllBytes(path, ShaderInventoryPackTests.Write(inventory, FixtureCompilers,
            ShaderInventoryPackTests.Entries(inventory)));
        return path;
    }
}
