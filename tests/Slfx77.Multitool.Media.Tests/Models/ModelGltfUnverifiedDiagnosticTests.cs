// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks the internal unverified diagnostic labels directly, without a writer, limit change or output file.</summary>
public sealed class ModelGltfUnverifiedDiagnosticTests
{
    private const string Refusal =
        "Native animation geometry exceeds its allowance with no absent native sample on a noninvariant candidate; further native resampling is unavailable.";

    private const string Statement =
        "GLB proof refused at clip 0, t=0.0016666668 s, bound 0.0005437378413307881 > 0.0005: \"" + Refusal + "\"";

    private const double DeclinedPosition = 0.0005437378413307881;
    private const double DeclinedNormal = 0.004995588316313804;
    private const double DeclinedLength = 0.00021200427765033505;
    private const float RefusedSeconds = 0.0016666668f;

    private static readonly string[] Features =
    [
        "transform/granny2-animated-position", "transform/granny2-animated-normal",
        "transform/granny2-animated-normal-length"
    ];

    private static readonly string[] Reasons =
    [
        ModelGltfUnverifiedDiagnostic.PositionReason, ModelGltfUnverifiedDiagnostic.NormalReason,
        ModelGltfUnverifiedDiagnostic.LengthReason
    ];

    /// <summary>The refused clip's three planned rows quote the refusal and its snapshot without a passing bound.</summary>
    [Fact]
    public void ClipRowsQuoteTheRefusalWithoutAPassingBound()
    {
        var rows = ModelGltfUnverifiedDiagnostic.ClipRows(0, Failure(DeclinedPosition, DeclinedNormal), 1);

        Assert.NotNull(rows);
        Assert.Equal(Features, rows.Select(static row => row.FeatureId));
        Assert.Equal(Reasons, rows.Select(static row => row.ReasonCode));
        Assert.All(rows, static row =>
        {
            Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.StartsWith(ModelGltfUnverifiedDiagnostic.Prefix + ". " + Statement +
                              " Refused admission point: window [0.0016666668, 0.0016666668] s, node 42, primitive 0, vertex 155, stage geometry; visited-vertex count 1 across all attempts.",
                row.Description, StringComparison.Ordinal);
            Assert.Contains("output position 0.0005437378413307881 (limit 0.0005 output-coordinate units)",
                row.Description, StringComparison.Ordinal);
            Assert.Contains("normal direction 0.004995588316313804 degrees (limit 0.1 degrees)", row.Description,
                StringComparison.Ordinal);
            Assert.Contains("raw normal length change 0.00021200427765033505 (declared maximum 0)", row.Description,
                StringComparison.Ordinal);
            Assert.Contains(
                "Later windows were not measured; no complete-clip bound exists. Channels are the unrefined admission candidate (4 requested native keys not applied).",
                row.Description, StringComparison.Ordinal);
            Assert.Equal(Statement, ModelGltfUnverifiedDiagnostic.Statement(row));
            Assert.True(ModelGltfUnverifiedDiagnostic.IsUnverified(row));
            Assert.False(row.Bounds!.IsWithinLimit);
        });
        Assert.Equal(.0005, rows[0].Bounds!.MaximumError);
        Assert.Equal(DeclinedPosition, rows[0].Bounds!.ObservedError);
        Assert.Equal("output-coordinate units", rows[0].Bounds!.Unit);
        Assert.Equal(.1, rows[1].Bounds!.MaximumError);
        Assert.Null(rows[1].Bounds!.ObservedError);
        Assert.Equal(0d, rows[2].Bounds!.MaximumError);
        Assert.Null(rows[2].Bounds!.ObservedError);
    }

    /// <summary>A position value at or below the scaled limit, or a nonfinite one, is never recorded as an observed bound.</summary>
    /// <param name="position">The declined visited-prefix position value.</param>
    /// <param name="scale">The output scale applied to the fixed allowance.</param>
    [Theory]
    [InlineData(.0005, 1d)]
    [InlineData(.0004, 1d)]
    [InlineData(DeclinedPosition, 2d)]
    [InlineData(double.PositiveInfinity, 1d)]
    [InlineData(double.NaN, 1d)]
    public void PositionRowOmitsAnyObservedValueThatIsNotAboveTheLimit(double position, double scale)
    {
        var rows = ModelGltfUnverifiedDiagnostic.ClipRows(0, Failure(position, .2), scale);

        Assert.NotNull(rows);
        Assert.Equal(.0005 * scale, rows[0].Bounds!.MaximumError);
        Assert.All(rows, static row =>
        {
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Null(row.Bounds!.ObservedError);
            Assert.False(row.Bounds.IsWithinLimit);
        });
        Assert.Contains(", no visited-vertex position bound above ", rows[0].Description, StringComparison.Ordinal);
        Assert.Contains("No observed value is recorded", rows[0].Description, StringComparison.Ordinal);
    }

