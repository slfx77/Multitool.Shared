// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the exact Blender command line, diagnostics tail and descriptor without launching anything.</summary>
public sealed class BlenderRunTests
{
    /// <summary>The argument list is exactly the documented background invocation.</summary>
    [Fact]
    public void ArgumentsAreExact()
    {
        var arguments = BlenderRun.BuildArguments("/s/import_model.py", "/p/package.zip", "/o/.model.blend.x.tmp");
        Assert.Equal(
        [
            "--background", "--factory-startup", "--python-exit-code", "1", "--python", "/s/import_model.py",
            "--", "--package", "/p/package.zip", "--output", "/o/.model.blend.x.tmp"
        ], arguments);
    }

    /// <summary>The diagnostics tail is bounded.</summary>
    [Fact]
    public void TailIsBounded()
    {
        Assert.Equal("short", BlenderRun.Tail("short"));
        var tail = BlenderRun.Tail(new string('x', BlenderRun.DiagnosticTailCharacters + 10));
        Assert.Equal(BlenderRun.DiagnosticTailCharacters, tail.Length);
    }

    /// <summary>A run without a located Blender fails before any process work.</summary>
    [Fact]
    public async Task RunWithoutExecutableThrows()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BlenderRun.RunAsync(BlendTestDocuments.UnlocatedEnvironment(), "/p/package.zip", "/o/staged.tmp",
                TestContext.Current.CancellationToken));
    }

    /// <summary>The descriptor names plain executables, allows directories, and requires 5.0 through metadata.</summary>
    [Fact]
    public void DescriptorMatchesThePlan()
    {
        var descriptor = BlenderToolDescriptor.Create();
        Assert.Equal("blender", descriptor.ToolId);
        Assert.Equal(["blender.exe", "blender", "Blender"], descriptor.ExecutableNames);
        Assert.True(descriptor.AllowDirectoryPath);
        Assert.Equal(new Version(5, 0), descriptor.MinimumVersion);
        Assert.Equal(ExternalToolVersionReaderProfile.FileVersionOrAdjacentVersionDirectory,
            descriptor.VersionReaderProfile);
        Assert.True(descriptor.KnownInstallDirectories.Count <= 256);
        Assert.All(descriptor.KnownInstallDirectories, directory => Assert.True(Path.IsPathFullyQualified(directory)));
    }

    /// <summary>The known directories are concrete, bounded and stable between calls.</summary>
    [Fact]
    public void KnownDirectoriesAreDeterministic()
    {
        var first = BlenderKnownInstallDirectories.Enumerate();
        var second = BlenderKnownInstallDirectories.Enumerate();
        Assert.Equal(first, second);
        Assert.True(first.Count <= BlenderKnownInstallDirectories.MaximumDirectories);
        Assert.DoesNotContain(first, directory => directory.Contains('*', StringComparison.Ordinal));
    }
}
