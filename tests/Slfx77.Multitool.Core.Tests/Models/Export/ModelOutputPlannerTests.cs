using System.Text;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks destination policy, bounded content recognition and borrowed ownership before any conversion starts.</summary>
public sealed class ModelOutputPlannerTests : IDisposable
{
    private readonly string _directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-model-output-" + Guid.NewGuid().ToString("N")));

    /// <summary>Deletes only the unique temporary directory owned by this test instance.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), _directory);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("multitool-model-output-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>Distinct output filenames cannot also be parent directories of another item in the same batch.</summary>
    [Fact]
    public async Task PlannedFileParentCollisionFailsBeforeAnyProbe()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[]
        {
            ModelInputItem.DirectoryFile(source.Add("foo.nif"), At("input"), "foo.nif"),
            ModelInputItem.DirectoryFile(source.Add("foo.glb/bar.nif"), At("input"), "foo.glb/bar.nif")
        };
        var writer = new ModelWriterContractTestWriter();
        var plan = await Planner(new ModelOutputTestReader(), writer)
            .PlanAsync(new ModelOutputRequest(inputs, At("output")), TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.Contains(plan.Errors, issue => issue.Code == "output-parent-collision");
        Assert.Empty(source.Opened);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A report's trailing separator cannot disappear during request normalization and become a JSON file.</summary>
    [Fact]
    public async Task ReportDirectoryIntentFailsBeforeAnyProbe()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var writer = new ModelWriterContractTestWriter();
        var request = new ModelOutputRequest([input], At("output"),
            reportPath: At("report.json") + Path.DirectorySeparatorChar);
        var plan = await Planner(new ModelOutputTestReader(), writer)
            .PlanAsync(request, TestContext.Current.CancellationToken);

        Assert.True(request.ReportIsDirectoryHint);
        Assert.False(plan.CanExecute);
        Assert.Contains(plan.Errors, issue => issue.Code == "report-path");
        Assert.Empty(source.Opened);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A Windows trailing-period alias normalizes to the protected input before any payload is opened.</summary>
    [Fact]
    public async Task WindowsParentAliasCannotBypassInputProtection()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Win32 trailing-period alias protection applies on Windows.");
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("source.glb"), At("out/source.glb"));

