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

/// <summary>Qualifies saved native point-welded skin, source corner data and deformed vertex correspondence.</summary>
public sealed class BlendPointSkinAnimationIntegrationTests
{
    private const string ReadbackScript = """
                                          import bpy
                                          import json
                                          import math
                                          import sys

                                          blend_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                          bpy.ops.wm.open_mainfile(filepath=blend_path)
                                          scene = bpy.context.scene
                                          root = next(obj for obj in scene.objects if "mt_root_matrix" in obj)
                                          meshes = [next(obj for obj in scene.objects if obj.get("mt_node_index") == node
                                                         and obj.get("mt_primitive_index") == 0) for node in (7, 8)]
                                          owners = [(node, False, next(obj for obj in scene.objects if obj.get("mt_node_index") == node
                                                                      and "mt_primitive_index" not in obj)) for node in (0, 1, 3)]
                                          owners += [(node, True, obj.data.shape_keys) for node, obj in zip((7, 8), meshes)]
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                          result = {
                                              "background": bpy.app.background, "fps": scene.render.fps,
                                              "independentShapeKeys": meshes[0].data.shape_keys != meshes[1].data.shape_keys,
                                              "armatureModifiers": sum(mod.type == "ARMATURE" for obj in meshes for mod in obj.modifiers),
                                              "actions": len(actions), "meshes": [], "samples": []
                                          }
                                          for obj in meshes:
                                              mesh = obj.data
                                              point_ids = [entry.value for entry in mesh.attributes["mt_point_index"].data]
                                              assert len(set(point_ids)) == len(mesh.vertices)
                                              attribute_rows = json.loads(mesh["mt_attributes"])
                                              assert len(attribute_rows) == 2
                                              assert sorted(row["index"] for row in attribute_rows) == [0, 1]
                                              source_attributes = sorted(attribute_rows, key=lambda row: row["index"])
                                              vertex_attribute = mesh.attributes[source_attributes[0]["blenderName"]]
                                              corner_attribute = mesh.attributes[source_attributes[1]["blenderName"]]
                                              armature = next(mod.object for mod in obj.modifiers if mod.type == "ARMATURE")
                                              groups = []
                                              for group in obj.vertex_groups:
                                                  bone = armature.data.bones[group.name]
                                                  entries = []
                                                  for vertex in mesh.vertices:
                                                      membership = [entry for entry in vertex.groups if entry.group == group.index]
                                                      assert len(membership) <= 1
                                                      if membership:
                                                          entries.append({"point": point_ids[vertex.index], "weight": membership[0].weight})
                                                  groups.append({"joint": bone["mt_joint_index"], "weights": entries})
                                              result["meshes"].append({
                                                  "vertexCount": len(mesh.vertices), "polygonCount": len(mesh.polygons), "loopCount": len(mesh.loops),
                                                  "pointCount": mesh["mt_point_count"], "pointIds": point_ids,
                                                  "vertices": [list(vertex.co) for vertex in mesh.vertices],
                                                  "vertexAttributeDomain": vertex_attribute.domain, "cornerAttributeDomain": corner_attribute.domain,
                                                  "sourceAttributes": source_attributes,
                                                  "groups": groups,
                                                  "loops": [{"point": point_ids[loop.vertex_index], "uv": list(mesh.uv_layers["uv0"].data[loop.index].uv),
                                                             "vertexValue": vertex_attribute.data[loop.index].value,
                                                             "cornerValue": corner_attribute.data[loop.index].value} for loop in mesh.loops]
                                              })
                                          for clip in (0, 1, 0):
                                              for node, morph, owner in owners:
                                                  matching = [action for action in actions if action["mt_animation_index"] == clip
                                                              and action["mt_node_index"] == node and ("mt_primitive_index" in action) == morph]
                                                  assert len(matching) == 1, "Missing exact animation owner"
                                                  owner.animation_data.action = matching[0]
                                                  owner.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0.0, 0.25, 0.5, 0.8125, 1.0, 1.5, 2.0):
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  undo_basis = root.evaluated_get(graph).matrix_world.inverted()
                                                  for node, obj in zip((7, 8), meshes):
                                                      evaluated = obj.evaluated_get(graph)
                                                      mesh = evaluated.to_mesh()
                                                      try:
                                                          source_world = undo_basis @ evaluated.matrix_world
                                                          point_ids = [entry.value for entry in mesh.attributes["mt_point_index"].data]
                                                          vertices = [{"point": point_ids[vertex.index], "position": list(source_world @ vertex.co)}
                                                                      for vertex in mesh.vertices]
                                                          result["samples"].append({"clip": clip, "node": node, "time": seconds, "vertices": vertices})
                                                      finally:
                                                          evaluated.to_mesh_clear()
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536, "Readback exceeded its bounded receipt"
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly float[] SampleTimes = [0, .25f, .5f, .8125f, 1, 1.5f, 2];

    /// <summary>Reopens a blend, checks actual welded weights and UV seams, and switches clips 1 to 2 to 1.</summary>
    [Fact(Explicit = true)]
    public async Task SavedPointSkinPreservesWeldingAndMatchesSourcePose()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to opt into actual headless Blender integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = BlendPointSkinAnimationTests.Document();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        var blendPath = Path.Combine(tree.OutputDirectory, "point-skin.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        var scriptPath = Path.Combine(tree.Root, "point-skin-readback.py");
        var receiptPath = Path.Combine(tree.Root, "point-skin-readback.json");
        await File.WriteAllTextAsync(scriptPath, ReadbackScript, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", scriptPath, "--",
                     blendPath, receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender point skin readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var process = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(process.ExitCode == 0,
            $"Readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 64 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        AssertReceipt(source, receipt.RootElement, token);
    }

    /// <summary>Checks real mesh topology and source point/group correspondence before comparing every sampled native vertex.</summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.True(receipt.GetProperty("independentShapeKeys").GetBoolean());
        Assert.Equal(2, receipt.GetProperty("armatureModifiers").GetInt32());
        Assert.Equal(10, receipt.GetProperty("actions").GetInt32());
        var primitive = source.Meshes[0].Primitives[0];
        var points = primitive.PointIndices!;
        var representatives = Enumerable.Range(0, primitive.Vertices.Count).GroupBy(vertex => points.Values[vertex])
            .ToDictionary(group => group.Key, group => group.First());
        var meshes = receipt.GetProperty("meshes").EnumerateArray().ToArray();
        Assert.Equal(2, meshes.Length);
        foreach (var mesh in meshes)
        {
            Assert.Equal(5, mesh.GetProperty("vertexCount").GetInt32());
            Assert.Equal(3, mesh.GetProperty("polygonCount").GetInt32());
            Assert.Equal(9, mesh.GetProperty("loopCount").GetInt32());
            Assert.Equal(120, mesh.GetProperty("pointCount").GetInt32());
            var pointIds = mesh.GetProperty("pointIds").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            Assert.Equal(representatives.Keys.Order(), pointIds.Order());
            Assert.Equal(5, pointIds.Distinct().Count());
            var vertices = mesh.GetProperty("vertices");
            Assert.Equal(ReadVector(vertices[Array.IndexOf(pointIds, 40)]),
                ReadVector(vertices[Array.IndexOf(pointIds, 65)]));
            Assert.Equal("CORNER", mesh.GetProperty("vertexAttributeDomain").GetString());
            Assert.Equal("CORNER", mesh.GetProperty("cornerAttributeDomain").GetString());
            var sourceAttributes = mesh.GetProperty("sourceAttributes");
            Assert.Equal(primitive.Attributes.Count, sourceAttributes.GetArrayLength());
            for (var attribute = 0; attribute < primitive.Attributes.Count; attribute++)
            {
                var declaration = sourceAttributes[attribute];
                Assert.Equal(attribute, declaration.GetProperty("index").GetInt32());
                Assert.Equal(primitive.Attributes[attribute].Name, declaration.GetProperty("name").GetString());
                Assert.Equal(primitive.Attributes[attribute].Domain.ToString(),
                    declaration.GetProperty("domain").GetString());
                Assert.Equal(primitive.Attributes[attribute].Count, declaration.GetProperty("count").GetInt32());
                Assert.Equal("CORNER", declaration.GetProperty("blenderDomain").GetString());
                Assert.False(string.IsNullOrWhiteSpace(declaration.GetProperty("blenderName").GetString()));
            }

            var loops = mesh.GetProperty("loops");
            Assert.Equal(primitive.Faces!.CornerCount, loops.GetArrayLength());
            for (var corner = 0; corner < loops.GetArrayLength(); corner++)
            {
                var sourceVertex = primitive.Faces.CornerIndices[corner];
                var loop = loops[corner];
                Assert.Equal(points.Values[sourceVertex], loop.GetProperty("point").GetInt32());
                var expectedUv = primitive.Vertices[sourceVertex].TexCoord;
                Assert.Equal(expectedUv.X, loop.GetProperty("uv")[0].GetSingle());
                Assert.Equal(1 - expectedUv.Y, loop.GetProperty("uv")[1].GetSingle());
                float[] sourceValues = [10, 11, 12, 20, 22, 15, 16];
                Assert.Equal(sourceValues[sourceVertex], loop.GetProperty("vertexValue").GetSingle());
                Assert.Equal(100 + corner, loop.GetProperty("cornerValue").GetSingle());
            }

            Assert.NotEqual(loops[0].GetProperty("uv").GetRawText(), loops[3].GetProperty("uv").GetRawText());
            AssertGroups(primitive, mesh.GetProperty("groups"), representatives);
        }

        var observations = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(3 * SampleTimes.Length * 2, observations.Length);
        var evaluator = new ScenePoseEvaluator(PoseOracle(source), token);
        var pose = evaluator.CreateWorkspace(0, token);
        var cursor = 0;
        foreach (var clip in new[] { 0, 1, 0 })
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, clip, time, token);
            foreach (var node in new[] { 7, 8 })
            {
                var observation = observations[cursor++];
                Assert.Equal(clip, observation.GetProperty("clip").GetInt32());
                Assert.Equal(node, observation.GetProperty("node").GetInt32());
                Assert.Equal(time, observation.GetProperty("time").GetSingle());
                var instance = Assert.Single(pose.Instances.Select((value, index) => (value, index)),
                    pair => pair.value.NodeIndex == node);
                var expected = pose.GetWorldPositions(instance.index).Span;
                var vertices = observation.GetProperty("vertices");
                Assert.Equal(5, vertices.GetArrayLength());
                var observedPoints = new HashSet<int>();
                foreach (var vertex in vertices.EnumerateArray())
                {
                    var point = vertex.GetProperty("point").GetInt32();
                    Assert.True(observedPoints.Add(point));
                    var actual = ReadVector(vertex.GetProperty("position"));
                    // Native rotation approximation is at most 0.1 degree; this fixture's small affine extent allows 0.003 source units.
                    Assert.InRange(Vector3.Distance(expected[representatives[point]], actual), 0, .003f);
                }

                Assert.Equal(representatives.Keys.Order(), observedPoints.Order());
            }
        }
    }

    /// <summary>Matches actual destination vertex groups to source joint identities and all seven original ordered lanes.</summary>
    private static void AssertGroups(ScenePrimitive primitive, JsonElement groups, Dictionary<int, int> representatives)
    {
        Assert.Equal(6, groups.GetArrayLength());
        var influence = primitive.SkinInfluences!;
        var jointIds = new HashSet<int>();
        foreach (var group in groups.EnumerateArray())
        {
            var joint = group.GetProperty("joint").GetInt32();
            Assert.True(jointIds.Add(joint));
            Assert.InRange(joint, 0, 5);
            var entries = group.GetProperty("weights").EnumerateArray().ToArray();
            Assert.Equal(5, entries.Length);
            Assert.Equal(representatives.Keys.Order(),
                entries.Select(entry => entry.GetProperty("point").GetInt32()).Order());
            foreach (var entry in entries)
            {
                var sourceVertex = representatives[entry.GetProperty("point").GetInt32()];
                var expected = 0f;
                for (var lane = 0; lane < influence.InfluencesPerVertex; lane++)
                {
                    var offset = sourceVertex * influence.InfluencesPerVertex + lane;
                    if (influence.JointIndices[offset] == joint)
                    {
                        expected += influence.Weights[offset];
                    }
                }

                Assert.Equal(expected, entry.GetProperty("weight").GetSingle());
            }
        }
    }

    /// <summary>
    ///     Supplies Core the untouched split vertex domain while removing source-only topology and corner attribute
    ///     declarations.
    /// </summary>
    private static ModelDocument PoseOracle(ModelDocument source)
    {
        var original = source.Meshes[0].Primitives[0];
        var primitive = new ScenePrimitive(original.Name, original.Vertices, original.Indices,
            morphTargets: original.MorphTargets, skinInfluences: original.SkinInfluences);
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            [new SceneMesh(source.Meshes[0].Name, [primitive], morphWeights: source.Meshes[0].MorphWeights)],
            animations: source.Animations, skins: source.Skins, units: source.Units, sourceBasis: source.SourceBasis);
    }

    /// <summary>Reads one source-space position from the independently generated receipt.</summary>
    private static Vector3 ReadVector(JsonElement value)
    {
        return new Vector3(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle());
    }
}
