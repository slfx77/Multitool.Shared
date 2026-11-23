// SPDX-License-Identifier: 0BSD

using System.IO.Compression;
using System.Text.Json;
using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Media.Processes;
using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Drives preflight through an isolated settings store and the write path through a stubbed Blender run.</summary>
public sealed class ModelBlendWriterTests : IDisposable
{
    private readonly string _directory;
    private readonly BlendTestTree _tree = new();
    private readonly ModelBlendWriter _writer;

    /// <summary>Creates an isolated store with discovery disabled, so no developer installation is found.</summary>
    public ModelBlendWriterTests()
    {
        _directory = Directory.CreateDirectory(_tree.Root).FullName;
        _writer = new ModelBlendWriter(_tree.Settings)
        {
            SearchOptions = new ExternalToolSearchOptions { SearchPath = false, KnownInstallDirectories = [] }
        };
    }

    /// <summary>Disposes the isolated fixture tree and its temporary files.</summary>
    public void Dispose()
    {
        _tree.Dispose();
    }

    /// <summary>Builds an ordinal option bag in which the last supplied value wins for a repeated key.</summary>
    /// <param name="pairs">Ordered option key and value pairs.</param>
    private static Dictionary<string, string> Bag(params (string Key, string Value)[] pairs)
    {
        var bag = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in pairs)
        {
            bag[key] = value;
        }

