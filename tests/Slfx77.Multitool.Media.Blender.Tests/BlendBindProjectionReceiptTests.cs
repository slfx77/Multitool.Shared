// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks actual process-error resolution independently of Blender execution and output publication.</summary>
public sealed class BlendBindProjectionReceiptTests
{
    private const string Schema = "multitool.blender-import/1";

    /// <summary>A correctly sized all-null projection recipe does not require new stdout fields from existing exact exports.</summary>
    [Fact]
    public void NoProjectionsReturnOriginalResolvedReport()
    {
        var plan = BlendAdmission.Plan(BlendTestScenes.Skinned(Matrix4x4.Identity),
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestWriter.Options(),
            TestContext.Current.CancellationToken);
        Assert.Null(Assert.Single(plan.Recipe.BindProjections));
        Assert.Same(plan.Fidelity, Resolve(plan, "ordinary Blender logs, no summary"));
    }

    /// <summary>Already resolved unrelated evidence remains the exact caller-owned report when no bind is projected.</summary>
    [Fact]
    public void SuppliedResolvedReportIsPreservedWithoutReadmission()
    {
        var token = TestContext.Current.CancellationToken;
        var plan = BlendAdmission.Plan(BlendTestScenes.Skinned(Matrix4x4.Identity),
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestWriter.Options(), token);
        var rows = plan.Fidelity.Rows.Reverse().ToArray();
        var original = rows[0];
        rows[0] = new ModelFidelityRow(original.Target, original.FeatureId, original.Outcome, original.ReasonCode,
            original.Description + " Additional completed evidence.", original.Bounds);
        var resolved = new ModelFidelityReport(rows, token);
        var actual =
            BlendBindProjectionReceipt.Resolve(plan, new BlenderRunResult("", "ordinary logs", null), resolved, token);
        Assert.Same(resolved, actual);
        Assert.Same(rows[0], actual.Rows[0]);
        Assert.NotSame(plan.Fidelity, actual);
    }

    /// <summary>Measured bind replacement keeps every unrelated row from the supplied report rather than the initial plan.</summary>
    [Fact]
    public void SuppliedResolvedRowsSurviveProjectedBindReplacement()
    {
        var token = TestContext.Current.CancellationToken;
        var plan = Plan();
        var rows = plan.Fidelity.Rows.ToArray();
        var index = Array.FindIndex(rows, static row => row.ReasonCode != BlendReasonCodes.BindProjected);
        var original = rows[index];
        var replacement = new ModelFidelityRow(original.Target, original.FeatureId, original.Outcome,
            original.ReasonCode,
            original.Description + " Retained completed evidence.", original.Bounds);
        rows[index] = replacement;
        var resolved = new ModelFidelityReport(rows, token);
        var run = new BlenderRunResult("", Summary(Record(0, .0001) + "," + Record(2, .0002)), null);
        var actual = BlendBindProjectionReceipt.Resolve(plan, run, resolved, token);
        Assert.Same(replacement, actual.Rows[index]);
        for (var row = 0; row < rows.Length; row++)
        {
            if (rows[row].ReasonCode != BlendReasonCodes.BindProjected)
            {
                Assert.Same(rows[row], actual.Rows[row]);
            }
        }

        Assert.Same(original, plan.Fidelity.Rows[index]);
        Assert.Equal(.0001, Assert.Single(actual.Rows, static row =>
                row.Target.Kind == SceneElementKind.Skin && row.Target.Index == 0 && row.FeatureId == "bind").Bounds!
            .ObservedError);
    }

    /// <summary>A supplied report cannot add targets, remove identities or retain unresolved rows.</summary>
    /// <param name="fault">An independent resolved-report contract violation.</param>
    [Theory]
    [InlineData("target")]
    [InlineData("feature")]
    [InlineData("missing")]
    [InlineData("pending")]
    public void SuppliedReportPreservesPlannedTargetAndIdentityValidation(string fault)
    {
        var token = TestContext.Current.CancellationToken;
        var plan = Plan();
        var rows = plan.Fidelity.Rows.ToList();
        var original = rows[0];
        if (fault == "missing")
        {
            rows.RemoveAt(0);
        }
        else
        {
            rows[0] = new ModelFidelityRow(
                fault == "target"
                    ? new SceneElementRef(SceneElementKind.Node, plan.Document.Nodes.Count)
                    : original.Target,
                fault == "feature" ? "unexpected-feature" : original.FeatureId,
                fault == "pending" ? null : original.Outcome, original.ReasonCode, original.Description,
                original.Bounds);
        }

        var report = new ModelFidelityReport(rows, token);
        Assert.Throws<InvalidDataException>(() => BlendBindProjectionReceipt.Resolve(plan,
            new BlenderRunResult("", Summary(Record(0, 0) + "," + Record(2, 0)), null), report, token));
    }

