// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks bounded native raw hierarchies and retains explicit refusals for unsupported local constructions.</summary>
public sealed class BlendWorldCompositionTests
{
    private static readonly float[] AuthoredTranslation = [1f, 0f, 0f];

    /// <summary>A typed child receives a complete world bound even when the static node policy is ordinary.</summary>
    [Fact]
    public async Task TypedChildReceivesImplicitNativeParentCertificate()
    {
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]), null, cancellationToken: token);
        var document = new ModelDocument("granny1", "implicit world arithmetic", [new SceneDefinition("scene", [0])],
            [new SceneNode("parent", Matrix4x4.Identity, [1]), new SceneNode("child", Matrix4x4.Identity)], [],
            animations:
            [
                new SceneAnimation("motion", [], matrixTracks: [new SceneMatrixTrack(1, source)], durationSeconds: 1)
            ]);
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(1), "transform/world-composition");
        Assert.Equal(BlendReasonCodes.NodeWorldCompositionBounded, row.ReasonCode);
        Assert.True(row.Bounds!.IsWithinLimit);
        Assert.Equal(2, plan.Fidelity.Rows.Count(static value => value.FeatureId == "transform/world-composition"));
        var manifest = BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(plan.Document, plan.Options, plan.Fidelity, []), token);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion, manifest.PackageVersion);
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion, manifest.EvaluationVersion);
        Assert.Single(manifest.Animations!);
        Assert.Equal(SceneWorldComposition.Standard, document.Nodes[1].WorldComposition);
    }

    /// <summary>Static authored TRS retains its original components and receives complete bounds for every hierarchy node.</summary>
    [Fact]
    public async Task StaticAuthoredTrsIsInspectableWithCompleteWorldBounds()
    {
        using var tree = new BlendTestTree();
        var document = Fixture();
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(1), "transform/world-composition");

        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated,
            BlendReasonCodes.NodeWorldCompositionBounded);
        Assert.NotNull(row.Bounds);
        Assert.True(row.Bounds.IsWithinLimit);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            var bound = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(index), "transform/world-composition");
            Assert.Equal(BlendReasonCodes.NodeWorldCompositionBounded, bound.ReasonCode);
            Assert.True(bound.Bounds!.IsWithinLimit);
        }

        var manifest = BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(document, plan.Options, plan.Fidelity, []),
            TestContext.Current.CancellationToken);
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            manifest.EvaluationVersion ?? manifest.PackageVersion);
        Assert.Null(manifest.Animations);
        var retainedTrs = Assert.IsType<BlenderPackageTrsManifest>(manifest.Nodes[1].Trs);
        Assert.Equal(AuthoredTranslation, retainedTrs.Translation);
        Assert.Equal(document.Nodes[1].LocalTransform.M41, manifest.Nodes[1].LocalMatrix[12]);
        Assert.Same(document, plan.Document);
        Assert.Empty(document.Animations);
        Assert.Equal(SceneWorldComposition.Granny1Pc53, document.Nodes[1].WorldComposition);
        Assert.Same(plan.Fidelity,
            ModelBlendWriter.ResolvePlan(plan, plan.Environment, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     A located Blender cannot run or create output directories for unproved component animation in a native
    ///     hierarchy.
    /// </summary>
    [Fact]
    public async Task ExecutionRefusesBeforeStagingOrInvokingBlender()
    {
        using var tree = new BlendTestTree();
        var invoked = false;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, _, _, _) =>
            {
                invoked = true;
                throw new InvalidOperationException("Unsupported world arithmetic must not reach Blender.");
            }
        };
        var document = Fixture(componentAnimation: true);
        var plan = writer.Plan(document, BlendTestDocuments.LocatedEnvironment(tree.CreateExecutable("tool")),
            BlendTestWriter.Options(), TestContext.Current.CancellationToken);
        var outputRoot = Path.Combine(tree.Root, "not-created");
        var output = Path.Combine(outputRoot, "model.blend");

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
            new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken));

        Assert.Contains("Node 1", error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(SceneWorldComposition.Granny1Pc53), error.Message, StringComparison.Ordinal);
        Assert.Contains("component", error.Message, StringComparison.Ordinal);
        Assert.False(invoked);
        Assert.False(Directory.Exists(outputRoot));
        Assert.Same(document, plan.Document);
    }

    /// <summary>An independently runnable package cannot erase the policy even when constructed outside the writer.</summary>
    [Fact]
    public async Task PackageConstructionRefusesBeforeWritingButOrdinaryNodesRemainSupported()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Fixture(componentAnimation: true));
        var request = new BlenderPackageRequest(plan.Document, plan.Options, plan.Fidelity, []);
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        var path = Path.Combine(tree.Root, "not-created", "model.zip");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            ModelBlendWriter.WritePackageAsync(plan, path, TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));

        var ordinary = await BlendTestWriter.PlanAsync(tree, Fixture(SceneWorldComposition.Standard, true));
        Assert.DoesNotContain(ordinary.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.NodeWorldCompositionUnsupported);
        BlendWorldComposition.RequireSupported(ordinary.Document, ordinary.Options.Scale,
            TestContext.Current.CancellationToken);
        var manifest = BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(ordinary.Document, ordinary.Options, ordinary.Fidelity, []),
            TestContext.Current.CancellationToken);
        Assert.NotNull(manifest);
        Assert.Equal("Translation", Assert.Single(Assert.Single(manifest.Animations!).Channels).Property);
    }

    /// <summary>Creates duplicate display names with one exact tagged child and an ordinary sibling using the same mesh.</summary>
    /// <param name="policy">The child policy; Standard supplies the unchanged-format control.</param>
    /// <param name="componentAnimation">
    ///     Whether to include a component clip whose execution is unsupported by the native
    ///     hierarchy certificate.
    /// </param>
    /// <returns>A prepared source retaining exact static transforms and, when requested, one unchanged component clip.</returns>
    private static ModelDocument Fixture(SceneWorldComposition policy = SceneWorldComposition.Granny1Pc53,
        bool componentAnimation = false)
    {
        return new ModelDocument("granny1", "static world arithmetic", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(1, 2, 3), [1, 2]),
                new SceneNode("same", new SceneTrs(new Vector3(1, 0, 0), Quaternion.Identity, Vector3.One),
                        meshIndex: 0)
                    { WorldComposition = policy },
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("mesh", [BlendTestScenes.Quad()])],
            animations: componentAnimation
                ?
                [
                    new SceneAnimation("component motion", [], transformTracks:
                        [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [1, 0, 0, 2, 0, 0])],
                        durationSeconds: 1)
                ]
                : [],
            units: BlendTestScenes.NifUnits, sourceBasis: BlendTestScenes.YUp);
    }
}
