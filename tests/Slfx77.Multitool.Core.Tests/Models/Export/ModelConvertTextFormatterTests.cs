using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks truthful conversion accounting, source-safe diagnostics and borrowed output ownership.</summary>
public sealed class ModelConvertTextFormatterTests
{
    /// <summary>Ordinary mixed results retain the approved summary and identify every unsuccessful occurrence.</summary>
    [Fact]
    public async Task WritesApprovedSummaryAndUnsuccessfulRelativePaths()
    {
        await using var source = new ModelOutputTestSource();
        var items = new List<ModelConversionItemResult>
        {
            new(Item(source, "nested/converted.nif"), ModelItemOutcome.Converted, null, 100),
            new(Item(source, "nested/skipped.nif"), ModelItemOutcome.Skipped, "appeared during run"),
            new(Item(source, "nested/readme.txt"), ModelItemOutcome.NotAModel, "No registered model signature"),
            new(Item(source, "nested/newer.nif"), ModelItemOutcome.Unsupported, "Revision is unsupported"),
            new(Item(source, "nested/damaged.nif", "entry:9:language:1033"), ModelItemOutcome.Failed, "Truncated block")
        };

        var text = Render(Final(items, elapsed: TimeSpan.FromSeconds(252)));

        Assert.StartsWith(
            "Converted 1, skipped 1 (exist), not converted 2 (1 not models, 1 unsupported), failed 1 in 00:04:12" +
            Environment.NewLine, text);
        Assert.Contains("Skipped: nested/skipped.nif [occurrence: none] | appeared during run", text);
        Assert.Contains("NotAModel: nested/readme.txt [occurrence: none] | No registered model signature", text);
        Assert.Contains("Unsupported: nested/newer.nif [occurrence: none] | Revision is unsupported", text);
        Assert.Contains("Failed: nested/damaged.nif [occurrence: entry:9:language:1033] | Truncated block", text);
        Assert.DoesNotContain("nested/converted.nif", text);
        Assert.Contains("exit code: 1", text);
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Admission and cancellation outcomes remain explicit even when no item has the Failed classification.</summary>
    [Fact]
    public async Task SeparatesNotAttemptedAndCanceledFromFailures()
    {
        await using var source = new ModelOutputTestSource();
        var items = new List<ModelConversionItemResult>
        {
            new(Item(source, "waiting.nif"), ModelItemOutcome.NotAttempted, "Low memory"),
            new(Item(source, "canceled.nif"), ModelItemOutcome.Canceled, "Canceled by caller")
        };

        var text = Render(Final(items, canceled: true, memoryStopped: true));

        Assert.Contains("failed 0, not attempted 1, canceled 1 in 00:00:00", text);
        Assert.Contains("NotAttempted: waiting.nif [occurrence: none] | Low memory", text);
        Assert.Contains("Canceled: canceled.nif [occurrence: none] | Canceled by caller", text);
        Assert.Contains("canceled: true", text);
        Assert.Contains("memory stopped: true", text);
        Assert.Contains("exit code: 130", text);
    }

    /// <summary>Each writer classification and pending work is accumulated, including admission evidence from failed writes.</summary>
    [Fact]
    public async Task AggregatesSelectedWriterFidelityWithoutHidingPendingOrUnevaluatedItems()
    {
        await using var source = new ModelOutputTestSource();
        var rows = new List<ModelFidelityRow>();
        foreach (var outcome in Enum.GetValues<ModelFidelityOutcome>())
        {
            rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, (int)outcome), "node", outcome,
                "fixture", "Fixture disposition",
                outcome == ModelFidelityOutcome.Approximated
                    ? new ModelFidelityBounds("position", "meters", 0.1, 0.01)
                    : null));
        }

        rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "texture", null, "decode-pending",
            "Awaiting pixel decoding"));
        var fidelity = new ModelFidelitySummary(new ModelFidelityReport(rows, TestContext.Current.CancellationToken));
        var items = new List<ModelConversionItemResult>
        {
            new(Item(source, "first.nif"), ModelItemOutcome.Failed, "Writer failed", fidelity: fidelity),
            new(Item(source, "second.nif"), ModelItemOutcome.Failed, "Writer failed", fidelity: fidelity),
            new(Item(source, "third.nif"), ModelItemOutcome.Skipped, "exists")
        };

        var text = Render(Final(items, "blend"));

        Assert.Contains(
            "fidelity: blend exact 2, converted 2, approximated 2, degraded 2, metadata 2, dropped 2, pending 2 (2 items evaluated, 1 not evaluated)",
            text);
        Assert.DoesNotContain("fidelity: glb", text);
    }

    /// <summary>Skipped sources are reported as unevaluated rather than receiving invented zero-loss classifications.</summary>
    [Fact]
    public async Task DistinguishesMissingFidelityEvidenceFromAnEvaluatedEmptyReport()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source, "skipped.nif");
        var missing = Render(Final([new ModelConversionItemResult(item, ModelItemOutcome.Skipped, "exists")]));
        var evaluated = Render(Final([
            new ModelConversionItemResult(item, ModelItemOutcome.Failed, "No geometry",
                fidelity: new ModelFidelitySummary(new ModelFidelityReport([], TestContext.Current.CancellationToken)))
        ]));

        Assert.Contains("fidelity: glb not evaluated (1 items)", missing);
        Assert.DoesNotContain("exact 0", missing);
        Assert.Contains(
            "fidelity: glb exact 0, converted 0, approximated 0, degraded 0, metadata 0, dropped 0, pending 0 (1 items evaluated, 0 not evaluated)",
            evaluated);
    }

    /// <summary>Published report names and all independent failure channels remain visible after a successful model commit.</summary>
    [Fact]
    public async Task ShowsActualReportPathAndIndependentFailuresWithoutReclassifyingConvertedOutput()
    {
        await using var source = new ModelOutputTestSource();
        var item = new ModelConversionItemResult(Item(source, "committed.nif", "entry:2"),
            ModelItemOutcome.Converted, null, 100, cleanupFailure: "Cache retirement failed");
        var result = Final([item], reportPath: "reports/run.20260923T120000Z.json",
            reportFailure: "Report publication failed", observerFailure: "Progress callback failed");

        var text = Render(result);

        Assert.Contains("Converted 1, skipped 0 (exist)", text);
        Assert.Contains("cleanup failure: committed.nif [occurrence: entry:2] | Cache retirement failed", text);
        Assert.Contains("report: reports/run.20260923T120000Z.json", text);
        Assert.Contains("report failure: Report publication failed", text);
        Assert.Contains("observer failure: Progress callback failed", text);
        Assert.Contains("exit code: 1", text);
        Assert.DoesNotContain("Failed: committed.nif", text);
        Assert.DoesNotContain("report: ", Render(Final([item])));
    }

    /// <summary>Global planning failures and warnings preserve reason codes and exact affected occurrences.</summary>
    [Fact]
    public async Task ShowsPlanningDiagnosticsAndFailureExitCode()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source, "nested/same.nif", "entry:8");
        var plan = Plan([item], errors: [new ModelPlanIssue("output-collision", "Two inputs share one destination", 0)],
            warnings: [new ModelPlanIssue("orphan-stage", "An orphaned stage remains", 0)]);

        var text = Render(new ModelConvertResult(plan,
            [new ModelConversionItemResult(item, ModelItemOutcome.NotAttempted, "Global plan failed")],
            false, false, TimeSpan.Zero, null, null));

        Assert.Contains(
            "plan error [output-collision]: nested/same.nif [occurrence: entry:8] | Two inputs share one destination",
            text);
        Assert.Contains(
            "plan warning [orphan-stage]: nested/same.nif [occurrence: entry:8] | An orphaned stage remains", text);
        Assert.Contains("failed 0, not attempted 1", text);
        Assert.Contains("exit code: 2", text);
    }

    /// <summary>Hostile source labels, occurrence tokens and messages cannot inject lines or terminal control sequences.</summary>
    [Fact]
    public async Task EscapesControlsAndUnicodeLineFormattingWithoutDiscardingDiagnostics()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source, "nested/line\nname\t.nif", "entry:\r\n\t\u001b\u2028\u2029\u202e\\end");
        var result = Final(
            [new ModelConversionItemResult(item, ModelItemOutcome.Failed, "bad\r\nvalue\t\u0007\u0085\\tail")],
            reportFailure: "report\nfailed", observerFailure: "observer\rfailed");

        var text = Render(result);
        var lines = text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(6, lines.Length);
        Assert.Equal(
            "Failed: nested/line\\nname\\t.nif [occurrence: entry:\\r\\n\\t\\u001b\\u2028\\u2029\\u202e\\\\end] | bad\\r\\nvalue\\t\\u0007\\u0085\\\\tail",
            lines[2]);
        Assert.Equal("report failure: report\\nfailed", lines[3]);
        Assert.Equal("observer failure: observer\\rfailed", lines[4]);
        Assert.DoesNotContain('\u001b', text);
        Assert.DoesNotContain('\u2028', text);
        Assert.DoesNotContain('\t', text);
    }

    /// <summary>Oversized adapter diagnostics have a finite escaped prefix and an explicit truncation marker.</summary>
    [Fact]
    public async Task BoundsPlanningDiagnosticsAndRetainsExistingItemTruncationMarker()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source, "damaged.nif");
        var plan = Plan([item], errors: [new ModelPlanIssue("bad-input", new string('\u001b', 10000))]);
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Failed, new string('r', 5000));

        var text = Render(new ModelConvertResult(plan, [result], false, false, TimeSpan.Zero, null, null));

        Assert.Contains(new string('r', 2048) + " [truncated]", text);
        Assert.DoesNotContain(new string('r', 2049), text);
        Assert.Contains("\\u001b [truncated]", text);
        Assert.InRange(text.Length, 1, 28000);
    }

    /// <summary>Total hours retain elapsed days and invariant formatting regardless of the caller's culture.</summary>
    [Fact]
    public async Task UsesInvariantElapsedTimeWithoutWrappingAfterTwentyFourHours()
    {
        await using var source = new ModelOutputTestSource();
        var item = new ModelConversionItemResult(Item(source, "existing.nif"), ModelItemOutcome.Skipped, "exists");
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            using var output = new StringWriter(CultureInfo.GetCultureInfo("ar-SA"));
            ModelConvertTextFormatter.Write(output, Final([item], elapsed: TimeSpan.FromHours(49) +
                                                                           TimeSpan.FromMinutes(3) +
                                                                           TimeSpan.FromSeconds(4.9)),
                TestContext.Current.CancellationToken);

            Assert.Contains("failed 0 in 49:03:04", output.ToString());
            Assert.Contains("exit code: 0", output.ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    /// <summary>Cancellation is checked before output and does not retire either the destination or retained sources.</summary>
    [Fact]
    public async Task PreCanceledFormattingWritesNothingAndLeavesBorrowedWriterOpen()
    {
        await using var source = new ModelOutputTestSource();
        var result = Final([
            new ModelConversionItemResult(Item(source, "existing.nif"), ModelItemOutcome.Skipped, "exists")
        ]);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            ModelConvertTextFormatter.Write(output, result, cancellation.Token));
        Assert.Equal(string.Empty, output.ToString());
        output.Write("owner still holds writer");
        Assert.Equal("owner still holds writer", output.ToString());
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Successful formatting leaves writer ownership with the caller, and destination failures propagate unchanged.</summary>
    [Fact]
    public async Task PreservesBorrowedWriterAfterSuccessAndPropagatesClosedWriterFailure()
    {
        await using var source = new ModelOutputTestSource();
        var result =
            Final([new ModelConversionItemResult(Item(source, "committed.nif"), ModelItemOutcome.Converted, null, 100)],
                canceled: true);
        var output = new StringWriter(CultureInfo.InvariantCulture);
        ModelConvertTextFormatter.Write(output, result, TestContext.Current.CancellationToken);
        output.WriteLine("owner continuation");
        Assert.Contains("failed 0, canceled 0 in 00:00:00", output.ToString());
        Assert.Contains("owner continuation", output.ToString());
        output.Dispose();

        Assert.Throws<ObjectDisposedException>(() => ModelConvertTextFormatter.Write(output, result,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid public arguments fail before the destination can receive partial accounting.</summary>
    [Fact]
    public async Task RejectsNullWriterAndResult()
    {
        await using var source = new ModelOutputTestSource();
        var result = Final([
            new ModelConversionItemResult(Item(source, "existing.nif"), ModelItemOutcome.Skipped, "exists")
        ]);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentNullException>(() => ModelConvertTextFormatter.Write(null!, result,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => ModelConvertTextFormatter.Write(output, null!,
            TestContext.Current.CancellationToken));
        Assert.Equal(string.Empty, output.ToString());
    }

    /// <summary>Other model formatters use the identical escaping rules and preserve an explicit unknown-value marker.</summary>
    [Fact]
    public void SharedFieldEscapingPreservesUnknownValuesAndPrintableText()
    {
        Assert.Equal("?", ModelTextOutput.Escape(null));
        Assert.Equal("", ModelTextOutput.Escape(""));
        Assert.Equal("model name \u00e9", ModelTextOutput.Escape("model name \u00e9"));
        Assert.Equal("a\\r\\n\\t\\u001b\\u2028\\\\z", ModelTextOutput.Escape("a\r\n\t\u001b\u2028\\z"));
    }

    /// <summary>Creates an archive occurrence without opening any payload or touching the filesystem.</summary>
    /// <param name="source">The existing borrowed fixture source.</param>
    /// <param name="path">The original source-relative path, including any embedded diagnostic characters.</param>
    /// <param name="occurrence">The exact optional archive occurrence.</param>
    /// <returns>A metadata-only planned item whose output path is unrelated to its display identity.</returns>
    private static ModelOutputItem Item(ModelOutputTestSource source, string path, string? occurrence = null)
    {
        return new ModelOutputItem(
            ModelInputItem.ContainerEntry(source.Add(path, occurrence: occurrence), At("input.bsa")),
            At("output/model.glb"), null, null, null);
    }

    /// <summary>Builds immutable planning evidence independently of parsing, admission or file publication.</summary>
    /// <param name="items">The original planned occurrences.</param>
    /// <param name="format">The selected registered output format.</param>
    /// <param name="errors">Optional global planning failures.</param>
    /// <param name="warnings">Optional observational planning warnings.</param>
    /// <returns>A plan using the existing inert writer environment fixture.</returns>
    private static ModelOutputPlan Plan(List<ModelOutputItem> items, string format = "glb",
        List<ModelPlanIssue>? errors = null, List<ModelPlanIssue>? warnings = null)
    {
        return new ModelOutputPlan(new ModelOutputRequest(items.Select(item => item.Input), At("output"),
                new ModelConvertOptions(format), At("requested-report.json"), TestContext.Current.CancellationToken),
            items, null, new ModelWriterContractTestEnvironment(format), errors ?? [], warnings ?? []);
    }

    /// <summary>Creates compact terminal accounting without pretending that a requested report has been published.</summary>
    /// <param name="items">The completed item results.</param>
    /// <param name="format">The selected registered output writer.</param>
    /// <param name="canceled">Whether caller cancellation stopped the run.</param>
    /// <param name="memoryStopped">Whether a memory check stopped the run.</param>
    /// <param name="elapsed">The measured duration after planning.</param>
    /// <param name="reportPath">The actually published report path, if any.</param>
    /// <param name="reportFailure">An independent report diagnostic.</param>
    /// <param name="observerFailure">An independent presentation callback diagnostic.</param>
    /// <returns>A result ready for formatting with no retained model document.</returns>
    private static ModelConvertResult Final(List<ModelConversionItemResult> items, string format = "glb",
        bool canceled = false, bool memoryStopped = false, TimeSpan elapsed = default, string? reportPath = null,
        string? reportFailure = null, string? observerFailure = null)
    {
        return new ModelConvertResult(Plan(items.Select(item => item.Item).ToList(), format), items, canceled,
            memoryStopped, elapsed,
            reportPath, reportFailure, observerFailure);
    }

    /// <summary>Formats one result through a borrowed invariant in-memory writer.</summary>
    /// <param name="result">The complete terminal accounting.</param>
    /// <returns>The formatter's text with the current platform's normal line terminators.</returns>
    private static string Render(ModelConvertResult result)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        ModelConvertTextFormatter.Write(output, result, TestContext.Current.CancellationToken);
        return output.ToString();
    }

    /// <summary>Supplies deterministic absolute fixture paths without creating their directories or files.</summary>
    /// <param name="relative">A synthetic relative filesystem path.</param>
    /// <returns>The current platform's absolute fixture path.</returns>
    private static string At(string relative)
    {
        return Path.GetFullPath(Path.Combine(Path.GetTempPath(),
            "multitool-text-report-fixture", relative.Replace('/', Path.DirectorySeparatorChar)));
    }
}
