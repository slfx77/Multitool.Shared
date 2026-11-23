using System.Text.Json;
using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks shared path storage with real files, independent writers, and recoverable invalid data.</summary>
public sealed class ExternalToolSettingsTests : IDisposable
{
    private readonly string _directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-external-tools-" + Guid.NewGuid().ToString("N")));

    /// <summary>Gets the settings file in this test instance's temporary directory.</summary>
    private string StoragePath => Path.Combine(_directory, "external-tools.json");

    /// <summary>Removes only this test instance's generated directory after checking its containment.</summary>
    public void Dispose()
    {
        var temporaryRoot = Path.GetFullPath(Path.GetTempPath());
        var relative = Path.GetRelativePath(temporaryRoot, _directory);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("multitool-external-tools-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>Every default instance uses the same platform configuration directory without an application key.</summary>
    [Fact]
    public void DefaultInstancesUseOneSharedLocation()
    {
        var expected = Path.Combine(Path.GetDirectoryName(SettingsLocation.ForApplication("Multitool.Shared"))!,
            "external-tools.json");
        Assert.Equal(expected, ExternalToolSettings.DefaultStoragePath);
        Assert.Equal(expected, new ExternalToolSettings().StoragePath);
        Assert.Equal(expected, new ExternalToolSettings().StoragePath);
    }

    /// <summary>Constructing and reading an absent store does not create configuration directories or require installed tools.</summary>
    [Fact]
    public void AbsentSelectionsDoNotCreateFiles()
    {
        var settings = new ExternalToolSettings(StoragePath);
        Assert.Null(settings.GetPath("blender"));
        Assert.Null(settings.GetPath("ffmpeg"));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Saved file and directory selections survive reopening; resetting one retains the other.</summary>
    [Fact]
    public void IndependentInstancesRetainSelectionsAndReset()
    {
        var blenderPath = Path.Combine(_directory, "not-installed", "blender.exe");
        var ffmpegDirectory = Path.Combine(_directory, "ffmpeg");
        var first = new ExternalToolSettings(StoragePath);
        var second = new ExternalToolSettings(StoragePath);
        Assert.True(first.SetPath("blender", blenderPath));
        Assert.True(second.SetPath("ffmpeg", ffmpegDirectory));
        Assert.Equal(blenderPath, second.GetPath("blender"));
        Assert.Equal(ffmpegDirectory, first.GetPath("ffmpeg"));
        Assert.False(first.SetPath("blender", blenderPath));
        Assert.True(second.Reset("blender"));
        Assert.False(first.Reset("blender"));
        Assert.Null(new ExternalToolSettings(StoragePath).GetPath("blender"));
        Assert.Equal(ffmpegDirectory, new ExternalToolSettings(StoragePath).GetPath("ffmpeg"));
        Assert.True(first.SetPath("ffmpeg", null));
        Assert.Null(second.GetPath("ffmpeg"));
    }

    /// <summary>Unknown tool setting values survive unchanged even when this API cannot interpret them as paths.</summary>
    [Fact]
    public void UpdatingAndResettingRetainsUnknownSettings()
    {
        var portableStore = new WorkflowSettingsStore(StoragePath);
        portableStore.Set("future-tool.option", "unrecognized setting value");
        portableStore.Set("future-tool.binary", Path.Combine(_directory, "future.exe"));
        var settings = new ExternalToolSettings(StoragePath);
        settings.SetPath("blender", Path.Combine(_directory, "blender.exe"));
        settings.Reset("blender");
        var retained = new WorkflowSettingsStore(StoragePath).Load();
        Assert.Equal(2, retained.Count);
        Assert.Equal("unrecognized setting value", retained["future-tool.option"]);
        Assert.Equal(Path.Combine(_directory, "future.exe"), retained["future-tool.binary"]);
    }

    /// <summary>Concurrent instances commit fresh snapshots so distinct tool selections cannot overwrite one another.</summary>
    [Fact]
    public async Task ConcurrentInstancesRetainEverySelection()
    {
        await Task.WhenAll(Enumerable.Range(0, 12).Select(index => Task.Run(() =>
                new ExternalToolSettings(StoragePath).SetPath("tool" + index, Path.Combine(_directory, "tool" + index)),
            TestContext.Current.CancellationToken)));
        var reader = new ExternalToolSettings(StoragePath);
        for (var index = 0; index < 12; index++)
        {
            Assert.Equal(Path.Combine(_directory, "tool" + index), reader.GetPath("tool" + index));
        }

        Assert.Empty(Directory.EnumerateFiles(_directory, "*.tmp"));
    }

    /// <summary>Invalid JSON, schemas, and duplicate settings remain available for recovery after reads or updates fail.</summary>
    [Theory]
    [InlineData("{broken")]
    [InlineData("{\"version\":2,\"values\":{}}")]
    [InlineData("{\"version\":\"1\",\"values\":{}}")]
    [InlineData("{\"version\":1,\"values\":{\"blender\":false}}")]
    [InlineData("{\"version\":1,\"values\":{\"blender\":\"one\",\"blender\":\"two\"}}")]
    public void CorruptDataIsNotDiscardedByUpdates(string contents)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(StoragePath, contents);
        var settings = new ExternalToolSettings(StoragePath);
        Assert.ThrowsAny<JsonException>(() => settings.GetPath("blender"));
        Assert.ThrowsAny<JsonException>(() => settings.SetPath("ffmpeg", Path.Combine(_directory, "ffmpeg")));
        Assert.ThrowsAny<JsonException>(() => settings.Reset("blender"));
        Assert.Equal(contents, File.ReadAllText(StoragePath));
        Assert.Empty(Directory.EnumerateFiles(_directory, "*.tmp"));
    }

    /// <summary>A relative persisted path is an explicit error instead of a missing selection or working-directory lookup.</summary>
    [Fact]
    public void InvalidSavedPathIsReportedAndRetained()
    {
        new WorkflowSettingsStore(StoragePath).Set("blender", "relative/blender.exe");
        var contents = File.ReadAllText(StoragePath);
        Assert.ThrowsAny<JsonException>(() => new ExternalToolSettings(StoragePath).GetPath("blender"));
        Assert.Equal(contents, File.ReadAllText(StoragePath));
    }

    /// <summary>File and directory paths are normalized without requiring them to exist or interpreting shell variables.</summary>
    [Fact]
    public void ExplicitPathsAreNormalizedWithoutDiscovery()
    {
        var settings = new ExternalToolSettings(StoragePath);
        var selected = Path.Combine(_directory, "temporary", "..", "%EXTERNAL_TOOL_HOME%", "tool.exe");
        Assert.True(settings.SetPath("custom-tool", selected));
        Assert.Equal(Path.GetFullPath(selected), new ExternalToolSettings(StoragePath).GetPath("custom-tool"));
        Assert.False(File.Exists(Path.GetFullPath(selected)));
    }

    /// <summary>Empty, relative, quoted, and drive-relative selections fail before an existing setting is changed.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("blender.exe")]
    [InlineData("./tools/blender")]
    [InlineData("C:tools\\blender.exe")]
    [InlineData("\"C:\\tools\\blender.exe\"")]
    public void NonAbsoluteSelectionsAreRejected(string selected)
    {
        var settings = new ExternalToolSettings(StoragePath);
        var original = Path.Combine(_directory, "original.exe");
        settings.SetPath("blender", original);
        var contents = File.ReadAllText(StoragePath);
        Assert.ThrowsAny<ArgumentException>(() => settings.SetPath("blender", selected));
        Assert.Equal(contents, File.ReadAllText(StoragePath));
        Assert.Equal(original, settings.GetPath("blender"));
    }

    /// <summary>A rooted Windows path still depending on the current drive is not an explicit selection.</summary>
    [Fact]
    public void WindowsCurrentDriveRelativeSelectionIsRejected()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var settings = new ExternalToolSettings(StoragePath);
        Assert.Throws<ArgumentException>(() => settings.SetPath("blender", "\\tools\\blender.exe"));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Invalid storage locations cannot silently become application-working-directory copies.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("external-tools.json")]
    public void NonAbsoluteStoragePathsAreRejected(string selected)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ExternalToolSettings(selected));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Shared keys have one invariant spelling and cannot contain display labels or path separators.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Blender")]
    [InlineData("blender path")]
    [InlineData("blender/path")]
    [InlineData("../blender")]
    [InlineData("1blender")]
    public void InvalidToolIdentifiersAreRejected(string toolId)
    {
        var settings = new ExternalToolSettings(StoragePath);
        Assert.ThrowsAny<ArgumentException>(() => settings.GetPath(toolId));
        Assert.ThrowsAny<ArgumentException>(() => settings.SetPath(toolId, Path.Combine(_directory, "tool")));
        Assert.ThrowsAny<ArgumentException>(() => settings.Reset(toolId));
        Assert.False(Directory.Exists(_directory));
    }
}
