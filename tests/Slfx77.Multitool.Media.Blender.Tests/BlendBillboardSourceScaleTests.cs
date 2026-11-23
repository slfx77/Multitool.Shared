// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks Blender's additive rest-world scalar metadata and the shared writer-independent loss classification.</summary>
public sealed class BlendBillboardSourceScaleTests
{
    /// <summary>Source-scale metadata uses the current package construction revision and preserves exact reader evidence.</summary>
    /// <param name="scale">The independent source-world rest scalar.</param>
    /// <param name="outcome">The expected rest classification.</param>
    [Theory]
    [InlineData(3.5, ModelFidelityOutcome.Metadata)]
    [InlineData(-3.5, ModelFidelityOutcome.Degraded)]
    [InlineData(0, ModelFidelityOutcome.Degraded)]
    public async Task AdditiveMetadataDoesNotChangeThePackageVersion(double scale, ModelFidelityOutcome outcome)
    {
        const string evidence = "  source scalar\r\nκ \t";
        var source = Document(new SceneBillboardSourceScale(scale, SceneValueProvenance.ReverseEngineered, evidence));
        using var tree = new BlendTestTree();
        using var baseline = await BlendTestPackage.WriteAsync(tree, Document(null), name: "baseline.zip");
        using var actual = await BlendTestPackage.WriteAsync(tree, source, name: "scale.zip");
        Assert.Equal(baseline.Root.GetProperty("packageVersion").GetInt32(),
            actual.Root.GetProperty("packageVersion").GetInt32());
        var stored = actual.Root.GetProperty("nodes")[0].GetProperty("billboard").GetProperty("sourceScale");
        Assert.Equal(scale, stored.GetProperty("restWorldScale").GetDouble());
        Assert.Equal("ReverseEngineered", stored.GetProperty("provenance").GetString());
        Assert.Equal(evidence, stored.GetProperty("evidence").GetString());
        Assert.False(
            baseline.Root.GetProperty("nodes")[0].GetProperty("billboard").TryGetProperty("sourceScale", out _));
        var row = Assert.Single(Plan(source).Fidelity.Rows, row => row.FeatureId == "billboard/source-scale");
        Assert.Equal(outcome, row.Outcome);
        if (scale < 0)
        {
            Assert.Equal(180, row.Bounds!.ObservedError);
        }
        else if (scale == 0)
        {
            Assert.NotNull(row.Bounds);
            Assert.Null(row.Bounds.ObservedError);
            Assert.False(row.Bounds.IsWithinLimit);
        }
        else
        {
            Assert.Null(row.Bounds);
        }

        var shared =
            Assert.Single(SceneBillboardSourceScaleFidelity.CreateRows(source, TestContext.Current.CancellationToken));
        Assert.Equal(shared, row);
        Assert.Equal(Matrix4x4.Identity, source.Nodes[0].LocalTransform);
    }

    /// <summary>Animated ancestry adds a separate shared limitation while retaining the complete package clip.</summary>
    [Fact]
    public async Task AnimatedAncestryRetainsItsClipAndExplicitMissingScaleRow()
    {
        var source = Document(new SceneBillboardSourceScale(1), true);
        var plan = Plan(source);
        var shared = SceneBillboardSourceScaleFidelity.CreateRows(source, TestContext.Current.CancellationToken)
            .ToArray();
        var actual = plan.Fidelity.Rows
            .Where(row => row.FeatureId.StartsWith("billboard/source-scale", StringComparison.Ordinal)).ToArray();
        Assert.Equal(shared, actual);
        var animated = Assert.Single(actual, row => row.FeatureId == "billboard/source-scale-animation");
        Assert.Equal(ModelFidelityOutcome.Degraded, animated.Outcome);
        Assert.Null(animated.Bounds!.ObservedError);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 1), animated.Target);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(1, package.Root.GetProperty("animationCount").GetInt32());
        Assert.Equal(1, package.Root.GetProperty("animations").GetArrayLength());
        Assert.Single(source.Animations);
    }

    /// <summary>Missing source declarations do not create new facts or classification rows.</summary>
    [Fact]
    public void AbsentSourceScaleHasNoInferredRows()
    {
        Assert.DoesNotContain(Plan(Document(null)).Fidelity.Rows,
            row => row.FeatureId.StartsWith("billboard/source-scale", StringComparison.Ordinal));
    }

    /// <summary>Creates one typed billboard occurrence with an optional animated parent.</summary>
    /// <param name="scale">The reader's exact independent scalar declaration.</param>
    /// <param name="animatedParent">Whether positive parent scale changes over one retained clip.</param>
    /// <returns>A structurally complete immutable source.</returns>
    private static ModelDocument Document(SceneBillboardSourceScale? scale, bool animatedParent = false)
    {
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera) { SourceScale = scale };
        var placement = new SceneNode("billboard", Matrix4x4.Identity, meshIndex: 0) { Billboard = billboard };
        SceneNode[] nodes = animatedParent
            ? [new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1]), placement]
            : [placement];
        return BlendTestDocuments.Single(nodes: nodes, units: new SceneUnits(1, SceneValueProvenance.Authored),
            basis: BlendTestScenes.YUp,
            animations: animatedParent
                ?
                [
                    new SceneAnimation("scale", [], transformTracks:
                        [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 2, 2])])
                ]
                : null);
    }

    /// <summary>Plans through the actual Blender admission path without launching an external executable.</summary>
    /// <param name="document">The complete test source.</param>
    /// <returns>The source-bound writer plan.</returns>
    private static BlendWritePlan Plan(ModelDocument document)
    {
        return BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(),
            TestContext.Current.CancellationToken);
    }
}
