// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ModelDumpJsonTestHelper;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the dump against exact retained source values, independently of renderer or interchange admission.</summary>
public sealed class ModelDocumentJsonWriterTests
{
    /// <summary>The member sequence of every matrix or quaternion node, which linear-slot support must not change.</summary>
    private static readonly string[] OrdinaryNodeProperties =
    [
        "name", "visible", "localTransform", "localTrs", "restPoseProvenance", "children", "meshIndex", "skinIndex",
        "cameraIndex", "presentation", "role", "billboard", "morphWeights", "extrasJson"
    ];

    /// <summary>The same sequence with the linear-slot member between the null quaternion member and provenance.</summary>
    private static readonly string[] LinearNodeProperties =
    [
        "name", "visible", "localTransform", "localTrs", "localLinearTrs", "restPoseProvenance", "children",
        "meshIndex", "skinIndex", "cameraIndex", "presentation", "role", "billboard", "morphWeights", "extrasJson"
    ];

    /// <summary>The versioned document envelope retains exact metadata and explicit absent or empty domains.</summary>
    [Fact]
    public void WritesVersionedCompleteRoot()
    {
        const string extras = "{ \"z\" : 1.00, \"z\": 2, \"text\":\"\\u0041\" }";
        var triangle = ScenePoseTestScenes.Single();
        var source = new ModelDocument(" Native.Format ", "same", triangle.Scenes, triangle.Nodes, triangle.Meshes,
            sourceIdentity: " archive:7 / same ", extrasJson: extras,
            units: new SceneUnits(double.Epsilon, SceneValueProvenance.Authored, " header unit "))
        {
            SourceProvenance = new SceneSourceProvenance("folder/source.mesh", new string('a', 64))
        };

        using var json = Dump(source);
        var root = json.RootElement;
        string[] expectedRootProperties = ["schemaVersion", "document"];
        Assert.Equal(expectedRootProperties, root.EnumerateObject().Select(property => property.Name));
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        var document = root.GetProperty("document");
        Assert.Equal(" Native.Format ", document.GetProperty("sourceFormat").GetString());
        Assert.Equal("same", document.GetProperty("name").GetString());
        Assert.Equal(" archive:7 / same ", document.GetProperty("sourceIdentity").GetString());
        Assert.Equal(extras, document.GetProperty("extrasJson").GetString());
        Assert.Equal("folder/source.mesh",
            document.GetProperty("sourceProvenance").GetProperty("relativePath").GetString());
        Assert.Equal(new string('a', 64), document.GetProperty("sourceProvenance").GetProperty("sha256").GetString());
        Assert.Equal(double.Epsilon, document.GetProperty("units").GetProperty("metersPerUnit").GetDouble());
        Assert.Equal(" header unit ", document.GetProperty("units").GetProperty("evidence").GetString());
        Assert.Equal(JsonValueKind.Null, document.GetProperty("sourceBasis").ValueKind);
        Assert.Equal(0, document.GetProperty("defaultSceneIndex").GetInt32());
        foreach (var name in new[]
                 {
                     "materials", "images", "samplers", "animations", "skins", "diagnostics", "nativeStates",
                     "layerSets"
                 })
        {
            Assert.Empty(document.GetProperty(name).EnumerateArray());
        }

        int[] expectedRootNodeIndices = [0];
        Assert.Equal(expectedRootNodeIndices,
            Integers(document.GetProperty("scenes")[0].GetProperty("rootNodeIndices")));
        Assert.Single(document.GetProperty("nodes").EnumerateArray());
        Assert.Single(document.GetProperty("meshes").EnumerateArray());
    }

