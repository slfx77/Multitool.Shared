// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks saved native reflection graphs, corner data and EEVEE front visibility with automatic scripts disabled.</summary>
/// <remarks>
///     The literal fixtures qualify EEVEE emission visibility, not Cycles, arbitrary skin authored-front behavior or
///     lit shading.
/// </remarks>
public sealed class BlendReflectedFaceIntegrationTests
{
    private const string ReadbackScript = """"
                                          import bpy
                                          import json
                                          import math
                                          import pathlib
                                          import sys
                                          from mathutils import Vector
                                          from bpy_extras.object_utils import world_to_camera_view

                                          blend_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                          original_namespace = set(bpy.app.driver_namespace)
                                          bpy.ops.wm.open_mainfile(filepath=blend_path)
                                          scene = bpy.context.scene
                                          root = next(obj for obj in scene.objects if "mt_root_matrix" in obj)
                                          objects = sorted((obj for obj in scene.objects if obj.type == "MESH" and "mt_node_index" in obj
                                                            and obj.get("mt_primitive_index") == 0), key=lambda obj: obj["mt_node_index"])
                                          by_node = {int(obj["mt_node_index"]): obj for obj in objects}

                                          def snapshot(mesh):
                                              """Read source topology and corner-associated data without changing the datablock."""
                                              uv = mesh.uv_layers.active
                                              return {"positions": [list(v.co) for v in mesh.vertices],
                                                      "faces": [list(p.vertices) for p in mesh.polygons],
                                                      "corners": {str(loop.vertex_index): [list(mesh.corner_normals[loop.index].vector),
                                                                   list(uv.data[loop.index].uv)] for loop in mesh.loops}}

                                          sources = {obj.data.name: snapshot(obj.data) for obj in objects}
                                          groups = {modifier.node_group.name: modifier.node_group for obj in objects for modifier in obj.modifiers
                                                    if modifier.type == "NODES" and modifier.name == "mt_reflected_face_winding"}
                                          native_graph = True
                                          for group in groups.values():
                                              types = {node.bl_idname for node in group.nodes}
                                              native_graph &= {"GeometryNodeCaptureAttribute", "GeometryNodeInputNormal", "GeometryNodeFlipFaces",
                                                               "GeometryNodeSetMeshNormal"} <= types
                                              restore = next(node for node in group.nodes if node.bl_idname == "GeometryNodeSetMeshNormal")
                                              native_graph &= restore.mode == "FREE" and restore.domain == "CORNER"
                                              native_graph &= any(link.to_node == restore and link.to_socket.name == "Custom Normal"
                                                                  and link.from_node.bl_idname == "GeometryNodeCaptureAttribute" for link in group.links)
                                          result = {"background": bpy.app.background, "version": list(bpy.app.version),
                                                    "autoexec": bpy.context.preferences.filepaths.use_scripts_auto_execute,
                                                    "callbackCount": sum(len(getattr(bpy.app.handlers, name)) for name in
                                                        ("frame_change_pre", "frame_change_post", "depsgraph_update_pre", "depsgraph_update_post")),
                                                    "customDriverNamespace": sorted(set(bpy.app.driver_namespace) - original_namespace),
                                                    "sharedMeshRetained": by_node[0].data == by_node[1].data,
                                                    "reflectionGroupCount": len(groups), "nativeNormalGraph": bool(native_graph),
                                                    "allDriversSimpleAndValid": True, "samples": [], "pixels": []}

                                          def evaluated_snapshot(obj):
                                              """Copy evaluated corners and winding, then release the temporary evaluated mesh immediately."""
                                              graph = bpy.context.evaluated_depsgraph_get()
                                              graph.update()
                                              evaluated = obj.evaluated_get(graph)
                                              mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=graph)
                                              try:
                                                  value = snapshot(mesh)
                                                  vertices = [evaluated.matrix_world @ v.co for v in mesh.vertices]
                                                  corners = mesh.polygons[0].vertices
                                                  cross = (vertices[corners[1]] - vertices[corners[0]]).cross(vertices[corners[2]] - vertices[corners[0]])
                                                  value["worldWinding"] = 1 if cross.z > 0 else -1 if cross.z < 0 else 0
                                                  value["center"] = list(sum(vertices, Vector()) / len(vertices))
                                                  return value
                                              finally:
                                                  evaluated.to_mesh_clear()

                                          scene.render.engine = "BLENDER_EEVEE"
                                          scene.render.resolution_x = 192
                                          scene.render.resolution_y = 96
                                          scene.render.resolution_percentage = 100
                                          scene.render.image_settings.file_format = "PNG"
                                          scene.render.image_settings.color_mode = "RGBA"
                                          scene.render.threads_mode = "FIXED"
                                          scene.render.threads = 2
                                          if hasattr(scene, "eevee") and hasattr(scene.eevee, "taa_render_samples"):
                                              scene.eevee.taa_render_samples = 8
                                          scene.view_settings.view_transform = "Standard"
                                          scene.view_settings.look = "None"
                                          scene.view_settings.exposure = 0
                                          scene.view_settings.gamma = 1
                                          scene.world.use_nodes = True
                                          scene.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0, 0, 0, 1)
                                          camera = bpy.data.objects.new("readback camera", bpy.data.cameras.new("readback camera"))
                                          scene.collection.objects.link(camera)
                                          camera.data.type = "ORTHO"
                                          camera.data.ortho_scale = 18
                                          scene.camera = camera
                                          observations = []
                                          for sample_index, (seconds, root_sign) in enumerate(((0, 1), (.5, 1), (1, 1), (0, 1), (.5, -1), (0, 1))):
                                              root.scale = (root_sign, 1, 1)
                                              frame = seconds * 32
                                              scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                              bpy.context.view_layer.update()
                                              current = {}
                                              centers = {}
                                              for obj in objects:
                                                  node = int(obj["mt_node_index"])
                                                  if node in (4, 5):
                                                      assert obj.hide_render, "Nondrawn geometry remained renderable"
                                                      centers[node] = obj.matrix_world @ Vector((0, -.4 / 3, 0))
                                                      continue
                                                  reflection = next((m for m in obj.modifiers if m.name == "mt_reflected_face_winding"), None)
                                                  if reflection is not None:
                                                      reflection.show_viewport = False
                                                      bpy.context.view_layer.update()
                                                  baseline = evaluated_snapshot(obj)
                                                  if reflection is not None:
                                                      reflection.show_viewport = True
                                                      bpy.context.view_layer.update()
                                                  evaluated = evaluated_snapshot(obj)
                                                  current[node] = evaluated
                                                  centers[node] = Vector(evaluated["center"])
                                                  result["samples"].append({"sample": sample_index, "node": node,
                                                      "unflippedWorldWinding": baseline["worldWinding"], "worldWinding": evaluated["worldWinding"],
                                                      "cornersExact": baseline["corners"] == evaluated["corners"],
                                                      "positionsExact": baseline["positions"] == evaluated["positions"]})
                                              observations.append(current)
                                              for obj in scene.objects:
                                                  if obj.animation_data is not None:
                                                      for channel in obj.animation_data.drivers:
                                                          result["allDriversSimpleAndValid"] &= bool(channel.driver.is_simple_expression and channel.driver.is_valid)
                                              if sample_index not in (0, 1, 2, 4):
                                                  continue
                                              for side in (1, -1):
                                                  camera.location = (0, 1, side * 10)
                                                  camera.rotation_euler = (Vector((0, 1, 0)) - camera.location).to_track_quat("-Z", "Y").to_euler()
                                                  bpy.context.view_layer.update()
                                                  path = str(pathlib.Path(receipt_path).with_suffix(".png"))
                                                  scene.render.filepath = path
                                                  bpy.ops.render.render(write_still=True)
                                                  image = bpy.data.images.load(path, check_existing=False)
                                                  try:
                                                      width, height = image.size
                                                      pixels = list(image.pixels)
                                                      for node, center in centers.items():
                                                          ndc = world_to_camera_view(scene, camera, center)
                                                          x, y = int(ndc.x * width), int(ndc.y * height)
                                                          assert 1 <= x < width - 1 and 1 <= y < height - 1, "Fixture left the camera"
                                                          values = [pixels[((y + dy) * width + x + dx) * 4 + channel]
                                                                    for dy in (-1, 0, 1) for dx in (-1, 0, 1) for channel in range(3)]
                                                          result["pixels"].append({"sample": sample_index, "node": node, "side": side,
                                                                                   "brightness": sum(values) / len(values)})
                                                  finally:
                                                      bpy.data.images.remove(image)
                                          result["reseekExact"] = observations[0] == observations[3] == observations[5]
                                          result["sourceMeshesUnchanged"] = sources == {obj.data.name: snapshot(obj.data) for obj in objects}
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 131072, "Readback exceeded its bounded receipt"
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """";

