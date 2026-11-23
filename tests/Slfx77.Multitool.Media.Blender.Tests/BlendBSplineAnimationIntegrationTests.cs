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

/// <summary>Checks saved native spline playback against original source poses after switching clips.</summary>
public sealed class BlendBSplineAnimationIntegrationTests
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
                                          obj = next(obj for obj in scene.objects if obj.get("mt_node_index") == 1 and obj.get("mt_primitive_index") == 0)
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                          assert len(actions) == 2, "Exact source owner must retain both complete clips"
                                          result = {"background": bpy.app.background, "fps": scene.render.fps,
                                                    "actionClips": sorted(action["mt_animation_index"] for action in actions),
                                                    "sources": json.loads(scene["mt_animation_sources"]), "samples": []}
                                          for clip in (1, 2, 1):
                                              matching = [action for action in actions if action["mt_animation_index"] == clip and action["mt_node_index"] == 1]
                                              assert len(matching) == 1
                                              obj.animation_data.action = matching[0]
                                              obj.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0, 0.1875, 0.46875, 0.90625, 1.34375, 1.84375, 2.25):
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  evaluated = obj.evaluated_get(graph)
                                                  orientation = evaluated.matrix_basis.to_quaternion().normalized()
                                                  source_world = root.evaluated_get(graph).matrix_world.inverted() @ evaluated.matrix_world
                                                  mesh = evaluated.to_mesh()
                                                  try:
                                                      vertices = [list(source_world @ vertex.co) for vertex in mesh.vertices]
                                                  finally:
                                                      evaluated.to_mesh_clear()
                                                  result["samples"].append({"clip": clip, "time": seconds,
                                                      "matrix": [float(value) for row in evaluated.matrix_basis.transposed() for value in row],
                                                      "rotation": [orientation.x, orientation.y, orientation.z, orientation.w], "vertices": vertices})
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly int[] ClipOrder = [1, 2, 1];
    private static readonly float[] SampleTimes = [0, .1875f, .46875f, .90625f, 1.34375f, 1.84375f, 2.25f];

    /// <summary>
    ///     Reopens the actual Blender file and validates evaluated geometry, normalized orientation and retained source
    ///     metadata.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedSplineActionsPreserveRawQuaternionPlaybackAndRestoration()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender spline integration.");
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
        var blendPath = Path.Combine(tree.OutputDirectory, "spline-animation.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        var scriptPath = Path.Combine(tree.Root, "spline-readback.py");
        var receiptPath = Path.Combine(tree.Root, "spline-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender spline animation readback")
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

    /// <summary>Creates independent source domains, duplicate labels and a metadata-only prefix before two executable clips.</summary>
    private static ModelDocument Document()
    {
        var translation = BlendBSplineAnimationTests.Track(SceneTransformProperty.Translation,
            BlendBSplineAnimationTests.NumericSpline(3, true), 1);
        var rotation = BlendBSplineAnimationTests.Track(SceneTransformProperty.Rotation,
            BlendBSplineAnimationTests.RotationSpline(false), 1);
        var scale = BlendBSplineAnimationTests.Track(SceneTransformProperty.Scale,
            new SceneBSplineCurve(2, 3, .125f, 1.625f, new[] { 1, 1.5f, .75f, 1.25f, .75f, 1.5f, .5f, 1.25f, 1 }), 1);
        SceneAnimation[] clips =
        [
            new("same", [],
                transformTracks:
                [
                    new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                        state: SceneAnimationChannelState.NotDriven)
                ]),
            new("same", [], transformTracks: [translation, rotation, scale]),
            new("same", [], transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                    state: SceneAnimationChannelState.Constant, staticValue: [-2, .5f, 1])
            ], durationSeconds: 2.25f)
        ];
        return new ModelDocument("fixture", "native splines", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("same",
                    new SceneTrs(new Vector3(2, -.5f, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f),
                        new Vector3(1.25f, .75f, 1)), [1]),
                new SceneNode("same",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f),
                        new Vector3(.5f, 2, 1.25f)), meshIndex: 0)
            ],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            animations: clips,
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Compares evaluated matrices and geometry with Core's original source B-spline sampler.</summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.Equal([1, 2], receipt.GetProperty("actionClips").EnumerateArray().Select(value => value.GetInt32()));
        var persisted = receipt.GetProperty("sources").EnumerateArray().ToArray();
        Assert.Equal([1, 2], persisted.Select(value => value.GetProperty("sourceIndex").GetInt32()));
        var declarations = persisted[0].GetProperty("metadata").GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(3, declarations.Length);
        for (var index = 0; index < declarations.Length; index++)
        {
            var track = source.Animations[1].TransformTracks[index];
            Assert.Equal("BSpline", declarations[index].GetProperty("interpolation").GetString());
            BlendBSplineAnimationTests.AssertDescriptor(track.Spline!, declarations[index].GetProperty("spline"));
            Assert.Empty(track.Times);
            Assert.Empty(track.Values);
        }

        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SampleTimes.Length, samples.Length);
        var cursor = 0;
        foreach (var clip in ClipOrder)
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, clip, time, token);
            var sample = samples[cursor++];
            Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            var local = pose.LocalMatrices.Span[1];
            AssertNear(BlendMatrixAnimationTests.Components(local), sample.GetProperty("matrix"), .003f);
            Assert.True(Matrix4x4.Decompose(local, out _, out var expectedRotation, out _));
            var actual = sample.GetProperty("rotation");
            var quaternion = new Quaternion(actual[0].GetSingle(), actual[1].GetSingle(), actual[2].GetSingle(),
                actual[3].GetSingle());
            Assert.InRange(AngleDegrees(expectedRotation, quaternion), 0, .1);
            var vertices = sample.GetProperty("vertices");
            var expected = pose.GetWorldPositions(0).Span;
            Assert.Equal(expected.Length, vertices.GetArrayLength());
            for (var vertex = 0; vertex < expected.Length; vertex++)
            {
                AssertNear([expected[vertex].X, expected[vertex].Y, expected[vertex].Z], vertices[vertex], .005f);
            }
        }
    }

    /// <summary>Checks concrete numeric components with a bound sufficient for the admitted angular error.</summary>
    private static void AssertNear(ReadOnlySpan<float> expected, JsonElement actual, float tolerance)
    {
        Assert.Equal(expected.Length, actual.GetArrayLength());
        for (var component = 0; component < expected.Length; component++)
        {
            Assert.InRange(actual[component].GetSingle(), expected[component] - tolerance,
                expected[component] + tolerance);
        }
    }

    /// <summary>Normalizes both evaluated orientations in double precision before measuring rotation error.</summary>
    private static double AngleDegrees(Quaternion expected, Quaternion actual)
    {
        var dot = (double)expected.X * actual.X + (double)expected.Y * actual.Y + (double)expected.Z * actual.Z +
                  (double)expected.W * actual.W;
        var a = (double)expected.X * expected.X + (double)expected.Y * expected.Y + (double)expected.Z * expected.Z +
                (double)expected.W * expected.W;
        var b = (double)actual.X * actual.X + (double)actual.Y * actual.Y + (double)actual.Z * actual.Z +
                (double)actual.W * actual.W;
        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / Math.Sqrt(a * b), 0, 1)) * 180 / Math.PI;
    }
}
