using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Preflight through the injected store: no launch, no default-store read, no discovery unless configured (plan
///     §1.6, §1.7, §4).
/// </summary>
public sealed class ModelBlendWriterPreflightTests
{
    /// <summary>
    ///     With no explicit key, no saved path and discovery disabled, preflight yields a null-executable environment
    ///     with defaults materialized.
    /// </summary>
    [Fact]
    public async Task NothingLocatedYieldsANullExecutableEnvironmentWithDefaults()
    {
        using var tree = new BlendTestTree();
        var environment = await BlendTestWriter.NullEnvironmentAsync(BlendTestWriter.Create(tree));
        Assert.Null(environment.ExecutableVersion);
        Assert.Equal("4", environment.Options["blender-memory"]);
        Assert.Equal("10", environment.Options["blender-timeout"]);
        Assert.False(environment.Options.ContainsKey("blender"));
        Assert.False(File.Exists(tree.StoragePath));
        var typed = Assert.IsType<BlendWriterEnvironment>(environment);
        Assert.Null(typed.ToolSource);
        Assert.True(typed.RequiresExecutable);
    }

    /// <summary>A saved path to a missing file is an error naming the path; discovery is never consulted as a fallback.</summary>
    [Fact]
    public async Task StaleSavedPathFailsPreflightNamingThePath()
    {
        using var tree = new BlendTestTree();
        var missing = Path.Combine(tree.Root, "gone", "blender.exe");
        tree.Settings.SetPath(BlenderToolDescriptor.ToolId, missing);
        var fallback = tree.TryCreateVersionedExecutable();
        var search = new ExternalToolSearchOptions
        {
            SearchPath = false, KnownInstallDirectories = fallback is null ? [] : [Path.GetDirectoryName(fallback)!]
        };
        var error = await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await BlendTestWriter.Create(tree, search).PreflightAsync(
                new Dictionary<string, string>(StringComparer.Ordinal), TestContext.Current.CancellationToken));
        Assert.Contains(missing, error.Message, StringComparison.Ordinal);
        Assert.Contains("SavedSetting", error.Message, StringComparison.Ordinal);
    }

    /// <summary>An explicit executable without readable version metadata fails as unknown version rather than being accepted.</summary>
    [Fact]
    public async Task ExecutableWithoutVersionMetadataFailsPreflight()
    {
        using var tree = new BlendTestTree();
        var stub = tree.CreateExecutable("stub");
        var error = await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await BlendTestWriter.Create(tree)
                .PreflightAsync(new Dictionary<string, string>(StringComparer.Ordinal) { ["blender"] = stub },
                    TestContext.Current.CancellationToken));
        Assert.Contains("version", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(stub, error.Message, StringComparison.Ordinal);
    }

    /// <summary>An explicit directory without a Blender executable is an error, never a fall-through.</summary>
    [Fact]
    public async Task ExplicitDirectoryWithoutAnExecutableFailsPreflight()
    {
        using var tree = new BlendTestTree();
        var empty = Directory.CreateDirectory(Path.Combine(tree.Root, "empty")).FullName;
        var error = await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await BlendTestWriter.Create(tree)
                .PreflightAsync(new Dictionary<string, string>(StringComparer.Ordinal) { ["blender"] = empty },
                    TestContext.Current.CancellationToken));
        Assert.Contains(empty, error.Message, StringComparison.Ordinal);
    }

    /// <summary>A relative explicit path is rejected by option parsing before any lookup.</summary>
    [Fact]
    public async Task RelativeExplicitPathFailsPreflight()
    {
        using var tree = new BlendTestTree();
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await BlendTestWriter.Create(tree)
                .PreflightAsync(new Dictionary<string, string>(StringComparer.Ordinal) { ["blender"] = "blender.exe" },
                    TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown option keys fail preflight, so a typo never silently becomes a default.</summary>
    [Fact]
    public async Task UnknownOptionKeysFailPreflight()
    {
        using var tree = new BlendTestTree();
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await BlendTestWriter.Create(tree)
                .PreflightAsync(new Dictionary<string, string>(StringComparer.Ordinal) { ["quality"] = "high" },
                    TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     A located executable with readable metadata yields the path, its version and the materialized blender key;
    ///     nothing is written to the store.
    /// </summary>
    [Fact]
    public async Task LocatedExecutableYieldsPathVersionAndToolSource()
    {
        using var tree = new BlendTestTree();
        var executable = tree.TryCreateVersionedExecutable();
        Assert.SkipWhen(executable is null, "No executable with readable version metadata is available on this host.");
        var environment = await BlendTestWriter.Create(tree).PreflightAsync(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["blender"] = executable! },
            TestContext.Current.CancellationToken);
        Assert.Equal(executable, environment.ExecutablePath);
        Assert.NotNull(environment.ExecutableVersion);
        Assert.True(environment.ExecutableVersion! >= new Version(5, 0));
        Assert.Equal(executable, environment.Options["blender"]);
        Assert.Equal(ExternalToolSource.Explicit, Assert.IsType<BlendWriterEnvironment>(environment).ToolSource);
        Assert.False(File.Exists(tree.StoragePath));
    }

    /// <summary>
    ///     The descriptor uses the shared settings key, plain executable names, the 5.0 minimum and the cross-platform
    ///     metadata profile.
    /// </summary>
    [Fact]
    public void DescriptorMatchesTheSharedSettingsKeyAndMinimumVersion()
    {
        var descriptor = BlenderToolDescriptor.Create();
        Assert.Equal("blender", descriptor.ToolId);
        Assert.Equal(new Version(5, 0), descriptor.MinimumVersion);
        Assert.True(descriptor.AllowDirectoryPath);
        Assert.Equal(ExternalToolVersionReaderProfile.FileVersionOrAdjacentVersionDirectory,
            descriptor.VersionReaderProfile);
        Assert.Equal(["blender.exe", "blender", "Blender"], descriptor.ExecutableNames);
        Assert.All(descriptor.ExecutableNames, name => Assert.Equal(-1, name.IndexOfAny(['/', '\\', ':'])));
    }

    /// <summary>Known installation directories are concrete, fully qualified, bounded and contain no glob.</summary>
    [Fact]
    public void KnownInstallDirectoriesAreConcreteFullyQualifiedAndBounded()
    {
        var directories = BlenderKnownInstallDirectories.Enumerate();
        Assert.True(directories.Count <= 256);
        Assert.Equal(directories.Count, directories.Distinct(StringComparer.Ordinal).Count());
        Assert.All(directories, directory =>
        {
            Assert.True(Path.IsPathFullyQualified(directory), directory);
            Assert.Equal(-1, directory.IndexOfAny(['*', '?']));
        });
        Assert.Same(directories.GetType(), BlenderToolDescriptor.Create().KnownInstallDirectories.GetType());
    }
}
