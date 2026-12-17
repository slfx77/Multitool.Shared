// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks source-only bit retention and failure publication independently of static numerical admission.</summary>
public sealed class ModelGltfGranny2StaticMetadataTests
{
    /// <summary>Raw amplitudes, signed zeros, component flags, repeated slots, and undrawn identities remain exact.</summary>
    /// <param name="precision">The independent original x87 precision declaration.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void OriginalBitsAndDrawMappingsSurvive(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(precision);
        var draw = Draw(source);
        var graph = Graph();
        var previous = graph.Extras;
        ModelGltfGranny2StaticMetadata.Apply(graph, source, draw, new Dictionary<int, ModelGltfAffineNode>(), token);
        Assert.NotSame(previous, graph.Extras);
        Assert.Equal("retained", graph.Extras["existing"]!.GetValue<string>());
        Assert.Null(previous[ModelGltfGranny2StaticMetadata.ExtrasName]);
        var metadata = graph.Extras[ModelGltfGranny2StaticMetadata.ExtrasName]!;
        Assert.Equal(1, metadata["version"]!.GetValue<int>());
        Assert.Equal("sourceMetadataOnly", metadata["execution"]!.GetValue<string>());
        Assert.Equal(0, metadata["sourceAnimationCount"]!.GetValue<int>());
        Assert.Empty(graph.LogicalAnimations);
        Assert.Empty(graph.LogicalAccessors);
        var bytes = graph.LogicalBufferViews[metadata["binaryBufferView"]!.GetValue<int>()].Content.AsSpan();
        var node = Assert.Single(metadata["nodes"]!.AsArray())!;
        Assert.Equal(0, node["sourceNode"]!.GetValue<int>());
        Assert.Equal(0, node["outputNode"]!.GetValue<int>());
        Assert.Null(node["helperNode"]);
        Assert.Equal(5, node["components"]!.GetValue<int>());
        Assert.Equal(precision.ToString(), node["precision"]!.GetValue<string>());
        var transform = source.Nodes[0].Granny2Transform!.Value.Transform;
        var scale = transform.ScaleShear;
        ReadOnlySpan<float> frame =
        [
            transform.Translation.X, transform.Translation.Y, transform.Translation.Z,
            transform.Rotation.X, transform.Rotation.Y, transform.Rotation.Z, transform.Rotation.W,
            scale.M11, scale.M12, scale.M13, scale.M21, scale.M22, scale.M23, scale.M31, scale.M32, scale.M33
        ];
        var start = node["frameByteOffset"]!.GetValue<int>();
        for (var lane = 0; lane < frame.Length; lane++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(frame[lane]), ReadBits(bytes, start + lane * sizeof(float)));
        }

        var primitives = metadata["primitives"]!.AsArray();
        Assert.Equal(2, primitives.Count);
        var undrawn = primitives[0]!;
        Assert.Equal(0, undrawn["sourceMesh"]!.GetValue<int>());
        Assert.Null(undrawn["outputMesh"]);
        Assert.Null(undrawn["outputPrimitive"]);
        Assert.Null(undrawn["jointByteOffset"]);
        Assert.Equal(int.MinValue, ReadBits(bytes, undrawn["normalByteOffset"]!.GetValue<int>()));
        var drawn = primitives[1]!;
        Assert.Equal(1, drawn["sourceMesh"]!.GetValue<int>());
        Assert.Equal(0, drawn["sourcePrimitive"]!.GetValue<int>());
        Assert.Equal(0, drawn["outputMesh"]!.GetValue<int>());
        Assert.Equal(0, drawn["outputPrimitive"]!.GetValue<int>());
        Assert.Equal(4, drawn["influencesPerVertex"]!.GetValue<int>());
        var normal = drawn["normalByteOffset"]!.GetValue<int>();
        Assert.Equal(int.MinValue, ReadBits(bytes, normal));
        Assert.Equal(BitConverter.SingleToInt32Bits(2), ReadBits(bytes, normal + 4));
        Assert.Equal(BitConverter.SingleToInt32Bits(-3), ReadBits(bytes, normal + 8));
        var original = source.Meshes[1].Primitives[0].SkinInfluences!;
        var joints = drawn["jointByteOffset"]!.GetValue<int>();
        var weights = drawn["weightByteOffset"]!.GetValue<int>();
        for (var slot = 0; slot < 4; slot++)
        {
            Assert.Equal(original.JointIndices[slot], ReadBits(bytes, joints + slot * sizeof(int)));
            Assert.Equal(original.Granny2FourWeightBytes![slot], bytes[weights + slot]);
        }
    }

    /// <summary>Even an empty authored clip prevents a static carrier; it cannot be silently dropped.</summary>
    [Fact]
    public void AnySourceAnimationRefusesWithoutMutation()
    {
        var source = Source(SceneGranny2Precision.Pc24, true);
        var graph = Graph();
        var extras = graph.Extras;
        Assert.Throws<NotSupportedException>(() => ModelGltfGranny2StaticMetadata.Apply(graph, source, Draw(source),
            new Dictionary<int, ModelGltfAffineNode>(), TestContext.Current.CancellationToken));
        Unchanged(graph, extras);
    }

    /// <summary>Ownership mismatch, reserved-name collision, and pre-cancellation never publish partial source records.</summary>
    [Fact]
    public void OwnershipCollisionAndCancellationRetainExistingGraph()
    {
        var source = Source(SceneGranny2Precision.Pc24);
        var draw = Draw(source);
        var graph = Graph();
        var extras = graph.Extras;
        var recipes = new Dictionary<int, ModelGltfAffineNode>();
        Assert.Throws<ArgumentException>(() => ModelGltfGranny2StaticMetadata.Apply(graph,
            Source(SceneGranny2Precision.Pc24), draw, recipes, TestContext.Current.CancellationToken));
        Unchanged(graph, extras);
        extras[ModelGltfGranny2StaticMetadata.ExtrasName] = new JsonObject { ["reserved"] = true };
        Assert.Throws<InvalidDataException>(() => ModelGltfGranny2StaticMetadata.Apply(graph, source, draw,
            recipes, TestContext.Current.CancellationToken));
        Unchanged(graph, extras);
        Assert.True(extras[ModelGltfGranny2StaticMetadata.ExtrasName]!["reserved"]!.GetValue<bool>());
        extras.AsObject().Remove(ModelGltfGranny2StaticMetadata.ExtrasName);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGranny2StaticMetadata.Apply(graph, source, draw, recipes, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Unchanged(graph, extras);
    }

    /// <summary>The complete JSON allowance is checked before appending a binary buffer or replacing extras.</summary>
    [Fact]
    public void JsonBudgetRefusesBeforePayloadPublication()
    {
        var source = Source(SceneGranny2Precision.Pc53);
        var graph = Graph();
        var extras = graph.Extras;
        extras["padding"] = new string('x', ModelGltfCarriers.MaximumMetadataBytes - 512);
        Assert.Throws<NotSupportedException>(() => ModelGltfGranny2StaticMetadata.Apply(graph, source, Draw(source),
            new Dictionary<int, ModelGltfAffineNode>(), TestContext.Current.CancellationToken));
        Unchanged(graph, extras);
    }

    /// <summary>A claimed helper must really parent the retained original node in the output graph.</summary>
    [Fact]
    public void MismatchedHelperRefusesBeforePayloadPublication()
    {
        var source = Source(SceneGranny2Precision.Pc24);
        var graph = Graph();
        var extras = graph.Extras;
        graph.CreateLogicalNode();
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var recipes = new Dictionary<int, ModelGltfAffineNode> { [0] = new(2, identity, identity, 0, 0) };
        Assert.Throws<InvalidDataException>(() => ModelGltfGranny2StaticMetadata.Apply(graph, source, Draw(source),
            recipes, TestContext.Current.CancellationToken));
        Unchanged(graph, extras);
    }

    /// <summary>Creates a tiny source with one unused primitive and one exact raw four-slot primitive.</summary>
    private static ModelDocument Source(SceneGranny2Precision precision, bool animated = false)
    {
        var minusZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var scale = Matrix4x4.Identity;
        scale.M12 = .25f;
        scale.M21 = minusZero;
        var frame = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(minusZero, 2, -3),
                new Quaternion(minusZero, .25f, -.5f, .75f), scale),
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.ScaleShear, precision);
        var ordinary = new ScenePrimitive("unused", [
            new SceneVertex(Vector3.Zero,
                new Vector3(minusZero, 0, 0), Vector4.One, Vector2.Zero)
        ], []);
        var raw = new ScenePrimitive("raw", [
                new SceneVertex(Vector3.One,
                    new Vector3(minusZero, 2, -3), Vector4.One, Vector2.Zero)
            ], [],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse([1, 0, 1, 0], [32, 64, 159, 0]));
        return new ModelDocument("gr2", "source", [new SceneDefinition("scene", [0])],
            [new SceneNode("raw", frame, [1], 1, skinIndex: 0), new SceneNode("joint", Matrix4x4.Identity)],
            [new SceneMesh("unused", [ordinary]), new SceneMesh("drawn", [raw])],
            animations: animated ? [new SceneAnimation("empty retained clip", [], durationSeconds: 1)] : [],
            skins: [new SceneSkin("palette", [0, 1], [Matrix4x4.Identity, Matrix4x4.Identity], 0)]);
    }

    /// <summary>Uses the actual writer selection policy while retaining its exact source owner.</summary>
    private static ModelGltfDrawPlan Draw(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var layers = ModelGltfLayers.Plan(source, new ModelConvertOptions().Layers, token);
        return ModelGltfDrawSelection.Plan(source, layers, token);
    }

    /// <summary>Creates only the output identity domains needed by the source carrier, without a renderer or encoder.</summary>
    private static ModelRoot Graph()
    {
        var graph = ModelRoot.CreateModel();
        graph.CreateLogicalNode();
        graph.CreateLogicalNode();
        graph.CreateMesh().CreatePrimitive();
        graph.Extras = new JsonObject { ["existing"] = "retained" };
        return graph;
    }

    /// <summary>Reads exact scalar bits from the declared little-endian source buffer.</summary>
    private static int ReadBits(ReadOnlySpan<byte> bytes, int offset)
    {
        return BinaryPrimitives.ReadInt32LittleEndian(bytes[offset..]);
    }

    /// <summary>Checks publication atomicity without comparing JSON node reference equality as semantic data.</summary>
    private static void Unchanged(ModelRoot graph, JsonNode extras)
    {
        Assert.Same(extras, graph.Extras);
        Assert.Empty(graph.LogicalBuffers);
        Assert.Empty(graph.LogicalBufferViews);
        Assert.Empty(graph.LogicalAccessors);
    }
}
