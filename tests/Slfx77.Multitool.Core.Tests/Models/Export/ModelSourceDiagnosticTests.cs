using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded source warnings survive terminal accounting and resolve only at presentation time.</summary>
public sealed class ModelSourceDiagnosticTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "model-source-warning-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only the unique temporary tree owned by this fixture.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), Path.GetFullPath(_directory));
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("model-source-warning-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>
    ///     Every post-read terminal path preserves source warnings after stream/cache retirement and result
    ///     reconstruction.
    /// </summary>
    /// <param name="mode">The independent write, admission, cancellation or retirement path.</param>
    /// <param name="outcome">The established item outcome, independent of its warning.</param>
    [Theory]
    [InlineData("converted", ModelItemOutcome.Converted)]
    [InlineData("unsupported", ModelItemOutcome.Unsupported)]
    [InlineData("failed", ModelItemOutcome.Failed)]
    [InlineData("canceled", ModelItemOutcome.Canceled)]
    [InlineData("cleanup", ModelItemOutcome.Converted)]
    [InlineData("late-callback", ModelItemOutcome.Converted)]
    public async Task TerminalPathsRetainWarningsAfterRetirement(string mode, ModelItemOutcome outcome)
    {
        await using var source = new ModelOutputTestSource();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var warning = new SceneDiagnostic("source.embedded-clips",
            DocumentText.Raw("3 embedded clips were not selected."));
        IReadOnlyList<SceneDiagnostic>? originalRows = null;
        var reader = new ModelConversionTestReader
        {
            OnRead = (item, context, token) =>
            {
                var read = ModelConversionTestReader.ReadModel(item, context, token);
                var document = new ModelDocument("fixture.model", "source warnings", [new SceneDefinition("root", [])],
                    [], [], sourceIdentity: item.Reference.OccurrenceId, diagnostics: [warning]);
                originalRows = document.Diagnostics;
                return new ModelReadResult(document, read.Coverage);
            }
        };
        var cache = new ModelConversionTestCache("warning", [])
        {
            DisposeFailure = mode == "cleanup" ? new IOException("retirement failed") : null
        };
        var writer = new ModelWriterContractTestWriter
        {
            OnPlan = (document, environment, options, token) => mode == "unsupported"
                ? throw new NotSupportedException("writer admission failed")
                : new ModelWriterContractTestPlan(document, environment, options, cancellationToken: token),
            OnWrite = async (request, token) =>
            {
                if (mode == "failed")
                {
                    throw new IOException("write failed");
                }

                if (mode == "canceled")
                {
                    await cancellation.CancelAsync();
                    token.ThrowIfCancellationRequested();
                }

                Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
                await File.WriteAllTextAsync(request.OutputPath, "published", token);
                if (mode == "late-callback")
                {
                    // The gate retains the callback's failure independently of this already committed output.
                    var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    using var registration = token.Register(() =>
                    {
                        entered.TrySetResult();
                        throw new IOException("late cancellation callback failed");
                    });
                    await cancellation.CancelAsync();
                    await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
                }

                return new ModelWriteResult(ModelItemOutcome.Converted, request.OutputPath, 9, request.Plan.Fidelity);
            }
        };
        var writers = new ModelWriterRegistry([writer]);
        var operation = new ModelConvertOperation(new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers),
            writers, new ModelMemoryGate(static () => new ModelMemorySample(128L * 1024 * 1024 * 1024)));
        var input = ModelInputItem.File(source.Add("source.nif", occurrence: "entry:17"),
            Path.Combine(_directory, "source.nif"));
        var request = new ModelConvertRequest(new ModelOutputRequest([input], Path.Combine(_directory, "output")),
            _ => cache, static item => new ModelMemoryEstimate(item.Source.Length!.Value, 0, "known fixture"));

        var result = await operation.ExecuteAsync(request, cancellation.Token);

        var item = Assert.Single(result.Items);
        Assert.Equal(outcome, item.Outcome);
        Assert.Same(warning, Assert.Single(item.SourceDiagnostics));
        Assert.NotSame(originalRows, item.SourceDiagnostics);
        Assert.Equal(0, item.OmittedSourceDiagnosticCount);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(2, source.StreamDisposals);
        Assert.NotNull(item.Memory);
        if (mode is "cleanup" or "late-callback")
        {
            Assert.NotNull(item.CleanupFailure);
        }

        if (mode == "cleanup")
        {
            Assert.Same(cache, item.UnretiredCache);
        }
        else
        {
            Assert.Null(item.UnretiredCache);
        }

        if (mode == "converted")
        {
            Assert.Equal(0, result.ExitCode);
        }

        await source.DisposeAsync();
        Assert.Equal(1, source.SourceDisposals);
        var text = Render(result);
        Assert.Contains(
            "source warning [source.embedded-clips]: source.nif [occurrence: entry:17] | 3 embedded clips were not selected.",
            text, StringComparison.Ordinal);
    }

    /// <summary>Only the admitted prefix and bounded expressions survive; every other source row is counted exactly.</summary>
    [Fact]
    public void PrefixAndExpressionCapsPreserveExactOmissionAccounting()
    {
        var token = TestContext.Current.CancellationToken;
        var leaf = DocumentText.Raw("");
        var allowedTree = DocumentText.Resource("label", Enumerable.Repeat<object?>(leaf, 63).ToArray());
        var oversizedTree = DocumentText.Resource("label", Enumerable.Repeat<object?>(leaf, 64).ToArray());
        SceneDiagnostic[] rows =
        [
            new(new string('c', 256), DocumentText.Raw(new string('m', 2048))),
            new(new string('c', 257), DocumentText.Raw("oversized code")),
            new("long-message", DocumentText.Raw(new string('m', 2049))),
            new("large-tree", oversizedTree), new("bounded-tree", allowedTree),
            .. Enumerable.Range(5, 15)
                .Select(static index => new SceneDiagnostic("row-" + index, DocumentText.Raw("retained")))
        ];
        var first = rows[0];
        var snapshot = ModelSourceDiagnosticSnapshot.Capture(rows, token);
        rows[0] = new SceneDiagnostic("replacement", DocumentText.Raw("changed"));
        Assert.Equal(13, snapshot.Rows.Count);
        Assert.Equal(7, snapshot.OmittedCount);
        Assert.Same(first, snapshot.Rows[0]);
        Assert.Same(allowedTree, snapshot.Rows[1].Message);
        Assert.Equal("row-15", snapshot.Rows[^1].Code);
        Assert.Throws<NotSupportedException>(() => ((IList<SceneDiagnostic>)snapshot.Rows).Clear());
        Assert.All(snapshot.Rows, static row =>
        {
            Assert.InRange(row.Code.Length, 1, 256);
            Assert.InRange(row.Message.RetainedCharacterCount, 0, 2048);
            Assert.InRange(row.Message.TextNodeCount, 1, 64);
        });
    }

    /// <summary>
    ///     Retained resource expressions localize after retirement while codes, raw braces and control characters stay
    ///     explicit.
    /// </summary>
    [Fact]
    public async Task FormatterLocalizesEscapesAndDisclosesOmittedRows()
    {
        await using var source = new ModelOutputTestSource();
        var snapshot = ModelSourceDiagnosticSnapshot.Capture([
            new SceneDiagnostic("raw\ncode", DocumentText.Raw("raw {0}\r\n\t\\\u2028")),
            new SceneDiagnostic("selected", DocumentText.Resource("selection", 3)),
            new SceneDiagnostic("oversized", DocumentText.Raw(new string('x', 2049)))
        ], TestContext.Current.CancellationToken);
        var result = Final(source, snapshot);
        var english = Render(result, Catalog("en-US"));
        var french = Render(result, Catalog("fr-FR"));
        Assert.Contains("source warning [raw\\ncode]", english, StringComparison.Ordinal);
        Assert.Contains("raw {0}\\r\\n\\t\\\\\\u2028", french, StringComparison.Ordinal);
        Assert.Contains("3 clips omitted", english, StringComparison.Ordinal);
        Assert.Contains("3 clips omis", french, StringComparison.Ordinal);
        Assert.Contains("source warnings omitted: source.nif [occurrence: entry:17] | 1 (bounded diagnostic snapshot)",
            french, StringComparison.Ordinal);
        Assert.Equal(english.Split(Environment.NewLine)[0], french.Split(Environment.NewLine)[0]);
        Assert.Contains("exit code: 0", french, StringComparison.Ordinal);
        Assert.DoesNotContain("\u2028", french, StringComparison.Ordinal);
    }

    /// <summary>Catalog expansion is visibly bounded by the established diagnostic output policy.</summary>
    [Fact]
    public async Task FormatterBoundsResolvedCatalogOutput()
    {
        await using var source = new ModelOutputTestSource();
        var snapshot = ModelSourceDiagnosticSnapshot.Capture([
            new SceneDiagnostic("expansion", DocumentText.Resource("long"))
        ], TestContext.Current.CancellationToken);
        var text = Render(Final(source, snapshot), Catalog("en-US"));
        Assert.Contains(new string('x', 4096) + " [truncated]", text, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('x', 4097), text, StringComparison.Ordinal);
    }

    /// <summary>Presentation-only warnings do not add properties or values to existing compact item serialization.</summary>
    [Fact]
    public async Task PresentationSnapshotDoesNotChangeSerializedItemSchema()
    {
        await using var source = new ModelOutputTestSource();
        var snapshot = ModelSourceDiagnosticSnapshot.Capture([
            new SceneDiagnostic("private-warning", DocumentText.Raw("presentation only"))
        ], TestContext.Current.CancellationToken);
        var item = Assert.Single(Final(source, snapshot).Items);
        var baseline = new ModelConversionItemResult(item.Item, item.Outcome, item.Reason, item.BytesWritten);
        var actual = JsonSerializer.Serialize(item);
        Assert.Equal(JsonSerializer.Serialize(baseline), actual);
        Assert.DoesNotContain("SourceDiagnostics", actual, StringComparison.Ordinal);
        Assert.DoesNotContain("OmittedSourceDiagnosticCount", actual, StringComparison.Ordinal);
        Assert.DoesNotContain("private-warning", actual, StringComparison.Ordinal);
    }

    /// <summary>Snapshot and formatter cancellation prevent completed presentation; null catalog validation is explicit.</summary>
    [Fact]
    public async Task CancellationAndCatalogAdmissionAreExplicit()
    {
        await using var source = new ModelOutputTestSource();
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => ModelSourceDiagnosticSnapshot.Capture([], canceled.Token));
        var result = Final(source, ModelSourceDiagnosticSnapshot.Empty);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Throws<OperationCanceledException>(() => ModelConvertTextFormatter.Write(output, result,
            Catalog("en-US"), canceled.Token));
        Assert.Throws<ArgumentNullException>(() => ModelConvertTextFormatter.Write(output, result, null!,
            TestContext.Current.CancellationToken));
        Assert.Equal(string.Empty, output.ToString());
    }

    /// <summary>Builds one converted item without parsing a model or creating an output directory.</summary>
    private ModelConvertResult Final(ModelOutputTestSource source, ModelSourceDiagnosticSnapshot diagnostics)
    {
        var input = ModelInputItem.ContainerEntry(source.Add("source.nif", occurrence: "entry:17"),
            Path.Combine(_directory, "source.bsa"));
        var item = new ModelOutputItem(input, Path.Combine(_directory, "model.glb"), null, null, null);
        var plan = new ModelOutputPlan(new ModelOutputRequest([input], _directory), [item], null,
            new ModelWriterContractTestEnvironment(), [], []);
        return new ModelConvertResult(plan,
            [new ModelConversionItemResult(item, ModelItemOutcome.Converted, null, 9, sourceDiagnostics: diagnostics)],
            false, false, TimeSpan.Zero, null, null);
    }

    /// <summary>Creates a real catalog with independently localized templates and one large catalog expansion.</summary>
    private static StringCatalog Catalog(string culture)
    {
        return new StringCatalog(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string>
                { ["selection"] = "{0} clips omitted", ["long"] = new('x', 5000) },
            ["fr-FR"] = new Dictionary<string, string> { ["selection"] = "{0} clips omis" }
        }, CultureInfo.GetCultureInfo(culture));
    }

    /// <summary>Formats through either the invariant compatibility overload or the current supplied display catalog.</summary>
    private static string Render(ModelConvertResult result, IStringCatalog? catalog = null)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        if (catalog is null)
        {
            ModelConvertTextFormatter.Write(output, result, TestContext.Current.CancellationToken);
        }
        else
        {
            ModelConvertTextFormatter.Write(output, result, catalog, TestContext.Current.CancellationToken);
        }

        return output.ToString();
    }
}
