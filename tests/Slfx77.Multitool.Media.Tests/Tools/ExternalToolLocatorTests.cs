using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Tools;

/// <summary>
///     Verifies selection precedence, safe filesystem discovery, and fail-closed metadata admission without
///     processes.
/// </summary>
public sealed class ExternalToolLocatorTests
{
    private static readonly ExternalToolDescriptor Tool = new("test-tool", "Test tool", ["tool.exe"]);

    private static readonly ExternalToolDescriptor VersionedTool = Tool with
    {
        MinimumVersion = new Version(5, 0),
        VersionReaderProfile = ExternalToolVersionReaderProfile.AdjacentVersionDirectory
    };

    /// <summary>An explicit selection prevents lower-priority sources from being consulted.</summary>
    [Fact]
    public void ExplicitSelectionPrecedesSavedPathAndDiscovery()
    {
        using var tree = new ExternalToolTestTree();
        var explicitPath = tree.CreateExecutable("explicit");
        tree.Settings.SetPath(Tool.ToolId, tree.CreateExecutable("saved"));
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool, new ExternalToolSearchOptions
        {
            ExplicitPath = explicitPath,
            PathVariable = Path.GetDirectoryName(tree.CreateExecutable("path")),
            KnownInstallDirectories = [Path.GetDirectoryName(tree.CreateExecutable("known"))!]
        });
        Assert.Equal(ExternalToolLookupStatus.Found, lookup.Status);
        Assert.Equal(explicitPath, lookup.Location!.ExecutablePath);
        Assert.Equal(ExternalToolSource.Explicit, lookup.Location.Source);
        Assert.All(lookup.Probed, entry => Assert.StartsWith("Explicit ", entry, StringComparison.Ordinal));
    }

    /// <summary>The shared saved path wins over valid PATH and known-folder candidates.</summary>
    [Fact]
    public void SavedSelectionPrecedesPathAndKnownInstallations()
    {
        using var tree = new ExternalToolTestTree();
        var saved = tree.CreateExecutable("saved");
        tree.Settings.SetPath(Tool.ToolId, saved);
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool, new ExternalToolSearchOptions
        {
            PathVariable = Path.GetDirectoryName(tree.CreateExecutable("path")),
            KnownInstallDirectories = [Path.GetDirectoryName(tree.CreateExecutable("known"))!]
        });
        Assert.Equal(saved, lookup.Location!.ExecutablePath);
        Assert.Equal(ExternalToolSource.SavedSetting, lookup.Location.Source);
        Assert.All(lookup.Probed, entry => Assert.StartsWith("SavedSetting ", entry, StringComparison.Ordinal));
    }

    /// <summary>Provided blank or relative CLI paths remain errors even when shared settings are valid.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("tool.exe")]
    [InlineData("./tool.exe")]
    public void InvalidExplicitSelectionDoesNotFallThrough(string selected)
    {
        using var tree = new ExternalToolTestTree();
        tree.Settings.SetPath(Tool.ToolId, tree.CreateExecutable("saved"));
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool,
            new ExternalToolSearchOptions { ExplicitPath = selected });
        Assert.Equal(ExternalToolLookupStatus.SelectionInvalid, lookup.Status);
        Assert.Null(lookup.Location);
        Assert.Single(lookup.Probed);
    }

    /// <summary>A missing CLI path fails before even attempting to read a corrupt shared store.</summary>
    [Fact]
    public void StaleExplicitSelectionDoesNotReadEvenCorruptSavedSettings()
    {
        using var tree = new ExternalToolTestTree();
        var fallback = tree.CreateExecutable("path");
        File.WriteAllText(tree.Settings.StoragePath, "corrupt settings");
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool, new ExternalToolSearchOptions
        {
            ExplicitPath = Path.Combine(tree.Root, "missing.exe"),
            PathVariable = Path.GetDirectoryName(fallback)
        });
        Assert.Equal(ExternalToolLookupStatus.SelectionInvalid, lookup.Status);
        Assert.Single(lookup.Probed);
        Assert.Contains("executable missing", lookup.Probed[0], StringComparison.Ordinal);
    }

    /// <summary>A stale saved path is diagnosed instead of silently selecting an executable from PATH.</summary>
    [Fact]
    public void StaleSavedSelectionDoesNotFallThroughToPath()
    {
        using var tree = new ExternalToolTestTree();
        tree.Settings.SetPath(Tool.ToolId, Path.Combine(tree.Root, "missing.exe"));
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool, new ExternalToolSearchOptions
        {
            PathVariable = Path.GetDirectoryName(tree.CreateExecutable("path"))
        });
        Assert.Equal(ExternalToolLookupStatus.SelectionInvalid, lookup.Status);
        Assert.Single(lookup.Probed);
        Assert.StartsWith("SavedSetting ", lookup.Probed[0], StringComparison.Ordinal);
    }

    /// <summary>Invalid persisted selections produce a settings error and leave recoverable data intact.</summary>
    [Fact]
    public void InvalidSavedDataIsReportedWithoutDiscoveryOrRepair()
    {
        using var tree = new ExternalToolTestTree();
        new WorkflowSettingsStore(tree.Settings.StoragePath).Set(Tool.ToolId, "relative/tool.exe");
        var original = File.ReadAllText(tree.Settings.StoragePath);
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool, new ExternalToolSearchOptions
        {
            PathVariable = Path.GetDirectoryName(tree.CreateExecutable("path"))
        });
        Assert.Equal(ExternalToolLookupStatus.SettingsInvalid, lookup.Status);
        Assert.Single(lookup.Probed);
        Assert.Equal(original, File.ReadAllText(tree.Settings.StoragePath));
    }

    /// <summary>PATH is searched before known folders, and auto-discovery never writes a preference.</summary>
    [Fact]
    public void PathPrecedesKnownInstallationsAndDoesNotSaveDiscovery()
    {
        using var tree = new ExternalToolTestTree();
        var path = tree.CreateExecutable("path");
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool with
        {
            KnownInstallDirectories = [Path.GetDirectoryName(tree.CreateExecutable("known"))!]
        }, new ExternalToolSearchOptions { PathVariable = Path.GetDirectoryName(path) });
        Assert.Equal(path, lookup.Location!.ExecutablePath);
        Assert.Equal(ExternalToolSource.Path, lookup.Location.Source);
        Assert.False(File.Exists(tree.Settings.StoragePath));
    }

    /// <summary>Empty and relative PATH segments are ignored even when a relative segment leads to a real fixture.</summary>
    [Fact]
    public void RelativePathEntriesCannotResolveAgainstTheWorkingDirectory()
    {
        using var tree = new ExternalToolTestTree();
        var relative = Path.GetRelativePath(Environment.CurrentDirectory,
            Path.GetDirectoryName(tree.CreateExecutable("relative-candidate"))!);
        Assert.SkipWhen(Path.IsPathRooted(relative),
            "The temporary folder and the working directory are on different drives, so no relative PATH entry reaches the candidate.");
        var known = tree.CreateExecutable("known");
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool, new ExternalToolSearchOptions
        {
            PathVariable = string.Join(Path.PathSeparator, "", ".", relative, ""),
            KnownInstallDirectories = [Path.GetDirectoryName(known)!]
        });
        Assert.Equal(known, lookup.Location!.ExecutablePath);
        Assert.Equal(ExternalToolSource.KnownInstall, lookup.Location.Source);
        Assert.Equal(4,
            lookup.Probed.Count(entry => entry.Contains("no working-directory fallback", StringComparison.Ordinal)));
    }

    /// <summary>A leftover numeric data directory cannot substitute for the required executable file.</summary>
    [Fact]
    public void LeftoverVersionFolderWithoutExecutableIsNotAnInstallation()
    {
        using var tree = new ExternalToolTestTree();
        var leftover = Directory.CreateDirectory(Path.Combine(tree.Root, "leftover")).FullName;
        Directory.CreateDirectory(Path.Combine(leftover, "5.1"));
        var lookup = new ExternalToolLocator(tree.Settings).Locate(VersionedTool,
            new ExternalToolSearchOptions { SearchPath = false, KnownInstallDirectories = [leftover] });
        Assert.Equal(ExternalToolLookupStatus.NotFound, lookup.Status);
        Assert.Null(lookup.Location);
        Assert.Contains(lookup.Probed, entry => entry.Contains("executable missing", StringComparison.Ordinal));
    }

    /// <summary>Independent FFmpeg and ffprobe descriptors accept either an executable or its containing directory.</summary>
    [Theory]
    [InlineData("ffmpeg")]
    [InlineData("ffprobe")]
    public void FileAndDirectorySelectionsSupportIndependentExecutableNames(string name)
    {
        using var tree = new ExternalToolTestTree();
        var executable = tree.CreateExecutable("bin", name + ".exe");
        var descriptor = new ExternalToolDescriptor(name, name, [name + ".exe"]) { AllowDirectoryPath = true };
        var locator = new ExternalToolLocator(tree.Settings);
        var selectedFile = locator.Locate(descriptor, new ExternalToolSearchOptions { ExplicitPath = executable });
        tree.Settings.SetPath(name, Path.GetDirectoryName(executable));
        var selectedDirectory = locator.Locate(descriptor);
        Assert.Equal(executable, selectedFile.Location!.ExecutablePath);
        Assert.Equal(executable, selectedDirectory.Location!.ExecutablePath);
        Assert.Equal(ExternalToolSource.SavedSetting, selectedDirectory.Location.Source);
    }

    /// <summary>A directory requires explicit descriptor support and must contain a matching executable.</summary>
    [Fact]
    public void DirectorySelectionsRequireDescriptorPermissionAndAnExecutable()
    {
        using var tree = new ExternalToolTestTree();
        var directory = Path.GetDirectoryName(tree.CreateExecutable("bin"))!;
        var locator = new ExternalToolLocator(tree.Settings);
        Assert.Equal(ExternalToolLookupStatus.SelectionInvalid,
            locator.Locate(Tool, new ExternalToolSearchOptions { ExplicitPath = directory }).Status);
        File.Delete(Path.Combine(directory, "tool.exe"));
        Assert.Equal(ExternalToolLookupStatus.SelectionInvalid,
            locator.Locate(Tool with { AllowDirectoryPath = true },
                new ExternalToolSearchOptions { ExplicitPath = directory }).Status);
    }

    /// <summary>Unix candidates must carry at least one executable permission bit.</summary>
    [Fact]
    public void UnixCandidateWithoutExecutePermissionIsRejected()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix executable permissions require a Unix host.");
            return;
        }

        using var tree = new ExternalToolTestTree();
        var candidate = tree.CreateExecutable("not-executable");
        File.SetUnixFileMode(candidate, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var lookup = new ExternalToolLocator(tree.Settings).Locate(Tool,
            new ExternalToolSearchOptions { ExplicitPath = candidate });
        Assert.Equal(ExternalToolLookupStatus.NotExecutable, lookup.Status);
    }

    /// <summary>Version admission distinguishes old, equal, newer, and unknown metadata without executing fixtures.</summary>
    [Theory]
    [InlineData("4.2", ExternalToolLookupStatus.VersionTooOld)]
    [InlineData("5.0", ExternalToolLookupStatus.Found)]
    [InlineData("5.1", ExternalToolLookupStatus.Found)]
    [InlineData("unversioned", ExternalToolLookupStatus.VersionUnknown)]
    public void MetadataAdmissionRequiresMinimumVersionWithoutLaunching(string directory,
        ExternalToolLookupStatus expected)
    {
        using var tree = new ExternalToolTestTree();
        var candidate = tree.CreateExecutable("selected");
        tree.CreateVersionDirectory(candidate, directory);
        var descriptor = VersionedTool with { MinimumVersion = new Version(5, 0, 0, 0) };
        var lookup = new ExternalToolLocator(tree.Settings).Locate(descriptor,
            new ExternalToolSearchOptions { ExplicitPath = candidate });
        Assert.Equal(expected, lookup.Status);
        Assert.False(lookup.Location!.Version!.IsRuntimeVerified);
    }

    /// <summary>Discovery can find a newer installation, while the same old candidate remains authoritative when saved.</summary>
    [Fact]
    public void SavedOldVersionStopsWhileDiscoveryMayFindACompatibleInstallation()
    {
        using var tree = new ExternalToolTestTree();
        var old = tree.CreateExecutable("old");
        tree.CreateVersionDirectory(old, "4.2");
        var current = tree.CreateExecutable("current");
        tree.CreateVersionDirectory(current, "5.1");
        var options = new ExternalToolSearchOptions
        {
            PathVariable = Path.GetDirectoryName(old),
            KnownInstallDirectories = [Path.GetDirectoryName(current)!]
        };
        var locator = new ExternalToolLocator(tree.Settings);
        Assert.Equal(current, locator.Locate(VersionedTool, options).Location!.ExecutablePath);
        tree.Settings.SetPath(Tool.ToolId, old);
        var saved = locator.Locate(VersionedTool, options);
        Assert.Equal(ExternalToolLookupStatus.VersionTooOld, saved.Status);
        Assert.Equal(old, saved.Location!.ExecutablePath);
        Assert.DoesNotContain(saved.Probed, entry => entry.Contains(current, StringComparison.Ordinal));
    }

    /// <summary>A minimum cannot be silently accepted when no metadata reader is configured.</summary>
    [Fact]
    public void MinimumWithoutMetadataReaderIsAnInvalidDescriptor()
    {
        using var tree = new ExternalToolTestTree();
        Assert.Throws<ArgumentException>(() => new ExternalToolLocator(tree.Settings).Locate(
            Tool with { MinimumVersion = new Version(5, 0) }));
    }

    /// <summary>Executable names cannot carry path syntax that bypasses the selected search directory.</summary>
    [Theory]
    [InlineData("../tool.exe")]
    [InlineData("subdir\\tool.exe")]
    [InlineData("/tool")]
    [InlineData(".")]
    [InlineData("C:tool.exe")]
    public void ExecutableNamesCannotEscapeCandidateDirectories(string name)
    {
        Assert.Throws<ArgumentException>(() => new ExternalToolDescriptor("tool", "Tool", [name]));
    }
}
