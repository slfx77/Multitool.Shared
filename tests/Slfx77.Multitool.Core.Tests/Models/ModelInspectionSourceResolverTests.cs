// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models;

/// <summary>Checks exact original-node navigation across real composed placements and inspection provider mappings.</summary>
public sealed class ModelInspectionSourceResolverTests
{
    /// <summary>A direct source keeps the provider's original node index, which differs from its target occurrence ordinal.</summary>
    [Fact]
    public void DirectModelUsesProviderNodeInsteadOfOccurrenceOrdinal()
    {
        var document = Source();
        var identity = new object();
        var provider = Provider(document, identity);
        var target = new InspectionTarget(provider.Domain, 0);
        var node = provider.GetNodeIndex(target);
        Assert.Equal(1, node);
        Assert.NotEqual(target.OccurrenceIndex, node);

        Assert.True(ModelInspectionSourceResolver.TryResolve(document, null, provider.Domain, target,
            node, identity, 42, out var source));
        Assert.NotNull(source);
        Assert.Same(document, source.Document);
        Assert.Equal(node, source.SourceNodeIndex);
        Assert.Equal(node, source.ComposedNodeIndex);
        Assert.Null(source.PlacementIdentity);
        Assert.Equal("unopened:duplicate-source", source.Document.SourceIdentity);
    }

    /// <summary>
    ///     Repeated templates share mesh storage but each picked node resolves to its exact placement and original source
    ///     object.
    /// </summary>
    [Fact]
    public void SharedMeshesAndDuplicateNamesDoNotCollapsePlacementIdentity()
    {
        var shared = Source();
        var independent = Source();
        var composition = Compose(shared, independent);
        Assert.Equal(composition.Placements[0].MeshOffset, composition.Placements[1].MeshOffset);
        Assert.NotEqual(composition.Placements[0].MeshOffset, composition.Placements[2].MeshOffset);
        var identity = new object();
        var provider = Provider(composition.Document, identity);
        Assert.Equal(6, provider.Domain.TargetCount);
        var resolved = new List<ModelInspectionSource>();
        for (var occurrence = 0; occurrence < provider.Domain.TargetCount; occurrence++)
        {
            var target = new InspectionTarget(provider.Domain, occurrence);
            var node = provider.GetNodeIndex(target);
            var map = Assert.Single(composition.Placements, placement =>
                node >= placement.NodeOffset && node < placement.NodeOffset + placement.Placement.Model.Nodes.Count);
            Assert.True(ModelInspectionSourceResolver.TryResolve(composition.Document, composition,
                provider.Domain, target, node, identity, 42, out var source));
            Assert.NotNull(source);
            Assert.Same(map.Placement.Model, source.Document);
            Assert.Equal(map.Placement.Identity, source.PlacementIdentity);
            Assert.Equal(node - map.NodeOffset, source.SourceNodeIndex);
            Assert.Equal(node, source.ComposedNodeIndex);
            Assert.Equal("duplicate node", source.Document.Nodes[source.SourceNodeIndex].Name);
            Assert.Equal(0, source.Document.Nodes[source.SourceNodeIndex].MeshIndex);
            Assert.True(map.TryGetSource(new SceneElementRef(SceneElementKind.Node, node), out var original));
            Assert.Equal(original!.Index, source.SourceNodeIndex);
            resolved.Add(source);
        }

        Assert.Equal(["first", "first", "second", "second", "third", "third"],
            resolved.Select(source => source.PlacementIdentity));
        Assert.Same(shared, resolved[0].Document);
        Assert.Same(shared, resolved[2].Document);
        Assert.Same(independent, resolved[4].Document);
    }

    /// <summary>Composer-created placement roots are rejected even though their labels exactly match valid placements.</summary>
    [Fact]
    public void CompositionHelpersDoNotPretendToBeOriginalNodes()
    {
        var composition = Compose(Source(), Source());
        var identity = new object();
        var domain = new InspectionDomain(identity, 42, composition.Document, new object(), new object(), 1);
        var target = new InspectionTarget(domain, 0);
        foreach (var helper in composition.Document.Scenes[0].RootNodeIndices)
        {
            Assert.Contains(composition.Placements,
                placement => placement.Placement.Identity == composition.Document.Nodes[helper].Name);
            Assert.False(ModelInspectionSourceResolver.TryResolve(composition.Document, composition,
                domain, target, helper, identity, 42, out var source));
            Assert.Null(source);
        }
    }

