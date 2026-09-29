// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks that assumed rest transforms remain distinguishable from authored data through composition and
///     inspection.
/// </summary>
public sealed class SceneRestPoseProvenanceTests
{
    /// <summary>Repeated placements retain exact rest transforms and source occurrences even when all node labels collide.</summary>
    /// <param name="components">Whether the source retains explicit TRS instead of an affine matrix with shear.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompositionPreservesRestEvidenceWithoutChangingTransforms(bool components)
    {
        var occurrence = new AssetReference("archive", "actors/idle.kf", "entry:17");
        var invented = new SceneRestPoseProvenance(SceneValueProvenance.Assumed, true,
            " supplied skeleton\r\n ", new SceneSourceLocation("kf:17", "node:2", 128, 64, occurrence));
        var authored = new SceneRestPoseProvenance(SceneValueProvenance.Authored, source:
            new SceneSourceLocation("skeleton:4", "node:2", assetReference:
                new AssetReference("archive", "actors/idle.kf", "entry:4")));
        var first = Node(components, invented);
        var second = Node(components, authored);
        var source = Document([first, second]);
        var composed = ModelSceneComposer.Compose("placements",
            [
                new ModelScenePlacement("left", source, Matrix4x4.Identity),
                new ModelScenePlacement("right", source, Matrix4x4.CreateTranslation(20, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);

        foreach (var placement in composed.Placements)
        {
            for (var index = 0; index < source.Nodes.Count; index++)
            {
                var original = source.Nodes[index];
                var copied = composed.Document.Nodes[placement.NodeOffset + index];
                Assert.Equal(original.LocalTransform, copied.LocalTransform);
                Assert.Equal(original.LocalTrs, copied.LocalTrs);
                Assert.Same(original.RestPoseProvenance, copied.RestPoseProvenance);
                Assert.Same(original.RestPoseProvenance!.Source, copied.RestPoseProvenance!.Source);
            }
        }

        Assert.NotEqual(invented.Source!.AssetReference, authored.Source!.AssetReference);
        Assert.Same(occurrence, first.RestPoseProvenance!.Source!.AssetReference);
        Assert.True(first.RestPoseProvenance.IsInvented);
        Assert.False(second.RestPoseProvenance!.IsInvented);
    }

    /// <summary>Inspection preserves invented rest evidence, original byte ranges and exact archive occurrence identities.</summary>
    [Fact]
    public void DumpRetainsInventedRestEvidenceAndSourceLocation()
    {
        var provenance = new SceneRestPoseProvenance(SceneValueProvenance.Assumed, true, "A\uD800B",
            new SceneSourceLocation("kf:17", " bone\r\n ", 128, 64,
                new AssetReference("archive", "actors/idle.kf", "entry:17")));
        using var dump = ModelDumpJsonTestHelper.Dump(Document([Node(false, provenance)]));
        var actual = dump.RootElement.GetProperty("document").GetProperty("nodes")[0].GetProperty("restPoseProvenance");
        Assert.Equal("Assumed", actual.GetProperty("provenance").GetString());
        Assert.True(actual.GetProperty("isInvented").GetBoolean());
        Assert.Equal("utf16le", actual.GetProperty("evidence").GetProperty("encoding").GetString());
        Assert.Equal(new byte[] { 0x41, 0, 0, 0xD8, 0x42, 0 },
            actual.GetProperty("evidence").GetProperty("codeUnits").GetBytesFromBase64());
        var location = actual.GetProperty("source");
        Assert.Equal("kf:17", location.GetProperty("sourceIdentity").GetString());
        Assert.Equal(" bone\r\n ", location.GetProperty("elementIdentity").GetString());
        Assert.Equal(128, location.GetProperty("byteOffset").GetInt64());
        Assert.Equal(64, location.GetProperty("byteLength").GetInt64());
        Assert.Equal("entry:17", location.GetProperty("assetReference").GetProperty("occurrenceId").GetString());
    }

    /// <summary>Legacy nodes, explicitly unknown poses and assumed poses remain distinct without changing structural validity.</summary>
    [Fact]
    public void UnknownRestEvidenceNeverBecomesAuthored()
    {
        var model = Document([
            Node(true, null), Node(true, new SceneRestPoseProvenance()),
            Node(true, new SceneRestPoseProvenance(SceneValueProvenance.Assumed, evidence: " external skeleton "))
        ]);
        SceneValidation.ValidateStructure(model, TestContext.Current.CancellationToken);
        using var dump = ModelDumpJsonTestHelper.Dump(model);
        var nodes = dump.RootElement.GetProperty("document").GetProperty("nodes");
        Assert.Equal(JsonValueKind.Null, nodes[0].GetProperty("restPoseProvenance").ValueKind);
        Assert.Equal("Unknown", nodes[1].GetProperty("restPoseProvenance").GetProperty("provenance").GetString());
        Assert.False(nodes[1].GetProperty("restPoseProvenance").GetProperty("isInvented").GetBoolean());
        Assert.Equal("Assumed", nodes[2].GetProperty("restPoseProvenance").GetProperty("provenance").GetString());
        Assert.False(nodes[2].GetProperty("restPoseProvenance").GetProperty("isInvented").GetBoolean());
    }

    /// <summary>Contradictory and undefined evidence cannot label a synthesized transform as authored source data.</summary>
    [Fact]
    public void InvalidEvidenceIsRejectedBeforePublication()
    {
        Assert.Throws<ArgumentException>(() => new SceneRestPoseProvenance(SceneValueProvenance.Authored, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneRestPoseProvenance((SceneValueProvenance)999));
    }

    /// <summary>Creates a colliding label with either explicit TRS or an undecomposed sheared matrix.</summary>
    /// <param name="components">Whether to preserve explicit TRS.</param>
    /// <param name="provenance">Optional immutable rest evidence retained on the node.</param>
    /// <returns>An immutable node whose numeric transform is independent of the evidence.</returns>
    private static SceneNode Node(bool components, SceneRestPoseProvenance? provenance)
    {
        return components
            ? new SceneNode("same", new SceneTrs(new Vector3(2, 3, 4), Quaternion.Identity, new Vector3(-2, 3, 1)))
                { RestPoseProvenance = provenance }
            : new SceneNode("same", new Matrix4x4(1, .25f, 0, 0, 0, 2, 0, 0, 0, 0, 1, 0, 2, 3, 4, 1))
                { RestPoseProvenance = provenance };
    }

    /// <summary>Places each source node at a separate root without adding unrelated geometry or material requirements.</summary>
    /// <param name="nodes">The complete immutable node domain.</param>
    /// <returns>A structurally valid source suitable for composition and exact inspection.</returns>
    private static ModelDocument Document(SceneNode[] nodes)
    {
        return new ModelDocument("rest.fixture", "rest",
            [new SceneDefinition("scene", Enumerable.Range(0, nodes.Length))], nodes, []);
    }
}
