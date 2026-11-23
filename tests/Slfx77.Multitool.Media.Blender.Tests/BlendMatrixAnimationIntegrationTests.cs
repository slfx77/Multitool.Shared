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

/// <summary>
///     Checks actual Blender matrix RNA indexing, post-transform composition and skin deformation after saving and
///     reopening.
/// </summary>
public sealed class BlendMatrixAnimationIntegrationTests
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
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                          owners = [(node, next(obj for obj in scene.objects if obj.get("mt_node_index") == node
                                                               and obj.animation_data is not None and obj.animation_data.action is not None
                                                               and obj.animation_data.action.get("mt_node_index") == node)) for node in (1, 2)]
                                          meshes = [next(obj for obj in scene.objects if obj.get("mt_node_index") == node
                                                         and obj.get("mt_primitive_index") == 0) for node in (1, 4)]
                                          result = {
                                              "background": bpy.app.background, "fps": scene.render.fps, "actions": len(actions),
                                              "jointRestOnlyActions": sum(action["mt_node_index"] == 2 and not json.loads(action["mt_animation_channels"])
                                                                          for action in actions), "samples": []
                                          }
                                          for clip in (0, 1, 2, 3, 0):
                                              for node, owner in owners:
                                                  matching = [action for action in actions if action["mt_animation_index"] == clip and action["mt_node_index"] == node]
                                                  assert len(matching) == 1, "Missing original-node action or automatic rest-only action"
                                                  owner.animation_data.action = matching[0]
                                                  owner.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0.0, 0.3125, 0.875, 1.5, 2.0):
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  undo_basis = root.evaluated_get(graph).matrix_world.inverted()
                                                  sample = {"clip": clip, "time": seconds, "owners": [], "meshes": []}
                                                  for node, owner in owners:
                                                      evaluated = owner.evaluated_get(graph)
                                                      sample["owners"].append({"node": node,
                                                          "parentInverse": [float(value) for row in evaluated.matrix_parent_inverse.transposed() for value in row],
                                                          "basis": [float(value) for row in evaluated.matrix_basis.transposed() for value in row]})
                                                  for node, obj in zip((1, 4), meshes):
                                                      evaluated = obj.evaluated_get(graph)
                                                      mesh = evaluated.to_mesh()
                                                      try:
                                                          source_world = undo_basis @ evaluated.matrix_world
                                                          sample["meshes"].append({"node": node, "vertices": [list(source_world @ vertex.co) for vertex in mesh.vertices]})
                                                      finally:
                                                          evaluated.to_mesh_clear()
                                                  result["samples"].append(sample)
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536, "Readback exceeded its bounded receipt"
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly int[] ClipOrder = [0, 1, 2, 3, 0];
    private static readonly float[] SampleTimes = [0, .3125f, .875f, 1.5f, 2];

    /// <summary>
    ///     Switches full matrices, TRS with a basis, ordinary TRS and basis-only clips while checking automatic rest
    ///     restoration.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedMatrixActionsPreserveAffineCompositionAndRestoration()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender matrix integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = Document();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        var blendPath = Path.Combine(tree.OutputDirectory, "matrix-animation.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        var scriptPath = Path.Combine(tree.Root, "matrix-readback.py");
        var receiptPath = Path.Combine(tree.Root, "matrix-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender matrix animation readback")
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

    /// <summary>
    ///     Creates asymmetric parented rigid geometry and a two-joint affine skin under four different clip transform
    ///     modes.
    /// </summary>
    private static ModelDocument Document()
    {
        var rigid = new ScenePrimitive("rigid", BlendTestDocuments.Triangle(), [0, 1, 2]);
        var skinned = new ScenePrimitive("skin", BlendTestDocuments.Triangle(), [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1], [.75f, .25f, .25f, .75f, .5f, .5f]));
        var rest = new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .4f),
            new Vector3(1, 2, .5f));
        SceneAnimation[] clips =
        [
            new("same", [], matrixTracks:
            [
                new SceneMatrixTrack(1, [0, 2],
                    [BlendMatrixAnimationTests.Asymmetric(-1), BlendMatrixAnimationTests.Asymmetric(1.5f)],
                    SceneMatrixInterpolation.LinearClamped),
                new SceneMatrixTrack(2, [0, 2],
                    [BlendMatrixAnimationTests.Asymmetric(1), BlendMatrixAnimationTests.Asymmetric(-.5f)],
                    SceneMatrixInterpolation.LinearClamped)
            ], durationSeconds: 2),
            new("same", [],
                transformTracks:
                [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 2], [1, 2, 3, -2, 1, .5f])],
                transformBases: [new SceneTransformBasis(1, BlendMatrixAnimationTests.Asymmetric(.125f))],
                durationSeconds: 2),
            new("same", [],
                transformTracks:
                [new SceneTransformTrack(1, SceneTransformProperty.Scale, [0, 2], [.5f, 1, 1, 1, 2, .75f])],
                durationSeconds: 2),
            new("same", [], transformBases: [new SceneTransformBasis(1, BlendMatrixAnimationTests.Asymmetric(-.5f))],
                durationSeconds: 2)
        ];
        return new ModelDocument("fixture", "matrix actions", [new SceneDefinition("scene", [0, 4])],
            [
                new SceneNode("same",
                    new SceneTrs(new Vector3(2, -1, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .25f),
                        new Vector3(1.5f, .75f, 1)), [1, 2]),
                new SceneNode("same", rest, meshIndex: 0),
                new SceneNode("same", BlendMatrixAnimationTests.Asymmetric(.5f), [3]),
                new SceneNode("same", BlendMatrixAnimationTests.Asymmetric(-.25f)),
                new SceneNode("same", Matrix4x4.CreateTranslation(10, 20, 30), meshIndex: 1, skinIndex: 0)
            ],
            [new SceneMesh("rigid", [rigid]), new SceneMesh("skin", [skinned])], animations: clips,
            skins:
            [
                new SceneSkin("skin", [2, 3],
                    [BlendMatrixAnimationTests.Asymmetric(0), Matrix4x4.CreateTranslation(0, -1, 0)], 2)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Compares actual RNA matrix components and evaluated mesh vertices with independent source pose sampling.</summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.Equal(8, receipt.GetProperty("actions").GetInt32());
        Assert.Equal(3, receipt.GetProperty("jointRestOnlyActions").GetInt32());
        var observations = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SampleTimes.Length, observations.Length);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var cursor = 0;
        foreach (var clipIndex in ClipOrder)
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, clipIndex, time, token);
            var clip = source.Animations[clipIndex];
            var sample = observations[cursor++];
            Assert.Equal(clipIndex, sample.GetProperty("clip").GetInt32());
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            foreach (var owner in sample.GetProperty("owners").EnumerateArray())
            {
                var node = owner.GetProperty("node").GetInt32();
                var matrixTrack = clip.MatrixTracks.SingleOrDefault(track => track.NodeIndex == node);
                var basis = clip.TransformBases.SingleOrDefault(value => value.NodeIndex == node);
                var expectedParentInverse = matrixTrack is not null
                    ? new SceneMatrixCurve(matrixTrack, token).Sample(time, token)
                    : basis?.PostTransform ?? (source.Nodes[node].LocalTrs.HasValue
                        ? Matrix4x4.Identity
                        : source.Nodes[node].LocalTransform);
                AssertNear(BlendMatrixAnimationTests.Components(expectedParentInverse),
                    owner.GetProperty("parentInverse"), .0002f);
                var expectedBasis = matrixTrack is not null || !source.Nodes[node].LocalTrs.HasValue
                    ? Matrix4x4.Identity
                    : TrsWithoutPostTransform(source, clip, node, time);
                AssertNear(BlendMatrixAnimationTests.Components(expectedBasis), owner.GetProperty("basis"), .0002f);
            }

            foreach (var mesh in sample.GetProperty("meshes").EnumerateArray())
            {
                var node = mesh.GetProperty("node").GetInt32();
                var instance = Assert.Single(pose.Instances.Select((value, index) => (value, index)),
                    pair => pair.value.NodeIndex == node);
                var expected = pose.GetWorldPositions(instance.index).Span;
                var actual = mesh.GetProperty("vertices");
                Assert.Equal(expected.Length, actual.GetArrayLength());
                for (var vertex = 0; vertex < expected.Length; vertex++)
                {
                    var point = new Vector3(actual[vertex][0].GetSingle(), actual[vertex][1].GetSingle(),
                        actual[vertex][2].GetSingle());
                    Assert.InRange(Vector3.Distance(expected[vertex], point), 0, .0005f);
                }
            }
        }
    }

    /// <summary>Evaluates this fixture's ordinary independent numeric TRS channels without composing its post-transform.</summary>
    private static Matrix4x4 TrsWithoutPostTransform(ModelDocument source, SceneAnimation clip, int node, float time)
    {
        var rest = source.Nodes[node].LocalTrs!.Value;
        var translation = rest.Translation;
        var scale = rest.Scale;
        foreach (var track in clip.TransformTracks.Where(track => track.NodeIndex == node))
        {
            var values = track.Values;
            var u = Math.Clamp(time / 2, 0, 1);
            var value = Vector3.Lerp(new Vector3(values[0], values[1], values[2]),
                new Vector3(values[3], values[4], values[5]), u);
            if (track.Property == SceneTransformProperty.Translation)
            {
                translation = value;
            }
            else
            {
                scale = value;
            }
        }

        return new SceneTrs(translation, rest.Rotation, scale).ToMatrix();
    }

    /// <summary>Checks every serialized matrix component, so asymmetric terms detect transposed RNA indexing.</summary>
    private static void AssertNear(float[] expected, JsonElement actual, float tolerance)
    {
        Assert.Equal(expected.Length, actual.GetArrayLength());
        for (var component = 0; component < expected.Length; component++)
        {
            Assert.InRange(actual[component].GetSingle(), expected[component] - tolerance,
                expected[component] + tolerance);
        }
    }
}
