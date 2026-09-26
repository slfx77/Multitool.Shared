using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Plan, request and result invariants of the Blender writer against the published Core contracts.</summary>
public sealed class ModelBlendWriterPlanTests
{
    /// <summary>The writer registers as blend.</summary>
    [Fact]
    public void FormatIsBlend()
    {
        using var tree = new BlendTestTree();
        Assert.Equal("blend", BlendTestWriter.Create(tree).Format);
    }

    /// <summary>A plan retains the exact analyzed document, environment and options, and the registry accepts it.</summary>
    [Fact]
    public async Task PlanRetainsTheExactDocumentEnvironmentAndOptions()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var registry = new ModelWriterRegistry([writer]);
        var document = BlendTestScenes.Minimal();
        var options = BlendTestWriter.Options();
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(document, environment, options, TestContext.Current.CancellationToken);
        Assert.Same(document, plan.Document);
        Assert.Same(environment, plan.Environment);
        Assert.Same(options, plan.Options);
        Assert.IsType<BlendWritePlan>(plan);
        Assert.IsType<BlendWriterEnvironment>(environment);
    }

    /// <summary>A structurally invalid document (a child index outside the node domain) fails in Plan, not later.</summary>
    [Fact]
    public async Task StructurallyInvalidDocumentsFailInPlan()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var broken = new ModelDocument(BlendTestScenes.SourceFormat, "broken", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity, children: [5], meshIndex: 0)], [new SceneMesh("mesh", [BlendTestScenes.Quad()])],
            units: BlendTestScenes.NifUnits, sourceBasis: BlendTestScenes.ZUp);
        Assert.Throws<InvalidDataException>(() => writer.Plan(broken, environment, BlendTestWriter.Options(), TestContext.Current.CancellationToken));
    }

    /// <summary>An explicit layer selection naming an absent set fails in Plan through the base contract.</summary>
    [Fact]
    public async Task ExplicitLayerSelectionMissingFromTheDocumentFailsInPlan()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var options = BlendTestWriter.Options(layers: new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["absent"]));
        Assert.Throws<InvalidDataException>(() => writer.Plan(BlendTestScenes.WithLayerSets(), environment, options, TestContext.Current.CancellationToken));
    }

    /// <summary>A request must be absolute and end in .blend; other extensions and relative paths throw.</summary>
    [Fact]
    public async Task RequestsRequireAnAbsoluteBlendPath()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var request = new ModelWriteRequest(plan, Path.Combine(tree.OutputDirectory, "model.blend"));
        Assert.Same(plan, request.Plan);
        Assert.Throws<ArgumentException>(() => new ModelWriteRequest(plan, Path.Combine(tree.OutputDirectory, "model.glb")));
        Assert.Throws<ArgumentException>(() => new ModelWriteRequest(plan, Path.Combine(tree.OutputDirectory, "model")));
        Assert.Throws<ArgumentException>(() => new ModelWriteRequest(plan, "model.blend"));
    }

    /// <summary>A converted result cannot carry pending rows; a skipped one needs a reason.</summary>
    [Fact]
    public async Task ConvertedResultsRefusePendingRowsAndSkipsNeedAReason()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Single(BlendTestScenes.Quad(additionalUvSets: 8)));
        var output = Path.Combine(tree.OutputDirectory, "model.blend");
        var pending = new ModelFidelityReport([new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "probe", null, "blender-not-located", "Waiting for the version.")]);
        Assert.Throws<ArgumentException>(() => new ModelWriteResult(ModelItemOutcome.Converted, output, 1, pending));
        Assert.Throws<ArgumentException>(() => new ModelWriteResult(ModelItemOutcome.Skipped, output, 0, plan.Fidelity));
        if (plan.Fidelity.PendingCount > 0)
            Assert.Throws<ArgumentException>(() => new ModelWriteResult(ModelItemOutcome.Converted, output, 1, plan.Fidelity));
    }

    /// <summary>Without a located Blender, WriteAsync fails before creating any staged file or temporary directory.</summary>
    [Fact]
    public async Task WriteWithoutALocatedBlenderFailsBeforeTouchingTheOutputDirectory()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var plan = writer.Plan(BlendTestScenes.Minimal(), environment, BlendTestWriter.Options(), TestContext.Current.CancellationToken);
        var output = tree.OutputDirectory;
        var temporaryBefore = WriterTemporaryDirectories();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(output, "model.blend")), TestContext.Current.CancellationToken));
        Assert.Contains("--blender", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(output));
        Assert.Equal(temporaryBefore, WriterTemporaryDirectories());
    }

    /// <summary>
    ///     The writer's staging directories in the temp folder. The tests' own trees (<c>multitool-blender-tests-*</c>), which
    ///     concurrently running tests create and remove, also match <c>multitool-blender-*</c> and are excluded.
    /// </summary>
    private static int WriterTemporaryDirectories() =>
        Directory.GetDirectories(Path.GetTempPath(), "multitool-blender-*")
            .Count(static path => !Path.GetFileName(path).StartsWith("multitool-blender-tests-", StringComparison.Ordinal));

    /// <summary>Cancellation before planning is honored with the caller's token and no plan is produced.</summary>
    [Fact]
    public async Task PlanHonorsPreCancellation()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            writer.Plan(BlendTestScenes.Minimal(), environment, BlendTestWriter.Options(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }
}