        return bag;
    }

    /// <summary>
    ///     Writes a text placeholder inside the fixture directory and returns its path; the file is not a runnable
    ///     Blender executable.
    /// </summary>
    /// <param name="name">Fixture file name beneath the isolated directory.</param>
    private string CreateStubExecutable(string name)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, "stub");
        return path;
    }

    /// <summary>The format is the registered extension.</summary>
    [Fact]
    public void FormatIsBlend()
    {
        Assert.Equal("blend", _writer.Format);
    }

    /// <summary>Nothing saved, nothing on PATH and no known directory yields an environment without an executable.</summary>
    [Fact]
    public async Task PreflightWithoutBlenderYieldsNullPath()
    {
        var environment = await _writer.PreflightAsync(Bag(), TestContext.Current.CancellationToken);
        var blend = Assert.IsType<BlendWriterEnvironment>(environment);
        Assert.Null(blend.ExecutablePath);
        Assert.True(environment.RequiresExecutable);
        Assert.Equal("4", blend.Options["blender-memory"]);
        Assert.Equal("10", blend.Options["blender-timeout"]);
    }

    /// <summary>A saved path to a missing file is an error naming the path, never a fall-through.</summary>
    [Fact]
    public async Task StaleSavedPathFailsPreflight()
    {
        var settings = _tree.Settings;
        var missing = Path.Combine(_directory, "gone", "blender.exe");
        settings.SetPath(BlenderToolDescriptor.ToolId, missing);
        var writer = new ModelBlendWriter(settings)
            { SearchOptions = new ExternalToolSearchOptions { SearchPath = false, KnownInstallDirectories = [] } };
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            writer.PreflightAsync(Bag(), TestContext.Current.CancellationToken).AsTask());
        Assert.Contains(missing, error.Message, StringComparison.Ordinal);
    }

    /// <summary>An explicit directory without an executable is an error.</summary>
    [Fact]
    public async Task ExplicitDirectoryWithoutExecutableFails()
    {
        var empty = Directory.CreateDirectory(Path.Combine(_directory, "empty")).FullName;
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            _writer.PreflightAsync(Bag(("blender", empty)), TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>An explicit stub without version metadata is rejected as version unknown.</summary>
    [Fact]
    public async Task ExplicitStubWithoutVersionFails()
    {
        var stub = CreateStubExecutable("blender.exe");
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            _writer.PreflightAsync(Bag(("blender", stub)), TestContext.Current.CancellationToken).AsTask());
        Assert.Contains("version", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>An unknown option key fails preflight.</summary>
    [Fact]
    public async Task UnknownOptionFailsPreflight()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _writer.PreflightAsync(Bag(("blender-threads", "4")), TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>Planning succeeds without Blender, but writing throws before any file exists.</summary>
    [Fact]
    public async Task WriteWithoutBlenderThrowsBeforeStaging()
    {
        var environment = await _writer.PreflightAsync(Bag(), TestContext.Current.CancellationToken);
        var plan = _writer.Plan(Single(), environment, Options(), TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "out", "model.blend");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(Path.GetDirectoryName(output)));
    }

    /// <summary>An existing no-overwrite output skips before requiring Blender, packaging or calling progress.</summary>
    [Fact]
    public async Task ExistingOutputSkipsWithoutBlenderOrPreparation()
    {
        var plan = _writer.Plan(Single(), UnlocatedEnvironment(), Options(), TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "existing.blend");
        await File.WriteAllTextAsync(output, "prior", TestContext.Current.CancellationToken);
        var progress = new BlendTestProgress(_ => throw new InvalidOperationException("Preparation started."));

        var result = await _writer.WriteAsync(new ModelWriteRequest(plan, output, progress),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Skipped, result.Outcome);
        Assert.Equal(0, result.BytesWritten);
        Assert.Equal("prior", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>The writer enforces its deadline even when the runner supplies no timeout of its own.</summary>
    [Fact]
    public async Task WriteDeadlineAppliesToWorkUsingTheWriterToken()
    {
        var writer = new ModelBlendWriter(_tree.Settings)
        {
            RunOverride = async (_, _, _, token) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), token);
                throw new InvalidOperationException("The writer deadline did not cancel the operation.");
            }
        };
        var environment = new BlendWriterEnvironment(
            BlendWriterOptions.Parse(Bag((BlendWriterOptions.TimeoutKey, "0.01"))),
            new ExternalToolLocation(CreateStubExecutable("blender.exe"), ExternalToolSource.Explicit, null));
        var plan = writer.Plan(Single(), environment, Options(overwrite: true), TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "existing.blend");
        await File.WriteAllTextAsync(output, "prior", TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken));
        Assert.Equal("prior", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation after Blender finishes preserves a prior output and retires its package and stage.</summary>
    [Fact]
    public async Task CancellationAfterRunnerCompletionDoesNotPublish()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        string? packagePath = null;
        string? stagedPath = null;
        var writer = new ModelBlendWriter(new ExternalToolSettings(Path.Combine(_directory, "cancel-settings.json")))
        {
            RunOverride = (_, package, staged, _) =>
            {
                packagePath = package;
                stagedPath = staged;
                File.WriteAllBytes(staged, "BLENDER-v500"u8.ToArray());
                cancellation.Cancel();
                return Task.FromResult(new BlenderRunResult("", "", null));
            }
        };
        var plan = writer.Plan(Single(), LocatedEnvironment(CreateStubExecutable("blender.exe")),
            Options(overwrite: true), TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "existing.blend");
        await File.WriteAllTextAsync(output, "prior", TestContext.Current.CancellationToken);

        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output), cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal("prior", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        Assert.NotNull(packagePath);
        Assert.NotNull(stagedPath);
        Assert.False(File.Exists(stagedPath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(packagePath)));
    }

    /// <summary>A borrowed observer is never invoked once output has been published.</summary>
    [Fact]
    public async Task ProgressCannotFailAfterPublication()
    {
        var writer = new ModelBlendWriter(new ExternalToolSettings(Path.Combine(_directory, "progress-settings.json")))
        {
            RunOverride = (_, _, staged, _) =>
            {
                File.WriteAllBytes(staged, "BLENDER-v500"u8.ToArray());
                return Task.FromResult(new BlenderRunResult("", "", null));
            }
        };
        var plan = writer.Plan(Single(), LocatedEnvironment(CreateStubExecutable("blender.exe")), Options(),
            TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "observed.blend");
        var observed = new List<ModelWriteProgress>();
        var progress = new BlendTestProgress(update =>
        {
            if (File.Exists(output))
            {
                throw new InvalidOperationException("Observer ran after publication.");
            }

            observed.Add(update);
        });

        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output, progress),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(12, result.BytesWritten);
        Assert.NotEmpty(observed);
        Assert.True(File.Exists(output));
    }

    /// <summary>A stubbed run that writes a valid file commits it, and the temporary package is gone.</summary>
    [Fact]
    public async Task StubbedRunCommitsAndCleansUp()
    {
        string? packagePath = null;
        const long gib = 1024L * 1024 * 1024;
        var admissionCapacity = new SystemMemoryCapacity(3 * gib, 10 * gib, 20 * gib);
        var lastCapacity = new SystemMemoryCapacity(2 * gib, 12 * gib, 20 * gib);
        var writer = new ModelBlendWriter(_tree.Settings)
        {
            RunOverride = (_, package, staged, _) =>
            {
                packagePath = package;
                Assert.True(File.Exists(package));
                using var archive = ZipFile.OpenRead(package);
                using var manifestStream = archive.GetEntry("manifest.json")!.Open();
                using var manifest = JsonDocument.Parse(manifestStream);
                Assert.True(manifest.RootElement.GetProperty("readDocumentSceneHeader").GetBoolean());
                Assert.True(manifest.RootElement.GetProperty("readDocumentGeometry").GetBoolean());
                Assert.False(manifest.RootElement.TryGetProperty("name", out _));
                Assert.False(manifest.RootElement.TryGetProperty("sourceFormat", out _));
                Assert.Equal(0, manifest.RootElement.GetProperty("scenes").GetArrayLength());
                var workerPrimitive = manifest.RootElement.GetProperty("meshes")[0].GetProperty("primitives")[0];
                foreach (var field in new[] { "position", "normal", "color", "indices", "faces", "points" })
                {
                    Assert.False(workerPrimitive.TryGetProperty(field, out _), field);
                }
                Assert.Equal(0, workerPrimitive.GetProperty("uv").GetArrayLength());
                Assert.DoesNotContain(archive.Entries, entry => entry.FullName.StartsWith("streams/", StringComparison.Ordinal));
                using var sourceStream = archive.GetEntry("source/model-document.json")!.Open();
                using var source = JsonDocument.Parse(sourceStream);
                var document = source.RootElement.GetProperty("document");
                Assert.Equal("document", document.GetProperty("name").GetString());
                Assert.Equal("scene", document.GetProperty("scenes")[0].GetProperty("name").GetString());
                var original = document.GetProperty("meshes")[0].GetProperty("primitives")[0];
                Assert.Equal([0, 1, 2], original.GetProperty("indices").EnumerateArray().Select(index => index.GetInt32()));
                var vertex = original.GetProperty("vertices")[1];
                Assert.Equal(1f, vertex.GetProperty("position")[0].GetSingle());
                Assert.Equal(1f, vertex.GetProperty("normal")[2].GetSingle());
                Assert.Equal(1f, vertex.GetProperty("color")[3].GetSingle());
                Assert.Equal(1f, vertex.GetProperty("texCoord")[0].GetSingle());
                File.WriteAllBytes(staged, "BLENDER-v500"u8.ToArray());
                return Task.FromResult(new BlenderRunResult("", "{}", new MediaProcessMemoryUsage(null, 2, 3, 4)
                {
                    AdmissionCapacity = admissionCapacity,
                    LastCapacity = lastCapacity,
                    MinimumAvailableCommitBytes = 8 * gib,
                    RequiredAvailableCapacityBytes = 6 * gib
                }));
            }
        };
        var environment = LocatedEnvironment(CreateStubExecutable("blender.exe"));
        var plan = writer.Plan(Single(), environment, Options(), TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "out", "model.blend");
        var progress = new List<ModelWriteProgress>();
        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output, new Progress<ModelWriteProgress>(progress.Add)),
                TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(12, result.BytesWritten);
        Assert.Equal(output, result.OutputPath);
        Assert.Same(plan.Fidelity, result.Fidelity);
        Assert.NotNull(result.WriterMemory);
        Assert.Null(result.WriterMemory.PeakPrivateBytes);
        Assert.Equal(2, result.WriterMemory.PeakWorkingSetBytes);
        Assert.Equal(3, result.WriterMemory.MinimumAvailableBytes);
        Assert.Equal(4, result.WriterMemory.PeakJobBytes);
        Assert.Same(admissionCapacity, result.WriterMemory.AdmissionCapacity);
        Assert.Same(lastCapacity, result.WriterMemory.LastCapacity);
        Assert.Equal(8 * gib, result.WriterMemory.MinimumAvailableCommitBytes);
        Assert.Equal(6 * gib, result.WriterMemory.RequiredAvailableCapacityBytes);
        Assert.Equal(0L, result.WriterMemory.RequiredPhysicalBytes);
        Assert.Equal(6 * gib, result.WriterMemory.RequiredCommitBytes);
        Assert.Equal("windows-current-commit", result.WriterMemory.PolicyId);
        Assert.False(File.Exists(packagePath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(packagePath)));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(output)!, ".*.tmp"));
    }

    /// <summary>Runner failures keep their identity and leave neither the staged file nor the temporary directory.</summary>
    /// <param name="kind">Which exception the stub throws.</param>
    [Theory]
    [InlineData("timeout")]
    [InlineData("memory")]
    [InlineData("crash")]
    public async Task StubbedFailuresPropagateAndCleanUp(string kind)
    {
        string? packagePath = null;
        string? stagedPath = null;
        var writer = new ModelBlendWriter(_tree.Settings)
        {
            RunOverride = (_, package, staged, _) =>
            {
                packagePath = package;
                stagedPath = staged;
                File.WriteAllBytes(staged, "BLENDER-v500"u8.ToArray());
                Exception error = kind switch
                {
                    "timeout" => new TimeoutException("deadline"),
                    "memory" => new ProcessMemoryLimitException("watchdog"),
                    _ => new InvalidDataException("Blender exited with code 1.")
                };
                return Task.FromException<BlenderRunResult>(error);
            }
        };
        var plan = writer.Plan(Single(), LocatedEnvironment(CreateStubExecutable("blender.exe")), Options(),
            TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "out", "model.blend");
        var task = writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => task);
        Assert.IsType(kind switch
        {
            "timeout" => typeof(TimeoutException),
            "memory" => typeof(ProcessMemoryLimitException),
            _ => typeof(InvalidDataException)
        }, error);
        Assert.False(File.Exists(stagedPath));
        Assert.False(File.Exists(packagePath));
        Assert.False(File.Exists(output));
    }

    /// <summary>A destination that appears while the stub runs becomes a skip with the staged file removed.</summary>
    [Fact]
    public async Task DestinationAppearingDuringRunIsSkipped()
    {
        var output = Path.Combine(_directory, "out", "model.blend");
        var writer = new ModelBlendWriter(_tree.Settings)
        {
            RunOverride = (_, _, staged, _) =>
            {
                File.WriteAllText(output, "appeared");
                File.WriteAllBytes(staged, "BLENDER-v500"u8.ToArray());
                return Task.FromResult(new BlenderRunResult("", "", null));
            }
        };
        var plan = writer.Plan(Single(), LocatedEnvironment(CreateStubExecutable("blender.exe")), Options(),
            TestContext.Current.CancellationToken);
        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Skipped, result.Outcome);
        Assert.Equal(BlendOutputCommit.AppearedDuringRun, result.Reason);
        Assert.Equal("appeared", File.ReadAllText(output));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(output)!, ".*.tmp"));
    }

    /// <summary>The registry's identity checks pass for a stubbed write.</summary>
    [Fact]
    public async Task RegistryAcceptsTheWriterUnderAStubbedRun()
    {
        var writer = new ModelBlendWriter(_tree.Settings)
        {
            RunOverride = (_, _, staged, _) =>
            {
                File.WriteAllBytes(staged, "BLENDER-v500"u8.ToArray());
                return Task.FromResult(new BlenderRunResult("", "", null));
            }
        };
        var registry = new ModelWriterRegistry([writer]);
        var document = Single();
        var options = Options();
        var environment = LocatedEnvironment(CreateStubExecutable("blender.exe"));
        var plan = registry.Plan(document, environment, options, TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "registry", "model.blend");
        var result =
            await registry.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
    }

    /// <summary>The standalone fidelity entry point resolves without staging, and rejects a foreign plan.</summary>
    [Fact]
    public void ResolvePlanIsPureAndTyped()
    {
        var environment = UnlocatedEnvironment();
        var plan = _writer.Plan(Single(), environment, Options(), TestContext.Current.CancellationToken);
        Assert.Same(plan.Fidelity,
            ModelBlendWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken));
        Assert.Same(plan.Fidelity,
            new ModelWriterRegistry([_writer]).ResolveFidelity(plan, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            ModelBlendWriter.ResolvePlan(plan, UnlocatedEnvironment(), TestContext.Current.CancellationToken));
    }
}