    /// <summary>
    ///     Opaque attributes retain NaN payloads, signed zero, wide integers and every padding byte alongside source
    ///     topology.
    /// </summary>
    [Fact]
    public void WritesExactAttributeStorageAndSourceTopology()
    {
        byte[] floats =
        [
            0x45, 0x23, 0xa1, 0x7f, 0xaa, 0x55, 0x01, 0xfe,
            0, 0, 0, 0x80, 0x11, 0x22, 0x33, 0x44,
            0, 0, 0x80, 0x7f, 0xcc, 0xdd, 0xee, 0xff
        ];
        byte[] integers =
        [
            0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff,
            1, 0, 0, 0, 0, 0, 0, 0x80
        ];
        byte[] doubles = [1, 0, 0, 0, 0, 0, 0xf0, 0x7f, 0, 0, 0, 0, 0, 0, 0, 0x80];
        var attributes = new[]
        {
            new SceneAttributeStream(" same ", " Native.Float ", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.Float32, 1, 3, floats, byteStride: 8),
            new SceneAttributeStream(" same ", " Native.Id ", SceneAttributeDomain.Face,
                SceneAttributeComponentType.UInt64, 1, 2, integers, true,
                SceneColorSpace.Linear, SceneValueProvenance.Authored,
                " source flag 0x20 "),
            new SceneAttributeStream("double", " Native.Double ", SceneAttributeDomain.Face,
                SceneAttributeComponentType.Float64, 1, 2, doubles)
        };
        var primitive = new ScenePrimitive("same", ScenePoseTestScenes.Vertices(), [2, 1, 0])
        {
            Faces = new SceneFaceList([3, 4], [2, 1, 0, 0, 1, 2, 0]),
            PointIndices = new ScenePointIndices(7, [6, 1, 4]),
            Attributes = attributes,
            Purpose = ScenePrimitivePurpose.Collision,
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };
        using var json = Dump(ScenePoseTestScenes.Single(mesh: new SceneMesh("same", [primitive])));
        var written = Primitive(json);
        int[] expectedIndices = [2, 1, 0];
        int[] expectedFaceSizes = [3, 4];
        int[] expectedCornerIndices = [2, 1, 0, 0, 1, 2, 0];
        int[] expectedPointIndices = [6, 1, 4];
        Assert.Equal(expectedIndices, Integers(written.GetProperty("indices")));
        Assert.Equal(expectedFaceSizes, Integers(written.GetProperty("faces").GetProperty("faceSizes")));
        Assert.Equal(expectedCornerIndices, Integers(written.GetProperty("faces").GetProperty("cornerIndices")));
        Assert.Equal(7, written.GetProperty("pointIndices").GetProperty("pointCount").GetInt32());
        Assert.Equal(expectedPointIndices, Integers(written.GetProperty("pointIndices").GetProperty("values")));
        Assert.Equal("Collision", written.GetProperty("purpose").GetString());
        var streams = written.GetProperty("attributes");
        Assert.Equal(3, streams.GetArrayLength());
        for (var index = 0; index < attributes.Length; index++)
        {
            var expected = attributes[index];
            var actual = streams[index];
            Assert.Equal(expected.Name, actual.GetProperty("name").GetString());
            Assert.Equal(expected.Semantic, actual.GetProperty("semantic").GetString());
            Assert.Equal(expected.Domain.ToString(), actual.GetProperty("domain").GetString());
            Assert.Equal(expected.ComponentType.ToString(), actual.GetProperty("componentType").GetString());
            Assert.Equal(expected.ComponentByteSize, actual.GetProperty("componentByteSize").GetInt32());
            Assert.Equal(expected.Components, actual.GetProperty("components").GetInt32());
            Assert.Equal(expected.Count, actual.GetProperty("count").GetInt32());
            Assert.Equal(expected.ByteStride, actual.GetProperty("byteStride").GetInt32());
            Assert.Equal(expected.ByteLength, actual.GetProperty("byteLength").GetInt32());
            Assert.Equal(expected.Normalized, actual.GetProperty("normalized").GetBoolean());
            Assert.Equal(expected.ColorSpaceEvidence, actual.GetProperty("colorSpaceEvidence").GetString());
            Assert.Equal(expected.CopyContent(), actual.GetProperty("data").GetBytesFromBase64());
        }

        Assert.Equal(floats, streams[0].GetProperty("data").GetBytesFromBase64());
        Assert.Equal(integers, streams[1].GetProperty("data").GetBytesFromBase64());
        Assert.Equal(doubles, streams[2].GetProperty("data").GetBytesFromBase64());
    }

