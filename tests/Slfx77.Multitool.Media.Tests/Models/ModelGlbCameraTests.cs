// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks authored lens precision, indexed placements and actual GLB publication independently of viewer cameras.</summary>
public sealed class ModelGlbCameraTests
{
    /// <summary>Camera-only and ordinary mesh exports retain duplicate camera labels, shared bindings and exact lens domains.</summary>
    /// <param name="geometry">Whether an ordinary triangle accompanies the authored cameras.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WriterRetainsCameraTableAndPlacementIdentity(bool geometry)
    {
        var source = Document(Cameras(), geometry);
        var (bytes, result) = await Encode(source);
        var json = Json(bytes);
        Assert.Equal(4, json["cameras"]!.AsArray().Count);
        Assert.Equal(0, json["nodes"]![1]!["camera"]!.GetValue<int>());
        Assert.Equal(0, json["nodes"]![2]!["camera"]!.GetValue<int>());
        Assert.Equal(1, json["nodes"]![3]!["camera"]!.GetValue<int>());
        Assert.Null(json["cameras"]![0]!["perspective"]!["aspectRatio"]);
        Assert.Null(json["cameras"]![0]!["perspective"]!["zfar"]);
        Assert.Equal(.8123456789012345, json["cameras"]![0]!["perspective"]!["yfov"]!.GetValue<double>());
        Assert.Equal(-2.123456789012345, json["cameras"]![1]!["orthographic"]!["xmag"]!.GetValue<double>());
        Assert.Equal(4.25, json["cameras"]![2]!["perspective"]!["yfov"]!.GetValue<double>());
        Assert.Equal(1e-100, json["cameras"]![2]!["perspective"]!["znear"]!.GetValue<double>());
        Assert.Equal(1e-60, json["cameras"]![2]!["perspective"]!["aspectRatio"]!.GetValue<double>());
        Assert.Equal(Math.BitIncrement(1d), json["cameras"]![3]!["perspective"]!["zfar"]!.GetValue<double>());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(source.Cameras[0].ExtrasJson!), json["cameras"]![0]!["extras"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(source.Cameras[0].Perspective!.ExtrasJson!),
            json["cameras"]![0]!["perspective"]!["extras"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(source.Cameras[1].Orthographic!.ExtrasJson!),
            json["cameras"]![1]!["orthographic"]!["extras"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(source.Nodes[1].ExtrasJson!), json["nodes"]![1]!["extras"]));

        var imported = Read(bytes);
        AssertLenses(source, imported, 1);
        Assert.Equal(source.Nodes[1].LocalTransform, imported.Nodes[1].LocalTransform);
        Assert.Equal(source.Nodes[2].LocalTransform, imported.Nodes[2].LocalTransform);
        Assert.Equal(source.Nodes[3].LocalTransform, imported.Nodes[3].LocalTransform);
        Assert.Equal(new int?[] { null, 0, 0, 1 }, imported.Nodes.Take(4).Select(node => node.CameraIndex));
        Assert.Equal(new Vector3(6, 2, 3), WorldTranslation(imported, 1));
        AssertMetadata(source.Cameras[0].ExtrasJson!, imported.Cameras[0].ExtrasJson!, 0);
        AssertMetadata(source.Cameras[0].Perspective!.ExtrasJson!, imported.Cameras[0].Perspective!.ExtrasJson!, 0);
        AssertMetadata(source.Cameras[1].Orthographic!.ExtrasJson!, imported.Cameras[1].Orthographic!.ExtrasJson!, 1);
        AssertMetadata(source.Nodes[1].ExtrasJson!, imported.Nodes[1].ExtrasJson!, 1);
        Assert.Equal(4, result.Fidelity.Rows.Count(row => row.Target.Kind == SceneElementKind.Camera &&
                                                          row.FeatureId == "camera/lens" &&
                                                          row.Outcome == ModelFidelityOutcome.Exact));
        Assert.Equal(3, result.Fidelity.Rows.Count(row => row.FeatureId == "camera/binding"));
        Assert.Equal(geometry ? 1 : 0, imported.Meshes.Count);
    }

    /// <summary>Coordinate conversion scales distance quantities once while nonuniform instance scale leaves lenses unchanged.</summary>
    /// <param name="scale">The requested output scale, including a value rounded by the existing coordinate parent.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(.1)]
    public async Task CoordinateConversionRetainsProjectionAndScalesDistancesOnce(double scale)
    {
        var source = Document(Cameras().Take(2).ToArray());
        var (bytes, result) = await Encode(source, scale);
        var imported = Read(bytes);
        var factor = (double)(float)scale;
        AssertLenses(source, imported, factor);
        Assert.Equal(source.Nodes[1].LocalTransform, imported.Nodes[1].LocalTransform);
        var expected = new Vector3(6, 2, 3) * (float)scale;
        Assert.Equal(expected, WorldTranslation(imported, 1));
        Assert.All(result.Fidelity.Rows.Where(row => row.FeatureId == "camera/lens"), row =>
        {
            Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
            Assert.NotNull(row.Bounds);
            Assert.True(row.Bounds.MaximumError > 0);
            Assert.Null(row.Bounds.ObservedError);
        });
    }

    /// <summary>The direct shared graph builder also retains lenses without float setter conversion or camera deduplication.</summary>
    [Fact]
    public void DirectBuilderRetainsPreciseCameraMetadata()
    {
        var source = Document(Cameras());
        var graph = SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, TestContext.Current.CancellationToken);
        var imported = Read(GltfExporter.Encode(graph, TestContext.Current.CancellationToken));
        AssertLenses(source, imported, 1);
        Assert.Equal(0, imported.Nodes[1].CameraIndex);
        Assert.Equal(0, imported.Nodes[2].CameraIndex);
        AssertMetadata(source.Cameras[0].Perspective!.ExtrasJson!, imported.Cameras[0].Perspective!.ExtrasJson!, 0);
    }

