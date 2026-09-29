// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact authored lens domains, indexed placements and source-preserving composition.</summary>
public sealed class SceneCameraTests
{
    /// <summary>Infinite far and viewport aspect remain unspecified; legal unusual source projections are not viewer-clamped.</summary>
    [Fact]
    public void RetainsDoublePrecisionUnboundedAndUnusualAuthoredLenses()
    {
        var angle = double.BitIncrement(Math.PI);
        var near = double.BitIncrement(0.125);
        var perspective = new SceneCamera("same", new ScenePerspectiveCamera(angle, near, extrasJson: "{\"lens\":1}"));
        var orthographic = new SceneCamera("same", orthographic: new SceneOrthographicCamera(-2.25, -3.5, 0, 1000.125));
        var cameras = new List<SceneCamera> { perspective, orthographic };
        var model = Document(cameras);
        cameras.Clear();

        SceneValidation.ValidateStructure(model, TestContext.Current.CancellationToken);
        SceneValidation.Validate(model, TestContext.Current.CancellationToken);
        SceneValidation.ValidatePose(model, TestContext.Current.CancellationToken);

        Assert.Equal(2, model.Cameras.Count);
        Assert.Same(perspective, model.Cameras[0]);
        Assert.Same(orthographic, model.Cameras[1]);
        Assert.Equal(BitConverter.DoubleToInt64Bits(angle),
            BitConverter.DoubleToInt64Bits(model.Cameras[0].Perspective!.VerticalFieldOfViewRadians));
        Assert.Equal(near, model.Cameras[0].Perspective!.NearPlane);
        Assert.Null(model.Cameras[0].Perspective!.FarPlane);
        Assert.Null(model.Cameras[0].Perspective!.AspectRatio);
        Assert.Equal(2, new ModelInfoDocument(model, TestContext.Current.CancellationToken).NumCameras);
    }

