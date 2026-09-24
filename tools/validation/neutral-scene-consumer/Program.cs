using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.Validation.NeutralSceneConsumer;

/// <summary>Exercises immutable neutral packages through their public API with no source project references.</summary>
internal static class Program
{
    private static int _checks;

    /// <summary>Builds and round-trips a scene, returning a machine-readable receipt only after every check succeeds.</summary>
    private static void Main()
    {
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==");
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var targets = Enumerable.Range(0, 12).Select(index => new SceneMorphTarget("pose" + index,
            Enumerable.Repeat(new Vector3(0, index, 0), 3))).ToArray();
        var primitive = new ScenePrimitive("draw", vertices, [0, 1, 2], 0,
            SceneColorEncoding.UnsignedShortNormalized, targets);
        var weights = new float[24];
        weights[23] = 1;
        var source = new ModelDocument("consumer", "same", [new SceneDefinition("scene", [1, 2])],
            [new SceneNode("same", Matrix4x4.CreateTranslation(1, 0, 0), meshIndex: 0),
             new SceneNode("parent", Matrix4x4.CreateScale(2), [0]),
             new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("same", [primitive])],
            [new SceneMaterial("first", Vector4.One, new SceneTextureBinding(0, 0)),
             new SceneMaterial("second", Vector4.One, new SceneTextureBinding(0, 1))],
            [new SceneImage("same", png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
             new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge)],
            [new SceneAnimation("pose", [new SceneMorphTrack(0, 12, [0, 1], weights),
                new SceneMorphTrack(2, 12, [0, 2], weights)])],
            sourceIdentity: "consumer:record/17", extrasJson: "{\"native\":17}");
        vertices[0] = vertices[0] with { Position = new Vector3(99) };
        png[0] = 0;
        weights[23] = 99;
        var graph = SceneGltfBuilder.Build(source, GltfExportIntent.Interchange);
        using var output = new MemoryStream();
        GltfExporter.Write(graph, output, leaveOpen: true);
        Check(output.CanWrite, "stream ownership");
        var encoded = output.ToArray();
        var model = ModelRoot.ParseGLB(encoded);
        Check(model.LogicalNodes.Count == 3 && model.LogicalNodes[0].VisualParent == model.LogicalNodes[1], "exact child-before-parent indices");
        Check(model.LogicalNodes[0].Mesh == model.LogicalNodes[2].Mesh, "shared mesh instance identity");
        Check(model.LogicalNodes[0].WorldMatrix == source.Nodes[0].LocalTransform * source.Nodes[1].LocalTransform, "hierarchy world transform");
        Check(model.LogicalMeshes[0].Primitives[0].GetVertexAccessor("POSITION").AsVector3Array()[0] == Vector3.Zero, "owned source vertices");
        Check(model.LogicalImages[0].Content.Content.Span[0] == 137, "owned encoded PNG");
        Check(model.LogicalMeshes[0].Primitives[0].GetVertexAccessor("COLOR_0").Encoding == EncodingType.UNSIGNED_SHORT, "explicit color precision");
        var first = model.LogicalMaterials[0].FindChannel("BaseColor")!.Value;
        var second = model.LogicalMaterials[1].FindChannel("BaseColor")!.Value;
        Check(first.Texture!.PrimaryImage == second.Texture!.PrimaryImage && first.TextureSampler != second.TextureSampler, "per-binding image and sampler");
        var channel = model.LogicalAnimations[0].FindMorphChannel(model.LogicalNodes[0]).GetMorphSampler();
        Check(channel.CreateCurveSampler().GetPoint(1).Length == 12 && channel.CreateCurveSampler().GetPoint(1)[11] == 1, "complete twelve-target owned weights");
        Check(model.LogicalAnimations[0].FindMorphChannel(model.LogicalNodes[2]).GetMorphSampler().CreateCurveSampler().GetPoint(1)[11] == 0.5f, "independent instance timing");
        Check(model.Extras!["multitoolSceneSource"]!["identity"]!.GetValue<string>() == "consumer:record/17" && model.Extras["native"]!.GetValue<int>() == 17, "source and native metadata");
        Check(SceneValidation.CountSceneTriangles(source) == 2, "instanced triangle count");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var cancelled = false;
        try { SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, cancellation.Token); }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled, "pre-cancelled graph build");
        Check(!System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault, "reflection-disabled JSON runtime");
        Console.WriteLine(SceneJson.Serialize(new JsonObject
        {
            ["schemaVersion"] = 1,
            ["checksPassed"] = _checks,
            ["packageOnly"] = true,
            ["glbBytes"] = encoded.Length,
            ["glbSha256"] = Convert.ToHexString(SHA256.HashData(encoded)).ToLowerInvariant()
        }));
    }

    /// <summary>Stops the consumer immediately when a public API contract is not met.</summary>
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidDataException("Neutral package acceptance failed: " + description);
        _checks++;
    }
}
