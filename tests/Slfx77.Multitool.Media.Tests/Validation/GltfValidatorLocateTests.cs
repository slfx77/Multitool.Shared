using System.Text;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Pins the search order and every stop condition against injected environments, PATHs and cache roots.</summary>
/// <remarks>Each ordering case arranges two valid candidates, so swapping the two steps changes the observed source.</remarks>
public sealed class GltfValidatorLocateTests
{
    private static readonly byte[] PayloadContent = Encoding.ASCII.GetBytes("synthetic validator payload");
    private static readonly GltfValidatorPin Pin = GltfValidatorTestTree.CreatePin(PayloadContent);

    /// <summary>A valid environment override is used even when a valid per-user payload exists.</summary>
    [Fact]
    public async Task EnvironmentOverrideBeatsTheUserPayload()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("environment", Banner());
        tree.CreatePayload(PayloadContent);
        var lookup = await LocateAsync(tree,
            new Dictionary<string, string?> { [KhronosGltfValidator.DefaultEnvironmentVariable] = fake });
        AssertFound(lookup, GltfValidatorSource.Environment, fake);
        Assert.DoesNotContain(lookup.Probed, line => line.StartsWith("UserPayload", StringComparison.Ordinal));
    }

    /// <summary>An explicit path replaces every environment variable, which is then never probed.</summary>
    [Fact]
    public async Task ExplicitPathBeatsTheEnvironment()
    {
        using var tree = new GltfValidatorTestTree();
        var explicitFake = await tree.CreateFakeAsync("explicit", Banner());
        var environmentFake = await tree.CreateFakeAsync("environment", Banner());
        var lookup = await LocateAsync(tree, explicitPath: explicitFake,
            environment: new Dictionary<string, string?>
                { [KhronosGltfValidator.DefaultEnvironmentVariable] = environmentFake });
        AssertFound(lookup, GltfValidatorSource.Explicit, explicitFake);
        Assert.Equal(0, GltfValidatorTestTree.RunCount(environmentFake));
    }

    /// <summary>Environment variables are read in order and the first nonblank one wins.</summary>
    [Fact]
    public async Task FirstEnvironmentNameBeatsTheSecond()
    {
        using var tree = new GltfValidatorTestTree();
        var first = await tree.CreateFakeAsync("first", Banner());
        var second = await tree.CreateFakeAsync("second", Banner());
        var lookup = await LocateAsync(tree, names: ["FIRST_VALIDATOR", "SECOND_VALIDATOR"],
            environment: new Dictionary<string, string?>
                { ["FIRST_VALIDATOR"] = first, ["SECOND_VALIDATOR"] = second });
        AssertFound(lookup, GltfValidatorSource.Environment, first);
        Assert.Equal(0, GltfValidatorTestTree.RunCount(second));
    }

    /// <summary>A blank first variable counts as unset, so the second one is used and the first is recorded.</summary>
    [Fact]
    public async Task BlankEnvironmentValueIsSkipped()
    {
        using var tree = new GltfValidatorTestTree();
        var second = await tree.CreateFakeAsync("second", Banner());
        var lookup = await LocateAsync(tree, names: ["FIRST_VALIDATOR", "SECOND_VALIDATOR"],
            environment: new Dictionary<string, string?>
                { ["FIRST_VALIDATOR"] = "   ", ["SECOND_VALIDATOR"] = second });
        AssertFound(lookup, GltfValidatorSource.Environment, second);
        Assert.Equal("Environment FIRST_VALIDATOR: unset", lookup.Probed[0]);
    }

    /// <summary>A valid per-user payload is used before a valid legacy candidate, identified by hash alone.</summary>
    [Fact]
    public async Task UserPayloadBeatsLegacyCandidates()
    {
        using var tree = new GltfValidatorTestTree();
        var payload = tree.CreatePayload(PayloadContent);
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        var lookup = await LocateAsync(tree, legacy: [legacy]);
        AssertFound(lookup, GltfValidatorSource.UserPayload, payload);
        Assert.Equal(Pin.Platforms[GltfValidatorTestTree.TestRuntimeIdentifier].Executable.Sha256,
            lookup.Location!.Sha256);
        Assert.Equal(GltfValidatorTestTree.TestVersion, lookup.Location.Version);
        Assert.Equal(0, GltfValidatorTestTree.RunCount(legacy));
    }

    /// <summary>A legacy candidate is used before PATH.</summary>
    [Fact]
    public async Task LegacyCandidateBeatsSearchPath()
    {
        using var tree = new GltfValidatorTestTree();
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        var onPath = await tree.CreateFakeAsync("path", Banner());
        var lookup = await LocateAsync(tree, legacy: [legacy], path: Path.GetDirectoryName(onPath));
        AssertFound(lookup, GltfValidatorSource.Legacy, legacy);
        Assert.Equal(0, GltfValidatorTestTree.RunCount(onPath));
    }

    /// <summary>Legacy candidates are tried in order, skipping relative and missing ones.</summary>
    [Fact]
    public async Task LegacyCandidatesSkipRelativeAndMissingEntries()
    {
        using var tree = new GltfValidatorTestTree();
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        var missing = Path.Combine(tree.Root, "missing", "gltf_validator");
        var lookup = await LocateAsync(tree, legacy: ["relative/gltf_validator", missing, legacy]);
        AssertFound(lookup, GltfValidatorSource.Legacy, legacy);
        Assert.Contains("Legacy relative/gltf_validator: not fully qualified", lookup.Probed);
        Assert.Contains($"Legacy {missing}: missing", lookup.Probed);
    }

    /// <summary>PATH is searched last, skipping empty and relative directories.</summary>
    [Fact]
    public async Task SearchPathIsTheLastSource()
    {
        using var tree = new GltfValidatorTestTree();
        var onPath = await tree.CreateFakeAsync("path", Banner());
        var path = string.Join(Path.PathSeparator, "", "relative-directory", Path.GetDirectoryName(onPath));
        var lookup = await LocateAsync(tree, path: path);
        AssertFound(lookup, GltfValidatorSource.SearchPath, onPath);
    }

    /// <summary>Disabling the PATH search ignores a validator on PATH.</summary>
    [Fact]
    public async Task SearchPathCanBeDisabled()
    {
        using var tree = new GltfValidatorTestTree();
        var onPath = await tree.CreateFakeAsync("path", Banner());
        var lookup = await LocateAsync(tree, path: Path.GetDirectoryName(onPath), searchPath: false);
        Assert.Equal(GltfValidatorLookupStatus.NotFound, lookup.Status);
        Assert.Equal(0, GltfValidatorTestTree.RunCount(onPath));
        Assert.DoesNotContain(lookup.Probed, line => line.StartsWith("SearchPath", StringComparison.Ordinal));
    }

    /// <summary>A relative override stops the search even though a valid payload and legacy candidate exist.</summary>
    /// <param name="explicitOverride">Whether the override is the explicit path rather than the environment.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RelativeOverrideIsInvalidWithoutFallThrough(bool explicitOverride)
    {
        using var tree = new GltfValidatorTestTree();
        tree.CreatePayload(PayloadContent);
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        const string relative = "tools/gltf_validator";
        var lookup = await LocateAsync(tree, explicitPath: explicitOverride ? relative : null, legacy: [legacy],
            environment: new Dictionary<string, string?>
                { [KhronosGltfValidator.DefaultEnvironmentVariable] = explicitOverride ? null : relative });
        Assert.Equal(GltfValidatorLookupStatus.OverrideInvalid, lookup.Status);
        Assert.Null(lookup.Location);
        Assert.Contains(relative, lookup.Problem!, StringComparison.Ordinal);
        Assert.Equal($"{(explicitOverride ? "Explicit" : "Environment")} {relative}: not fully qualified",
            lookup.Probed[^1]);
        Assert.DoesNotContain(lookup.Probed, line => line.StartsWith("UserPayload", StringComparison.Ordinal));
        Assert.Equal(0, GltfValidatorTestTree.RunCount(legacy));
    }

    /// <summary>A fully qualified override that names no file stops the search.</summary>
    [Fact]
    public async Task MissingOverrideIsInvalidWithoutFallThrough()
    {
        using var tree = new GltfValidatorTestTree();
        tree.CreatePayload(PayloadContent);
        var missing = Path.Combine(tree.Root, "nowhere", GltfValidatorTestTree.SearchPathExecutableName);
        var lookup = await LocateAsync(tree,
            new Dictionary<string, string?> { [KhronosGltfValidator.DefaultEnvironmentVariable] = missing });
        Assert.Equal(GltfValidatorLookupStatus.OverrideInvalid, lookup.Status);
        Assert.Equal(new[] { $"Environment {missing}: missing" }, lookup.Probed);
    }

    /// <summary>A payload whose executable differs from the pinned hash stops the search before legacy and PATH.</summary>
    [Fact]
    public async Task PayloadWithTheWrongHashIsInvalidWithoutFallThrough()
    {
        using var tree = new GltfValidatorTestTree();
        tree.CreatePayload(Encoding.ASCII.GetBytes("tampered validator payload"));
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        var onPath = await tree.CreateFakeAsync("path", Banner());
        var lookup = await LocateAsync(tree, legacy: [legacy], path: Path.GetDirectoryName(onPath));
        Assert.Equal(GltfValidatorLookupStatus.PayloadInvalid, lookup.Status);
        Assert.Null(lookup.Location);
        Assert.Contains(KhronosGltfValidator.RestoreCommand, lookup.Problem!, StringComparison.Ordinal);
        Assert.Equal($"UserPayload {tree.PayloadDirectory}: invalid", lookup.Probed[^1]);
        Assert.Equal(0, GltfValidatorTestTree.RunCount(legacy));
        Assert.Equal(0, GltfValidatorTestTree.RunCount(onPath));
    }

    /// <summary>A payload directory without its executable is invalid rather than absent.</summary>
    [Fact]
    public async Task PayloadDirectoryWithoutItsExecutableIsInvalid()
    {
        using var tree = new GltfValidatorTestTree();
        Directory.CreateDirectory(tree.PayloadDirectory);
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        var lookup = await LocateAsync(tree, legacy: [legacy]);
        Assert.Equal(GltfValidatorLookupStatus.PayloadInvalid, lookup.Status);
        Assert.Equal(0, GltfValidatorTestTree.RunCount(legacy));
    }

    /// <summary>An absent payload is recorded at its exact directory and the search continues.</summary>
    [Fact]
    public async Task AbsentPayloadIsRecordedAndTheSearchContinues()
    {
        using var tree = new GltfValidatorTestTree();
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        var lookup = await LocateAsync(tree, legacy: [legacy]);
        AssertFound(lookup, GltfValidatorSource.Legacy, legacy);
        Assert.Contains($"UserPayload {tree.PayloadDirectory}: absent", lookup.Probed);
    }

    /// <summary>Nothing found reports every probe in order and names the restore command.</summary>
    [Fact]
    public async Task NotFoundCarriesEveryProbeAndTheRestoreCommand()
    {
        using var tree = new GltfValidatorTestTree();
        var missing = Path.Combine(tree.Root, "legacy", "gltf_validator");
        var lookup = await LocateAsync(tree, legacy: [missing], path: Path.Combine(tree.Root, "empty-path"));
        Assert.Equal(GltfValidatorLookupStatus.NotFound, lookup.Status);
        Assert.Null(lookup.Location);
        Assert.Contains(KhronosGltfValidator.RestoreCommand, lookup.Problem!, StringComparison.Ordinal);
        Assert.Contains(GltfValidatorTestTree.TestVersion, lookup.Problem!, StringComparison.Ordinal);
        Assert.Equal(new[]
        {
            $"Environment {KhronosGltfValidator.DefaultEnvironmentVariable}: unset",
            $"UserPayload {tree.PayloadDirectory}: absent",
            $"Legacy {missing}: missing",
            $"SearchPath {GltfValidatorTestTree.SearchPathExecutableName}: not on PATH"
        }, lookup.Probed);
    }

    /// <summary>With no payload for this host, PATH is not searched and the result is UnsupportedPlatform.</summary>
    /// <param name="runtimeIdentifier">No identifier, or one the pin does not list.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("linux-arm64")]
    public async Task UnsupportedPlatformSkipsThePayloadAndPath(string? runtimeIdentifier)
    {
        using var tree = new GltfValidatorTestTree();
        tree.CreatePayload(PayloadContent);
        var onPath = await tree.CreateFakeAsync("path", Banner());
        var lookup = await LocateAsync(tree, path: Path.GetDirectoryName(onPath), runtimeIdentifier: runtimeIdentifier);
        Assert.Equal(GltfValidatorLookupStatus.UnsupportedPlatform, lookup.Status);
        Assert.Contains(KhronosGltfValidator.DefaultEnvironmentVariable, lookup.Problem!, StringComparison.Ordinal);
        Assert.Contains(lookup.Probed,
            line => line.StartsWith("UserPayload: no pinned payload for ", StringComparison.Ordinal));
        Assert.Equal(0, GltfValidatorTestTree.RunCount(onPath));
    }

    /// <summary>An unsupported platform still honors an environment override and legacy candidates.</summary>
    [Fact]
    public async Task UnsupportedPlatformStillHonorsOverridesAndLegacyCandidates()
    {
        using var tree = new GltfValidatorTestTree();
        var environmentFake = await tree.CreateFakeAsync("environment", Banner());
        var legacy = await tree.CreateFakeAsync("legacy", Banner());
        var fromEnvironment = await LocateAsync(tree, runtimeIdentifier: null,
            environment: new Dictionary<string, string?>
                { [KhronosGltfValidator.DefaultEnvironmentVariable] = environmentFake });
        AssertFound(fromEnvironment, GltfValidatorSource.Environment, environmentFake);
        var fromLegacy = await LocateAsync(tree, runtimeIdentifier: null, legacy: [legacy]);
        AssertFound(fromLegacy, GltfValidatorSource.Legacy, legacy);
    }

    /// <summary>The public entry point uses the embedded pin: a candidate reporting the pinned version matches it.</summary>
    [Fact]
    public async Task PublicLookupUsesTheEmbeddedPin()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("environment", Banner(KhronosGltfValidator.Pin.Version));
        var lookup = await KhronosGltfValidator.LocateAsync(new GltfValidatorSearchOptions
        {
            ReadEnvironment = name => name == KhronosGltfValidator.DefaultEnvironmentVariable ? fake : null,
            CacheRootOverride = tree.CacheRoot,
            PathVariable = string.Empty
        }, TestContext.Current.CancellationToken);
        AssertFound(lookup, GltfValidatorSource.Environment, fake);
        Assert.Equal("2.0.0-dev.3.10", lookup.Location!.Version);
    }

    /// <summary>The default tool cache is the shared per-user Slfx77/Multitool/tool-cache directory.</summary>
    [Fact]
    public void DefaultToolCacheIsTheSharedApplicationCache()
    {
        var directory = GltfValidatorLocator.GetDefaultToolCacheDirectory();
        Assert.True(Path.IsPathFullyQualified(directory));
        Assert.EndsWith(Path.Combine("Slfx77", "Multitool", "tool-cache"), directory, StringComparison.Ordinal);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Slfx77", "Multitool", "tool-cache"), directory);
        }

        Assert.Equal(Path.Combine(directory, "gltf-validator", "2.0.0-dev.3.10", "linux-x64"),
            GltfValidatorLocator.GetPayloadDirectory(directory, KhronosGltfValidator.Pin.Version, "linux-x64"));
    }

    /// <summary>Settings that cannot describe a search are rejected before anything is probed.</summary>
    [Fact]
    public async Task InvalidSettingsAreRejected()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => KhronosGltfValidator.LocateAsync(
            new GltfValidatorSearchOptions { EnvironmentVariables = [" "] }, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => KhronosGltfValidator.LocateAsync(
            new GltfValidatorSearchOptions { VersionProbeTimeout = TimeSpan.Zero },
            TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() => KhronosGltfValidator.LocateAsync(
            new GltfValidatorSearchOptions { CacheRootOverride = " " }, TestContext.Current.CancellationToken));
    }

    /// <summary>The banner the synthetic pin requires, printed the way the real validator prints it.</summary>
    /// <param name="version">The reported version.</param>
    /// <returns>The fake behavior.</returns>
    private static GltfValidatorFakeBehavior Banner(string version = GltfValidatorTestTree.TestVersion)
    {
        return GltfValidatorFakeBehavior.StandardErrorBanner(version);
    }

    /// <summary>Runs the internal search with a synthetic pin and fully injected process state.</summary>
    /// <param name="tree">The test tree supplying the cache root.</param>
    /// <param name="environment">The injected environment; absent names read as unset.</param>
    /// <param name="names">The environment variable names, defaulting to the public default.</param>
    /// <param name="explicitPath">The explicit override.</param>
    /// <param name="legacy">Legacy candidates.</param>
    /// <param name="path">The injected PATH, empty by default so the real PATH is never searched.</param>
    /// <param name="searchPath">Whether PATH is searched.</param>
    /// <param name="runtimeIdentifier">The host identifier the search assumes.</param>
    /// <returns>The lookup.</returns>
    private static Task<GltfValidatorLookup> LocateAsync(GltfValidatorTestTree tree,
        Dictionary<string, string?>? environment = null, IReadOnlyList<string>? names = null,
        string? explicitPath = null,
        IReadOnlyList<string>? legacy = null, string? path = null, bool searchPath = true,
        string? runtimeIdentifier = GltfValidatorTestTree.TestRuntimeIdentifier)
    {
        var values = environment ?? new Dictionary<string, string?>();
        var options = new GltfValidatorSearchOptions
        {
            EnvironmentVariables = names ?? [KhronosGltfValidator.DefaultEnvironmentVariable],
            ExplicitPath = explicitPath,
            LegacyCandidates = legacy ?? [],
            SearchPath = searchPath,
            ReadEnvironment = name => values.GetValueOrDefault(name),
            PathVariable = path ?? string.Empty,
            CacheRootOverride = tree.CacheRoot
        };
        return GltfValidatorLocator.LocateAsync(options, Pin, runtimeIdentifier, TestContext.Current.CancellationToken);
    }

    /// <summary>Asserts a found lookup from one source at one path, matching the synthetic or embedded pin.</summary>
    /// <param name="lookup">The lookup.</param>
    /// <param name="source">The expected source.</param>
    /// <param name="path">The expected executable path.</param>
    private static void AssertFound(GltfValidatorLookup lookup, GltfValidatorSource source, string path)
    {
        Assert.True(lookup.Status == GltfValidatorLookupStatus.Found,
            $"{lookup.Status}: {lookup.Problem} Probed: {string.Join(" | ", lookup.Probed)}");
        Assert.NotNull(lookup.Location);
        Assert.Equal(source, lookup.Location.Source);
        Assert.Equal(path, lookup.Location.ExecutablePath);
        Assert.True(lookup.Location.MatchesPin);
        Assert.Null(lookup.Problem);
        Assert.EndsWith(": found", lookup.Probed[^1], StringComparison.Ordinal);
    }
}