    /// <summary>Missing selections and stale source, document or provider identities never publish an original-node result.</summary>
    /// <param name="mismatch">The independent authority or range check to invalidate.</param>
    [Theory]
    [InlineData("missing-domain")]
    [InlineData("missing-target")]
    [InlineData("missing-node")]
    [InlineData("negative-node")]
    [InlineData("past-last-node")]
    [InlineData("equal-source-label")]
    [InlineData("stale-generation")]
    [InlineData("foreign-catalog")]
    [InlineData("foreign-target-domain")]
    [InlineData("foreign-composition")]
    public void StaleOrUnmappedSelectionsReturnNoSource(string mismatch)
    {
        var composition = Compose(Source(), Source());
        var document = composition.Document;
        object identity = new string("same source label".ToCharArray());
        InspectionDomain? domain = new(identity, 42, document, new object(), new object(), 1);
        InspectionTarget? target = new(domain, 0);
        int? node = composition.Placements[0].NodeOffset + 1;
        var generation = 42L;
        switch (mismatch)
        {
            case "missing-domain": domain = null; break;
            case "missing-target": target = null; break;
            case "missing-node": node = null; break;
            case "negative-node": node = -1; break;
            case "past-last-node": node = document.Nodes.Count; break;
            case "equal-source-label": identity = new string("same source label".ToCharArray()); break;
            case "stale-generation": generation = 43; break;
            case "foreign-catalog":
                domain = new InspectionDomain(identity, 42, Source(), new object(), new object(), 1);
                target = new InspectionTarget(domain, 0);
                break;
            case "foreign-target-domain":
                var other = new InspectionDomain(identity, 42, document, domain.ProviderIdentity,
                    domain.GranularityIdentity, 1);
                target = new InspectionTarget(other, 0);
                break;
            case "foreign-composition": composition = Compose(Source(), Source()); break;
            default: throw new ArgumentOutOfRangeException(nameof(mismatch));
        }

        Assert.False(ModelInspectionSourceResolver.TryResolve(document, composition, domain, target,
            node, identity, generation, out var source));
        Assert.Null(source);
    }

    /// <summary>Creates the real immutable target-to-node mapping without needing a renderer or a pose sample.</summary>
    /// <param name="document">The selected direct or composed source.</param>
    /// <param name="identity">The current source owner marker.</param>
    /// <returns>The shared geometric inspector with its exact occurrence domain.</returns>
    private static SceneTriangleInspectionProvider Provider(ModelDocument document, object identity)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(document.DefaultSceneIndex, token);
        return new SceneTriangleInspectionProvider(identity, 42, pose,
            new SceneTriangleInspectionLimits(16, 16, 16, 16), token);
    }

    /// <summary>Places a reused template twice and an independently owned equal-label source once.</summary>
    /// <param name="shared">The template whose immutable mesh storage should be reused.</param>
    /// <param name="independent">An equal-label source that must retain separate original identity.</param>
    /// <returns>The actual shared composition with disjoint original-node ranges and placement helpers.</returns>
    private static ModelCompositionResult Compose(ModelDocument shared, ModelDocument independent)
    {
        return ModelSceneComposer.Compose("duplicate scene",
        [
            new ModelScenePlacement("first", shared, Matrix4x4.Identity),
            new ModelScenePlacement("second", shared, Matrix4x4.CreateTranslation(10, 0, 0)),
            new ModelScenePlacement("third", independent, Matrix4x4.CreateTranslation(20, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Creates two equally named nodes sharing one mesh, beneath a non-drawable original root.</summary>
    /// <returns>An immutable source whose labels and source string deliberately cannot distinguish occurrences.</returns>
    private static ModelDocument Source()
    {
        var primitive = new ScenePrimitive("duplicate surface", new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY }
            .Select(static position => new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero)), [0, 1, 2]);
        return new ModelDocument("fixture", "duplicate source", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("root", Matrix4x4.Identity, [1, 2]),
            new SceneNode("duplicate node", Matrix4x4.Identity, meshIndex: 0),
            new SceneNode("duplicate node", Matrix4x4.CreateTranslation(0, 0, 1), meshIndex: 0)
        ], [new SceneMesh("duplicate mesh", [primitive])], sourceIdentity: "unopened:duplicate-source");
    }
}
