// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks direct package correspondence and exact numeric storage without claiming native geometry fidelity.</summary>
public sealed class BlendDirectRigPackageTests
{
    private static readonly int[] OneBone = [0];
    private static readonly float[] OriginalTimes = [0, .25f, 1];
    private static readonly float[] OriginalWeights = [1, 1, 1, 1];
    /// <summary>Native controls, true-rest defaults, original normal slots and every source clip survive serialization.</summary>
    [Fact]
    public async Task DirectPackageCarriesControlsRestAndOriginalNormalSlots()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var direct = Prepare(source);
        var layout = BlenderPackageManifestBuilder.Build(Request(source, direct), token);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        using var json = JsonDocument.Parse(bytes);
        var root = json.RootElement;
        Assert.Equal(20, root.GetProperty("packageVersion").GetInt32());
        Assert.Equal("multitool.blender-direct-rig/1", root.GetProperty("packageType").GetString());
        Assert.Equal(4, root.GetProperty("evaluationVersion").GetInt32());
        Assert.False(root.TryGetProperty("constructionVersion", out _));
        Assert.False(root.TryGetProperty("animations", out _));
        Assert.Equal(1, root.GetProperty("directHierarchy").GetProperty("version").GetInt32());
        Assert.Equal(0, root.GetProperty("directHierarchy").GetProperty("nodes").GetArrayLength());
        var sources = root.GetProperty("animationSources");
        Assert.Equal(2, sources.GetArrayLength());
        for (var index = 0; index < 2; index++)
        {
            Assert.Equal(index, sources[index].GetProperty("sourceIndex").GetInt32());
            Assert.Equal(index, sources[index].GetProperty("directActionIndex").GetInt32());
            Assert.Equal(JsonValueKind.Null, sources[index].GetProperty("outputAnimationIndex").ValueKind);
            Assert.Equal("same name", sources[index].GetProperty("name").GetString());
        }
        var rig = Assert.Single(layout.Manifest.DirectRigs!);
        Assert.Equal(0, rig.Skin);
        Assert.Equal(OneBone, rig.BoneNodes);
        Assert.Null(Assert.Single(rig.BoneParents));
        Assert.Equal(.25f, Assert.Single(rig.BoneLengths));
        Assert.Equal(direct.Rigs[0].RestLocal[0].Location, rig.RestLocal[0].Location);
        Assert.Equal(new[] { 1f, 0, 0, 0 }, rig.RestLocal[0].RotationQuaternion);
        Assert.Equal(2, rig.Animations.Count);
        Assert.Empty(rig.Animations[1].Channels);
        var position = Assert.Single(rig.Animations[0].Channels, static channel => channel.Property == "location");
        var preparedPosition = Assert.Single(direct.Rigs[0].Actions[0].Channels,
            static channel => channel.Property == "location");
        Assert.Equal(1, position.Times.Components);
        Assert.Equal(3, position.Values.Components);
        Assert.Equal(3, position.Times.Count);
        Assert.Equal(3, position.Values.Count);
        Assert.Equal(OriginalTimes, await ReadFloats(layout, position.Times));
        Assert.Equal(preparedPosition.Values, await ReadFloats(layout, position.Values));
        Assert.Equal(preparedPosition.HandleLeftTimes, await ReadFloats(layout, position.HandleLeftTimes!));
        Assert.Equal(preparedPosition.HandleRightTimes, await ReadFloats(layout, position.HandleRightTimes!));
        Assert.Equal(preparedPosition.HandleLeftValues, await ReadFloats(layout, position.HandleLeftValues!));
        Assert.Equal(preparedPosition.HandleRightValues, await ReadFloats(layout, position.HandleRightValues!));
        Assert.All(position.SegmentInterpolations, static mode => Assert.Equal("BEZIER", mode));
        var rotation = Assert.Single(rig.Animations[0].Channels,
            static channel => channel.Property == "rotation_quaternion");
        Assert.Equal(4, rotation.Values.Components);
        Assert.Equal(new[] { 2f, 0, 0, 0 }, await ReadFloats(layout, rotation.Values));
        Assert.Null(rotation.HandleLeftValues);
        Assert.DoesNotContain(layout.Streams, static entry => entry.Path.StartsWith("streams/animation_", StringComparison.Ordinal));
        Assert.Same(source, Assert.Single(layout.Streams, static entry => entry.SourceDocument is not null).SourceDocument);
        var primitive = layout.Manifest.Meshes[0].Primitives[0];
        Assert.NotNull(primitive.NormalInfluences);
        Assert.Equal(OriginalWeights, await ReadFloats(layout, primitive.NormalInfluences.Weights));
        Assert.NotEqual(primitive.Influences!.Weights.Path, primitive.NormalInfluences.Weights.Path);
        Assert.Null(layout.Manifest.Skins[0].StaticBounds);
        Assert.Null(layout.Manifest.Skins[0].BindProjection);
    }

    /// <summary>The ordinary bounded transport retains its outer version and carries the separate direct marker inside.</summary>
    [Fact]
    public async Task DirectAndLegacyPackagesKeepDistinctSemanticHeadersWithinVersion19Transport()
    {
        var token = TestContext.Current.CancellationToken;
        var directSource = Document();
        var directLayout = BlenderPackageManifestBuilder.Build(Request(directSource, Prepare(directSource)), token);
        var legacySource = BlendTestScenes.Minimal();
        var legacyLayout = BlenderPackageManifestBuilder.Build(
            new BlenderPackageRequest(legacySource, BlendTestWriter.Options(), new ModelFidelityReport([]), []), token);
        using var directJson = await TransportHeader(directLayout);
        using var legacyJson = await TransportHeader(legacyLayout);
        Assert.Equal(19, directJson.RootElement.GetProperty("packageVersion").GetInt32());
        Assert.Equal(20, directJson.RootElement.GetProperty("manifest").GetProperty("packageVersion").GetInt32());
        Assert.Equal(19, legacyJson.RootElement.GetProperty("packageVersion").GetInt32());
        var legacy = legacyJson.RootElement.GetProperty("manifest");
        Assert.Equal(2, legacy.GetProperty("packageVersion").GetInt32());
        Assert.False(legacy.TryGetProperty("packageType", out _));
        Assert.False(legacy.TryGetProperty("directRigs", out _));
        Assert.False(legacy.TryGetProperty("directHierarchy", out _));
        Assert.DoesNotContain("directActionIndex", legacyJson.RootElement.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>Older transform or geometry rows cannot be reused to certify the separate direct-action representation.</summary>
    [Theory]
    [InlineData("geometry/native-position", "old-result")]
    [InlineData("bind", "bind-native-measured")]
    [InlineData("transform/world-composition", "node-world-composition-bounded")]
    [InlineData("geometry/weights", "native-geometry-raw-weights")]
    public void LegacyEvidenceCannotQualifyDirectActions(string feature, string reason)
    {
        var source = Document();
        var report = new ModelFidelityReport([new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
            feature, ModelFidelityOutcome.Exact, reason, "Legacy fixture evidence must not be accepted here.")]);
        var request = Request(source, Prepare(source), report);
        Assert.Throws<NotSupportedException>(() => BlenderPackageManifestBuilder.Build(request, TestContext.Current.CancellationToken));
    }

    /// <summary>A source or option-scale mismatch is rejected before any deferred stream is planned.</summary>
    [Fact]
    public void CandidateCannotBePackagedForAnotherSourceOrScale()
    {
        var source = Document();
        var direct = Prepare(source);
        Assert.Throws<ArgumentException>(() => Request(Document(), direct));
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(source, BlendTestWriter.Options(scale: 2),
            new ModelFidelityReport([]), [], null, null, directRigs: direct));
    }

    /// <summary>An unclaimed original matrix track keeps the whole candidate on the established fallback route.</summary>
    [Fact]
    public void MixedSourceCannotSilentlyDropAnUnclaimedTrack()
    {
        var source = Document(unclaimedTrack: true);
        Assert.Null(BlendDirectRigSet.TryCreate(source, 1, [Rest()], TestContext.Current.CancellationToken));
        Assert.Equal(2, source.Animations[0].MatrixTracks.Count);
    }

    /// <summary>The top-level direct package retains static source helpers without duplicating palette bones.</summary>
    [Fact]
    public void DirectPackageRetainsTheOriginalHelperParentAndWorld()
    {
        var source = Document(helper: true);
        var layout = BlenderPackageManifestBuilder.Build(Request(source, Prepare(source)), TestContext.Current.CancellationToken);
        var hierarchy = Assert.IsType<BlenderPackageDirectHierarchyManifest>(layout.Manifest.DirectHierarchy);
        Assert.Equal(1, hierarchy.Version);
        var row = Assert.Single(hierarchy.Nodes);
        Assert.Equal(1, row.Node);
        Assert.Equal(1, layout.Manifest.Nodes[0].Parent);
        Assert.Equal(0, Assert.Single(layout.Manifest.Nodes[1].Children));
        Assert.Equal(2f, row.WorldMatrix[12]);
        Assert.Equal(3f, row.WorldMatrix[13]);
        Assert.Equal(4f, row.WorldMatrix[14]);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        using var json = JsonDocument.Parse(bytes);
        Assert.Equal(1, json.RootElement.GetProperty("directHierarchy").GetProperty("nodes")[0].GetProperty("node").GetInt32());
    }

    /// <summary>Reads the actual deferred Float32 bytes independently of the typed manifest's values.</summary>
    private static async Task<float[]> ReadFloats(BlenderPackageLayout layout, BlenderPackageStreamManifest descriptor)
    {
        var entry = Assert.Single(layout.Streams, item => item.Path == descriptor.Path);
        using var stream = new MemoryStream();
        await entry.Write(stream, TestContext.Current.CancellationToken);
        var bytes = stream.ToArray();
        Assert.Equal(descriptor.ByteLength, bytes.LongLength);
        var result = new float[bytes.Length / sizeof(float)];
        for (var index = 0; index < result.Length; index++)
        {
            result[index] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(index * sizeof(float), sizeof(float)));
        }
        return result;
    }

    /// <summary>Serializes the real bounded transport header entirely in memory.</summary>
    private static async Task<JsonDocument> TransportHeader(BlenderPackageLayout layout)
    {
        var token = TestContext.Current.CancellationToken;
        var transport = await BlenderPackageTransport.CreateAsync(layout, token);
        var entry = Assert.Single(transport.Entries, static item => item.Path == BlenderPackageWriter.ManifestEntryName);
        using var stream = new MemoryStream();
        await entry.Write(stream, token);
        return JsonDocument.Parse(stream.ToArray());
    }

    /// <summary>Prepares an ordinary one-joint candidate; actual native fidelity is qualified separately.</summary>
    private static BlendDirectRigSet Prepare(ModelDocument source) =>
        Assert.IsType<BlendDirectRigSet>(BlendDirectRigSet.TryCreate(source, 1, [Rest()], TestContext.Current.CancellationToken));

    /// <summary>Supplies the same measured source-space identity rest and display length for the fixture's single joint.</summary>
    private static BlendDirectRigRest Rest() => new([null], [.25f], [Matrix4x4.Identity], [Matrix4x4.Identity], Matrix4x4.Identity);

    /// <summary>Retains the direct owner through the internal request seam without any legacy native evidence.</summary>
    private static BlenderPackageRequest Request(ModelDocument source, BlendDirectRigSet direct,
        ModelFidelityReport? report = null) => new(source, BlendTestWriter.Options(), report ?? new ModelFidelityReport([]),
        [], null, null, directRigs: direct);

    /// <summary>Uses a typed original matrix clip and explicit vertex influences; repeated names exercise ordinal identity.</summary>
    private static ModelDocument Document(bool unclaimedTrack = false, bool helper = false)
    {
        var position = new SceneGrannyCurve(2, 3, [0, .25f, 1], [0, 0, 0, 1, 0, 0, 2, 0, 0], 1);
        var rotation = new SceneGrannyCurve(1, 4, [0], [0, 0, 0, 2]);
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, position, rotation, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var tracks = new List<SceneMatrixTrack> { new(0, native) };
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24);
        var nodes = new List<SceneNode> { new("bone", frame, meshIndex: 0, skinIndex: 0) };
        if (unclaimedTrack)
        {
            nodes.Add(new SceneNode("outside", frame));
            tracks.Add(new SceneMatrixTrack(1, native));
        }
        if (helper)
        {
            nodes.Add(new SceneNode("source helper", Matrix4x4.CreateTranslation(2, 3, 4), children: [0]));
        }
        var primitive = BlendTestScenes.Quad(skinInfluences: new SceneSkinInfluences(1, [0, 0, 0, 0], [1, 1, 1, 1]));
        int[] roots = unclaimedTrack ? [0, 1] : [0];
        if (helper)
        {
            roots = [1];
        }
        return new ModelDocument("granny2", "direct source", [new SceneDefinition("scene", roots)],
            nodes, [new SceneMesh("mesh", [primitive])], skins: [new SceneSkin("rig", [0], [Matrix4x4.Identity], 0)],
            animations: [new SceneAnimation("same name", [], matrixTracks: tracks, durationSeconds: 1),
                new SceneAnimation("same name", [], matrixTracks:
                    [new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
                        SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24))], durationSeconds: 1)],
            sourceBasis: BlendTestScenes.ZUp, units: new SceneUnits(1, SceneValueProvenance.Authored, "fixture unit"));
    }
}
