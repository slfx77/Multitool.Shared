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

/// <summary>Uses actual saved Blender armatures and evaluated mesh vertices to qualify native quaternion skin playback.</summary>
public sealed class BlendQuaternionSkinIntegrationTests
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
                                                         and obj.get("mt_primitive_index") == 0) for node in (2, 3)]
                                          joints = [next(obj for obj in scene.objects if obj.get("mt_node_index") == node
                                                         and "mt_primitive_index" not in obj) for node in (0, 1)]
                                          owners = [(node, False, obj) for node, obj in enumerate(joints)]
                                          owners += [(node, True, obj.data.shape_keys) for node, obj in zip((2, 3), meshes)]
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                          result = {
                                              "background": bpy.app.background, "fps": scene.render.fps,
                                              "independentShapeKeys": meshes[0].data.shape_keys != meshes[1].data.shape_keys,
                                              "armatureModifiers": sum(mod.type == "ARMATURE" for obj in meshes for mod in obj.modifiers),
                                              "actions": len(actions), "samples": []
                                          }
                                          for clip in (0, 1, 0):
                                              for node, morph, owner in owners:
                                                  matching = [action for action in actions if action["mt_animation_index"] == clip
                                                              and action["mt_node_index"] == node and ("mt_primitive_index" in action) == morph]
                                                  assert len(matching) == 1, "Missing exact animation owner"
                                                  owner.animation_data.action = matching[0]
                                                  owner.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0.0, 0.25, 0.8125, 1.5, 2.25):
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  undo_basis = root.evaluated_get(graph).matrix_world.inverted()
                                                  for node, obj in zip((2, 3), meshes):
                                                      evaluated = obj.evaluated_get(graph)
                                                      mesh = evaluated.to_mesh()
                                                      try:
                                                          source_world = undo_basis @ evaluated.matrix_world
                                                          vertices = [list(source_world @ vertex.co) for vertex in mesh.vertices]
                                                          result["samples"].append({"clip": clip, "node": node, "time": seconds, "vertices": vertices})
                                                      finally:
                                                          evaluated.to_mesh_clear()
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536, "Readback exceeded its bounded receipt"
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    /// <summary>
    ///     Reopens a saved file, switches independent actions and checks complete blended skin and morph deformation
    ///     against Core.
    /// </summary>
    /// <param name="mode">The exact inverse-bind or joint-local binding profile being qualified.</param>
    [Theory(Explicit = true)]
    [InlineData(SceneSkinBindMode.InverseBind)]
    [InlineData(SceneSkinBindMode.JointLocalIdentity)]
    public async Task SavedSkinAnimationMatchesCoreVertices(SceneSkinBindMode mode)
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
        var source = BlendQuaternionSkinAnimationTests.SkinDocument(mode);
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable,
            ["blender-memory"] = "2",
            ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        var blendPath = Path.Combine(tree.OutputDirectory, "quaternion-skin.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        var scriptPath = Path.Combine(tree.Root, "skin-readback.py");
        var receiptPath = Path.Combine(tree.Root, "skin-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender skin animation readback")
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

    /// <summary>Compares source-space evaluated vertices after removing only the importer's units/basis root transform.</summary>
    /// <param name="source">The unchanged normalized source document.</param>
    /// <param name="receipt">The bounded save/reopen process evidence.</param>
    /// <param name="token">Cancels Core deformation sampling.</param>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.True(receipt.GetProperty("independentShapeKeys").GetBoolean());
        Assert.Equal(2, receipt.GetProperty("armatureModifiers").GetInt32());
        Assert.Equal(8, receipt.GetProperty("actions").GetInt32());
        var observations = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(30, observations.Length);
        var evaluator = new ScenePoseEvaluator(PoseOracle(source), token);
        var pose = evaluator.CreateWorkspace(0, token);
        var cursor = 0;
        foreach (var clip in new[] { 0, 1, 0 })
        foreach (var time in new[] { 0f, .25f, .8125f, 1.5f, 2.25f })
        {
            evaluator.EvaluateClip(pose, clip, time, token);
            foreach (var node in new[] { 2, 3 })
            {
                var observation = observations[cursor++];
                Assert.Equal(clip, observation.GetProperty("clip").GetInt32());
                Assert.Equal(node, observation.GetProperty("node").GetInt32());
                Assert.Equal(time, observation.GetProperty("time").GetSingle());
                var instance = Assert.Single(pose.Instances.Select((value, index) => (value, index)),
                    pair => pair.value.NodeIndex == node);
                var expected = pose.GetWorldPositions(instance.index).Span;
                var vertices = observation.GetProperty("vertices");
                Assert.Equal(expected.Length, vertices.GetArrayLength());
                for (var vertex = 0; vertex < expected.Length; vertex++)
                {
                    var actual = new Vector3(vertices[vertex][0].GetSingle(), vertices[vertex][1].GetSingle(),
                        vertices[vertex][2].GetSingle());
                    // The maximum 0.1-degree rotation approximation over this fixture's <4-unit radius permits <0.007 units.
                    Assert.InRange(Vector3.Distance(expected[vertex], actual), 0, .008f);
                }
            }
        }
    }

    /// <summary>Expresses joint-local deformation as identity inverse binds for the legacy Core pose oracle only.</summary>
    /// <param name="source">The unchanged document already exported with its actual bind mode.</param>
    /// <returns>The source or an equivalent oracle snapshot: joint-local p times J equals p times identity times J.</returns>
    private static ModelDocument PoseOracle(ModelDocument source)
    {
        if (source.Skins.All(skin => skin.BindMode == SceneSkinBindMode.InverseBind))
        {
            return source;
        }

        var skins = source.Skins.Select(skin => skin.BindMode == SceneSkinBindMode.JointLocalIdentity
            ? new SceneSkin(skin.Name, skin.JointNodeIndices, skin.JointNodeIndices.Select(_ => Matrix4x4.Identity),
                skin.SkeletonRootNodeIndex, skin.ExtrasJson)
            : skin);
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            source.Materials, source.Images, source.Samplers, source.Animations, source.DefaultSceneIndex,
            source.SourceIdentity, source.ExtrasJson, skins, source.Diagnostics, source.Units, source.SourceBasis,
            source.NativeStates, source.LayerSets) { SourceProvenance = source.SourceProvenance };
    }
}