    /// <summary>
    ///     Only projected rows receive actual scaled-meter evidence; row order, reasons and the original plan remain
    ///     unchanged.
    /// </summary>
    /// <param name="scale">The output scale applied to the admitted meter budget.</param>
    [Theory]
    [InlineData(1d)]
    [InlineData(2d)]
    public void ActualErrorsReplaceAnalyticEstimatesWithoutMutatingPlan(double scale)
    {
        var plan = Plan(scale);
        var firstError = .0001 * scale;
        var secondError = .0004 * scale;
        var original = plan.Fidelity.Rows.ToArray();
        var output = "Blender 4.5\n{\"unrelated\":true}\n" +
                     Summary(Record(2, secondError) + "," + Record(0, firstError)) + "\nBlender quit\n";
        var result = Resolve(plan, output);
        Assert.NotSame(plan.Fidelity, result);
        Assert.Equal(original.Length, result.Rows.Count);
        for (var index = 0; index < original.Length; index++)
        {
            var before = original[index];
            var after = result.Rows[index];
            Assert.Same(before, plan.Fidelity.Rows[index]);
            Assert.Equal(before.Target, after.Target);
            Assert.Equal(before.FeatureId, after.FeatureId);
            Assert.Equal(before.Outcome, after.Outcome);
            Assert.Equal(before.ReasonCode, after.ReasonCode);
            if (before.ReasonCode != BlendReasonCodes.BindProjected)
            {
                Assert.Same(before, after);
                continue;
            }

            var expected = before.Target.Index == 0 ? firstError : secondError;
            Assert.Equal(expected, after.Bounds!.ObservedError);
            Assert.NotEqual(before.Bounds!.ObservedError, after.Bounds.ObservedError);
            Assert.Equal(BlendFidelityBounds.PositionMaximumMeters * scale, after.Bounds.MaximumError);
            Assert.Equal("position", after.Bounds.Domain);
            Assert.Equal("m", after.Bounds.Unit);
            Assert.Contains("static dependency-graph world positions", after.Description, StringComparison.Ordinal);
            Assert.Contains("measured output error", after.Description, StringComparison.Ordinal);
        }
    }

    /// <summary>The exact admitted budget is inclusive and never replaced by the smaller analytic estimate.</summary>
    [Fact]
    public void ActualMeasurementMayExceedEstimateWithinAdmittedBudget()
    {
        var plan = Plan();
        var maximum = plan.Recipe.BindProjections[0]!.MaximumAllowedErrorMeters;
        Assert.True(plan.Recipe.BindProjections[0]!.MaximumErrorMeters < maximum);
        var result = Resolve(plan, Summary(Record(0, maximum) + "," + Record(2, 0)));
        Assert.Equal(maximum, Assert.Single(result.Rows, row =>
            row.Target == new SceneElementRef(SceneElementKind.Skin, 0) &&
            row.FeatureId == "bind").Bounds!.ObservedError);
    }