    /// <summary>
    ///     Reopens a real export and checks animated handedness, a reflected output root and repeated seeks from both
    ///     camera sides.
    /// </summary>
    /// <param name="rule">The source rule; only drawn winding admits the deliberately reflected skin.</param>
    [Theory(Explicit = true)]
    [InlineData(SceneReflectedFaceRule.AuthoredFront)]
    [InlineData(SceneReflectedFaceRule.DrawnWinding)]
    public async Task ReopenedNativeReflectionPreservesCornerDataAndDrawnSides(SceneReflectedFaceRule rule)
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender 5.1 integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(Document(rule), environment, BlendTestWriter.Options(bag: options), token);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Outcome == ModelFidelityOutcome.Dropped);
        var blendPath = Path.Combine(tree.OutputDirectory, "reflected-faces.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        var scriptPath = Path.Combine(tree.Root, "reflected-face-readback.py");
        var receiptPath = Path.Combine(tree.Root, "reflected-face-readback.json");
        await File.WriteAllTextAsync(scriptPath, ReadbackScript, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--disable-autoexec", "--python-exit-code", "1",
                     "--python", scriptPath, "--", blendPath, receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender reflected-face readback")
        {
            // Rendering includes GPU-driver shader compilation; retain a bounded 3 GiB job plus the 2 GiB reserve.
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 3L << 30)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        TestContext.Current.TestOutputHelper?.WriteLine($"Readback memory: {result.MemoryUsage}");
        Assert.True(result.ExitCode == 0,
            $"Readback exited {result.ExitCode}: {result.StandardError}\n{Encoding.UTF8.GetString(result.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 128 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        AssertReceipt(rule, receipt.RootElement);
    }

    /// <summary>
    ///     Builds separated culling controls, shared-mesh placements, a nondrawn parent and an optional reflected
    ///     one-joint skin.
    /// </summary>
    /// <param name="rule">The declared reflection rule.</param>
    /// <returns>A Z-up scene with one step scale track and authored corner data.</returns>
    private static ModelDocument Document(SceneReflectedFaceRule rule)
    {
        var skinned = rule == SceneReflectedFaceRule.DrawnWinding;
        var nodes = new List<SceneNode>
        {
            Placement("positive", new Vector3(-6, 3, 0), 0),
            Placement("animated handedness", new Vector3(-3, 3, 0), 0, new Vector3(-1, 1, 1)),
            Placement("front culled", new Vector3(0, 3, 0), 1),
            Placement("both sides", new Vector3(3, 3, 0), 2),
            Placement("both culled", new Vector3(6, 3, 0), 3),
            new("nondrawn parent", new SceneTrs(new Vector3(-6, -1, 0), Quaternion.Identity, Vector3.One), [6], 0)
                { Role = SceneNodeRole.NoDraw },
            Placement("visible child", new Vector3(3, 0, 0), 0)
        };
        if (skinned)
        {
            nodes.Add(new SceneNode("reflected skin", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                meshIndex: 4, skinIndex: 0));
            nodes.Add(new SceneNode("reflected joint",
                new SceneTrs(new Vector3(3, -1, 0), Quaternion.Identity, new Vector3(-1, 1, 1))));
        }

        var meshes = Enumerable.Range(0, skinned ? 5 : 4).Select(index => new SceneMesh($"mesh {index}",
        [
            new ScenePrimitive("asymmetric triangle",
                [
                    new SceneVertex(new Vector3(-.8f, -.65f, 0), Vector3.Normalize(new Vector3(.1f, .2f, 1)),
                        Vector4.One, new Vector2(.1f, .2f)),
                    new SceneVertex(new Vector3(.8f, -.65f, 0), Vector3.Normalize(new Vector3(-.2f, .15f, 1)),
                        Vector4.One, new Vector2(.8f, .25f)),
                    new SceneVertex(new Vector3(0, .9f, 0), Vector3.Normalize(new Vector3(.3f, -.1f, .9f)), Vector4.One,
                        new Vector2(.3f, .9f))
                ], [0, 1, 2], index == 4 ? 0 : index,
                skinInfluences: index == 4 ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null)
        ])).ToArray();
        return new ModelDocument("fixture", "reflected faces",
            [new SceneDefinition("scene", skinned ? [0, 1, 2, 3, 4, 5, 7, 8] : [0, 1, 2, 3, 4, 5])],
            nodes, meshes,
            [
                Material(SceneCullMode.Back), Material(SceneCullMode.Front), Material(SceneCullMode.None),
                Material(SceneCullMode.FrontAndBack)
            ],
            skins: skinned ? [new SceneSkin("one reflected joint", [8], [Matrix4x4.Identity])] : [],
            animations:
            [
                new SceneAnimation("sign changes", [], durationSeconds: 1, transformTracks:
                [
                    new SceneTransformTrack(1, SceneTransformProperty.Scale, [0, .5f, 1],
                        [-1, 1, 1, 1, 1, 1, -1, 1, 1], SceneInterpolation.Step)
                ])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp)
        {
            ReflectedFaces = new SceneReflectedFaces(rule, SceneValueProvenance.Authored,
                "Literal culling and signed-transform integration fixture.")
        };
    }

    /// <summary>Creates one rigid placement without baking signed transforms into its shared mesh.</summary>
    /// <param name="name">Readable label.</param>
    /// <param name="position">Local translation.</param>
    /// <param name="mesh">Mesh index.</param>
    /// <param name="scale">Optional signed scale.</param>
    /// <returns>A transform-compatible scene node.</returns>
    private static SceneNode Placement(string name, Vector3 position, int mesh, Vector3? scale = null)
    {
        return new SceneNode(name, new SceneTrs(position, Quaternion.Identity, scale ?? Vector3.One), meshIndex: mesh);
    }

    /// <summary>Creates white emission with an explicit orientation policy, so visible pixels do not depend on lighting.</summary>
    /// <param name="cull">The culled face orientation.</param>
    /// <returns>An unlit material with counterclockwise authored fronts.</returns>
    private static SceneMaterial Material(SceneCullMode cull)
    {
        return new SceneMaterial(cull.ToString(), Vector4.One, unlit: true)
            { RenderState = new SceneRenderState(cull: cull, frontFace: SceneFaceWinding.CounterClockwise) };
    }

    /// <summary>Compares saved-file observations against literal front-side expectations independently of the importer.</summary>
    /// <param name="rule">The requested source policy.</param>
    /// <param name="receipt">Bounded native readback and pixel observations.</param>
    private static void AssertReceipt(SceneReflectedFaceRule rule, JsonElement receipt)
    {
        var drawn = rule == SceneReflectedFaceRule.DrawnWinding;
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.False(receipt.GetProperty("autoexec").GetBoolean());
        Assert.Equal(0, receipt.GetProperty("callbackCount").GetInt32());
        Assert.Empty(receipt.GetProperty("customDriverNamespace").EnumerateArray());
        Assert.True(receipt.GetProperty("allDriversSimpleAndValid").GetBoolean());
        Assert.True(receipt.GetProperty("sourceMeshesUnchanged").GetBoolean());
        Assert.True(receipt.GetProperty("sharedMeshRetained").GetBoolean());
        Assert.True(receipt.GetProperty("reseekExact").GetBoolean());
        Assert.True(receipt.GetProperty("nativeNormalGraph").GetBoolean());
        Assert.Equal(drawn ? 1 : 0, receipt.GetProperty("reflectionGroupCount").GetInt32());
        var observations = receipt.GetProperty("samples");
        Assert.Equal(6 * (drawn ? 6 : 5), observations.GetArrayLength());
        foreach (var sample in observations.EnumerateArray())
        {
            var index = sample.GetProperty("sample").GetInt32();
            var node = sample.GetProperty("node").GetInt32();
            var rootSign = index == 4 ? -1 : 1;
            var animationSign = node == 1 && index is not (1 or 4) ? -1 : 1;
            var baseSign = node is 2 or 7 ? -1 : 1;
            Assert.Equal(baseSign * rootSign * animationSign, sample.GetProperty("unflippedWorldWinding").GetInt32());
            Assert.Equal(drawn && node != 3 ? baseSign : baseSign * rootSign * animationSign,
                sample.GetProperty("worldWinding").GetInt32());
            Assert.True(sample.GetProperty("cornersExact").GetBoolean(),
                $"Corner attributes changed at sample {index}, node {node}.");
            Assert.True(sample.GetProperty("positionsExact").GetBoolean());
        }

        var pixels = receipt.GetProperty("pixels");
        Assert.Equal(4 * 2 * (drawn ? 8 : 7), pixels.GetArrayLength());
        foreach (var pixel in pixels.EnumerateArray())
        {
            var sample = pixel.GetProperty("sample").GetInt32();
            var node = pixel.GetProperty("node").GetInt32();
            var side = pixel.GetProperty("side").GetInt32();
            var front = node is 2 or 7 ? -1 : 1;
            if (drawn)
            {
                front *= (sample == 4 ? -1 : 1) * (node == 1 && sample is not (1 or 4) ? -1 : 1);
            }

            var visible = node == 3 || (node is not (4 or 5) && side == front);
            var brightness = pixel.GetProperty("brightness").GetDouble();
            Assert.True(visible ? brightness > .8 : brightness < .02,
                $"{rule}, sample {sample}, node {node}, camera side {side}: expected visible={visible}, brightness={brightness}.");
        }
    }
}
