using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Produces small real GLBs and edits only their JSON framing for independent admission fixtures.</summary>
internal static class GlbImportFixture
{
    /// <summary>Creates one triangle with independently known source order and two target deltas.</summary>
    internal static SceneMesh Mesh(SceneSkinInfluences? influences = null, float[]? weights = null)
    {
        return new SceneMesh("mesh", [
            new ScenePrimitive("triangle",
                [
                    new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                    new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                ], [2, 0, 1], 0,
                morphTargets:
                [
                    new SceneMorphTarget("x", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]),
                    new SceneMorphTarget("y", [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY])
                ], skinInfluences: influences)
        ], morphWeights: weights);
    }

    /// <summary>Creates a standard source with duplicate instance labels and a nonzero default scene index.</summary>
    internal static ModelDocument Scene()
    {
        return new ModelDocument("fixture", "glb",
            [new SceneDefinition("empty", []), new SceneDefinition("shown", [1])],
            [
                new SceneNode("same", new SceneTrs(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 0,
                    extrasJson: "{\"sourceId\":123}", morphWeights: [.75f, 0]),
                new SceneNode("parent", Matrix4x4.CreateTranslation(0, 3, 0), [0, 2]),
                new SceneNode("same", new SceneTrs(new Vector3(5, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
            ],
            [Mesh(weights: [.25f, .5f])], [new SceneMaterial("surface", Vector4.One)], defaultSceneIndex: 1,
            extrasJson: "{\"sourceDocument\":\"kept\"}");
    }

    /// <summary>Uses the maintained exporter to generate actual indexed binary storage.</summary>
    internal static byte[] Encode(ModelDocument source)
    {
        return GltfExporter.Encode(
            SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Mutates JSON while preserving the binary chunk and updating exact GLB chunk lengths.</summary>
    internal static byte[] Edit(byte[] source, Action<JsonObject> mutate)
    {
        var jsonLength = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(12)));
        var root = JsonNode.Parse(source.AsSpan(20, jsonLength))!.AsObject();
        mutate(root);
        return ReplaceJson(source, SceneJson.Serialize(root));
    }

    /// <summary>Builds valid binary framing around caller-controlled JSON, including malformed semantic fixtures.</summary>
    internal static byte[] ReplaceJson(byte[] source, string json)
    {
        var oldLength = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(12)));
        var encoded = Encoding.UTF8.GetBytes(json);
        var padded = (encoded.Length + 3) & ~3;
        var tail = source.AsSpan(20 + oldLength);
        var result = new byte[checked(20 + padded + tail.Length)];
        BinaryPrimitives.WriteUInt32LittleEndian(result, 0x46546c67);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8), (uint)result.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(12), (uint)padded);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(16), 0x4e4f534a);
        result.AsSpan(20, padded).Fill(32);
        encoded.CopyTo(result, 20);
        tail.CopyTo(result.AsSpan(20 + padded));
        return result;
    }
}
