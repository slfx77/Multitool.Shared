using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Runs real fake processes through the --version probe: banner placement, versions, deadlines and caching.</summary>
public sealed class GltfValidatorVersionProbeTests
{
    private static readonly string[] ExpectedVersionArguments = ["--version"];

    private static readonly GltfValidatorPin Pin =
        GltfValidatorTestTree.CreatePin(Encoding.ASCII.GetBytes("synthetic validator payload"));

    /// <summary>The real validator's shape: banner and usage on stderr only, exit code 1, which is ignored.</summary>
    [Fact]
    public async Task BannerOnStandardErrorWithExitCodeOneIsAccepted()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake",
            GltfValidatorFakeBehavior.StandardErrorBanner(GltfValidatorTestTree.TestVersion));
        var lookup = await LocateAsync(tree, fake);
        Assert.Equal(GltfValidatorLookupStatus.Found, lookup.Status);
        Assert.Equal(GltfValidatorTestTree.TestVersion, lookup.Location!.Version);
        Assert.True(lookup.Location.MatchesPin);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(fake))), lookup.Location.Sha256);
        Assert.Equal(ExpectedVersionArguments, GltfValidatorTestTree.ReadArguments(fake));
    }

    /// <summary>A banner printed on stdout with exit code zero is accepted too.</summary>
    [Fact]
    public async Task BannerOnStandardOutputIsAccepted()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake",
            GltfValidatorFakeBehavior.StandardOutputBanner(GltfValidatorTestTree.TestVersion));
        var lookup = await LocateAsync(tree, fake);
        Assert.Equal(GltfValidatorLookupStatus.Found, lookup.Status);
        Assert.True(lookup.Location!.MatchesPin);
    }

    /// <summary>Stderr is read before stdout, so its banner wins when both carry one.</summary>
    [Fact]
    public async Task StandardErrorBannerIsReadBeforeStandardOutput()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake", new GltfValidatorFakeBehavior(
            "glTF 2.0 Validator, version 9.9.9\n",
            $"glTF 2.0 Validator, version {GltfValidatorTestTree.TestVersion}\n", 1));
        var lookup = await LocateAsync(tree, fake);
        Assert.Equal(GltfValidatorLookupStatus.Found, lookup.Status);
        Assert.Equal(GltfValidatorTestTree.TestVersion, lookup.Location!.Version);
    }

    /// <summary>Another version is a mismatch when the pinned version is required, and reports the candidate.</summary>
    [Fact]
    public async Task OtherVersionIsAMismatchWhenThePinIsRequired()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake", GltfValidatorFakeBehavior.StandardErrorBanner("2.0.0-dev.3.9"));
        var lookup = await LocateAsync(tree, fake);
        Assert.Equal(GltfValidatorLookupStatus.VersionMismatch, lookup.Status);
        Assert.NotNull(lookup.Location);
        Assert.Equal("2.0.0-dev.3.9", lookup.Location.Version);
        Assert.False(lookup.Location.MatchesPin);
        Assert.Contains(GltfValidatorTestTree.TestVersion, lookup.Problem!, StringComparison.Ordinal);
        Assert.Equal($"Environment {fake}: version 2.0.0-dev.3.9", lookup.Probed[^1]);
    }

    /// <summary>Another version is found, but marked as not matching, when the caller relaxes the requirement.</summary>
    [Fact]
    public async Task OtherVersionIsFoundWhenThePinIsNotRequired()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake", GltfValidatorFakeBehavior.StandardErrorBanner("2.0.0-dev.3.9"));
        var lookup = await LocateAsync(tree, fake, false);
        Assert.Equal(GltfValidatorLookupStatus.Found, lookup.Status);
        Assert.Equal("2.0.0-dev.3.9", lookup.Location!.Version);
        Assert.False(lookup.Location.MatchesPin);
        Assert.Null(lookup.Problem);
    }

    /// <summary>Output without the banner fails the probe instead of guessing a version.</summary>
    [Fact]
    public async Task UnrecognizedBannerFailsTheProbe()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake", new GltfValidatorFakeBehavior(
            StandardError: "gltf_validator 2.0.0-dev.3.10\nglTF 2.0 Validator, version \n", ExitCode: 1));
        var lookup = await LocateAsync(tree, fake);
        Assert.Equal(GltfValidatorLookupStatus.ProbeFailed, lookup.Status);
        Assert.Null(lookup.Location);
        Assert.Equal($"Environment {fake}: no version banner", lookup.Probed[^1]);
    }

    /// <summary>A candidate that never exits is killed at the probe deadline and reported as a failed probe.</summary>
    [Fact]
    public async Task ProbeDeadlineEndsAHungCandidate()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake",
            GltfValidatorFakeBehavior.StandardErrorBanner(GltfValidatorTestTree.TestVersion));
        // Warm the executable once so its cold start does not consume the short deadline below.
        Assert.Equal(GltfValidatorLookupStatus.Found, (await LocateAsync(tree, fake)).Status);
        (GltfValidatorFakeBehavior.StandardErrorBanner(GltfValidatorTestTree.TestVersion) with { Sleep = true })
            .WriteTo(Path.GetDirectoryName(fake)!);
        File.Delete(Path.Combine(Path.GetDirectoryName(fake)!, "pid.txt"));
        File.SetLastWriteTimeUtc(fake, File.GetLastWriteTimeUtc(fake).AddMinutes(1));

        var lookup = await LocateAsync(tree, fake, timeout: TimeSpan.FromSeconds(2));
        Assert.Equal(GltfValidatorLookupStatus.ProbeFailed, lookup.Status);
        Assert.Contains("did not exit within 2 s", lookup.Problem!, StringComparison.Ordinal);
        Assert.Equal($"Environment {fake}: probe failed", lookup.Probed[^1]);
        var processId = await GltfValidatorTestTree.WaitForProcessIdAsync(fake, TimeSpan.FromMilliseconds(500));
        if (processId is { } id)
        {
            GltfValidatorTestTree.AssertProcessEnded(id);
        }
    }

    /// <summary>Caller cancellation during a probe surfaces the caller's own token and ends the candidate.</summary>
    [Fact]
    public async Task CallerCancellationDuringAProbeKeepsTheCallerToken()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake", new GltfValidatorFakeBehavior(Sleep: true));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var operation = LocateAsync(tree, fake, cancellationToken: cancellation.Token);
        var processId = await GltfValidatorTestTree.WaitForProcessIdAsync(fake, TimeSpan.FromSeconds(25));
        Assert.NotNull(processId);
        await cancellation.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        Assert.Equal(cancellation.Token, error.CancellationToken);
        GltfValidatorTestTree.AssertProcessEnded(processId.Value);
    }

    /// <summary>A probe is reused until the executable's length or last-write time changes.</summary>
    [Fact]
    public async Task ProbeResultsAreCachedUntilTheFileChanges()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("fake",
            GltfValidatorFakeBehavior.StandardErrorBanner(GltfValidatorTestTree.TestVersion));
        Assert.Equal(GltfValidatorLookupStatus.Found, (await LocateAsync(tree, fake)).Status);
        Assert.Equal(GltfValidatorLookupStatus.Found, (await LocateAsync(tree, fake)).Status);
        Assert.Equal(1, GltfValidatorTestTree.RunCount(fake));

        GltfValidatorFakeBehavior.StandardErrorBanner("2.0.0-dev.3.9").WriteTo(Path.GetDirectoryName(fake)!);
        File.SetLastWriteTimeUtc(fake, File.GetLastWriteTimeUtc(fake).AddMinutes(1));
        var changed = await LocateAsync(tree, fake);
        Assert.Equal(2, GltfValidatorTestTree.RunCount(fake));
        Assert.Equal(GltfValidatorLookupStatus.VersionMismatch, changed.Status);
    }

    /// <summary>The banner parser takes the first run of non-whitespace after the prefix.</summary>
    /// <param name="standardError">Probe stderr.</param>
    /// <param name="standardOutput">Probe stdout.</param>
    /// <param name="expected">The expected version, or null.</param>
    [Theory]
    [InlineData("glTF 2.0 Validator, version 2.0.0-dev.3.10\nSupported extensions:", "", "2.0.0-dev.3.10")]
    [InlineData("", "glTF 2.0 Validator, version 1.2.3\r\n", "1.2.3")]
    [InlineData("glTF 2.0 Validator, version  2.0\n", "", null)]
    [InlineData("glTF 2.0 Validator, version \nglTF 2.0 Validator, version 4.5", "", "4.5")]
    [InlineData("glTF 2.0 validator, version 2.0", "", null)]
    [InlineData("", "", null)]
    public void BannerParsingIsExact(string standardError, string standardOutput, string? expected)
    {
        Assert.Equal(expected, GltfValidatorVersionProbe.ParseBanner(standardError, standardOutput));
    }

    /// <summary>Runs the search with the candidate as the only environment override.</summary>
    /// <param name="tree">The test tree supplying the cache root.</param>
    /// <param name="fake">The candidate executable.</param>
    /// <param name="requirePinnedVersion">Whether the synthetic pin's version is required.</param>
    /// <param name="timeout">The probe deadline.</param>
    /// <param name="cancellationToken">The caller token, defaulting to the test's.</param>
    /// <returns>The lookup.</returns>
    private static Task<GltfValidatorLookup> LocateAsync(GltfValidatorTestTree tree, string fake,
        bool requirePinnedVersion = true, TimeSpan? timeout = null, CancellationToken? cancellationToken = null)
    {
        return GltfValidatorLocator.LocateAsync(new GltfValidatorSearchOptions
            {
                ReadEnvironment = name => name == KhronosGltfValidator.DefaultEnvironmentVariable ? fake : null,
                RequirePinnedVersion = requirePinnedVersion,
                VersionProbeTimeout = timeout ?? TimeSpan.FromSeconds(30),
                CacheRootOverride = tree.CacheRoot,
                PathVariable = string.Empty
            }, Pin, GltfValidatorTestTree.TestRuntimeIdentifier,
            cancellationToken ?? TestContext.Current.CancellationToken);
    }
}