    /// <summary>Required numeric domains reject malformed values even for unplaced camera definitions.</summary>
    /// <param name="invalid">The malformed lens field to test.</param>
    [Theory]
    [InlineData("no-lens")]
    [InlineData("two-lenses")]
    [InlineData("zero-fov")]
    [InlineData("negative-fov")]
    [InlineData("infinite-fov")]
    [InlineData("nan-near")]
    [InlineData("zero-near")]
    [InlineData("equal-far")]
    [InlineData("infinite-far")]
    [InlineData("zero-aspect")]
    [InlineData("nan-aspect")]
    [InlineData("zero-x")]
    [InlineData("zero-y")]
    [InlineData("infinite-x")]
    [InlineData("nan-y")]
    [InlineData("negative-ortho-near")]
    [InlineData("equal-ortho-far")]
    [InlineData("nan-ortho-far")]
    public void RejectsInvalidAuthoredLensDomains(string invalid)
    {
        var camera = invalid switch
        {
            "no-lens" => new SceneCamera("invalid"),
            "two-lenses" => new SceneCamera("invalid", new ScenePerspectiveCamera(1, .1),
                new SceneOrthographicCamera(1, 1, 0, 1)),
            "zero-fov" => new SceneCamera("invalid", new ScenePerspectiveCamera(0, .1)),
            "negative-fov" => new SceneCamera("invalid", new ScenePerspectiveCamera(-1, .1)),
            "infinite-fov" => new SceneCamera("invalid", new ScenePerspectiveCamera(double.PositiveInfinity, .1)),
            "nan-near" => new SceneCamera("invalid", new ScenePerspectiveCamera(1, double.NaN)),
            "zero-near" => new SceneCamera("invalid", new ScenePerspectiveCamera(1, 0)),
            "equal-far" => new SceneCamera("invalid", new ScenePerspectiveCamera(1, .1, .1)),
            "infinite-far" => new SceneCamera("invalid", new ScenePerspectiveCamera(1, .1, double.PositiveInfinity)),
            "zero-aspect" => new SceneCamera("invalid", new ScenePerspectiveCamera(1, .1, aspectRatio: 0)),
            "nan-aspect" => new SceneCamera("invalid", new ScenePerspectiveCamera(1, .1, aspectRatio: double.NaN)),
            "zero-x" => new SceneCamera("invalid", orthographic: new SceneOrthographicCamera(0, 1, 0, 1)),
            "zero-y" => new SceneCamera("invalid", orthographic: new SceneOrthographicCamera(1, 0, 0, 1)),
            "infinite-x" => new SceneCamera("invalid",
                orthographic: new SceneOrthographicCamera(double.PositiveInfinity, 1, 0, 1)),
            "nan-y" => new SceneCamera("invalid", orthographic: new SceneOrthographicCamera(1, double.NaN, 0, 1)),
            "negative-ortho-near" => new SceneCamera("invalid", orthographic: new SceneOrthographicCamera(1, 1, -1, 1)),
            "equal-ortho-far" => new SceneCamera("invalid", orthographic: new SceneOrthographicCamera(1, 1, 1, 1)),
            _ => new SceneCamera("invalid", orthographic: new SceneOrthographicCamera(1, 1, 0, double.NaN))
        };
        var model = Document([camera]);

        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(model,
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(model,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Both matrix and TRS nodes use exact table references; equal labels cannot repair invalid indices.</summary>
    /// <param name="index">The invalid camera table reference.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void RejectsInvalidCameraReferences(int index)
    {
        foreach (var node in new[]
                 {
                     new SceneNode("node", Matrix4x4.Identity, cameraIndex: index),
                     new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                         cameraIndex: index)
                 })
        {
            var model = new ModelDocument("fixture", "camera", [new SceneDefinition("scene", [0])], [node], [],
                cameras: [new SceneCamera("node", new ScenePerspectiveCamera(1, .1))]);
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(model,
                TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Camera-targeted native metadata uses the same exact indexed domain as node attachments.</summary>
    [Fact]
    public void RejectsNativeReferencesOutsideTheCameraTable()
    {
        var model = new ModelDocument("fixture", "camera", [new SceneDefinition("scene", [])], [], [],
            cameras: [new SceneCamera("same", new ScenePerspectiveCamera(1, .1))],
            nativeStates:
            [new SceneNativeState(new SceneElementRef(SceneElementKind.Camera, 1), "fixture.camera", 1, "{}")]);

        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(model,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Distinct source domains stay distinct while repeated placements share lenses and remap node attachments.</summary>
    [Fact]
    public void CompositionRemapsCamerasWithoutScalingOrMergingNames()
    {
        var camera = new SceneCamera("same", new ScenePerspectiveCamera(1.125, .25, 1200, 1.75, "{\"lens\":true}"),
            extrasJson: "{\"camera\":true}");
        var first = PlacedDocument(camera);
        var second = PlacedDocument(camera);
        var token = TestContext.Current.CancellationToken;
        var result = ModelSceneComposer.Compose("composed",
            [
                new ModelScenePlacement("first", first, Matrix4x4.Identity),
                new ModelScenePlacement("repeated", first, Matrix4x4.CreateScale(10)),
                new ModelScenePlacement("independent", second, Matrix4x4.CreateTranslation(20, 30, 40))
            ], SceneUnits.Unknown,
            cancellationToken: token);

        Assert.Equal(2, result.Document.Cameras.Count);
        Assert.Same(camera, result.Document.Cameras[0]);
        Assert.Same(camera, result.Document.Cameras[1]);
        Assert.Equal([0, 0, 1], result.Placements.Select(map => map.CameraOffset));
        foreach (var map in result.Placements)
        {
            Assert.Equal(map.CameraOffset, result.Document.Nodes[map.NodeOffset].CameraIndex);
            Assert.Equal(map.CameraOffset, result.Document.Nodes[map.NodeOffset + 1].CameraIndex);
            var target = new SceneElementRef(SceneElementKind.Camera, map.CameraOffset);
            Assert.Equal(target, map.Map(new SceneElementRef(SceneElementKind.Camera, 0)));
            Assert.True(map.TryGetSource(target, out var original));
            Assert.Equal(new SceneElementRef(SceneElementKind.Camera, 0), original);
            Assert.Equal(target, result.Document.NativeStates[map.NativeStateOffset].Target);
        }

        using var metadata = JsonDocument.Parse(result.Document.ExtrasJson!);
        var placements = metadata.RootElement.GetProperty("multitoolComposition").GetProperty("placements");
        Assert.Equal([1, 1],
            ModelDumpJsonTestHelper.Integers(placements[2].GetProperty("ranges").GetProperty("cameras")));
        SceneValidation.ValidateStructure(result.Document, token);
    }

    /// <summary>Dumping retains double values, optional fields, node references and separately scoped metadata.</summary>
    [Fact]
    public void DumpRetainsCameraAndLensMetadataInTheirOriginalScopes()
    {
        var camera = new SceneCamera("same", new ScenePerspectiveCamera(double.BitIncrement(1), double.BitIncrement(.1),
            extrasJson: "{\"lens\":1}"), extrasJson: "{\"camera\":2}");
        using var json = ModelDumpJsonTestHelper.Dump(PlacedDocument(camera));
        var document = json.RootElement.GetProperty("document");
        var dumped = document.GetProperty("cameras")[0];
        var lens = dumped.GetProperty("perspective");

        Assert.Equal(camera.Name, dumped.GetProperty("name").GetString());
        Assert.Equal(camera.ExtrasJson, dumped.GetProperty("extrasJson").GetString());
        Assert.Equal(camera.Perspective!.ExtrasJson, lens.GetProperty("extrasJson").GetString());
        Assert.Equal(camera.Perspective.VerticalFieldOfViewRadians,
            lens.GetProperty("verticalFieldOfViewRadians").GetDouble());
        Assert.Equal(camera.Perspective.NearPlane, lens.GetProperty("nearPlane").GetDouble());
        Assert.Equal(JsonValueKind.Null, lens.GetProperty("farPlane").ValueKind);
        Assert.Equal(JsonValueKind.Null, lens.GetProperty("aspectRatio").ValueKind);
        Assert.Equal(0, document.GetProperty("nodes")[0].GetProperty("cameraIndex").GetInt32());
        Assert.Equal("Camera",
            document.GetProperty("nativeStates")[0].GetProperty("target").GetProperty("kind").GetString());
    }

    /// <summary>Camera and lens extras use the same object-shaped source-metadata contract as the rest of the scene.</summary>
    [Fact]
    public void RejectsNonObjectMetadataAndHonorsCancellation()
    {
        Assert.Throws<ArgumentException>(() =>
            new SceneCamera("camera", new ScenePerspectiveCamera(1, .1), extrasJson: "[]"));
        Assert.Throws<ArgumentException>(() => new ScenePerspectiveCamera(1, .1, extrasJson: "true"));
        Assert.Throws<ArgumentException>(() => new SceneOrthographicCamera(1, 1, 0, 1, "null"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneValidation.ValidateStructure(
            Document([new SceneCamera("camera", new ScenePerspectiveCamera(1, .1))]), cancellation.Token));
    }

    /// <summary>Creates an empty scene that retains even uninstantiated camera definitions.</summary>
    /// <param name="cameras">The exact ordered camera domain to snapshot.</param>
    /// <returns>A geometry-independent source document.</returns>
    private static ModelDocument Document(IEnumerable<SceneCamera> cameras)
    {
        return new ModelDocument("fixture", "cameras", [new SceneDefinition("scene", [])], [], [], cameras: cameras);
    }

    /// <summary>Creates matrix and TRS instances sharing a lens and a camera-targeted native row.</summary>
    /// <param name="camera">The exact immutable source lens definition.</param>
    /// <returns>A source graph with explicit camera identity independent of repeated node labels.</returns>
    private static ModelDocument PlacedDocument(SceneCamera camera)
    {
        return new ModelDocument("fixture", "camera", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(1, 2, 3), cameraIndex: 0),
                new SceneNode("same", new SceneTrs(new Vector3(4, 5, 6), Quaternion.Identity, Vector3.One),
                    cameraIndex: 0)
            ], [],
            cameras: [camera],
            nativeStates:
            [
                new SceneNativeState(new SceneElementRef(SceneElementKind.Camera, 0), "fixture.camera", 1,
                    "{\"source\":true}")
            ]);
    }
}
