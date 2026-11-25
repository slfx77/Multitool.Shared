// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks the export/blender-runtime row: planned from the located Blender, then stating the version and build
///     the import reported. Any Blender at or above 5.0 is accepted, so the row states the runtime and never refuses.
/// </summary>
public sealed class BlendRuntimeStatementTests
{
    private const string Summary =
        "{\"schema\":\"multitool.blender-import/1\",\"output\":\"runtime.blend\",\"blender\":\"5.3.0\"," +
        "\"blenderVersion\":[5,3,0],\"buildHash\":\"02f0899d78e3\",\"packageVersion\":2,\"nodes\":1}";

    /// <summary>The plan names the located metadata version, the minimum and the planned-arithmetic scope.</summary>
    [Fact]
    public void PlanStatesTheLocatedBlenderAndTheMinimum()
    {
        using var tree = new BlendTestTree();
        var plan = BlendTestDocuments.Plan(BlendTestDocuments.Single(), Located(tree, new Version(5, 3, 0, 0)));
        var row = Runtime(plan.Fidelity);
        Assert.Equal(SceneElementKind.Document, row.Target.Kind);
        Assert.Null(row.Target.Index);
        Assert.Equal((ModelFidelityOutcome.Metadata, BlendRuntimeStatement.LocatedReason),
            (row.Outcome!.Value, row.ReasonCode));
        Assert.Null(row.Bounds);
        Assert.StartsWith("Blender 5.3.0.0 is located (file metadata", row.Description, StringComparison.Ordinal);
        Assert.Contains("Any Blender 5.0 or newer is accepted", row.Description, StringComparison.Ordinal);
        Assert.Contains("describe the planned arithmetic", row.Description, StringComparison.Ordinal);
    }

    /// <summary>A plan without a located Blender still states the runtime rule, so inspection reports carry it.</summary>
    [Fact]
    public void UnlocatedPlanStatesTheMinimum()
    {
        var plan = BlendTestDocuments.Plan(BlendTestDocuments.Single(), BlendTestDocuments.UnlocatedEnvironment());
        var row = Runtime(plan.Fidelity);
        Assert.Equal((ModelFidelityOutcome.Metadata, BlendRuntimeStatement.NotLocatedReason),
            (row.Outcome!.Value, row.ReasonCode));
        Assert.Contains("needs Blender 5.0 or newer", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A 5.3 candidate writes; the planned row keeps its identity and states the version and build the import
    ///     reported, and that 5.3 is not one of the measured 5.1.1 images.
    /// </summary>
    [Fact]
    public async Task WriteStatesTheVersionAndBuildTheImportReported()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var registry = new ModelWriterRegistry([Writer(tree, "Read prefs: none\n" + Summary + "\n")]);
        var plan = registry.Plan(BlendTestDocuments.Single(), Located(tree, new Version(5, 3, 0, 0)),
            BlendTestDocuments.Options(), token);
        var output = Path.Combine(tree.OutputDirectory, "runtime.blend");

        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
        var planned = Runtime(plan.Fidelity);
        var written = Runtime(result.Fidelity);
        Assert.Equal(planned.Target, written.Target);
        Assert.Equal(BlendRuntimeStatement.LocatedReason, planned.ReasonCode);
        Assert.Equal((ModelFidelityOutcome.Metadata, BlendRuntimeStatement.ReportedReason),
            (written.Outcome!.Value, written.ReasonCode));
        Assert.Null(written.Bounds);
        Assert.StartsWith("Blender 5.3.0 (build 02f0899d78e3) wrote this file", written.Description,
            StringComparison.Ordinal);
        Assert.Contains("It is not one of the measured 5.1.1 images.", written.Description, StringComparison.Ordinal);
        Assert.Contains("describe the planned arithmetic", written.Description, StringComparison.Ordinal);
    }

    /// <summary>A run whose stdout holds no single well-formed summary keeps the planned row unchanged.</summary>
    [Fact]
    public async Task WriteWithoutASummaryKeepsThePlannedRow()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var writer = Writer(tree, "");
        var plan = writer.Plan(BlendTestDocuments.Single(), Located(tree, new Version(5, 3, 0, 0)),
            BlendTestDocuments.Options(), token);
        var result = await writer.WriteAsync(
            new ModelWriteRequest(plan, Path.Combine(tree.OutputDirectory, "unreported.blend")), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(Runtime(plan.Fidelity), Runtime(result.Fidelity));
    }

    /// <summary>The summary line is found among ordinary logs; its version and build are read exactly.</summary>
    [Fact]
    public void SummaryAmongLogsStatesItsRuntime()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(new BlendRuntimeIdentity(new Version(5, 3, 0), "02f0899d78e3"),
            BlendRuntimeStatement.ReadSummary("Blender 5.3.0 (hash 02f0899d78e3)\n{\"other\":1}\n" + Summary + "\r\n",
                token));
        Assert.Equal("Blender 5.1.1 (build b70da489d7f4)", BlendRuntimeStatement.ReadSummary(
            Summary.Replace("[5,3,0]", "[5,1,1]", StringComparison.Ordinal)
                .Replace("02f0899d78e3", "b70da489d7f4", StringComparison.Ordinal), token)!.ToString());
    }