        var request = new ModelOutputRequest([input], At("out./source.glb"), new ModelConvertOptions(overwrite: true));
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter())
            .PlanAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(input.PhysicalInputPath, request.OutputPath);
        Assert.Equal(input.PhysicalInputPath,
            ModelInputItem.File(input.Source, At("out./source.glb")).PhysicalInputPath);
        Assert.False(plan.CanExecute);
        Assert.Contains(plan.Errors, issue => issue.Code == "output-is-input");
        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A named destination with the selected extension is retained exactly without creating its parent.</summary>
    [Fact]
    public async Task NamedFileUsesExactSelectedExtensionWithoutConversion()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("display/other.name"), At("input/model.nif"));
        var reader = new ModelOutputTestReader();
        var writer = new ModelWriterContractTestWriter();
        var output = At("missing-parent/renamed.glb");
        var plan = await Planner(reader, writer)
            .PlanAsync(new ModelOutputRequest([input], output), TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        var item = Assert.Single(plan.Items);
        Assert.Same(input, item.Input);
        Assert.Equal(output, item.OutputPath);
        Assert.True(item.IsReady);
        Assert.Null(item.Outcome);
        Assert.Same(reader, item.Selection!.Reader);
        Assert.NotNull(plan.Environment);
        Assert.Single(source.Opened);
        Assert.Equal(1, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Equal(1, writer.PreflightCalls);
        AssertPlanningOnly(reader, writer);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A mismatched explicit output extension is a global usage failure rather than a silently created directory.</summary>
    [Fact]
    public async Task MismatchedOutputExtensionRejectsThePlan()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var reader = new ModelOutputTestReader();
        var writer = new ModelWriterContractTestWriter();
        var plan = await Planner(reader, writer).PlanAsync(new ModelOutputRequest([input], At("wrong.blend")),
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.NotEmpty(plan.Errors);
        Assert.Null(plan.Environment);
        AssertPlanningOnly(reader, writer);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>An extensionless output is a directory and uses the physical input stem rather than source display metadata.</summary>
    [Fact]
    public async Task ExtensionlessOutputUsesPhysicalInputStem()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("unrelated/metadata.bin"), At("input/body.part.nif"));
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter())
            .PlanAsync(new ModelOutputRequest([input], At("output")), TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(At("output/body.part.glb"), Assert.Single(plan.Items).OutputPath);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>An existing dotted directory takes precedence over the single-file extension heuristic.</summary>
    [Fact]
    public async Task ExistingDottedDirectoryRemainsADirectory()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var output = At("assets.blend");
        Directory.CreateDirectory(output);
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter())
            .PlanAsync(new ModelOutputRequest([input], output), TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(Path.Combine(output, "model.glb"), Assert.Single(plan.Items).OutputPath);
        Assert.Empty(Directory.GetFileSystemEntries(output));
    }

    /// <summary>A caller's trailing separator retains directory intent even for an absent dotted directory.</summary>
    [Fact]
    public async Task TrailingSeparatorKeepsDottedDirectoryIntent()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var output = At("assets.blend") + Path.DirectorySeparatorChar;
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter())
            .PlanAsync(new ModelOutputRequest([input], output), TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(At("assets.blend/model.glb"), Assert.Single(plan.Items).OutputPath);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Directory batches preserve relative subdirectories and sort paths independently of adapter enumeration order.</summary>
    [Fact]
    public async Task DirectoryBatchMirrorsRelativeLayoutInOrdinalOrder()
    {
        await using var source = new ModelOutputTestSource();
        var root = At("input");
        var last = ModelInputItem.DirectoryFile(source.Add("other-last"), root, "z/body.part.nif");
        var first = ModelInputItem.DirectoryFile(source.Add("other-first"), root, "A/model.nif");
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([last, first], At("output")),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal([first, last], plan.Items.Select(item => item.Input));
        Assert.Equal([At("output/A/model.glb"), At("output/z/body.part.glb")],
            plan.Items.Select(item => item.OutputPath));
        Assert.Equal(2, source.StreamDisposals);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Recursive expansion excludes only the actual output subtree, retaining siblings with the same prefix.</summary>
    [Fact]
    public async Task DirectoryOutputSubtreeIsExcludedBeforeProbing()
    {
        await using var source = new ModelOutputTestSource();
        var root = At("input");
        var retained = ModelInputItem.DirectoryFile(source.Add("retained"), root, "out-other/body.nif");
        var excluded = ModelInputItem.DirectoryFile(source.Add("excluded"), root, "out/old.nif");
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([excluded, retained], At("input/out")),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Same(retained, Assert.Single(plan.Items).Input);
        Assert.Equal(At("input/out/out-other/body.glb"), plan.Items[0].OutputPath);
        Assert.Same(retained.Source.Reference, Assert.Single(source.Opened));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Container outputs include the archive stem and complete logical filename, including its native suffix.</summary>
    [Fact]
    public async Task ContainerEntryAppendsFormatToCompleteEntryFilename()
    {
        await using var source = new ModelOutputTestSource();
        var native = source.Add("stored/not-output", occurrence: "entry:7;language=1041");
        var input = ModelInputItem.ContainerEntry(native, At("archives/characters.main.bsa"), "actors/body.part.nif");
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter())
            .PlanAsync(new ModelOutputRequest([input], At("output")), TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(At("output/characters.main/actors/body.part.nif.glb"), Assert.Single(plan.Items).OutputPath);
        Assert.Same(native.Reference, Assert.Single(source.Opened));
        Assert.Equal("entry:7;language=1041", source.Opened[0].OccurrenceId);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Distinct occurrences with the same logical output remain visible and prohibit every conversion.</summary>
    [Fact]
    public async Task DuplicateContainerOccurrencesAreGlobalOutputCollisions()
    {
        await using var source = new ModelOutputTestSource();
        var second = ModelInputItem.ContainerEntry(source.Add("same.nif", occurrence: "entry:2"), At("archive.bsa"));
        var first = ModelInputItem.ContainerEntry(source.Add("same.nif", occurrence: "entry:1"), At("archive.bsa"));
        var reader = new ModelOutputTestReader();
        var writer = new ModelWriterContractTestWriter();
        var plan = await Planner(reader, writer).PlanAsync(new ModelOutputRequest([second, first], At("output")),
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.NotEmpty(plan.Errors);
        Assert.Equal(2, plan.Items.Count);
        Assert.Equal(["entry:1", "entry:2"], plan.Items.Select(item => item.Input.Source.Reference.OccurrenceId));
        Assert.All(plan.Items, item => Assert.Equal(At("output/archive/same.nif.glb"), item.OutputPath));
        AssertPlanningOnly(reader, writer);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Already-existing output files do not conceal duplicate destinations in the complete plan.</summary>
    [Fact]
    public async Task ExistingSkippedDestinationStillParticipatesInCollisionDetection()
    {
        await using var source = new ModelOutputTestSource();
        var first = ModelInputItem.DirectoryFile(source.Add("first"), At("input"), "same.nif");
        var second = ModelInputItem.DirectoryFile(source.Add("second"), At("input"), "same.ase");
        Directory.CreateDirectory(At("output"));
        var output = At("output/same.glb");
        await File.WriteAllTextAsync(output, "existing", TestContext.Current.CancellationToken);
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([first, second], At("output")),
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.NotEmpty(plan.Errors);
        Assert.Equal(2, plan.Items.Count);
        Assert.Empty(source.Opened);
        Assert.Equal("existing", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>A normalized output/input alias is a plan error even when ordinary existing-file policy would skip it.</summary>
    [Fact]
    public async Task NormalizedOutputAliasCannotOverwriteAnInput()
    {
        await using var source = new ModelOutputTestSource();
        Directory.CreateDirectory(_directory);
        var path = At("model.glb");
        await File.WriteAllTextAsync(path, "original", TestContext.Current.CancellationToken);
        var input = ModelInputItem.File(source.Add("model.glb"), path);
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([input], At("unused/../model.glb"),
                new ModelConvertOptions(overwrite: true)), TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.NotEmpty(plan.Errors);
        Assert.Equal("original", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    /// <summary>Skipping an existing output avoids opening even a damaged input, unless overwrite was explicitly selected.</summary>
    /// <param name="overwrite">Whether the caller requests source inspection and replacement.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingOutputSkipNeverReadsTheSource(bool overwrite)
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        source.OpenFailure = _ => new IOException("Synthetic source is unavailable.");
        Directory.CreateDirectory(_directory);
        var output = At("model.glb");
        await File.WriteAllTextAsync(output, "existing", TestContext.Current.CancellationToken);
        var reader = new ModelOutputTestReader();
        var writer = new ModelWriterContractTestWriter();
        var plan = await Planner(reader, writer).PlanAsync(
            new ModelOutputRequest([input], output, new ModelConvertOptions(overwrite: overwrite)),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        var item = Assert.Single(plan.Items);
        Assert.Equal(overwrite ? ModelItemOutcome.Failed : ModelItemOutcome.Skipped, item.Outcome);
        Assert.Null(item.Selection);
        Assert.Equal(overwrite ? 1 : 0, source.Opened.Count);
        Assert.Equal(0, reader.ProbeCalls);
        AssertPlanningOnly(reader, writer);
        Assert.Equal("existing", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>A directory occupying one generated filename fails that item while unrelated items remain executable.</summary>
    [Fact]
    public async Task DirectoryAtGeneratedOutputFailsOnlyThatItem()
    {
        await using var source = new ModelOutputTestSource();
        var blocked = ModelInputItem.DirectoryFile(source.Add("blocked"), At("input"), "blocked.nif");
        var ready = ModelInputItem.DirectoryFile(source.Add("ready"), At("input"), "ready.nif");
        Directory.CreateDirectory(At("output/blocked.glb"));
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([blocked, ready], At("output")),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(ModelItemOutcome.Failed, plan.Items[0].Outcome);
        Assert.NotNull(plan.Items[0].Reason);
        Assert.True(plan.Items[1].IsReady);
        Assert.Same(ready.Source.Reference, Assert.Single(source.Opened));
        Assert.True(Directory.Exists(At("output/blocked.glb")));
    }

    /// <summary>Windows-invalid logical filenames are reported rather than renamed into apparently successful outputs.</summary>
    /// <param name="entry">The logical container filename that Windows cannot create faithfully.</param>
    [Theory]
    [InlineData("actors/CON.nif")]
    [InlineData("actors/bad?.nif")]
    [InlineData("actors/trailing./model.nif")]
    public async Task WindowsInvalidGeneratedFilenameFailsWithoutSanitizing(string entry)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows filename rules require a Windows host.");
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.ContainerEntry(source.Add("stored.nif"), At("archive.bsa"), entry);
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter())
            .PlanAsync(new ModelOutputRequest([input], At("output")), TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(ModelItemOutcome.Failed, Assert.Single(plan.Items).Outcome);
        Assert.NotNull(plan.Items[0].Reason);
        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Non-model and unsupported bytes remain explicit per-item outcomes rather than triggering a full reader.</summary>
    /// <param name="signature">The actual content signature.</param>
    /// <param name="outcome">The required per-item outcome.</param>
    /// <param name="selection">The required retained recognition evidence.</param>
    [Theory]
    [InlineData("junk", ModelItemOutcome.NotAModel, ModelSourceSelectionKind.NotAModel)]
    [InlineData("UNS1", ModelItemOutcome.Unsupported, ModelSourceSelectionKind.Unsupported)]
    public async Task RecognitionPreservesNonModelAndUnsupportedResults(string signature, ModelItemOutcome outcome,
        ModelSourceSelectionKind selection)
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif", Encoding.ASCII.GetBytes(signature)),
            At("input/model.nif"));
        var reader = new ModelOutputTestReader();
        var writer = new ModelWriterContractTestWriter();
        var plan = await Planner(reader, writer).PlanAsync(new ModelOutputRequest([input], At("output")),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        var item = Assert.Single(plan.Items);
        Assert.Equal(outcome, item.Outcome);
        Assert.Equal(selection, item.Selection!.Kind);
        Assert.True(item.Input.ExplicitlyNamed);
        Assert.False(item.IsReady);
        Assert.NotNull(item.Reason);
        if (outcome == ModelItemOutcome.Unsupported)
        {
            Assert.Contains("UNS1", item.Reason, StringComparison.Ordinal);
        }

        Assert.Equal(1, source.StreamDisposals);
        AssertPlanningOnly(reader, writer);
    }

    /// <summary>
    ///     Two supported recognizers preserve every match and prohibit conversion rather than breaking ties by registry
    ///     order.
    /// </summary>
    [Fact]
    public async Task AmbiguousProbePreservesBothMatchesAndRejectsThePlan()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var first = new ModelOutputTestReader("fixture.first");
        var second = new ModelOutputTestReader("fixture.second");
        var writer = new ModelWriterContractTestWriter();
        var planner =
            new ModelOutputPlanner(new ModelSourceRegistry([first, second]), new ModelWriterRegistry([writer]));
        var plan = await planner.PlanAsync(new ModelOutputRequest([input], At("output")),
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.Contains(plan.Errors, issue => issue.Code == "ambiguous-reader");
        var item = Assert.Single(plan.Items);
        Assert.Equal(ModelItemOutcome.Failed, item.Outcome);
        Assert.Equal(ModelSourceSelectionKind.Ambiguous, item.Selection!.Kind);
        Assert.Equal(2, item.Selection.Matches.Count);
        Assert.Null(item.Selection.Reader);
        Assert.False(item.IsReady);
        Assert.Equal(0, writer.PreflightCalls);
        AssertPlanningOnly(first, writer);
        Assert.Equal(0, second.ReadCalls);
    }

    /// <summary>A damaged probe stream fails its item, is closed, and does not stop recognition of a later valid source.</summary>
    [Fact]
    public async Task ProbeReadFailureRetiresItsStreamAndContinuesOtherItems()
    {
        await using var source = new ModelOutputTestSource();
        var broken = ModelInputItem.DirectoryFile(source.Add("broken"), At("input"), "a.nif");
        var good = ModelInputItem.DirectoryFile(source.Add("good"), At("input"), "b.nif");
        source.OnRead = () =>
        {
            source.OnRead = null;
            throw new IOException("Damaged candidate payload.");
        };
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([broken, good], At("output")),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(ModelItemOutcome.Failed, plan.Items[0].Outcome);
        Assert.Contains("Damaged candidate payload.", plan.Items[0].Reason!, StringComparison.Ordinal);
        Assert.True(plan.Items[1].IsReady);
        Assert.Equal(2, source.Opened.Count);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>
    ///     Missing writer dependencies reject all conversion while retaining the diagnostic rather than selecting another
    ///     writer.
    /// </summary>
    [Fact]
    public async Task WriterPreflightFailureIsAGlobalPlanError()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var writer = new ModelWriterContractTestWriter("blend")
        {
            OnPreflight = (_, _) =>
                ValueTask.FromException<ModelWriterEnvironment>(new FileNotFoundException("Blender is missing."))
        };
        var reader = new ModelOutputTestReader();
        var plan = await Planner(reader, writer).PlanAsync(
            new ModelOutputRequest([input], At("output"), new ModelConvertOptions("blend")),
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.Null(plan.Environment);
        Assert.Contains(plan.Errors, issue => issue.Message.Contains("Blender is missing.", StringComparison.Ordinal));
        Assert.Equal(1, writer.PreflightCalls);
        AssertPlanningOnly(reader, writer);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Only a required, unlocated executable prevents conversion; in-process writers preserve their default behavior.</summary>
    /// <param name="required">Whether the writer requires an external executable.</param>
    /// <param name="located">Whether preflight returned a resolved path.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ExecutableRequirementIsCheckedBeforeAnyFullReadOrWriterPlan(bool required, bool located)
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var reader = new ModelOutputTestReader();
        var environment = new ModelWriterContractTestEnvironment("blend", requiresExecutable: required,
            executablePath: located ? At("tools/blender.exe") : null);
        var writer = new ModelWriterContractTestWriter("blend")
        {
            OnPreflight = (_, _) => ValueTask.FromResult<ModelWriterEnvironment>(environment)
        };

        var plan = await Planner(reader, writer).PlanAsync(
            new ModelOutputRequest([input], At("output"), new ModelConvertOptions("blend")),
            TestContext.Current.CancellationToken);

        Assert.Same(environment, plan.Environment);
        Assert.Equal(required, environment.RequiresExecutable);
        Assert.Equal(!required || located, plan.CanExecute);
        if (required && !located)
        {
            var issue = Assert.Single(plan.Errors);
            Assert.Equal("writer-executable-missing", issue.Code);
            Assert.Contains("blend", issue.Message, StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(plan.Errors);
        }

        AssertPlanningOnly(reader, writer);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A pre-canceled caller prevents source inspection and writer dependency discovery.</summary>
    [Fact]
    public async Task PreCancellationNeverOpensSourcesOrPreflights()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var request = new ModelOutputRequest([input], At("output"));
        var writer = new ModelWriterContractTestWriter();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Planner(new ModelOutputTestReader(), writer).PlanAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Cancellation closes the probe before an existing retired source lease can release its underlying source.</summary>
    [Fact]
    public async Task CancellationRetiresProbeBeforeTheCallerReleasesItsSourceLease()
    {
        var source = new ModelOutputTestSource();
        var native = source.Add("model.nif", occurrence: "old:17");
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var lease = session.AcquireCurrent()!;
        await session.ReplaceAsync(new ModelOutputTestSource(), TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.OnRead = cancellation.Cancel;
        var input = ModelInputItem.File(native, At("input/model.nif"));

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter())
                .PlanAsync(new ModelOutputRequest([input], At("output")), cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Same(lease.Snapshot.Source, input.Source.Source);
        Assert.Same(native.Reference, Assert.Single(source.Opened));
        Assert.Equal(["stream"], source.Events);
        Assert.Equal(0, source.SourceDisposals);
        await lease.DisposeAsync();
        Assert.Equal(["stream", "source"], source.Events);
        Assert.Equal(1, source.SourceDisposals);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>
    ///     Stage discovery warns only about exact file matches and never deletes them during planning, even with
    ///     overwrite.
    /// </summary>
    /// <param name="overwrite">The later model publication policy.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OrphanWarningsRequireExactStagePatternAndNeverMutateFiles(bool overwrite)
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        var output = At("output/model.glb");
        Directory.CreateDirectory(At("output"));
        var exact = At("output/.model.glb.0123456789abcdef0123456789abcdef.tmp");
        string[] ignored =
        [
            At("output/.model.glb.not-a-guid.tmp"), At("output/.other.glb.0123456789abcdef0123456789abcdef.tmp"),
            At("output/.model.glb.0123456789abcdef0123456789abcdef.tmp.bak")
        ];
        foreach (var path in ignored.Append(exact))
        {
            await File.WriteAllTextAsync(path, "retained", TestContext.Current.CancellationToken);
        }

        var stageDirectory = At("output/.model.glb.ffffffffffffffffffffffffffffffff.tmp");
        Directory.CreateDirectory(stageDirectory);
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([input], output, new ModelConvertOptions(overwrite: overwrite)),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(exact, Assert.Single(Assert.Single(plan.Items).OrphanedStages));
        Assert.Contains(plan.Warnings, issue => issue.Message.Contains(exact, StringComparison.Ordinal));
        Assert.Equal(4, Directory.GetFiles(At("output")).Length);
        Assert.True(Directory.Exists(stageDirectory));
        foreach (var path in ignored.Append(exact))
        {
            Assert.Equal("retained", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        }

        Assert.False(File.Exists(output));
    }

    /// <summary>An existing report receives the requested UTC suffix while neither the old report nor model output is written.</summary>
    [Fact]
    public async Task ExistingReportIsRenamedIndependentlyOfModelOverwrite()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        Directory.CreateDirectory(_directory);
        var report = At("report.json");
        await File.WriteAllTextAsync(report, "old report", TestContext.Current.CancellationToken);
        var clock = new ModelReportTimeProvider(new DateTimeOffset(2026, 9, 23, 20, 4, 5, TimeSpan.Zero));
        var planner = new ModelOutputPlanner(new ModelSourceRegistry([new ModelOutputTestReader()]),
            new ModelWriterRegistry([new ModelWriterContractTestWriter()]), clock);
        var plan = await planner.PlanAsync(
            new ModelOutputRequest([input], At("output"), new ModelConvertOptions(overwrite: true), report),
            TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Equal(At("report.20260923T200405Z.json"), plan.Report!.PlannedPath);
        Assert.Equal("old report", await File.ReadAllTextAsync(report, TestContext.Current.CancellationToken));
        Assert.Equal([report], Directory.GetFiles(_directory));
        Assert.False(Directory.Exists(At("output")));
    }

    /// <summary>Report publication is prohibited from occupying an input file even if model outputs are independent.</summary>
    [Fact]
    public async Task ReportInputAliasIsAGlobalError()
    {
        await using var source = new ModelOutputTestSource();
        var physical = At("input/model.json");
        var input = ModelInputItem.File(source.Add("model.nif"), physical);
        var plan = await Planner(new ModelOutputTestReader(), new ModelWriterContractTestWriter()).PlanAsync(
            new ModelOutputRequest([input], At("output"), reportPath: physical),
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.NotEmpty(plan.Errors);
        Assert.Null(plan.Report);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Constructs paths beneath this test's exclusive directory with host-native separators.</summary>
    /// <param name="relative">A fixture-relative path.</param>
    /// <returns>A full path without creating its parent.</returns>
    private string At(string relative)
    {
        return Path.Combine(_directory, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>Builds the production planner with one explicit reader and writer registration.</summary>
    /// <param name="reader">The observable content reader.</param>
    /// <param name="writer">The observable writer.</param>
    /// <returns>A planner without application singleton or discovery dependencies.</returns>
    private static ModelOutputPlanner Planner(ModelOutputTestReader reader, ModelWriterContractTestWriter writer)
    {
        return new ModelOutputPlanner(new ModelSourceRegistry([reader]), new ModelWriterRegistry([writer]));
    }

    /// <summary>Asserts that planning did not parse a document, perform writer admission or write output.</summary>
    /// <param name="reader">The observed content reader.</param>
    /// <param name="writer">The observed writer.</param>
    private static void AssertPlanningOnly(ModelOutputTestReader reader, ModelWriterContractTestWriter writer)
    {
        Assert.Equal(0, reader.ReadCalls);
        Assert.Equal(0, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
    }
}