    /// <summary>A refusal before any window and without a snapshot still yields labelled rows recording nothing as measured.</summary>
    [Fact]
    public void RefusalWithoutSnapshotStatesWhatWasNotRecorded()
    {
        const string partition = "Native geometry partition exceeds 1,048,576 emitted-key visits.";

        var rows = ModelGltfUnverifiedDiagnostic.ClipRows(3, new NotSupportedException(partition), 1);

        Assert.NotNull(rows);
        Assert.All(rows, static row =>
        {
            Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 3), row.Target);
            Assert.Equal(
                "GLB proof refused at clip 3, no admission window, no visited-vertex position bound above 0.0005: \"" +
                partition + "\"", ModelGltfUnverifiedDiagnostic.Statement(row));
            Assert.Contains(
                "window none, node not recorded, primitive not recorded, vertex not recorded, stage not recorded",
                row.Description, StringComparison.Ordinal);
            Assert.Contains("its refinement counters were not recorded", row.Description, StringComparison.Ordinal);
            Assert.Null(row.Bounds!.ObservedError);
        });
    }

    /// <summary>A refusal that cannot be quoted whole within the row text limit is left to propagate unchanged.</summary>
    [Fact]
    public void UnquotableRefusalYieldsNoRows()
    {
        Assert.Null(ModelGltfUnverifiedDiagnostic.ClipRows(0, new NotSupportedException(new string('x', 8192)), 1));
    }

    /// <summary>A refusal that itself contains the details marker is still recovered whole.</summary>
    [Fact]
    public void RefusalContainingTheDetailsMarkerIsQuotedWhole()
    {
        const string refusal = "Refusal text with Refused admission point: inside it.";

        var rows = ModelGltfUnverifiedDiagnostic.ClipRows(0, Failure(DeclinedPosition, DeclinedNormal, refusal), 1);

        Assert.NotNull(rows);
        Assert.All(rows, static row => Assert.EndsWith("\"" + refusal + "\"",
            ModelGltfUnverifiedDiagnostic.Statement(row), StringComparison.Ordinal));
    }

    /// <summary>The label keeps every other row's identity, outcome, reason and bound bits and appends the refusal.</summary>
    [Fact]
    public void LabelAppendsTheRefusalAndKeepsEveryOtherRowsBits()
    {
        var token = TestContext.Current.CancellationToken;
        var unverified = ModelGltfUnverifiedDiagnostic.ClipRows(0, Failure(DeclinedPosition, DeclinedNormal), 1)!;
        var report = new ModelFidelityReport([StaticRow(), .. unverified, BlendRow()], token);

        var labelled = ModelGltfUnverifiedDiagnostic.Label(report, token);

        Assert.NotSame(report, labelled);
        Assert.Equal(report.Rows.Count, labelled.Rows.Count);
        Assert.Equal(0, labelled.PendingCount);
        for (var index = 0; index < report.Rows.Count; index++)
        {
            var original = report.Rows[index];
            var actual = labelled.Rows[index];
            Assert.Equal(original.Target, actual.Target);
            Assert.Equal(original.FeatureId, actual.FeatureId);
            Assert.Equal(original.Outcome, actual.Outcome);
            Assert.Equal(original.ReasonCode, actual.ReasonCode);
            Assert.Same(original.Bounds, actual.Bounds);
            if (ModelGltfUnverifiedDiagnostic.IsUnverified(original))
            {
                Assert.Same(original, actual);
            }
            else
            {
                Assert.Equal(original.Description + " [UNVERIFIED DIAGNOSTIC OUTPUT: " + Statement + "]",
                    actual.Description);
            }
        }
    }

    /// <summary>Product reports, including product reason codes that end in "-unverified", are never labelled.</summary>
    [Fact]
    public void ReportsWithoutSeamRowsAreNotLabelled()
    {
        var token = TestContext.Current.CancellationToken;
        var report = new ModelFidelityReport([StaticRow(), BlendRow()], token);

        Assert.Same(report, ModelGltfUnverifiedDiagnostic.Label(report, token));
        Assert.Null(ModelGltfUnverifiedDiagnostic.Reason(report, token));
        Assert.All(report.Rows, static row => Assert.False(ModelGltfUnverifiedDiagnostic.IsUnverified(row)));
        Assert.All(report.Rows, static row => Assert.Null(ModelGltfUnverifiedDiagnostic.Statement(row)));
        Assert.Throws<ArgumentException>(() =>
            ModelGltfUnverifiedDiagnostic.Stamp(ModelRoot.CreateModel(), report, token));
    }

    /// <summary>A row that cannot carry the whole label refuses the labelled report instead of leaving it unlabelled.</summary>
    [Fact]
    public void LabelThatDoesNotFitIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var unverified = ModelGltfUnverifiedDiagnostic.ClipRows(0, Failure(DeclinedPosition, DeclinedNormal), 1)!;
        var full = new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "full",
            ModelFidelityOutcome.Converted, "test.full", new string('d', 8182));

        Assert.Throws<InvalidDataException>(() =>
            ModelGltfUnverifiedDiagnostic.Label(new ModelFidelityReport([full, .. unverified], token), token));
    }

    /// <summary>The asset label states verified false with every unverified row and its exact numbers.</summary>
    [Fact]
    public void StampMarksTheAssetUnverifiedWithExactNumbers()
    {
        var token = TestContext.Current.CancellationToken;
        var unverified = ModelGltfUnverifiedDiagnostic.ClipRows(0, Failure(DeclinedPosition, DeclinedNormal), 1)!;
        var report = ModelGltfUnverifiedDiagnostic.Label(new ModelFidelityReport([StaticRow(), .. unverified], token),
            token);
        var model = ModelRoot.CreateModel();

        ModelGltfUnverifiedDiagnostic.Stamp(model, report, token);

        var label = JsonNode.Parse(model.Asset.Extras.ToJsonString())![ModelGltfUnverifiedDiagnostic.ExtrasName]!;
        Assert.False(label["verified"]!.GetValue<bool>());
        Assert.False(label["productOutput"]!.GetValue<bool>());
        Assert.Equal("glb", label["writer"]!.GetValue<string>());
        Assert.Equal(ModelGltfUnverifiedDiagnostic.Reason(report, token), label["statement"]!.GetValue<string>());
        var rows = label["rows"]!.AsArray();
        Assert.Equal(unverified.Count, rows.Count);
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index]!;
            var expected = unverified[index];
            Assert.Equal("Animation", row["target"]!["kind"]!.GetValue<string>());
            Assert.Equal(0, row["target"]!["index"]!.GetValue<int>());
            Assert.Null(row["target"]!["primitiveIndex"]);
            Assert.Equal(expected.FeatureId, row["featureId"]!.GetValue<string>());
            Assert.Equal("Degraded", row["outcome"]!.GetValue<string>());
            Assert.Equal(expected.ReasonCode, row["reasonCode"]!.GetValue<string>());
            Assert.Equal(expected.Description, row["description"]!.GetValue<string>());
            Assert.Equal(expected.Bounds!.Domain, row["domain"]!.GetValue<string>());
            Assert.Equal(expected.Bounds.Unit, row["unit"]!.GetValue<string>());
            Assert.Equal(expected.Bounds.MaximumError, row["maximumError"]!.GetValue<double>());
        }

        Assert.Equal(DeclinedPosition, rows[0]!["observedError"]!.GetValue<double>());
        Assert.Null(rows[1]!["observedError"]);
        Assert.Null(rows[2]!["observedError"]);
        Assert.Throws<InvalidDataException>(() => ModelGltfUnverifiedDiagnostic.Stamp(model, report, token));
    }

    /// <summary>The writer reason labels the output unverified and states the refusal word for word.</summary>
    [Fact]
    public void ReasonQuotesTheRefusalWordForWord()
    {
        var token = TestContext.Current.CancellationToken;
        var unverified = ModelGltfUnverifiedDiagnostic.ClipRows(0, Failure(DeclinedPosition, DeclinedNormal), 1)!;
        var report = ModelGltfUnverifiedDiagnostic.Label(new ModelFidelityReport([StaticRow(), .. unverified], token),
            token);

        Assert.Equal("UNVERIFIED DIAGNOSTIC OUTPUT: internal test seam output, not a product conversion. " + Statement +
                     " No complete-clip bound exists for any refused clip; those published channels are unverified.",
            ModelGltfUnverifiedDiagnostic.Reason(report, token));
    }

    /// <summary>Reproduces the Reporter's refused admission snapshot through the real progress owner.</summary>
    /// <param name="position">The declined visited-prefix position value.</param>
    /// <param name="normal">The declined visited-prefix direction value in degrees.</param>
    /// <param name="message">The refusal text.</param>
    /// <returns>A refusal carrying the attached snapshot, as the conversion seam receives it.</returns>
    private static NotSupportedException Failure(double position, double normal, string message = Refusal)
    {
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(0, 0, 0, 0));
        for (var key = 0; key < 4; key++)
        {
            progress.RequestedKey();
        }

        progress.Begin(0, (RefusedSeconds, RefusedSeconds), 0);
        progress.SetStage("geometry");
        progress.LocateNode(42);
        progress.LocatePrimitive(0);
        progress.VisitVertex(155);
        progress.Declined(position, normal, DeclinedLength);
        var failure = new NotSupportedException(message);
        progress.Attach(failure);
        return failure;
    }

    /// <summary>A completed product rest row whose bound is within its limit.</summary>
    private static ModelFidelityRow StaticRow()
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
            "transform/granny2-static-position", ModelFidelityOutcome.Approximated, "granny2.static-position",
            "Static rest proof.", new ModelFidelityBounds("complete rest output-position displacement",
                "output-coordinate units", .0005, .0001));
    }

    /// <summary>A product row whose reason code also ends in "-unverified" although the seam did not create it.</summary>
    private static ModelFidelityRow BlendRow()
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, 0),
            "material/alpha", ModelFidelityOutcome.Degraded, "material.blend-rendering-unverified",
            "Product blend row.");
    }
}
