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

/// <summary>Checks native quaternion component polynomials after saving, reopening and switching source clips.</summary>
public sealed class BlendQuaternionPolynomialIntegrationTests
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
                                          assert len(actions) == 2, "Each duplicate-named source clip must retain its own complete action"
                                          result = {"background": bpy.app.background, "fps": scene.render.fps,
                                                    "actionClips": sorted(action["mt_animation_index"] for action in actions),
                                                    "sources": json.loads(scene["mt_animation_sources"]), "samples": []}
                                          for clip in (0, 1, 0):
                                              matching = [action for action in actions if action["mt_animation_index"] == clip and action["mt_node_index"] == 1]
                                              assert len(matching) == 1
                                              obj.animation_data.action = matching[0]
                                              obj.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0, 0.125, 0.21875, 0.4375, 0.5, 0.78125, 1.328125, 1.75, 2.125, 0.34375, 1.109375, 0.125):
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

    private static readonly int[] ClipOrder = [0, 1, 0];

    private static readonly float[] SampleTimes =
        [0, .125f, .21875f, .4375f, .5f, .78125f, 1.328125f, 1.75f, 2.125f, .34375f, 1.109375f, .125f];

    /// <summary>
    ///     Measures actual normalized orientations, local matrices and evaluated geometry against Core's original source
    ///     curves.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedPolynomialActionsPreserveBothPoliciesAndClipRestoration()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender quaternion polynomial integration.");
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
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var blendPath = Path.Combine(tree.OutputDirectory, "quaternion-polynomials.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        var scriptPath = Path.Combine(tree.Root, "polynomial-readback.py");
        var receiptPath = Path.Combine(tree.Root, "polynomial-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender quaternion polynomial readback")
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
    ///     Uses duplicate labels, a transformed parent, nonidentity rest TRS and different partial companions for both
    ///     polynomial actions.
    /// </summary>
    private static ModelDocument Document()
    {
        SceneAnimation[] clips =
        [
            new("same", [], transformTracks:
            [
                BlendQuaternionPolynomialTests.SafeTrack(SceneInterpolation.CubicSpline, 1),
                new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                    state: SceneAnimationChannelState.Constant, staticValue: [-.5f, 1, .25f])
            ], durationSeconds: 2.125f),
            new("same", [], transformTracks:
            [
                BlendQuaternionPolynomialTests.SafeTrack(SceneInterpolation.Hermite, 1),
                new SceneTransformTrack(1, SceneTransformProperty.Scale, [], [],
                    state: SceneAnimationChannelState.Constant, staticValue: [1.25f, .75f, 1.5f])
            ], durationSeconds: 2.125f)
        ];
        return new ModelDocument("fixture", "native quaternion polynomials", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same",
                    new SceneTrs(new Vector3(2, -.5f, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f),
                        new Vector3(1.25f, .75f, 1)), [1]),
                new SceneNode("same",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f),
                        new Vector3(.5f, 2, 1.25f)), meshIndex: 0)
            ],
            [new SceneMesh("same", [new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            animations: clips,
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>
    ///     Checks retained source ordinals and reports measured native errors separately from the continuous coefficient
    ///     certificate.
    /// </summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.Equal([0, 1], receipt.GetProperty("actionClips").EnumerateArray().Select(value => value.GetInt32()));
        var persisted = receipt.GetProperty("sources").EnumerateArray().ToArray();
        Assert.Equal([0, 1], persisted.Select(value => value.GetProperty("sourceIndex").GetInt32()));
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            var metadata = persisted[clip].GetProperty("metadata");
            Assert.Equal("same", metadata.GetProperty("sourceName").GetString());
            var declaration = Assert.Single(metadata.GetProperty("channels").EnumerateArray(), value =>
                value.GetProperty("property").GetString() == "Rotation" &&
                value.GetProperty("sourceTrack").GetInt32() == 0);
            BlendQuaternionPolynomialTests.AssertDescriptor(source.Animations[clip].TransformTracks[0], declaration);
        }

        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SampleTimes.Length, samples.Length);
        var maximumAngle = 0d;
        var maximumMatrixError = 0d;
        var maximumVertexError = 0d;
        var cursor = 0;
        foreach (var clip in ClipOrder)
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, clip, time, token);
            var sample = samples[cursor++];
            Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            var local = pose.LocalMatrices.Span[1];
            maximumMatrixError = Math.Max(maximumMatrixError,
                MaximumError(BlendMatrixAnimationTests.Components(local), sample.GetProperty("matrix")));
            Assert.True(Matrix4x4.Decompose(local, out _, out var expectedRotation, out _));
            var actual = sample.GetProperty("rotation");
            var quaternion = new Quaternion(actual[0].GetSingle(), actual[1].GetSingle(), actual[2].GetSingle(),
                actual[3].GetSingle());
            maximumAngle = Math.Max(maximumAngle,
                BlendQuaternionPolynomialTests.AngleDegrees(expectedRotation, quaternion));
            var vertices = sample.GetProperty("vertices");
            var expected = pose.GetWorldPositions(0).Span;
            Assert.Equal(expected.Length, vertices.GetArrayLength());
            for (var vertex = 0; vertex < expected.Length; vertex++)
            {
                maximumVertexError = Math.Max(maximumVertexError,
                    MaximumError([expected[vertex].X, expected[vertex].Y, expected[vertex].Z], vertices[vertex]));
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Measured native maxima: orientation={maximumAngle:G9} degrees, local matrix={maximumMatrixError:G9}, world vertex={maximumVertexError:G9}.");
        Assert.InRange(maximumAngle, 0, .1);
        Assert.InRange(maximumMatrixError, 0, .003);
        Assert.InRange(maximumVertexError, 0, .005);
    }

    /// <summary>Measures the largest absolute component difference without hiding the actual observed error.</summary>
    private static double MaximumError(ReadOnlySpan<float> expected, JsonElement actual)
    {
        Assert.Equal(expected.Length, actual.GetArrayLength());
        var result = 0d;
        for (var component = 0; component < expected.Length; component++)
        {
            result = Math.Max(result, Math.Abs((double)actual[component].GetSingle() - expected[component]));
        }

        return result;
    }
}
