// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete, invariant writer evidence and the unchanged inspection fidelity text through borrowed output.</summary>
public sealed class ModelWriteTextFormatterTests
{
    private const string FidelityLines = """
                                         fidelity: Document/?/?/? | source | Exact | preserved | Original bytes.
                                         fidelity: Mesh/2/?/? | topology | Converted | triangles | Lossless triangles.
                                         fidelity: MorphTarget/3/4/5 | shape | Approximated | bounded | Measured displacement.
                                         bound: position | observed 0.125 | maximum 0.5 meters
                                         fidelity: Material/6/?/? | alpha | Degraded | over-budget | Source behavior differs.
                                         bound: alpha | observed 0.75 | maximum 0.5 alpha
                                         fidelity: Animation/7/?/? | events | Metadata | metadata | Event text retained.
                                         fidelity: Image/8/?/? | pixels | Dropped | unavailable | No pixels retained.
                                         fidelity: Sampler/9/?/? | filtering | pending | unmeasured | Measurement pending.
                                         bound: filtering | observed ? | maximum 2 ulp
                                         """ + "\n";

    /// <summary>Every outcome, exact nested identity and bound is emitted in original order, including pending skip evidence.</summary>
    [Fact]
    public void CompleteRowsAndBoundsRemainOrderedAndExplicit()
    {
        var result = Result(AllRows(), true, "Destination already exists.");
        using var output = new ModelWriteTextTestWriter();

        ModelWriteTextFormatter.Write(output, result, TestContext.Current.CancellationToken);

        Assert.Equal($"outcome: Skipped\noutputPath: {EscapedPath(result)}\nbytesWritten: 0\n" +
                     "reason: Destination already exists.\n" + FidelityLines, output.ToString());
        Assert.Equal(7, result.Fidelity.Rows.Count);
        Assert.Equal(1, result.Fidelity.PendingCount);
    }

