using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks real report collisions, atomic publication, cancellation and bounded protected-path planning.</summary>
public sealed class ModelReportPathTests : IDisposable
{
    private readonly ModelReportTimeProvider _clock =
        new(new DateTimeOffset(2026, 9, 23, 15, 4, 5, TimeSpan.FromHours(-5)));

    private readonly string _directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-model-report-" + Guid.NewGuid().ToString("N")));

    /// <summary>Returns the report destination within this test's owned temporary directory.</summary>
    private string ReportPath => Path.Combine(_directory, "report.json");

    /// <summary>Returns the expected UTC fallback without consulting the production planner.</summary>
    private string TimestampPath => Path.Combine(_directory, "report.20260923T200405Z.json");

    /// <summary>Removes only this test's generated directory after checking its exact temporary-root containment.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), _directory);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("multitool-model-report-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>A relative request is normalized once without creating its missing destination directory.</summary>
    [Fact]
    public void PlanningNormalizesRelativePathWithoutCreatingDirectories()
    {
        var requested = Path.GetRelativePath(Environment.CurrentDirectory, ReportPath);
        var plan = ModelReportPath.Create(requested, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ReportPath, plan.RequestedPath);
        Assert.Equal(ReportPath, plan.PlannedPath);
        Assert.False(Directory.Exists(_directory));
        Assert.Equal(1, _clock.Reads);
    }

