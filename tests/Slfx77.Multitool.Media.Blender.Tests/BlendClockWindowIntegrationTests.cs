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
///     Plays saved clocked clips without an authored duration in actual Blender and compares them with Core inside
///     the derived window, the window the GLB writer also uses.
/// </summary>
public sealed class BlendClockWindowIntegrationTests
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
                                          obj = next(obj for obj in scene.objects if obj.get("mt_node_index") == 0 and obj.get("mt_primitive_index") == 0)
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action and action["mt_node_index"] == 0]
                                          assert sorted(action["mt_animation_index"] for action in actions) == [0, 1]
                                          result = {"background": bpy.app.background, "fps": scene.render.fps,
                                                    "durations": [action["mt_duration_seconds"] for action in actions], "samples": []}
                                          for clip in (0, 1, 0):
                                              matching = [action for action in actions if action["mt_animation_index"] == clip]
                                              assert len(matching) == 1
                                              obj.animation_data.action = matching[0]
                                              obj.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0, 0.125, 0.3125, 0.5, 0.78125, 1.0, 1.328125, 1.46875, 0.21875):
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  evaluated = obj.evaluated_get(graph)
                                                  source_world = root.evaluated_get(graph).matrix_world.inverted() @ evaluated.matrix_world
                                                  mesh = evaluated.to_mesh()
                                                  try:
                                                      vertices = [list(source_world @ vertex.co) for vertex in mesh.vertices]
                                                  finally:
                                                      evaluated.to_mesh_clear()
                                                  result["samples"].append({"clip": clip, "time": seconds,
                                                      "matrix": [float(value) for row in evaluated.matrix_basis.transposed() for value in row],
                                                      "vertices": vertices})
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly int[] ClipOrder = [0, 1, 0];

    // Inside the 1.5 s windows and clear of the Loop wrap at 1.5 s, where two keys lie one Float32 step apart and
    // Blender's F-curve key search treats them as one key.
    private static readonly float[] SampleTimes = [0, .125f, .3125f, .5f, .78125f, 1, 1.328125f, 1.46875f, .21875f];

    /// <summary>
    ///     A Loop clip and a Clamp clip, both without a duration, reopen with 1.5-second actions whose poses match
    ///     Core; comparing each clip with the other clip's source fails, so the check discriminates.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedDerivedWindowClipsMatchCoreInsideTheirWindow()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender clock-window integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = Document();
        Assert.All(source.Animations, clip => Assert.Null(clip.DurationSeconds));
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        foreach (var clip in new[] { 0, 1 })
        {
            BlendFidelityRows.Expect(
                BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(clip), "playback-window"),
                ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationClockWindow);
        }

        var blendPath = Path.Combine(tree.OutputDirectory, "clock-window.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token)).Outcome);
        var scriptPath = Path.Combine(tree.Root, "clock-window-readback.py");
        var receiptPath = Path.Combine(tree.Root, "clock-window-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender clock-window readback")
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

    /// <summary>Compares every sample with its own clip and, as the control, with the other clip.</summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        // Both derived windows are 1.5 s: one Loop interval, and the time the half-speed Clamp takes to reach its stop.
        Assert.All(receipt.GetProperty("durations").EnumerateArray(), value => Assert.Equal(1.5, value.GetDouble(), 6));
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SampleTimes.Length, samples.Length);
        double own = 0, swapped = double.MaxValue;
        var cursor = 0;
        foreach (var clip in ClipOrder)
        foreach (var time in SampleTimes)
        {
            var sample = samples[cursor++];
            Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            var ownError = Error(evaluator, pose, clip, time, sample, token);
            own = Math.Max(own, ownError);
            // Control: the other clip's source pose at the same time is far from what Blender played.
            swapped = Math.Min(swapped, Error(evaluator, pose, 1 - clip, time, sample, token));
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Derived-window clips: own maximum {own:G9}; swapped-clip minimum {swapped:G9}.");
        Assert.InRange(own, 0, .001);
        Assert.True(swapped > .05, $"The swapped-clip control does not discriminate: {swapped:G9}.");
    }

    /// <summary>Returns the larger of the local-matrix component error and the world-vertex distance.</summary>
    private static double Error(ScenePoseEvaluator evaluator, ScenePoseWorkspace pose, int clip, float time,
        JsonElement sample, CancellationToken token)
    {
        evaluator.EvaluateClip(pose, clip, time, token);
        var local = BlendMatrixAnimationTests.Components(pose.LocalMatrices.Span[0]);
        var matrix = sample.GetProperty("matrix");
        double maximum = 0;
        for (var component = 0; component < local.Length; component++)
        {
            maximum = Math.Max(maximum, Math.Abs((double)matrix[component].GetSingle() - local[component]));
        }

        var expected = pose.GetWorldPositions(0).Span;
        var vertices = sample.GetProperty("vertices");
        Assert.Equal(expected.Length, vertices.GetArrayLength());
        for (var vertex = 0; vertex < expected.Length; vertex++)
        {
            maximum = Math.Max(maximum, Vector3.Distance(expected[vertex],
                new Vector3(vertices[vertex][0].GetSingle(), vertices[vertex][1].GetSingle(),
                    vertices[vertex][2].GetSingle())));
        }

        return maximum;
    }

    /// <summary>A Loop clip clock over [0, 1.5) and a half-speed Clamp clip clock from 0.25 to 1, both without a duration.</summary>
    private static ModelDocument Document()
    {
        return new ModelDocument("fixture", "derived clock windows", [new SceneDefinition("same", [0])],
            [new SceneNode("same", new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("same", [new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2])])], animations:
            [
                new SceneAnimation("same", [], clock: new SceneAnimationClock(1, 0, 0, 1.5f, SceneAnimationCycle.Loop),
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, .75f, 1.5f],
                            [0, 0, 0, 1, 2, 0, 0, 0, 3]),
                        new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1.5f], [1, 1, 1, 2, .5f, 1])
                    ]),
                new SceneAnimation("same", [],
                    clock: new SceneAnimationClock(.5f, .25f, 0, 1, SceneAnimationCycle.Clamp), transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [2, 0, 0, 0, 1, 1]),
                        new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [.5f, .5f, .5f, 1, 1, 2])
                    ])
            ], units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }
}