    /// <summary>Overflow and underflow are explicit planning failures instead of invalid projection output.</summary>
    /// <param name="overflow">Selects a finite source that overflows, or a subnormal near plane that underflows.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NonrepresentableScaledLensIsExplicitlyUnsupported(bool overflow)
    {
        var camera = overflow
            ? new SceneCamera("camera", new ScenePerspectiveCamera(1, 1e308, 1.5e308))
            : new SceneCamera("camera", new ScenePerspectiveCamera(1, double.Epsilon, 1));
        var source = Document([camera]);
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment,
            new ModelConvertOptions(scale: overflow ? 4 : .5),
            TestContext.Current.CancellationToken));
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.Target == new SceneElementRef(SceneElementKind.Camera, 0) &&
                                                   row.ReasonCode == "camera.scaled-lens-unrepresentable");
    }

    /// <summary>Malformed lens objects and out-of-domain node references fail the actual GLB importer.</summary>
    /// <param name="failure">The independent malformed field or reference.</param>
    [Theory]
    [InlineData("near")]
    [InlineData("far")]
    [InlineData("aspect")]
    [InlineData("magnitude")]
    [InlineData("reference")]
    public async Task MalformedCameraCannotSilentlyDisappear(string failure)
    {
        var (bytes, _) = await Encode(Document(Cameras()));
        var json = Json(bytes);
        switch (failure)
        {
            case "near": json["cameras"]![0]!["perspective"]!["znear"] = 0; break;
            case "far": json["cameras"]![0]!["perspective"]!["zfar"] = .01; break;
            case "aspect": json["cameras"]![0]!["perspective"]!["aspectRatio"] = 0; break;
            case "magnitude": json["cameras"]![1]!["orthographic"]!["xmag"] = 0; break;
            case "reference": json["nodes"]![1]!["camera"] = 4; break;
        }

        Assert.Throws<InvalidDataException>(() => Read(ReplaceJson(bytes, json)));
    }

    /// <summary>Supplies duplicate labels, shared and unreferenced lenses, nested metadata and precision beyond float32.</summary>
    private static SceneCamera[] Cameras()
    {
        return
        [
            new SceneCamera("same", new ScenePerspectiveCamera(.8123456789012345, .12500000000000003,
                    extrasJson: "{\"lens\":\"perspective\",\"values\":[1,null,3]}"),
                extrasJson: "{\"role\":\"authored shot\"}"),
            new SceneCamera("same", orthographic: new SceneOrthographicCamera(-2.123456789012345, 1.2345678901234567, 0,
                100.00000000000001,
                "{\"lens\":\"orthographic\"}")),
            new SceneCamera("same", new ScenePerspectiveCamera(4.25, 1e-100, 2, 1e-60)),
            new SceneCamera("same", new ScenePerspectiveCamera(1, 1, Math.BitIncrement(1d)))
        ];
    }

    /// <summary>Builds indexed camera placements with literal transforms and optional ordinary geometry.</summary>
    private static ModelDocument Document(SceneCamera[] cameras, bool geometry = false)
    {
        SceneMesh[] meshes = geometry
            ?
            [
                new SceneMesh("triangle", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ]
            : [];
        return new ModelDocument("fixture", "authored cameras", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("parent", Matrix4x4.CreateTranslation(5, 0, 0), [1, 2, 3]),
                new SceneNode("same", new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, new Vector3(3, 2, 4)),
                    extrasJson: "{\"placement\":\"first\"}", cameraIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(-2, 1, 4), cameraIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(0, -1, 2), meshIndex: geometry ? 0 : null,
                    cameraIndex: cameras.Length > 1 ? 1 : 0)
            ], meshes,
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored), cameras: cameras);
    }

    /// <summary>Compares all authored lens fields directly rather than deriving expectations from serialized data.</summary>
    private static void AssertLenses(ModelDocument source, ModelDocument imported, double factor)
    {
        Assert.Equal(source.Cameras.Count, imported.Cameras.Count);
        for (var index = 0; index < source.Cameras.Count; index++)
        {
            var expected = source.Cameras[index];
            var actual = imported.Cameras[index];
            Assert.Equal(expected.Name, actual.Name);
            if (expected.Perspective is { } perspective)
            {
                Assert.Null(actual.Orthographic);
                Assert.NotNull(actual.Perspective);
                Assert.Equal(perspective.VerticalFieldOfViewRadians, actual.Perspective.VerticalFieldOfViewRadians);
                Assert.Equal(perspective.AspectRatio, actual.Perspective.AspectRatio);
                Assert.Equal(perspective.NearPlane * factor, actual.Perspective.NearPlane);
                Assert.Equal(perspective.FarPlane * factor, actual.Perspective.FarPlane);
            }
            else
            {
                var orthographic = expected.Orthographic!;
                Assert.Null(actual.Perspective);
                Assert.NotNull(actual.Orthographic);
                Assert.Equal(orthographic.XMagnitude * factor, actual.Orthographic.XMagnitude);
                Assert.Equal(orthographic.YMagnitude * factor, actual.Orthographic.YMagnitude);
                Assert.Equal(orthographic.NearPlane * factor, actual.Orthographic.NearPlane);
                Assert.Equal(orthographic.FarPlane * factor, actual.Orthographic.FarPlane);
            }
        }
    }

    /// <summary>Checks original extras inside the importer's explicit source-index metadata envelope.</summary>
    private static void AssertMetadata(string expected, string imported, int index)
    {
        var metadata = JsonNode.Parse(imported)!;
        Assert.Equal(index, metadata["glTFIndex"]!.GetValue<int>());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), metadata["glTFExtras"]));
    }

    /// <summary>Evaluates actual imported hierarchy placement independently of lens metadata.</summary>
    /// <param name="document">The imported camera-bearing scene.</param>
    /// <param name="node">The original indexed camera placement.</param>
    /// <returns>The rest-pose world translation after any emitted coordinate parents.</returns>
    private static Vector3 WorldTranslation(ModelDocument document, int node)
    {
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        return pose.WorldMatrices.Span[node].Translation;
    }

    /// <summary>Publishes a real model-writer output and removes only its uniquely owned temporary directory.</summary>
    private static async Task<(byte[] Bytes, ModelWriteResult Result)> Encode(ModelDocument source, double scale = 1)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(scale: scale),
            token));
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-camera-").FullName;
        try
        {
            var path = Path.Combine(directory, "cameras.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            return (await File.ReadAllBytesAsync(path, token), result);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Uses the production normalized importer with stable fixture provenance.</summary>
    private static ModelDocument Read(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "cameras", "fixture:cameras",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Reads the actual serialized JSON chunk for independent numeric and omission assertions.</summary>
    private static JsonObject Json(byte[] bytes)
    {
        return JsonNode.Parse(bytes.AsSpan(20,
            BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12))))!.AsObject();
    }

    /// <summary>Replaces a GLB JSON chunk while retaining any binary chunk unchanged and recomputing aligned lengths.</summary>
    private static byte[] ReplaceJson(byte[] bytes, JsonObject json)
    {
        var payload = Encoding.UTF8.GetBytes(json.ToJsonString());
        var length = checked((payload.Length + 3) & ~3);
        var oldEnd = checked(20 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12)));
        var result = new byte[checked(20 + length + bytes.Length - oldEnd)];
        bytes.AsSpan(0, 20).CopyTo(result);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8), result.Length);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(12), length);
        result.AsSpan(20, length).Fill((byte)' ');
        payload.CopyTo(result, 20);
        bytes.AsSpan(oldEnd).CopyTo(result.AsSpan(20 + length));
        return result;
    }
}
