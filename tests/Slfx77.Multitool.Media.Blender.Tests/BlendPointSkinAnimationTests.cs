// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Qualifies exact source point correspondence before animated skin geometry can be welded.</summary>
public sealed class BlendPointSkinAnimationTests
{
    private static readonly int[] JointLanes = [0, 1, 2, 3, 4, 5, 0];

    /// <summary>Sparse point IDs, unused point-domain entries and all original split streams survive animated admission.</summary>
    /// <param name="pointCount">The source domain size, independent of its seven split vertices and five used points.</param>
    [Theory]
    [InlineData(120)]
    [InlineData(int.MaxValue)]
    public async Task ConsistentPointSkinRetainsSourceStreamsAndDescriptors(int pointCount)
    {
        using var tree = new BlendTestTree();
        var source = Document(pointCount: pointCount);
        var primitive = source.Meshes[0].Primitives[0];
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var bind = Assert.Single(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Skin && row.FeatureId == "bind");
        Assert.True(bind.Outcome is ModelFidelityOutcome.Exact or ModelFidelityOutcome.Converted, bind.ToString());
        using var package =
            await BlendTestPackage.WriteAsync(plan, Path.Combine(tree.OutputDirectory, "point-skin.zip"));
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        Assert.Equal([0, 1],
            package.Root.GetProperty("animations").EnumerateArray()
                .Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        var row = package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        Assert.Equal(7, row.GetProperty("vertexCount").GetInt32());
        var points = row.GetProperty("points");
        Assert.Equal(pointCount, points.GetProperty("pointCount").GetInt32());
        AssertStream(points.GetProperty("indices"), "Int32", 1, 7);
        Assert.Equal(primitive.PointIndices!.Values, package.Ints(PathOf(points.GetProperty("indices"))));
        Assert.Equal([40, 3, 90, 40, 90, 12, 65], primitive.PointIndices.Values);
        Assert.Equal(primitive.Vertices.SelectMany(vertex => Components(vertex.Position)),
            package.Floats(PathOf(row.GetProperty("position"))));
        Assert.Equal(primitive.Vertices.SelectMany(vertex => new[] { vertex.TexCoord.X, vertex.TexCoord.Y }),
            package.Floats(PathOf(row.GetProperty("uv")[0])));
        Assert.Equal(primitive.Faces!.CornerIndices,
            package.Ints(PathOf(row.GetProperty("faces").GetProperty("corners"))));
        var influences = row.GetProperty("influences");
        Assert.Equal(7, influences.GetProperty("influencesPerVertex").GetInt32());
        AssertStream(influences.GetProperty("joints"), "Int32", 7, 7);
        AssertStream(influences.GetProperty("weights"), "Float32", 7, 7);
        Assert.Equal(primitive.SkinInfluences!.JointIndices, package.Ints(PathOf(influences.GetProperty("joints"))));
        Assert.Equal(primitive.SkinInfluences.Weights, package.Floats(PathOf(influences.GetProperty("weights"))));
        for (var morph = 0; morph < primitive.MorphTargets.Count; morph++)
        {
            var stream = row.GetProperty("morphs")[morph].GetProperty("positionDeltas");
            AssertStream(stream, "Float32", 3, 7);
            Assert.Equal(primitive.MorphTargets[morph].PositionDeltas.SelectMany(Components),
                package.Floats(PathOf(stream)));
        }

        var attributes = row.GetProperty("attributes");
        Assert.Equal("Vertex", attributes[0].GetProperty("domain").GetString());
        Assert.Equal("FaceCorner", attributes[1].GetProperty("domain").GetString());
        Assert.Equal([10f, 11, 12, 20, 22, 15, 16], package.Floats(PathOf(attributes[0].GetProperty("stream"))));
        Assert.Equal(Enumerable.Range(100, 9).Select(value => (float)value),
            package.Floats(PathOf(attributes[1].GetProperty("stream"))));
        Assert.Equal(primitive.Vertices[0].Position, primitive.Vertices[6].Position);
        Assert.NotEqual(primitive.PointIndices.Values[0], primitive.PointIndices.Values[6]);
        Assert.NotEqual(primitive.Vertices[0].TexCoord, primitive.Vertices[3].TexCoord);
    }

    /// <summary>Every conflicting point field refuses the whole export before planning or creating package output.</summary>
    /// <param name="mismatch">The single source field changed on a split duplicate of point 40.</param>
    [Theory]
    [InlineData("position")]
    [InlineData("morph")]
    [InlineData("weights")]
    [InlineData("joint")]
    [InlineData("zero-joint")]
    [InlineData("reordered-lanes")]
    public async Task InconsistentPointSkinRefusesBeforeOutput(string mismatch)
    {
        using var tree = new BlendTestTree();
        var source = Document(mismatch);
        var request = Request(source);
        var exceptionType = mismatch == "position" ? typeof(InvalidDataException) : typeof(NotSupportedException);
        var error = Assert.Throws(exceptionType,
            () => BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        Assert.Contains("point", error.Message, StringComparison.OrdinalIgnoreCase);
        await Assert.ThrowsAsync(exceptionType, () => BlendTestWriter.PlanAsync(tree, source));
        await Assert.ThrowsAsync(exceptionType, () => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "invalid-point-skin.zip"),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Pre-canceled input stops correspondence validation and stream output without producing any file.</summary>
    [Fact]
    public async Task CanceledPointSkinProducesNoOutput()
    {
        using var tree = new BlendTestTree();
        var request = Request(Document(pointCount: int.MaxValue));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            BlenderPackageWriter.BuildManifest(request, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "canceled-point-skin.zip"), cancellationToken: cancellation.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Builds a seam-split quad, a separate coincident point, seven ordered lanes and duplicate animated placements.</summary>
    /// <param name="mismatch">An optional deliberate point-field inconsistency for refusal tests.</param>
    /// <param name="pointCount">The original point domain, including unused identities.</param>
    /// <returns>The immutable fixture shared with the saved/reopened native integration test.</returns>
    internal static ModelDocument Document(string? mismatch = null, int pointCount = 120)
    {
        Vector3[] positions =
            [Vector3.Zero, Vector3.UnitX, new(1, 1, 0), Vector3.Zero, new(1, 1, 0), Vector3.UnitY, Vector3.Zero];
        Vector2[] uv = [new(0, 0), new(1, 0), new(1, 1), new(.25f, .125f), new(.75f, .875f), new(0, 1), new(.5f, .25f)];
        var vertices = positions
            .Select((position, index) => new SceneVertex(position, Vector3.UnitZ, Vector4.One, uv[index])).ToArray();
        int[] points = [40, 3, 90, 40, 90, 12, 65];
        int[] corners = [0, 1, 2, 3, 4, 5, 6, 5, 1];
        var joints = Enumerable.Range(0, 7).SelectMany(_ => JointLanes).ToArray();
        float[][] rows =
        [
            [.25f, .25f, .125f, .125f, .125f, .125f, 0],
            [.125f, .125f, .25f, .25f, .125f, .125f, 0],
            [.125f, .125f, .125f, .125f, .25f, .25f, 0],
            [.25f, .25f, .125f, .125f, .125f, .125f, 0],
            [.125f, .125f, .125f, .125f, .25f, .25f, 0],
            [.375f, .125f, .125f, .125f, .125f, .125f, 0],
            [.125f, .375f, .125f, .125f, .125f, .125f, 0]
        ];
        var weights = rows.SelectMany(row => row).ToArray();
        Vector3[] lift =
        [
            new(.1f, 0, .05f), new(.2f, .05f, .1f), new(0, .1f, .15f), new(.1f, 0, .05f), new(0, .1f, .15f),
            new(-.1f, .05f, .1f), new(0, 0, .3f)
        ];
        var spread = positions.Select(position => new Vector3(position.X * .1f, position.Y * -.15f, .05f)).ToArray();
        if (mismatch == "position")
        {
            vertices[3] = vertices[3] with { Position = new Vector3(.000001f, 0, 0) };
        }

        if (mismatch == "morph")
        {
            spread[3] += new Vector3(0, 0, .000001f);
        }

        if (mismatch == "weights")
        {
            weights[21] += .0625f;
            weights[22] -= .0625f;
        }

        if (mismatch == "joint")
        {
            joints[21] = 1;
        }

        if (mismatch == "zero-joint")
        {
            joints[27] = 5;
        }

        if (mismatch == "reordered-lanes")
        {
            (joints[21], joints[23]) = (joints[23], joints[21]);
            (weights[21], weights[23]) = (weights[23], weights[21]);
        }

        var primitive = new ScenePrimitive("welded quad with seam", vertices, corners,
            morphTargets: [new SceneMorphTarget("lift", lift), new SceneMorphTarget("spread", spread)],
            skinInfluences: new SceneSkinInfluences(7, joints, weights))
        {
            PointIndices = new ScenePointIndices(pointCount, points), Faces = new SceneFaceList([3, 3, 3], corners),
            Attributes =
            [
                new SceneAttributeStream("source_vertex_value", "custom", SceneAttributeDomain.Vertex,
                    SceneAttributeComponentType.Float32, 1, 7,
                    FloatBytes([10, 11, 12, 20, 22, 15, 16])),
                new SceneAttributeStream("source_corner_value", "custom", SceneAttributeDomain.FaceCorner,
                    SceneAttributeComponentType.Float32, 1, 9,
                    FloatBytes(Enumerable.Range(100, 9).Select(value => (float)value).ToArray()))
            ]
        };
        SceneNode[] nodes =
        [
            new("same", new SceneTrs(new Vector3(.1f, -.2f, .125f), Quaternion.Identity, Vector3.One),
                [1, 2, 3, 4, 5, 6]),
            new("same", new SceneTrs(new Vector3(.1f, 0, 0), Quaternion.Identity, Vector3.One)),
            new("same", new SceneTrs(new Vector3(0, .1f, 0), Quaternion.Identity, Vector3.One)),
            new("same", new SceneTrs(new Vector3(0, 0, .1f), Quaternion.Identity, Vector3.One)),
            new("same", new SceneTrs(new Vector3(-.1f, 0, 0), Quaternion.Identity, Vector3.One)),
            new("same", new SceneTrs(new Vector3(0, -.1f, 0), Quaternion.Identity, Vector3.One)),
            new("same", new SceneTrs(new Vector3(0, 0, -.1f), Quaternion.Identity, Vector3.One)),
            new("same", new SceneTrs(new Vector3(8, 9, 10), Quaternion.Identity, new Vector3(2, 3, 4)), meshIndex: 0,
                skinIndex: 0, morphWeights: [.2f, .1f]),
            new("same", new SceneTrs(new Vector3(-10, -9, -8), Quaternion.Identity, new Vector3(4, 3, 2)), meshIndex: 0,
                skinIndex: 0, morphWeights: [.6f, .3f])
        ];
        var shear = new Matrix4x4(1, .15f, 0, 0, 0, 1, -.1f, 0, .1f, 0, 1, 0, -.1f, .1f, .1f, 1);
        var reflected = Matrix4x4.CreateScale(-1, .9f, 1.1f) * Matrix4x4.CreateTranslation(.1f, 0, 0);
        var skin = new SceneSkin("affine", [1, 2, 3, 4, 5, 6],
        [
            shear, reflected, Matrix4x4.Identity, Matrix4x4.CreateScale(.9f, 1.1f, 1),
            Matrix4x4.CreateTranslation(0, .1f, 0), shear
        ], 0);
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .6f);
        SceneAnimation[] clips =
        [
            new("same",
                [
                    new SceneMorphTrack(7, 2, [0, .5f, 2], [.2f, .1f, .8f, .4f, .4f, .2f]),
                    new SceneMorphTrack(8, 2, [0, .75f, 2], [.6f, .3f, .15f, .8f, .9f, .2f])
                ],
                transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
                        [0, 0, 0, 1, rotation.X, rotation.Y, rotation.Z, rotation.W]),
                    new SceneTransformTrack(1, SceneTransformProperty.Scale, [0, 1, 2],
                        [1, 1, 1, 0, .5f, -1, -1, -.5f, .75f]),
                    new SceneTransformTrack(3, SceneTransformProperty.Scale, [0, 2], [1, 1, 1, .75f, -1, 1.25f])
                ], durationSeconds: 2),
            new("same",
                [
                    new SceneMorphTrack(7, 2, [0, 2], [.7f, .2f, .1f, .8f]),
                    new SceneMorphTrack(8, 2, [0, 2], [.2f, .9f, .8f, .1f])
                ],
                transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
                        [rotation.X, rotation.Y, rotation.Z, rotation.W, 0, 0, 0, 1]),
                    new SceneTransformTrack(1, SceneTransformProperty.Scale, [0, 2], [-1, 1, .5f, .5f, 1.25f, 1]),
                    new SceneTransformTrack(3, SceneTransformProperty.Scale, [0, 2], [1, .5f, .75f, -.5f, 1, 1])
                ], durationSeconds: 2)
        ];
        return new ModelDocument("fixture", "point skin animations", [new SceneDefinition("scene", [0, 7, 8])], nodes,
            [new SceneMesh("shared", [primitive], morphWeights: [.3f, .2f])], animations: clips, skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Builds a direct package request without relying on writer fidelity admission.</summary>
    private static BlenderPackageRequest Request(ModelDocument source)
    {
        return new BlenderPackageRequest(source, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken), []);
    }

    /// <summary>Checks the declared packed source domain independently of the stream bytes.</summary>
    private static void AssertStream(JsonElement stream, string componentType, int components, int count)
    {
        Assert.Equal(componentType, stream.GetProperty("componentType").GetString());
        Assert.Equal(components, stream.GetProperty("components").GetInt32());
        Assert.Equal(count, stream.GetProperty("count").GetInt32());
        Assert.Equal(components * 4, stream.GetProperty("byteStride").GetInt32());
        Assert.Equal((long)count * components * 4, stream.GetProperty("byteLength").GetInt64());
    }

    /// <summary>Reads an independently addressed manifest stream path.</summary>
    private static string PathOf(JsonElement stream)
    {
        return stream.GetProperty("path").GetString()!;
    }

    /// <summary>Enumerates original source position components in packed stream order.</summary>
    private static float[] Components(Vector3 value)
    {
        return [value.X, value.Y, value.Z];
    }

    /// <summary>Encodes small fixture attributes as exact little-endian Float32 tuples.</summary>
    private static byte[] FloatBytes(float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 4), values[index]);
        }

        return bytes;
    }
}