    /// <summary>Existing reports receive an invariant UTC timestamp and deterministic counters for the same instant.</summary>
    [Fact]
    public async Task ExistingNamesReceiveUtcTimestampAndSameSecondCounter()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(ReportPath, "original", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(TimestampPath, "earlier report", TestContext.Current.CancellationToken);
        var firstCounter = Path.Combine(_directory, "report.20260923T200405Z.1.json");
        Directory.CreateDirectory(firstCounter);

        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(_directory, "report.20260923T200405Z.2.json"), plan.PlannedPath);
        Assert.Equal(2, Directory.GetFiles(_directory).Length);
        Assert.Equal("original", await File.ReadAllTextAsync(ReportPath, TestContext.Current.CancellationToken));
    }

    /// <summary>Report paths cannot alias a normalized physical source or planned model output.</summary>
    [Fact]
    public void RequestedReservedAliasIsRejected()
    {
        var alias = Path.Combine(_directory, "unused", "..", "report.json");

        Assert.Throws<ArgumentException>(() => ModelReportPath.Create(alias, [ReportPath], _clock,
            TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A report cannot require an input or planned model-output file to become a parent directory.</summary>
    [Fact]
    public void RequestedReportBelowReservedFileIsRejected()
    {
        var reservedFile = Path.Combine(_directory, "model.glb");
        var report = Path.Combine(reservedFile, "nested", "report.json");

        Assert.Throws<ArgumentException>(() => ModelReportPath.Create(report, [reservedFile], _clock,
            TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A report cannot occupy the directory required by a protected input or planned model output.</summary>
    [Fact]
    public void RequestedReportAncestorOfReservedFileIsRejected()
    {
        var reservedFile = Path.Combine(ReportPath, "nested", "model.glb");

        Assert.Throws<ArgumentException>(() => ModelReportPath.Create(ReportPath, [reservedFile], _clock,
            TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Text prefixes alone are not ancestor or descendant relationships between protected paths.</summary>
    [Fact]
    public void AdjacentPathPrefixesDoNotPreventReportPlanning()
    {
        var beforePrefix = Path.Combine(ReportPath + "-other", "model.glb");
        var afterPrefix = Path.Combine(ReportPath + "0", "model.glb");
        var shorterFilename = Path.Combine(_directory, "report");

        var plan = ModelReportPath.Create(ReportPath, [afterPrefix, shorterFilename, beforePrefix], _clock,
            TestContext.Current.CancellationToken);

        Assert.Equal(ReportPath, plan.PlannedPath);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A trailing separator is an explicit directory request, even when the last component ends in .json.</summary>
    [Fact]
    public void RequestedReportWithTrailingSeparatorIsRejected()
    {
        Assert.Throws<ArgumentException>(() => ModelReportPath.Create(ReportPath + Path.DirectorySeparatorChar,
            timeProvider: _clock, cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Reserved-path case comparison follows the required Windows/macOS versus Linux policy.</summary>
    [Fact]
    public void ReservedAliasesUsePlatformCasePolicy()
    {
        var differentlyCased = Path.Combine(_directory, "REPORT.JSON");
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            Assert.Throws<ArgumentException>(() => ModelReportPath.Create(ReportPath, [differentlyCased], _clock,
                TestContext.Current.CancellationToken));
        }
        else
        {
            var plan = ModelReportPath.Create(ReportPath, [differentlyCased], _clock,
                TestContext.Current.CancellationToken);
            Assert.Equal(ReportPath, plan.PlannedPath);
        }
    }

    /// <summary>The reserved-descendant search uses the same platform case identity as direct path protection.</summary>
    [Fact]
    public void ReservedDescendantsUsePlatformCasePolicy()
    {
        var differentlyCasedDescendant = Path.Combine(_directory, "REPORT.JSON", "model.glb");
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            Assert.Throws<ArgumentException>(() => ModelReportPath.Create(ReportPath, [differentlyCasedDescendant],
                _clock,
                TestContext.Current.CancellationToken));
        }
        else
        {
            var plan = ModelReportPath.Create(ReportPath, [differentlyCasedDescendant], _clock,
                TestContext.Current.CancellationToken);
            Assert.Equal(ReportPath, plan.PlannedPath);
        }
    }

    /// <summary>Generated timestamp names skip reserved model outputs even when those outputs do not yet exist.</summary>
    [Fact]
    public async Task TimestampCandidateCannotOccupyAReservedOutput()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(ReportPath, "original", TestContext.Current.CancellationToken);
        var plan = ModelReportPath.Create(ReportPath, [TimestampPath], _clock,
            TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(_directory, "report.20260923T200405Z.1.json"), plan.PlannedPath);
        Assert.False(File.Exists(TimestampPath));
    }

    /// <summary>Timestamp and numbered fallback names skip directories required by protected model outputs.</summary>
    [Fact]
    public async Task GeneratedCandidatesSkipReservedDescendants()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(ReportPath, "original", TestContext.Current.CancellationToken);
        var firstCounter = Path.Combine(_directory, "report.20260923T200405Z.1.json");
        var protectedPaths = new[]
        {
            Path.Combine(TimestampPath + "0", "unrelated.glb"),
            Path.Combine(firstCounter, "nested", "second.glb"),
            Path.Combine(TimestampPath + "-other", "unrelated.glb"),
            Path.Combine(TimestampPath, "first.glb")
        };

        var plan = ModelReportPath.Create(ReportPath, protectedPaths, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(_directory, "report.20260923T200405Z.2.json"), plan.PlannedPath);
        Assert.Equal(new[] { ReportPath }, Directory.GetFiles(_directory));
        Assert.False(Directory.Exists(TimestampPath));
    }

    /// <summary>A request naming an existing directory is an error rather than an instruction to place a report inside it.</summary>
    [Fact]
    public void RequestedDirectoryIsRejected()
    {
        Directory.CreateDirectory(ReportPath);

        Assert.Throws<IOException>(() => ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_directory));
    }

    /// <summary>A report request must identify a named JSON file.</summary>
    /// <param name="filename">An invalid report filename.</param>
    [Theory]
    [InlineData("report.txt")]
    [InlineData("report")]
    [InlineData(".json")]
    public void NonJsonAndUnnamedFilesAreRejected(string filename)
    {
        Assert.Throws<ArgumentException>(() => ModelReportPath.Create(Path.Combine(_directory, filename),
            timeProvider: _clock, cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A successful publication creates its missing parent and exposes only the complete final report.</summary>
    [Fact]
    public async Task PublicationCreatesMissingParentAndRemovesItsStage()
    {
        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        var calls = 0;
        var actual = await plan.PublishAsync(async (stream, token) =>
        {
            calls++;
            Assert.False(File.Exists(ReportPath));
            Assert.Single(Directory.GetFiles(_directory, ".report.json.*.tmp"));
            await stream.WriteAsync(Encoding.UTF8.GetBytes("{\"complete\":true}"), token);
        }, TestContext.Current.CancellationToken);

        Assert.Equal(ReportPath, actual);
        Assert.Equal(1, calls);
        Assert.Equal("{\"complete\":true}", await File.ReadAllTextAsync(actual, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { ReportPath }, Directory.GetFiles(_directory));
        Assert.Equal(1, _clock.Reads);
    }

    /// <summary>
    ///     A report appearing during serialization triggers a new name without repeating serialization or replacing
    ///     either file.
    /// </summary>
    [Fact]
    public async Task PublicationRaceRetriesMoveWithTheSameSerializedBytes()
    {
        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        var calls = 0;
        var actual = await plan.PublishAsync(async (stream, token) =>
        {
            calls++;
            await stream.WriteAsync(Encoding.UTF8.GetBytes("new report"), token);
            await File.WriteAllTextAsync(ReportPath, "concurrent original", token);
            await File.WriteAllTextAsync(TimestampPath, "concurrent fallback", token);
        }, TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(_directory, "report.20260923T200405Z.1.json"), actual);
        Assert.Equal(1, calls);
        Assert.Equal("new report", await File.ReadAllTextAsync(actual, TestContext.Current.CancellationToken));
        Assert.Equal("concurrent original",
            await File.ReadAllTextAsync(ReportPath, TestContext.Current.CancellationToken));
        Assert.Equal("concurrent fallback",
            await File.ReadAllTextAsync(TimestampPath, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
        Assert.Equal(1, _clock.Reads);
    }

    /// <summary>A destination race cannot cause the retained report bytes to occupy a protected model's parent directory.</summary>
    [Fact]
    public async Task PublicationRaceSkipsAReservedFallbackDescendant()
    {
        var protectedOutput = Path.Combine(TimestampPath, "model.glb");
        var plan = ModelReportPath.Create(ReportPath, [protectedOutput], _clock, TestContext.Current.CancellationToken);
        var calls = 0;

        var actual = await plan.PublishAsync(async (stream, token) =>
        {
            calls++;
            await stream.WriteAsync(Encoding.UTF8.GetBytes("new report"), token);
            await File.WriteAllTextAsync(ReportPath, "concurrent original", token);
        }, TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(_directory, "report.20260923T200405Z.1.json"), actual);
        Assert.Equal(1, calls);
        Assert.Equal("new report", await File.ReadAllTextAsync(actual, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(TimestampPath));
        Assert.False(Directory.Exists(TimestampPath));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    /// <summary>Independent publications of the same immutable plan retain both reports when their serializers overlap.</summary>
    [Fact]
    public async Task ConcurrentPublicationsRetainBothReports()
    {
        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var first = plan.PublishAsync(async (stream, token) =>
        {
            if (Interlocked.Increment(ref calls) == 2)
            {
                ready.TrySetResult();
            }

            await ready.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            await stream.WriteAsync(Encoding.UTF8.GetBytes("first report"), token);
        }, TestContext.Current.CancellationToken);
        var second = plan.PublishAsync(async (stream, token) =>
        {
            if (Interlocked.Increment(ref calls) == 2)
            {
                ready.TrySetResult();
            }

            await ready.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            await stream.WriteAsync(Encoding.UTF8.GetBytes("second report"), token);
        }, TestContext.Current.CancellationToken);
        var paths = await Task.WhenAll(first, second);

        Assert.NotEqual(paths[0], paths[1]);
        Assert.Equal("first report", await File.ReadAllTextAsync(paths[0], TestContext.Current.CancellationToken));
        Assert.Equal("second report", await File.ReadAllTextAsync(paths[1], TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    /// <summary>Canceling before publication avoids both callback execution and filesystem changes.</summary>
    [Fact]
    public async Task CancellationBeforePublicationLeavesNoDirectory()
    {
        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var calls = 0;

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => plan.PublishAsync((_, _) =>
        {
            calls++;
            return Task.CompletedTask;
        }, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, calls);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Canceling after serialization removes only this publication's stage and retains unrelated orphan stages.</summary>
    [Fact]
    public async Task CancellationAfterSerializationRetainsOrphansAndExistingReports()
    {
        Directory.CreateDirectory(_directory);
        var orphan = Path.Combine(_directory, ".report.json." + Guid.NewGuid().ToString("N") + ".tmp");
        await File.WriteAllTextAsync(orphan, "orphan", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(ReportPath, "existing report", TestContext.Current.CancellationToken);
        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            plan.PublishAsync(async (stream, token) =>
            {
                await stream.WriteAsync(Encoding.UTF8.GetBytes("incomplete report"), token);
                cancellation.Cancel();
            }, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal("orphan", await File.ReadAllTextAsync(orphan, TestContext.Current.CancellationToken));
        Assert.Equal("existing report", await File.ReadAllTextAsync(ReportPath, TestContext.Current.CancellationToken));
        Assert.Equal(2, Directory.GetFiles(_directory).Length);
        Assert.False(File.Exists(TimestampPath));
    }

    /// <summary>Serializer failures preserve the original exception and leave neither a report nor an owned stage.</summary>
    [Fact]
    public async Task SerializationFailureIsNotMistakenForACommitCollision()
    {
        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        var expected = new IOException("Serializer storage failure.");

        var actual = await Assert.ThrowsAsync<IOException>(() => plan.PublishAsync(
            (_, _) => Task.FromException(expected),
            TestContext.Current.CancellationToken));

        Assert.Same(expected, actual);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    /// <summary>An existing file in the parent-directory position preserves the OS failure and never invokes the serializer.</summary>
    [Fact]
    public async Task ParentDirectoryFailureDoesNotPublishOrRetrySerialization()
    {
        Directory.CreateDirectory(_directory);
        var parentFile = Path.Combine(_directory, "parent-file");
        await File.WriteAllTextAsync(parentFile, "existing parent file", TestContext.Current.CancellationToken);
        var plan = ModelReportPath.Create(Path.Combine(parentFile, "report.json"), timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        var calls = 0;

        await Assert.ThrowsAnyAsync<IOException>(() => plan.PublishAsync((_, _) =>
        {
            calls++;
            return Task.CompletedTask;
        }, TestContext.Current.CancellationToken));

        Assert.Equal(0, calls);
        Assert.Equal("existing parent file",
            await File.ReadAllTextAsync(parentFile, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(_directory));
    }

    /// <summary>A cancellation requested after successful publication cannot remove or invalidate the committed report.</summary>
    [Fact]
    public async Task CancellationAfterCommitPreservesSuccessfulResult()
    {
        var plan = ModelReportPath.Create(ReportPath, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var actual = await plan.PublishAsync(
            (stream, token) => stream.WriteAsync(Encoding.UTF8.GetBytes("complete"), token).AsTask(),
            cancellation.Token);
        cancellation.Cancel();

        Assert.Equal(ReportPath, actual);
        Assert.Equal("complete", await File.ReadAllTextAsync(actual, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Repeated archive entries retain one physical-container identity rather than consuming another path budget per
    ///     entry.
    /// </summary>
    [Fact]
    public void RepeatedContainerPathsAreCountedOnce()
    {
        var path = Path.Combine(_directory, "models.archive");
        var alias = Path.Combine(_directory, "unused", "..", "models.archive");
        var reserved = Enumerable.Range(0, 96_000).Select(index => index % 2 == 0 ? path : alias);

        var plan = ModelReportPath.Create(ReportPath, reserved, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(ReportPath, plan.PlannedPath);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>An oversized protected path is rejected before it can consume the retained snapshot's text budget.</summary>
    [Fact]
    public void IndividualReservedPathLengthIsBounded()
    {
        var oversized = new string('a', ModelReportPath.MaximumPathCharacters + 1);

        Assert.Throws<ArgumentException>(() => ModelReportPath.Create(ReportPath, [oversized], _clock,
            TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Oversized paths are rejected before normalization or filesystem inspection.</summary>
    [Fact]
    public void IndividualPathLengthIsBounded()
    {
        var path = new string('a', ModelReportPath.MaximumPathCharacters + 1);

        Assert.Throws<ArgumentException>(() => ModelReportPath.Create(path, timeProvider: _clock,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>An exhausted collision search terminates without creating a directory or altering existing reports.</summary>
    [Fact]
    public async Task CandidateSearchStopsAtItsFixedLimit()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(ReportPath, "original", TestContext.Current.CancellationToken);
        var reserved = new List<string> { TimestampPath };
        for (var index = 1; index < ModelReportPath.MaximumCandidates - 1; index++)
        {
            reserved.Add(Path.Combine(_directory, "report.20260923T200405Z." +
                                                  index.ToString(CultureInfo.InvariantCulture) + ".json"));
        }

        Assert.Throws<IOException>(() => ModelReportPath.Create(ReportPath, reserved, _clock,
            TestContext.Current.CancellationToken));
        Assert.Equal(new[] { ReportPath }, Directory.GetFiles(_directory));
    }
}