    /// <summary>Log scanning requires exactly one supported, complete summary within the runner's retained text allowance.</summary>
    /// <param name="fault">The independent summary failure to inject around otherwise valid error records.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("revision")]
    [InlineData("duplicate-summary")]
    [InlineData("missing-errors")]
    [InlineData("null-errors")]
    [InlineData("duplicate-errors")]
    [InlineData("duplicate-schema")]
    [InlineData("malformed")]
    [InlineData("truncated")]
    [InlineData("oversized")]
    [InlineData("deep")]
    public void InvalidSummaryRejectsReceipt(string fault)
    {
        var records = Record(0, .0001) + "," + Record(2, .0001);
        var valid = Summary(records);
        var output = fault switch
        {
            "missing" => "Blender finished without a receipt",
            "revision" => valid.Replace(Schema, "multitool.blender-import/2", StringComparison.Ordinal),
            "duplicate-summary" => valid + "\n" + valid,
            "missing-errors" => "{\"schema\":\"" + Schema + "\"}",
            "null-errors" => "{\"schema\":\"" + Schema + "\",\"bindProjectionErrors\":null}",
            "duplicate-errors" => valid[..^1] + ",\"bindProjectionErrors\":[" + records + "]}",
            "duplicate-schema" => valid[..^1] + ",\"schema\":\"" + Schema + "\"}",
            "malformed" => "{\"schema\":\"" + Schema + "\",wrong}",
            "truncated" => valid[..^1],
            "oversized" => new string(' ', BlenderRun.MaximumStandardOutputBytes) + valid,
            "deep" => valid[..^1] + ",\"extra\":" + new string('[', 17) + "0" + new string(']', 17) + "}",
            _ => throw new ArgumentOutOfRangeException(nameof(fault))
        };
        Assert.Throws<InvalidDataException>(() => Resolve(Plan(), output));
    }

    /// <summary>Errors identify exact projected skins once, with finite nonnegative numeric meter values inside budget.</summary>
    /// <param name="record">An invalid first record; the valid skin-two record remains present.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"skinIndex\":-1,\"maximumErrorMeters\":0}")]
    [InlineData("{\"skinIndex\":1,\"maximumErrorMeters\":0}")]
    [InlineData("{\"skinIndex\":99,\"maximumErrorMeters\":0}")]
    [InlineData("{\"skinIndex\":\"0\",\"maximumErrorMeters\":0}")]
    [InlineData("{\"skinIndex\":0.5,\"maximumErrorMeters\":0}")]
    [InlineData("{\"skinIndex\":0,\"maximumErrorMeters\":-0.0001}")]
    [InlineData("{\"skinIndex\":0,\"maximumErrorMeters\":0.000501}")]
    [InlineData("{\"skinIndex\":0,\"maximumErrorMeters\":1e999}")]
    [InlineData("{\"skinIndex\":0,\"maximumErrorMeters\":NaN}")]
    [InlineData("{\"skinIndex\":0,\"maximumErrorMeters\":\"0\"}")]
    [InlineData("{\"skinIndex\":0,\"maximumErrorMeters\":null}")]
    [InlineData("{\"skinIndex\":0,\"skinIndex\":0,\"maximumErrorMeters\":0}")]
    [InlineData("{\"skinIndex\":0,\"maximumErrorMeters\":0,\"maximumErrorMeters\":0}")]
    public void InvalidErrorRecordRejectsReceipt(string record)
    {
        Assert.Throws<InvalidDataException>(() => Resolve(Plan(), Summary(record + "," + Record(2, 0))));
    }

    /// <summary>Missing or repeated records cannot be mistaken for a complete per-skin validation.</summary>
    [Fact]
    public void EveryProjectedSkinMustBeReportedExactlyOnce()
    {
        var plan = Plan();
        Assert.Throws<InvalidDataException>(() => Resolve(plan, Summary("")));
        Assert.Throws<InvalidDataException>(() => Resolve(plan, Summary(Record(0, 0))));
        Assert.Throws<InvalidDataException>(() =>
            Resolve(plan, Summary(Record(0, 0) + "," + Record(0, 0) + "," + Record(2, 0))));
    }