    /// <summary>
    ///     Completed writer fields and numeric bounds keep the same text under cultures with different decimal
    ///     separators.
    /// </summary>
    /// <param name="culture">The ambient culture that must not alter invariant output.</param>
    [Theory]
    [InlineData("fr-FR")]
    [InlineData("ar-EG")]
    public void ConvertedHeaderAndBoundsUseInvariantCulture(string culture)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            var fidelity = new ModelFidelityReport([
                new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, 12),
                    "position", ModelFidelityOutcome.Approximated, "bounded", "Measured.",
                    new ModelFidelityBounds("position", "meters", .5, .125))
            ], TestContext.Current.CancellationToken);
            var result = Result(fidelity);
            using var output = new ModelWriteTextTestWriter();

            ModelWriteTextFormatter.Write(output, result, TestContext.Current.CancellationToken);

            Assert.Equal(
                $"outcome: Converted\noutputPath: {EscapedPath(result)}\nbytesWritten: 123456789\nreason: ?\n" +
                "fidelity: Node/12/?/? | position | Approximated | bounded | Measured.\n" +
                "bound: position | observed 0.125 | maximum 0.5 meters\n", output.ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    /// <summary>The extracted row renderer preserves the inspection formatter's existing prefix, fields and complete bytes.</summary>
    [Fact]
    public void InspectionFidelityRowsRetainTheirExistingFormat()
    {
        var source = new ModelOutputTestSource();
        var original = source.Add("meshes/item.gr2", occurrence: "entry#2");
        var input = ModelInputItem.ContainerEntry(new ModelSourceItem(source, new AssetEntry(original.Reference, 4)),
            Path.Combine(Path.GetTempPath(), "model-write-text.omt"), explicitlyNamed: true);
        var document = new ModelDocument("fixture", "metadata", [new SceneDefinition("empty", [])], [], []);
        var info = new ModelInfoResult(input, ModelInfoStatus.Completed,
            document: new ModelInfoDocument(document, TestContext.Current.CancellationToken),
            writers: [new ModelInfoWriterResult("glb", AllRows(), null, null)]);
        using var output = new ModelWriteTextTestWriter();

        ModelInfoTextFormatter.Write(output, info, true, TestContext.Current.CancellationToken);

        var expected = FidelityLines.Replace("fidelity:", "glb.fidelity:", StringComparison.Ordinal)
            .Replace("bound:", "glb.bound:", StringComparison.Ordinal);
        Assert.EndsWith(expected, output.ToString(), StringComparison.Ordinal);
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>
    ///     Untrusted controls, separators and literal backslashes stay distinguishable, complete and on their intended
    ///     output lines.
    /// </summary>
    [Fact]
    public void UntrustedFieldsAreEscapedWithoutTruncation()
    {
        var tail = new string('x', 3000);
        var fidelity = new ModelFidelityReport([
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
                "feature\nline", null, "code\tvalue", "literal\\n\r\u2028\u2029\u202e" + tail,
                new ModelFidelityBounds("domain\nvalue", "u\t", .25))
        ], TestContext.Current.CancellationToken);
        var result = Result(fidelity, true, "reason\r\nline\\text");
        using var output = new ModelWriteTextTestWriter();

        ModelWriteTextFormatter.Write(output, result, TestContext.Current.CancellationToken);

        var text = output.ToString();
        Assert.Contains("reason: reason\\r\\nline\\\\text\n", text, StringComparison.Ordinal);
        Assert.EndsWith(
            "fidelity: Document/?/?/? | feature\\nline | pending | code\\tvalue | literal\\\\n\\r\\u2028\\u2029\\u202e" +
            tail + "\nbound: domain\\nvalue | observed ? | maximum 0.25 u\\t\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("[truncated]", text, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', text);
        Assert.DoesNotContain('\u2028', text);
    }

    /// <summary>Successful formatting does not flush or dispose the destination and respects its chosen newline.</summary>
    [Fact]
    public void BorrowedWriterRemainsOpenAndUnflushed()
    {
        var result = Result(new ModelFidelityReport([], TestContext.Current.CancellationToken));
        using var output = new ModelWriteTextTestWriter { NewLine = "\r\n" };

        ModelWriteTextFormatter.Write(output, result, TestContext.Current.CancellationToken);

        Assert.Equal(0, output.FlushCount);
        Assert.Equal(0, output.DisposeCount);
        Assert.Equal(
            $"outcome: Converted\r\noutputPath: {EscapedPath(result)}\r\nbytesWritten: 123456789\r\nreason: ?\r\n",
            output.ToString());
        output.Write("tail");
        Assert.EndsWith("tail", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Pre-cancellation writes nothing and preserves the exact token and caller-owned output.</summary>
    [Fact]
    public void PreCancellationLeavesOutputUntouched()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var result = Result(AllRows(), true, "skip");
        using var output = new ModelWriteTextTestWriter();

        var failure =
            Assert.Throws<OperationCanceledException>(() =>
                ModelWriteTextFormatter.Write(output, result, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal("", output.ToString());
        Assert.Equal(0, output.FlushCount);
        Assert.Equal(0, output.DisposeCount);
    }

    /// <summary>
    ///     Cancellation inside a long diagnostic stops bounded character streaming rather than waiting for the whole
    ///     field.
    /// </summary>
    /// <param name="fidelityField">Whether cancellation interrupts a fidelity description instead of the result reason.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationDuringFieldRetainsOnlyTheWrittenPrefix(bool fidelityField)
    {
        using var cancellation = new CancellationTokenSource();
        var diagnostic = new string('x', 4096);
        var report = fidelityField
            ? new ModelFidelityReport([
                    new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
                        "pending", null, "measurement", diagnostic, new ModelFidelityBounds("position", "meters", .5))
                ],
                TestContext.Current.CancellationToken)
            : AllRows();
        var result = Result(report, true, fidelityField ? "skip" : diagnostic);
        using var output = new ModelWriteTextTestWriter();
        var diagnosticCharacters = 0;
        output.OnCharacter = character =>
        {
            if (character == 'x' && ++diagnosticCharacters == 32)
            {
                cancellation.Cancel();
            }
        };

        var failure =
            Assert.Throws<OperationCanceledException>(() =>
                ModelWriteTextFormatter.Write(output, result, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.InRange(diagnosticCharacters, 32, 287);
        Assert.DoesNotContain(fidelityField ? "bound:" : "fidelity:", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, output.DisposeCount);
        output.OnCharacter = null;
        output.Write("tail");
        Assert.EndsWith("tail", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Storage and owner-disposal failures propagate unchanged without changing the completed writer result.</summary>
    [Fact]
    public void OutputAndDisposedWriterFailuresPropagate()
    {
        var result = Result(new ModelFidelityReport([], TestContext.Current.CancellationToken));
        var expected = new IOException("storage stopped");
        using var output = new ModelWriteTextTestWriter { WriteFailure = expected };

        Assert.Same(expected, Assert.Throws<IOException>(() => ModelWriteTextFormatter.Write(output, result,
            TestContext.Current.CancellationToken)));
        Assert.Equal(0, output.DisposeCount);
        output.WriteFailure = null;
        output.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ModelWriteTextFormatter.Write(output, result,
            TestContext.Current.CancellationToken));
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(123456789, result.BytesWritten);
        Assert.Null(result.Reason);
    }

    /// <summary>Invalid arguments are rejected before any borrowed output is written.</summary>
    [Fact]
    public void NullArgumentsDoNotStartOutput()
    {
        var result = Result(new ModelFidelityReport([], TestContext.Current.CancellationToken));
        using var output = new ModelWriteTextTestWriter();
        Assert.Throws<ArgumentNullException>(() =>
            ModelWriteTextFormatter.Write(null!, result, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            ModelWriteTextFormatter.Write(output, null!, TestContext.Current.CancellationToken));
        Assert.Equal("", output.ToString());
    }

    /// <summary>
    ///     Builds one bounded report covering all fidelity classes and explicit unknown evidence with distinct nested
    ///     identities.
    /// </summary>
    /// <returns>Original ordered rows without a live scene or writer dependency.</returns>
    private static ModelFidelityReport AllRows()
    {
        return new ModelFidelityReport(
        [
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "source", ModelFidelityOutcome.Exact,
                "preserved", "Original bytes."),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Mesh, 2), "topology",
                ModelFidelityOutcome.Converted, "triangles", "Lossless triangles."),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.MorphTarget, 3, 4, 5), "shape",
                ModelFidelityOutcome.Approximated, "bounded", "Measured displacement.",
                new ModelFidelityBounds("position", "meters", .5, .125)),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, 6), "alpha",
                ModelFidelityOutcome.Degraded, "over-budget", "Source behavior differs.",
                new ModelFidelityBounds("alpha", "alpha", .5, .75)),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, 7), "events",
                ModelFidelityOutcome.Metadata, "metadata", "Event text retained."),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, 8), "pixels", ModelFidelityOutcome.Dropped,
                "unavailable", "No pixels retained."),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Sampler, 9), "filtering", null, "unmeasured",
                "Measurement pending.", new ModelFidelityBounds("filtering", "ulp", 2))
        ], TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a completed result with a portable absolute path but no filesystem or output side effects.</summary>
    /// <param name="fidelity">The original report.</param>
    /// <param name="skipped">Whether pending evidence is allowed.</param>
    /// <param name="reason">The optional conversion explanation or required skip reason.</param>
    /// <returns>An immutable writer result with an explicit committed-byte count.</returns>
    private static ModelWriteResult Result(ModelFidelityReport fidelity, bool skipped = false, string? reason = null)
    {
        return new ModelWriteResult(skipped ? ModelItemOutcome.Skipped : ModelItemOutcome.Converted,
            Path.Combine(Path.GetTempPath(), "model-write-text", "output.glb"), skipped ? 0 : 123456789, fidelity,
            reason);
    }

    /// <summary>Derives only the platform-dependent expected path escaping without invoking production text formatting.</summary>
    /// <param name="result">The result whose normalized absolute path is already independently constructed.</param>
    /// <returns>The path with doubled literal backslashes; this fixture has no other special pathname characters.</returns>
    private static string EscapedPath(ModelWriteResult result)
    {
        return result.OutputPath.Replace("\\", "\\\\", StringComparison.Ordinal);
    }
}
