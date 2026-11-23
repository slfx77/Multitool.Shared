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
///     Checks actual saved matrix-clock actions, affine ancestry and automatic rest restoration against original Core
///     poses.
/// </summary>
public sealed class BlendMatrixClockIntegrationTests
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
                                          mesh_owner = next(obj for obj in scene.objects if obj.get("mt_node_index") == 2 and obj.get("mt_primitive_index") == 0)
                                          curves = []
                                          for action in actions:
                                              bag = action.layers[0].strips[0].channelbag(action.slots[0])
                                              for curve in bag.fcurves:
                                                  if curve.data_path == "matrix_parent_inverse" and curve.array_index == 0:
                                                      curves.append({"clip": action["mt_animation_index"], "node": action["mt_node_index"],
                                                          "keys": [{"co": list(point.co), "left": list(point.handle_left),
                                                                    "right": list(point.handle_right), "mode": point.interpolation}
                                                                   for point in curve.keyframe_points]})
                                          result = {"background": bpy.app.background, "fps": scene.render.fps, "actions": len(actions), "curves": curves,
                                                    "restOnlyActions": sum(action["mt_node_index"] == 2 and not json.loads(action["mt_animation_channels"]) for action in actions),
                                                    "sources": json.loads(scene["mt_animation_sources"]), "samples": []}
                                          for clip in (0, 1, 0):
                                              for node, owner in owners:
                                                  matching = [action for action in actions if action["mt_animation_index"] == clip and action["mt_node_index"] == node]
                                                  assert len(matching) == 1
                                                  owner.animation_data.action = matching[0]
                                                  owner.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0, 0.1875, 0.4375, 0.8125, 1.0625, 1.4375, 1.75, 2, 0.3125, 1.25):
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  sample = {"clip": clip, "time": seconds, "owners": []}
                                                  for node, owner in owners:
                                                      evaluated = owner.evaluated_get(graph)
                                                      sample["owners"].append({"node": node,
                                                          "parentInverse": [float(value) for row in evaluated.matrix_parent_inverse.transposed() for value in row],
                                                          "basis": [float(value) for row in evaluated.matrix_basis.transposed() for value in row]})
                                                  evaluated = mesh_owner.evaluated_get(graph)
                                                  source_world = root.evaluated_get(graph).matrix_world.inverted() @ evaluated.matrix_world
                                                  mesh = evaluated.to_mesh()
                                                  try:
                                                      sample["vertices"] = [list(source_world @ vertex.co) for vertex in mesh.vertices]
                                                  finally:
                                                      evaluated.to_mesh_clear()
                                                  result["samples"].append(sample)
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly int[] ClipOrder = [0, 1, 0];

    private static readonly float[] SampleTimes =
        [0, .1875f, .4375f, .8125f, 1.0625f, 1.4375f, 1.75f, 2, .3125f, 1.25f];

    /// <summary>Reopens two rich clocked matrix clips and measures RNA components and evaluated vertices over thirty poses.</summary>
    [Fact(Explicit = true)]
    public async Task SavedMatrixClocksPreserveAffineParentsAndRestoration()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender matrix-clock integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = BlendMatrixClockTests.NativeDocument();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var blendPath = Path.Combine(tree.OutputDirectory, "matrix-clocks.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token)).Outcome);
        var scriptPath = Path.Combine(tree.Root, "matrix-clock-readback.py");
        var receiptPath = Path.Combine(tree.Root, "matrix-clock-readback.json");
        await File.WriteAllTextAsync(scriptPath, ReadbackScript, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", scriptPath, "--",
                     blendPath, receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender matrix clock readback")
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
    ///     Compares every owner with its complete local matrix and the parented mesh with the original evaluator's world
    ///     positions.
    /// </summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.Equal(4, receipt.GetProperty("actions").GetInt32());
        Assert.Equal(1, receipt.GetProperty("restOnlyActions").GetInt32());
        var persisted = receipt.GetProperty("sources").EnumerateArray().ToArray();
        Assert.Equal([0, 1], persisted.Select(value => value.GetProperty("sourceIndex").GetInt32()));
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            BlendMatrixClockTests.AssertMetadata(source.Animations[clip], persisted[clip].GetProperty("metadata"));
        }

        foreach (var curve in receipt.GetProperty("curves").EnumerateArray())
        {
            var clip = source.Animations[curve.GetProperty("clip").GetInt32()];
            var node = curve.GetProperty("node").GetInt32();
            var declaration = BlendAnimationCurves.Enumerate(clip)
                .SingleOrDefault(value => value.Node == node && value.Property == "LocalMatrix");
            if (declaration is null)
            {
                continue; // The existing pose checks verify the rest-only action.
            }

            var lowered = BlendAnimationCurves.Lower(declaration, token);
            var keys = curve.GetProperty("keys").EnumerateArray().ToArray();
            Assert.Equal(lowered.Times.Count, keys.Length);
            for (var key = 0; key < keys.Length; key++)
            {
                Assert.Equal(lowered.Times[key] * 32, keys[key].GetProperty("co")[0].GetSingle());
                var cubic = lowered.Interpolation == SceneInterpolation.CubicSpline;
                Assert.Equal(lowered.Values[(key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * 16],
                    keys[key].GetProperty("co")[1].GetSingle());
            }
        }

        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SampleTimes.Length, samples.Length);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        double maximumMatrix = 0, maximumBasis = 0, maximumVertex = 0;
        var cursor = 0;
        foreach (var clip in ClipOrder)
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, clip, time, token);
            var sample = samples[cursor++];
            Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            foreach (var owner in sample.GetProperty("owners").EnumerateArray())
            {
                var node = owner.GetProperty("node").GetInt32();
                var expectedMatrix = BlendMatrixAnimationTests.Components(pose.LocalMatrices.Span[node]);
                var actualMatrix = owner.GetProperty("parentInverse");
                var matrixError = MaximumError(expectedMatrix, actualMatrix);
                if (matrixError > .0005)
                {
                    TestContext.Current.TestOutputHelper?.WriteLine(
                        $"Matrix mismatch: clip={clip}, time={time:R}, node={node}, expected=[{string.Join(',', expectedMatrix)}], actual={actualMatrix.GetRawText()}.");
                }

                maximumMatrix = Math.Max(maximumMatrix, matrixError);
                maximumBasis = Math.Max(maximumBasis,
                    MaximumError(BlendMatrixAnimationTests.Components(Matrix4x4.Identity), owner.GetProperty("basis")));
            }

            var expected = pose.GetWorldPositions(0).Span;
            var actual = sample.GetProperty("vertices");
            Assert.Equal(expected.Length, actual.GetArrayLength());
            for (var vertex = 0; vertex < expected.Length; vertex++)
            {
                var point = new Vector3(actual[vertex][0].GetSingle(), actual[vertex][1].GetSingle(),
                    actual[vertex][2].GetSingle());
                maximumVertex = Math.Max(maximumVertex, Vector3.Distance(expected[vertex], point));
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Measured matrix-clock native maxima: matrix={maximumMatrix:G9}, identity basis={maximumBasis:G9}, world vertex={maximumVertex:G9}.");
        if (maximumMatrix > .0005)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"Native matrix curve diagnostics: {receipt.GetProperty("curves").GetRawText()}");
        }

        Assert.InRange(maximumMatrix, 0, .0005);
        Assert.InRange(maximumBasis, 0, .000001);
        Assert.InRange(maximumVertex, 0, .002);
    }

    /// <summary>Measures the complete sixteen-component affine difference without attempting decomposition.</summary>
    private static double MaximumError(ReadOnlySpan<float> expected, JsonElement actual)
    {
        Assert.Equal(expected.Length, actual.GetArrayLength());
        var maximum = 0d;
        for (var component = 0; component < expected.Length; component++)
        {
            maximum = Math.Max(maximum, Math.Abs((double)actual[component].GetSingle() - expected[component]));
        }

        return maximum;
    }
}