    /// <summary>Runtime evidence cannot repair a missing, renamed, nonapproximated or differently bounded planned bind row.</summary>
    /// <param name="fault">The inconsistent row field.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("feature")]
    [InlineData("reason")]
    [InlineData("outcome")]
    [InlineData("domain")]
    [InlineData("budget")]
    [InlineData("analytic")]
    public void InvalidCorrespondingPlanRowRejectsReceipt(string fault)
    {
        var plan = Plan();
        var rows = plan.Fidelity.Rows.ToList();
        var index = rows.FindIndex(row =>
            row.Target == new SceneElementRef(SceneElementKind.Skin, 0) && row.FeatureId == "bind");
        var row = rows[index];
        if (fault == "missing")
        {
            rows.RemoveAt(index);
        }
        else
        {
            rows[index] = new ModelFidelityRow(row.Target, fault == "feature" ? "other" : row.FeatureId,
                fault == "outcome" ? ModelFidelityOutcome.Converted : row.Outcome,
                fault == "reason" ? BlendReasonCodes.BindHelperEmpty : row.ReasonCode, row.Description,
                new ModelFidelityBounds(fault == "domain" ? "angle" : "position", "m",
                    fault == "budget" ? .001 : row.Bounds!.MaximumError,
                    fault == "analytic" ? .0004 : row.Bounds!.ObservedError));
        }

        var changed = new BlendWritePlan(plan.Document, plan.BlendEnvironment, plan.Options,
            new ModelFidelityReport(rows, TestContext.Current.CancellationToken), plan.Recipe,
            TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() => Resolve(changed, Summary(Record(0, 0) + "," + Record(2, 0))));
    }

    /// <summary>Truncated projection vectors and erased projection decisions cannot bypass output measurements.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StaleProjectionRecipeRejectsReceipt(bool erased)
    {
        var plan = Plan();
        var original = plan.Recipe;
        var recipe = new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials,
            erased ? new BlendBindProjection?[plan.Document.Skins.Count] : []);
        var stale = new BlendWritePlan(plan.Document, plan.BlendEnvironment, plan.Options, plan.Fidelity, recipe,
            TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() => Resolve(stale, Summary(Record(0, 0) + "," + Record(2, 0))));
    }

    /// <summary>A canceled resolver never publishes even when the receipt would otherwise be valid.</summary>
    [Fact]
    public void CancellationPrecedesReceiptResolution()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => BlendBindProjectionReceipt.Resolve(Plan(),
            new BlenderRunResult("", Summary(Record(0, 0) + "," + Record(2, 0)), null), canceled.Token));
    }

    /// <summary>
    ///     Plans two near-rigid static skins through production admission, with an unprojected skin between their
    ///     indices.
    /// </summary>
    private static BlendWritePlan Plan(double scale = 1)
    {
        var nearRigid = Matrix4x4.CreateScale(1.000001f);
        var influences = new SceneSkinInfluences(1, [0, 0, 0], [1f, 1f, 1f]);
        var source = BlendTestDocuments.Single(
            new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2], skinInfluences: influences),
            nodes:
            [
                new SceneNode("first", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("first joint", Matrix4x4.Identity),
                new SceneNode("second", Matrix4x4.Identity, meshIndex: 0, skinIndex: 2),
                new SceneNode("second joint", Matrix4x4.Identity)
            ],
            skins:
            [
                new SceneSkin("first", [1], [nearRigid]), new SceneSkin("rigid", [1], [Matrix4x4.Identity]),
                new SceneSkin("second", [3], [nearRigid])
            ], units: BlendTestScenes.NifUnits, basis: BlendTestScenes.ZUp);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        var plan = BlendAdmission.Plan(source, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestWriter.Options(scale),
            TestContext.Current.CancellationToken);
        Assert.Equal(3, plan.Recipe.BindProjections.Count);
        Assert.NotNull(plan.Recipe.BindProjections[0]);
        Assert.Null(plan.Recipe.BindProjections[1]);
        Assert.NotNull(plan.Recipe.BindProjections[2]);
        return plan;
    }

    /// <summary>Resolves a synthetic stdout receipt without starting Blender or touching output files.</summary>
    private static ModelFidelityReport Resolve(BlendWritePlan plan, string output)
    {
        return BlendBindProjectionReceipt.Resolve(plan, new BlenderRunResult("", output, null),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Builds the additive one-line schema around caller-supplied record JSON.</summary>
    private static string Summary(string records)
    {
        return "{\"schema\":\"" + Schema + "\",\"bindProjectionErrors\":[" + records + "]}";
    }

    /// <summary>Formats one exact skin identity and meter measurement independently of current UI culture.</summary>
    private static string Record(int skin, double error)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"{{\"skinIndex\":{skin},\"maximumErrorMeters\":{error:R}}}");
    }
}
