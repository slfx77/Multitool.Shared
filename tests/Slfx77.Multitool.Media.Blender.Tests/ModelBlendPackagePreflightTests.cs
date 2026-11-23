// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises package preparation through public APIs without discovery overrides or a Blender process.</summary>
public sealed class ModelBlendPackagePreflightTests
{
    /// <summary>A broken saved selection still rejects .blend preflight, but cannot prevent deterministic package inspection.</summary>
    /// <param name="corruptSettings">Whether the isolated store contains malformed JSON instead of a stale saved executable.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PackagesIgnoreBrokenSettingsAndPreserveDocumentStreams(bool corruptSettings)
    {
        using var tree = new BlendTestTree();
        Directory.CreateDirectory(tree.Root);
        if (corruptSettings)
        {
            await File.WriteAllTextAsync(tree.StoragePath, "{broken settings", TestContext.Current.CancellationToken);
        }
        else
        {
            tree.Settings.SetPath("blender", Path.Combine(tree.Root, "missing", "blender.exe"));
        }

        var savedBytes = await File.ReadAllBytesAsync(tree.StoragePath, TestContext.Current.CancellationToken);
        var writer = new ModelBlendWriter(tree.Settings);
        var options = BlendTestWriter.Options();

        var lookupError = await Assert.ThrowsAsync<InvalidDataException>(() =>
            writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken).AsTask());
        Assert.Contains("SavedSetting", lookupError.Message, StringComparison.Ordinal);

        var environment =
            ModelBlendWriter.PreflightPackage(options.WriterOptions, TestContext.Current.CancellationToken);
        Assert.Equal("blend", environment.Format);
        Assert.True(environment.RequiresExecutable);
        Assert.Null(environment.ExecutablePath);
        Assert.Null(environment.ExecutableVersion);
        Assert.Equal("4", environment.Options["blender-memory"]);
        Assert.Equal("10", environment.Options["blender-timeout"]);
        var document = BlendTestScenes.Minimal();
        var firstPlan = writer.Plan(document, environment, options, TestContext.Current.CancellationToken);
        var secondPlan = writer.Plan(document,
            ModelBlendWriter.PreflightPackage(options.WriterOptions, TestContext.Current.CancellationToken), options,
            TestContext.Current.CancellationToken);
        using var first = await BlendTestPackage.WriteAsync(firstPlan, Path.Combine(tree.OutputDirectory, "first.zip"));
        using var second =
            await BlendTestPackage.WriteAsync(secondPlan, Path.Combine(tree.OutputDirectory, "second.zip"));

        Assert.Equal(first.Bytes, second.Bytes);
        Assert.Equal(2, first.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal("minimal", first.Root.GetProperty("name").GetString());
        Assert.Equal(BlendTestScenes.SourceFormat, first.Root.GetProperty("sourceFormat").GetString());
        Assert.Equal([0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f],
            first.Floats(BlendTestPackage.Stream(0, 0, "position")));
        Assert.Equal([0, 1, 2], first.Ints(BlendTestPackage.Stream(0, 0, "indices")));
        Assert.Equal(savedBytes, await File.ReadAllBytesAsync(tree.StoragePath, TestContext.Current.CancellationToken));
    }

    /// <summary>An absolute explicit path is retained as an option without probing it or allowing caller mutation afterward.</summary>
    [Fact]
    public void MissingExplicitExecutableIsNotLocatedAndOptionsAreOwned()
    {
        using var tree = new BlendTestTree();
        var missing = Path.Combine(tree.Root, "missing", "blender.exe");
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = missing,
            ["blender-memory"] = "2.5",
            ["blender-timeout"] = "1.25"
        };

        var environment = ModelBlendWriter.PreflightPackage(options, TestContext.Current.CancellationToken);
        options.Clear();

        Assert.True(environment.RequiresExecutable);
        Assert.Null(environment.ExecutablePath);
        Assert.Null(environment.ExecutableVersion);
        Assert.Equal(missing, environment.Options["blender"]);
        Assert.Equal("2.5", environment.Options["blender-memory"]);
        Assert.Equal("1.25", environment.Options["blender-timeout"]);
        Assert.False(Directory.Exists(tree.Root));
    }

    /// <summary>Skipping tool discovery preserves the regular writer's syntactic validation.</summary>
    /// <param name="key">The invalid option key or the key whose value is invalid.</param>
    /// <param name="value">The invalid value.</param>
    [Theory]
    [InlineData("blender-threads", "4")]
    [InlineData("blender", "relative/blender.exe")]
    [InlineData("blender-memory", "0")]
    [InlineData("blender-memory", "1025")]
    [InlineData("blender-timeout", "NaN")]
    [InlineData("blender-timeout", "1441")]
    public void InvalidOptionsFailBeforePackagePreparation(string key, string value)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal) { [key] = value };
        var error = Assert.Throws<ArgumentException>(() =>
            ModelBlendWriter.PreflightPackage(options, TestContext.Current.CancellationToken));
        Assert.Contains(key, error.Message, StringComparison.Ordinal);
    }

    /// <summary>Null options and cancellation retain their public argument and cancellation identities.</summary>
    [Fact]
    public void NullOptionsAndCancellationAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ModelBlendWriter.PreflightPackage(null!, TestContext.Current.CancellationToken));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() =>
            ModelBlendWriter.PreflightPackage(new Dictionary<string, string>(StringComparer.Ordinal),
                cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
    }

    /// <summary>A package environment cannot start ordinary .blend writing or create its output directory.</summary>
    [Fact]
    public async Task BlendWriteStillRequiresALocatedExecutableBeforeStaging()
    {
        using var tree = new BlendTestTree();
        var writer = new ModelBlendWriter(tree.Settings);
        var options = BlendTestWriter.Options();
        var environment =
            ModelBlendWriter.PreflightPackage(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(BlendTestScenes.Minimal(), environment, options, TestContext.Current.CancellationToken);
        var output = Path.Combine(tree.Root, "uncreated", "model.blend");
        var progress = new BlendTestProgress(_ => throw new InvalidOperationException("Output preparation started."));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output, progress), TestContext.Current.CancellationToken));

        Assert.Equal(ModelBlendWriter.NotLocatedMessage, error.Message);
        Assert.True(environment.RequiresExecutable);
        Assert.False(Directory.Exists(tree.Root));
    }
}