    /// <summary>Finite numeric state is neither normalized nor reduced, and signed zero survives all component arrays.</summary>
    [Fact]
    public void WritesAllVectorComponentsMatricesAndUnprunedInfluences()
    {
        var minusZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var vertices = ScenePoseTestScenes.Vertices();
        vertices[0] = new SceneVertex(new Vector3(minusZero, float.Epsilon, -1.25f), new Vector3(2, 3, 4),
            new Vector4(2, -1, .5f, 3), new Vector2(minusZero, 8.5f));
        int[] joints = [4, 1, 4, 0, 2, 3];
        float[] weights = [2, -1, .125f, minusZero, .25f, .5f];
        var target = new SceneMorphTarget("same", [], [Vector3.One, Vector3.Zero, Vector3.UnitY],
            [Vector3.UnitX, Vector3.Zero, Vector3.UnitZ],
            [new Vector3(4, 5, 6), Vector3.UnitX, Vector3.UnitY]);
        var primitive = new ScenePrimitive("same", vertices, [0, 1, 2], morphTargets: [target],
            skinInfluences: ScenePoseTestScenes.Influences(joints, weights),
            tangents: new SceneTangents([new Vector4(2, 3, 4, .5f), Vector4.UnitX, Vector4.UnitY]),
            additionalTextureCoordinates:
            [new SceneTextureCoordinates([new Vector2(2, -3), Vector2.UnitY, Vector2.One])]);
        var matrix = new Matrix4x4(1, 2, 3, 0, 4, 5, 6, 0, 7, 8, 9, 0, 10, 11, 12, 1);
        var trs = new SceneTrs(new Vector3(minusZero, 2, 3), new Quaternion(minusZero, .6f, 0, .8f),
            new Vector3(-2, 0, 4));
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", matrix, meshIndex: 0), new SceneNode("same", trs)],
            [new SceneMesh("same", [primitive], morphWeights: [minusZero])],
            skins: [new SceneSkin("same", [0, 1], [matrix, Matrix4x4.Identity])]);
        using var json = Dump(source);
        var document = json.RootElement.GetProperty("document");
        var written = Primitive(json);
        Singles([minusZero, float.Epsilon, -1.25f], written.GetProperty("vertices")[0].GetProperty("position"));
        Singles([2, 3, 4], written.GetProperty("vertices")[0].GetProperty("normal"));
        Singles([2, -1, .5f, 3], written.GetProperty("vertices")[0].GetProperty("color"));
        Singles([minusZero, 8.5f], written.GetProperty("vertices")[0].GetProperty("texCoord"));
        Singles([2, 3, 4, .5f], written.GetProperty("tangents").GetProperty("values")[0]);
        Singles([2, -3], written.GetProperty("additionalTextureCoordinates")[0].GetProperty("values")[0]);
        var skin = written.GetProperty("skinInfluences");
        Assert.Equal(6, skin.GetProperty("influencesPerVertex").GetInt32());
        Assert.Equal(Enumerable.Range(0, 3).SelectMany(_ => joints), Integers(skin.GetProperty("jointIndices")));
        Singles(Enumerable.Range(0, 3).SelectMany(_ => weights).ToArray(), skin.GetProperty("weights"));
        Assert.Empty(written.GetProperty("morphTargets")[0].GetProperty("positionDeltas").EnumerateArray());
        Singles([4, 5, 6], written.GetProperty("morphTargets")[0].GetProperty("absolutePositions")[0]);
        Singles([1, 1, 1], written.GetProperty("morphTargets")[0].GetProperty("normalDeltas")[0]);
        Singles([1, 0, 0], written.GetProperty("morphTargets")[0].GetProperty("tangentDeltas")[0]);
        float[] expectedMatrix = [1, 2, 3, 0, 4, 5, 6, 0, 7, 8, 9, 0, 10, 11, 12, 1];
        Singles(expectedMatrix, document.GetProperty("nodes")[0].GetProperty("localTransform"));
        Assert.Equal(JsonValueKind.Null, document.GetProperty("nodes")[0].GetProperty("localTrs").ValueKind);
        Singles([minusZero, 2, 3], document.GetProperty("nodes")[1].GetProperty("localTrs").GetProperty("translation"));
        Singles([minusZero, .6f, 0, .8f],
            document.GetProperty("nodes")[1].GetProperty("localTrs").GetProperty("rotation"));
        Singles([-2, 0, 4], document.GetProperty("nodes")[1].GetProperty("localTrs").GetProperty("scale"));
        Singles(expectedMatrix, document.GetProperty("skins")[0].GetProperty("inverseBindMatrices")[0]);
        Singles([minusZero], document.GetProperty("meshes")[0].GetProperty("morphWeights"));
    }

    /// <summary>Linear-slot components follow the null quaternion member with their exact stored bits and composite.</summary>
    /// <remarks>
    ///     Expected values are the constructor inputs and the hand products of the element rule: 2 * (.5, -0, 2),
    ///     -1 * (0, 1, 0) and 4 * (epsilon, 0, -4), where 4 * 2^-149 is the exact subnormal with bits 4. Values are compared
    ///     as Float32 bits, so the negative zeros and the subnormal cannot pass as other values.
    /// </remarks>
    [Fact]
    public void WritesLinearSlotComponentsAfterTheNullQuaternionMember()
    {
        var minusZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var linear = new SceneLinearTrs(new Vector3(minusZero, -1.5e-6f, 12.25f),
            new Matrix4x4(.5f, minusZero, 2, 0, 0, 1, 0, 0, float.Epsilon, 0, -4, 0, 0, 0, 0, 1),
            new Vector3(2, -1, 4));
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0])],
            [new SceneNode("same", linear, meshIndex: 0)], [ScenePoseTestScenes.Triangle()]);

        using var json = Dump(source);
        var node = json.RootElement.GetProperty("document").GetProperty("nodes")[0];
        Assert.Equal(LinearNodeProperties, node.EnumerateObject().Select(property => property.Name));
        Assert.Equal(JsonValueKind.Null, node.GetProperty("localTrs").ValueKind);
        var written = node.GetProperty("localLinearTrs");
        string[] expectedLinearProperties = ["translation", "rotationSlot", "scale"];
        Assert.Equal(expectedLinearProperties, written.EnumerateObject().Select(property => property.Name));
        Singles([minusZero, -1.5e-6f, 12.25f], written.GetProperty("translation"));
        Singles([.5f, minusZero, 2, 0, 0, 1, 0, 0, float.Epsilon, 0, -4, 0, 0, 0, 0, 1],
            written.GetProperty("rotationSlot"));
        Singles([2, -1, 4], written.GetProperty("scale"));
        Singles(
        [
            1, minusZero, 4, 0, minusZero, -1, minusZero, 0, BitConverter.Int32BitsToSingle(4), 0, -16, 0,
            minusZero, -1.5e-6f, 12.25f, 1
        ], node.GetProperty("localTransform"));
    }

    /// <summary>Matrix and quaternion nodes omit the linear-slot member, so their dumps keep the original member sequence.</summary>
    /// <remarks>
    ///     Control: writing the member as null on every node would add "localLinearTrs" to both sequences
    ///     (rejects "always write null"); the linear-slot case above pins where the member goes when present.
    /// </remarks>
    [Fact]
    public void OmitsLinearSlotComponentsFromMatrixAndQuaternionNodes()
    {
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(1, 2, 3), meshIndex: 0),
                new SceneNode("same", new SceneTrs(Vector3.UnitX, Quaternion.Identity, Vector3.One))
            ],
            [ScenePoseTestScenes.Triangle()]);

        using var json = Dump(source);
        var nodes = json.RootElement.GetProperty("document").GetProperty("nodes");
        Assert.Equal(2, nodes.GetArrayLength());
        foreach (var node in nodes.EnumerateArray())
        {
            Assert.Equal(OrdinaryNodeProperties, node.EnumerateObject().Select(property => property.Name));
            Assert.False(node.TryGetProperty("localLinearTrs", out _));
        }

        Assert.Equal(JsonValueKind.Null, nodes[0].GetProperty("localTrs").ValueKind);
        Assert.Equal(JsonValueKind.Object, nodes[1].GetProperty("localTrs").ValueKind);
    }

    /// <summary>Cubic tangents, repeated matrix knots and independent authored durations remain source data.</summary>
    [Fact]
    public void WritesAuthoredAnimationBuffersWithoutSampling()
    {
        float[] times = [.125f, 2.75f];
        float[] morphWeights = [-1, .25f, 2, 3, .5f, -4];
        var transforms = Enumerable.Range(0, 18).Select(value => value * .125f - 1).ToArray();
        var matrix = Matrix4x4.Identity with { M12 = .375f, M31 = -.625f, M41 = 19 };
        var clip = new SceneAnimation(" same ",
            [new SceneMorphTrack(0, 1, times, morphWeights, SceneInterpolation.CubicSpline)],
            "{ \"rate\": 17.50 }",
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, times, transforms,
                    SceneInterpolation.CubicSpline)
            ],
            [
                new SceneMatrixTrack(1, [-1, -1, 3], [matrix, Matrix4x4.Identity, matrix],
                    SceneMatrixInterpolation.NextKey)
            ],
            1.125f, [new SceneTransformBasis(0, matrix)]);
        using var json = Dump(ScenePoseTestScenes.Single([clip]));
        var actual = json.RootElement.GetProperty("document").GetProperty("animations")[0];
        Assert.Equal(" same ", actual.GetProperty("name").GetString());
        Assert.Equal("{ \"rate\": 17.50 }", actual.GetProperty("extrasJson").GetString());
        Assert.Equal(1.125f, actual.GetProperty("durationSeconds").GetSingle());
        Singles(times, actual.GetProperty("morphTracks")[0].GetProperty("times"));
        Singles(morphWeights, actual.GetProperty("morphTracks")[0].GetProperty("weights"));
        Assert.Equal("CubicSpline", actual.GetProperty("morphTracks")[0].GetProperty("interpolation").GetString());
        Singles(transforms, actual.GetProperty("transformTracks")[0].GetProperty("values"));
        Assert.Equal("Translation", actual.GetProperty("transformTracks")[0].GetProperty("property").GetString());
        Singles([-1, -1, 3], actual.GetProperty("matrixTracks")[0].GetProperty("times"));
        Assert.Equal("NextKey", actual.GetProperty("matrixTracks")[0].GetProperty("interpolation").GetString());
        float[] expectedMatrix = [1, .375f, 0, 0, 0, 1, 0, 0, -.625f, 0, 1, 0, 19, 0, 0, 1];
        Singles(expectedMatrix, actual.GetProperty("matrixTracks")[0].GetProperty("matrices")[0]);
        Singles(expectedMatrix, actual.GetProperty("matrixTracks")[0].GetProperty("matrices")[2]);
        Singles(expectedMatrix, actual.GetProperty("transformBases")[0].GetProperty("postTransform"));
    }
}
