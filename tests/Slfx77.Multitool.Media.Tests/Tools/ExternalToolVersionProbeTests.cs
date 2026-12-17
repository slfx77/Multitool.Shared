using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Tools;

/// <summary>Checks metadata-only version evidence and bounded cache lifetime using inert files and resource directories.</summary>
public sealed class ExternalToolVersionProbeTests
{
    private const ExternalToolVersionReaderProfile DirectoryProfile =
        ExternalToolVersionReaderProfile.AdjacentVersionDirectory;

    /// <summary>A single numeric resource directory supplies a version with explicit non-runtime provenance.</summary>
    [Fact]
    public void ExactlyOneAdjacentVersionDirectoryReportsMetadataOnly()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("installation");
        var directory = tree.CreateVersionDirectory(executable, "5.1");
        var result = new ExternalToolVersionProbe().Read(executable, DirectoryProfile);
        Assert.Equal(new Version(5, 1), result.Version);
        Assert.Equal(ExternalToolVersionEvidence.AdjacentVersionDirectory, result.Evidence);
        Assert.False(result.IsRuntimeVerified);
        Assert.Contains(directory, result.Detail, StringComparison.Ordinal);
        Assert.Contains("metadata only", result.Detail, StringComparison.Ordinal);
    }

    /// <summary>Multiple numeric resource folders fail as ambiguous instead of selecting the newest name.</summary>
    [Fact]
    public void MultipleVersionDirectoriesAreAmbiguousEvenWhenOneIsNewer()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("installation");
        var old = tree.CreateVersionDirectory(executable, "4.2");
        var current = tree.CreateVersionDirectory(executable, "5.1");
        var result = new ExternalToolVersionProbe().Read(executable, DirectoryProfile);
        Assert.Null(result.Version);
        Assert.Contains("Ambiguous", result.Detail, StringComparison.Ordinal);
        Assert.Contains(old, result.Detail, StringComparison.Ordinal);
        Assert.Contains(current, result.Detail, StringComparison.Ordinal);
    }

    /// <summary>Version-looking executable and parent-directory names cannot manufacture trusted metadata.</summary>
    [Fact]
    public void VersionInExecutableOrInstallFolderNameIsNotEvidence()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("Tool 5.1", "tool-5.1.exe");
        tree.CreateVersionDirectory(executable, "5.1-preview");
        tree.CreateVersionDirectory(executable, "v5.1");
        var result = new ExternalToolVersionProbe().Read(executable, DirectoryProfile);
        Assert.Null(result.Version);
        Assert.Contains("No adjacent numeric version directory", result.Detail, StringComparison.Ordinal);
    }

    /// <summary>Removing an executable leaves its adjacent data insufficient to report a version.</summary>
    [Fact]
    public void AdjacentVersionDirectoryCannotRescueAMissingExecutable()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("missing");
        tree.CreateVersionDirectory(executable, "5.1");
        File.Delete(executable);
        var result = new ExternalToolVersionProbe().Read(executable, DirectoryProfile);
        Assert.Null(result.Version);
        Assert.Contains("does not exist", result.Detail, StringComparison.Ordinal);
    }

    /// <summary>The Windows automatic profile reports missing PE metadata even when numeric data folders exist.</summary>
    [Fact]
    public void WindowsCombinedProfileDoesNotFallBackFromMissingPeVersion()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("PE version-resource probing requires Windows.");
            return;
        }

        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("installation");
        tree.CreateVersionDirectory(executable, "5.1");
        var result = new ExternalToolVersionProbe().Read(executable,
            ExternalToolVersionReaderProfile.FileVersionOrAdjacentVersionDirectory);
        Assert.Null(result.Version);
        Assert.Equal(ExternalToolVersionEvidence.FileVersionResource, result.Evidence);
        Assert.False(result.IsRuntimeVerified);
    }

    /// <summary>The compiled assembly's PE file resource can be inspected without attempting process startup.</summary>
    [Fact]
    public void WindowsPeVersionResourceIsReadWithoutStartingTheAssembly()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("PE version-resource probing requires Windows.");
            return;
        }

        var assemblyPath = typeof(ExternalToolVersionProbe).Assembly.Location;
        var result = new ExternalToolVersionProbe().Read(assemblyPath,
            ExternalToolVersionReaderProfile.FileVersionResource);
        Assert.NotNull(result.Version);
        Assert.Equal(ExternalToolVersionEvidence.FileVersionResource, result.Evidence);
        Assert.Contains(assemblyPath, result.Detail, StringComparison.Ordinal);
        Assert.False(result.IsRuntimeVerified);
    }

    /// <summary>A conventional app bundle's sibling Resources folder supplies installation metadata.</summary>
    [Fact]
    public void AppBundleResourceDirectoryCanSupplyAdjacentMetadata()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable(Path.Combine("Tool.app", "Contents", "MacOS"), "tool");
        var resource = Directory.CreateDirectory(Path.Combine(tree.Root, "Tool.app", "Contents", "Resources", "5.1"));
        var result = new ExternalToolVersionProbe().Read(executable, DirectoryProfile);
        Assert.Equal(new Version(5, 1), result.Version);
        Assert.Contains(resource.FullName, result.Detail, StringComparison.Ordinal);
    }

    /// <summary>A Unix PATH symlink reads version folders beside the actual executable target.</summary>
    [Fact]
    public void UnixExecutableLinkUsesTheInstallationBesideItsTarget()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix executable-link discovery requires a Unix host.");
            return;
        }

        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("installation", "tool");
        var resource = tree.CreateVersionDirectory(executable, "5.1");
        var bin = Directory.CreateDirectory(Path.Combine(tree.Root, "bin"));
        var link = File.CreateSymbolicLink(Path.Combine(bin.FullName, "tool"), executable);
        var result = new ExternalToolVersionProbe().Read(link.FullName, DirectoryProfile);
        Assert.Equal(new Version(5, 1), result.Version);
        Assert.Contains(resource, result.Detail, StringComparison.Ordinal);
    }

    /// <summary>Independent size and modification-time changes invalidate a cached observation.</summary>
    [Fact]
    public void CacheInvalidatesWhenExecutableLengthOrModificationTimeChanges()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("installation");
        tree.CreateVersionDirectory(executable, "5.1");
        var probe = new ExternalToolVersionProbe();
        var first = probe.Read(executable, DirectoryProfile);
        Assert.Same(first, probe.Read(executable, DirectoryProfile));
        var writeTime = File.GetLastWriteTimeUtc(executable);
        File.AppendAllText(executable, " changed length");
        File.SetLastWriteTimeUtc(executable, writeTime);
        var lengthChanged = probe.Read(executable, DirectoryProfile);
        Assert.NotSame(first, lengthChanged);
        Assert.Same(lengthChanged, probe.Read(executable, DirectoryProfile));
        File.SetLastWriteTimeUtc(executable, writeTime.AddMinutes(1));
        Assert.NotSame(lengthChanged, probe.Read(executable, DirectoryProfile));
    }

    /// <summary>Equal-size files and alternate metadata readers cannot share one cached observation.</summary>
    [Fact]
    public void CacheSeparatesExecutablePathsAndReaderProfiles()
    {
        using var tree = new ExternalToolTestTree();
        var firstPath = tree.CreateExecutable("first");
        var secondPath = tree.CreateExecutable("second");
        tree.CreateVersionDirectory(firstPath, "5.1");
        tree.CreateVersionDirectory(secondPath, "5.1");
        File.SetLastWriteTimeUtc(secondPath, File.GetLastWriteTimeUtc(firstPath));
        var probe = new ExternalToolVersionProbe();
        var first = probe.Read(firstPath, DirectoryProfile);
        var second = probe.Read(secondPath, DirectoryProfile);
        Assert.NotSame(first, second);
        Assert.Contains(secondPath[..secondPath.LastIndexOf(Path.DirectorySeparatorChar)], second.Detail,
            StringComparison.Ordinal);
        var platformProfile =
            probe.Read(firstPath, ExternalToolVersionReaderProfile.FileVersionOrAdjacentVersionDirectory);
        Assert.NotSame(first, platformProfile);
        Assert.Same(first, probe.Read(firstPath, DirectoryProfile));
    }

    /// <summary>Adding resource folders invalidates cached unknown and successful versions without changing the executable.</summary>
    [Fact]
    public void CacheTracksResourceChangesEvenWhenExecutableIdentityIsUnchanged()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("installation");
        var writeTime = File.GetLastWriteTimeUtc(executable);
        var length = new FileInfo(executable).Length;
        var probe = new ExternalToolVersionProbe();
        var absent = probe.Read(executable, DirectoryProfile);
        Assert.Null(absent.Version);
        Assert.Same(absent, probe.Read(executable, DirectoryProfile));
        tree.CreateVersionDirectory(executable, "5.1");
        var present = probe.Read(executable, DirectoryProfile);
        Assert.Equal(new Version(5, 1), present.Version);
        tree.CreateVersionDirectory(executable, "5.0");
        var ambiguous = probe.Read(executable, DirectoryProfile);
        Assert.Null(ambiguous.Version);
        Assert.Contains("Ambiguous", ambiguous.Detail, StringComparison.Ordinal);
        Assert.Equal(length, new FileInfo(executable).Length);
        Assert.Equal(writeTime, File.GetLastWriteTimeUtc(executable));
    }

    /// <summary>The bounded cache preserves recent reads and evicts the least recently used entry.</summary>
    [Fact]
    public void CacheEvictsLeastRecentlyUsedObservationAtConfiguredBound()
    {
        using var tree = new ExternalToolTestTree();
        var firstPath = tree.CreateExecutable("first");
        var secondPath = tree.CreateExecutable("second");
        var thirdPath = tree.CreateExecutable("third");
        tree.CreateVersionDirectory(firstPath, "5.1");
        tree.CreateVersionDirectory(secondPath, "5.1");
        tree.CreateVersionDirectory(thirdPath, "5.1");
        var probe = new ExternalToolVersionProbe(2);
        var first = probe.Read(firstPath, DirectoryProfile);
        var second = probe.Read(secondPath, DirectoryProfile);
        Assert.Same(first, probe.Read(firstPath, DirectoryProfile));
        probe.Read(thirdPath, DirectoryProfile);
        Assert.Same(first, probe.Read(firstPath, DirectoryProfile));
        Assert.NotSame(second, probe.Read(secondPath, DirectoryProfile));
    }

    /// <summary>Too many numeric folders produce bounded ambiguity evidence instead of an unbounded snapshot.</summary>
    [Fact]
    public void ExcessiveVersionDirectoriesFailWithBoundedEvidence()
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("installation");
        for (var index = 0; index < 33; index++)
        {
            tree.CreateVersionDirectory(executable, "5." + index);
        }

        var result = new ExternalToolVersionProbe().Read(executable, DirectoryProfile);
        Assert.Null(result.Version);
        Assert.Contains("more than 32", result.Detail, StringComparison.Ordinal);
        Assert.True(result.Detail.Length < 1024);
    }

    /// <summary>Invalid cache limits are rejected before any observations can be retained.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(4097)]
    public void CacheCapacityMustBeBounded(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExternalToolVersionProbe(capacity));
    }
}
