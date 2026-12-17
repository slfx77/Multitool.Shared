// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Operations;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that package text remains line-safe, borrowed and explicit about unverified Blender output.</summary>
public sealed class ModelPackageTextFormatterTests
{
    /// <summary>
    ///     Published bytes, pending plan rows and cleanup failures remain independent, without claiming rendered
    ///     fidelity.
    /// </summary>
    [Fact]
    public async Task TextReportsPackageEvidenceAndEscapesCleanupWhileLeavingOutputOpen()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
        var fidelity = new ModelFidelityReport(
            [
                new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "fixture/import", null,
                    "import-pending", "Blender import remains unverified.")
            ],
            TestContext.Current.CancellationToken);
        var result = new ModelPackageResult(input, ModelItemOutcome.Converted, Path.Combine(tree.Root, "output.zip"),
            123, fidelity, cleanupFailure: "retirement failed\ninjected: value");
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        ModelPackageTextFormatter.Write(output, result, TestContext.Current.CancellationToken);
        var text = output.ToString();
        output.Write("still open");

        Assert.Contains("outcome: Converted", text, StringComparison.Ordinal);
        Assert.Contains("bytesWritten: 123", text, StringComparison.Ordinal);
        Assert.Contains("evidence: Blender package only; Blender was not run.", text, StringComparison.Ordinal);
        Assert.Contains("plannedFidelity:", text, StringComparison.Ordinal);
        Assert.Contains("pending 1", text, StringComparison.Ordinal);
        Assert.Contains("cleanupFailure: retirement failed\\ninjected: value", text, StringComparison.Ordinal);
        Assert.Contains("exitCode: 1", text, StringComparison.Ordinal);
        Assert.EndsWith("still open", output.ToString(), StringComparison.Ordinal);
        Assert.Empty(source.Opened);
    }

    /// <summary>Pre-canceled formatting writes no partial header or source identity.</summary>
    [Fact]
    public async Task PreCanceledFormattingLeavesOutputEmpty()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
        var result = new ModelPackageResult(input, ModelItemOutcome.Skipped, Path.Combine(tree.Root, "output.zip"));
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() =>
            ModelPackageTextFormatter.Write(output, result, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Empty(output.ToString());
    }
}