    /// <summary>Absent, repeated or malformed summaries state nothing, so the planned row stays.</summary>
    /// <param name="output">The run's stdout.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"schema\":\"multitool.blender-import/1\",\"blenderVersion\":[5,3,0]}")]
    [InlineData("{\"schema\":\"multitool.blender-import/1\",\"blenderVersion\":[5,3],\"buildHash\":\"abc\"}")]
    [InlineData("{\"schema\":\"multitool.blender-import/1\",\"blenderVersion\":[5,3,0],\"buildHash\":\"a b\"}")]
    [InlineData("{\"schema\":\"multitool.blender-import/1\",\"blenderVersion\":[5,3,0],\"buildHash\":\"abc\"," +
                "\"buildHash\":\"abc\"}")]
    [InlineData("{\"schema\":\"multitool.blender-import/1\",\"blenderVersion\":[5,3,0],\"buildHash\":\"abc\"}\n" +
                "{\"schema\":\"multitool.blender-import/1\",\"blenderVersion\":[5,3,0],\"buildHash\":\"abc\"}")]
    public void UnusableSummaryKeepsThePlannedRow(string output)
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Null(BlendRuntimeStatement.ReadSummary(output, token));
        var report = new ModelFidelityReport([BlendRuntimeStatement.Planned(BlendTestDocuments.UnlocatedEnvironment())],
            token);
        Assert.Same(report, BlendRuntimeStatement.Resolve(report, new BlenderRunResult("", output, null), null, token));
    }

    /// <summary>The measured version and build are named as such; the executable bytes were not compared.</summary>
    [Fact]
    public void MeasuredVersionAndBuildAreNamedWithoutClaimingTheImage()
    {
        var description = BlendRuntimeStatement.Describe(
            new BlendRuntimeIdentity(new Version(5, 1, 1), "b70da489d7f4"), null);
        Assert.StartsWith("Blender 5.1.1 (build b70da489d7f4) wrote this file", description, StringComparison.Ordinal);
        Assert.Contains("those of the measured 5.1.1 images; its executable was not compared", description,
            StringComparison.Ordinal);
        Assert.Contains("It is not one of the measured 5.1.1 images.",
            BlendRuntimeStatement.Describe(new BlendRuntimeIdentity(new Version(5, 1, 1), "0123456789ab"), null),
            StringComparison.Ordinal);
    }

    /// <summary>The single runtime row of a report.</summary>
    private static ModelFidelityRow Runtime(ModelFidelityReport report)
    {
        return Assert.Single(report.Rows, static row => row.FeatureId == BlendRuntimeStatement.Feature);
    }

    /// <summary>An environment whose executable is an inert fixture reporting the given metadata version.</summary>
    private static BlendWriterEnvironment Located(BlendTestTree tree, Version version)
    {
        return new BlendWriterEnvironment(BlendWriterOptions.Parse(new Dictionary<string, string>()),
            new ExternalToolLocation(tree.CreateExecutable("runtime-" + version), ExternalToolSource.Explicit,
                new ExternalToolVersionResult(version, ExternalToolVersionEvidence.FileVersionResource, "fixture")));
    }

    /// <summary>A writer whose stubbed import saves a placeholder file and prints the given stdout.</summary>
    private static ModelBlendWriter Writer(BlendTestTree tree, string output)
    {
        return new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, _, staged, _) =>
            {
                File.WriteAllBytes(staged, "BLENDER-v500"u8.ToArray());
                return Task.FromResult(new BlenderRunResult("", output, null));
            }
        };
    }
}
