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

/// <summary>Opt-in saved-file evidence from the actual Blender importer and dependency-graph evaluator.</summary>
public sealed class BlendNativeAnimationIntegrationTests
{
    private const string ReadbackScript = """
                                          import bpy
                                          import json
                                          import math
                                          import sys

                                          blend_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                          bpy.ops.wm.open_mainfile(filepath=blend_path)
                                          scene = bpy.context.scene
                                          nodes = [next(obj for obj in scene.objects if obj.get("mt_node_index") == index
                                                        and obj.get("mt_primitive_index") == 0) for index in range(2)]
                                          owners = [(index, False, obj) for index, obj in enumerate(nodes)]
                                          owners += [(index, True, obj.data.shape_keys) for index, obj in enumerate(nodes)]
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                          result = {
                                              "background": bpy.app.background,
                                              "fps": scene.render.fps,
                                              "independentMeshes": nodes[0].data != nodes[1].data,
                                              "independentShapeKeys": nodes[0].data.shape_keys != nodes[1].data.shape_keys,
                                              "actions": [], "owners": [], "samples": []
                                          }
                                          for action in actions:
                                              channels = json.loads(action["mt_animation_channels"])
                                              result["actions"].append({
                                                  "identity": "%s/%s/%s" % (action["mt_animation_index"], action["mt_node_index"],
                                                                            action.get("mt_primitive_index", "object")),
                                                  "clip": action["mt_animation_index"], "node": action["mt_node_index"],
                                                  "morph": "mt_primitive_index" in action, "sourceName": action["mt_name"],
                                                  "fakeUser": action.use_fake_user, "slots": len(action.slots),
                                                  "channels": [[c["sourceDomain"], c["sourceTrack"], c["node"], c["property"],
                                                                c["componentOffset"], c["width"]] for c in channels]
                                              })
                                          for node, morph, owner in owners:
                                              data = owner.animation_data
                                              result["owners"].append({
                                                  "activeClip": data.action["mt_animation_index"],
                                                  "allMuted": all(track.mute for track in data.nla_tracks),
                                                  "stashedClips": sorted(strip.action["mt_animation_index"]
                                                                         for track in data.nla_tracks for strip in track.strips)
                                              })
                                          # Switch away and back after reopening; partial channels must restore authored rest components.
                                          for clip in (0, 1, 0):
                                              for node, morph, owner in owners:
                                                  matching = [a for a in actions if a["mt_animation_index"] == clip and a["mt_node_index"] == node
                                                              and ("mt_primitive_index" in a) == morph]
                                                  assert len(matching) == 1, "Missing or repeated exact action owner"
                                                  owner.animation_data.action = matching[0]
                                                  owner.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in (0.0625, 0.3125, 0.9375, 2.25):
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  for node, obj in enumerate(nodes):
                                                      evaluated = obj.evaluated_get(graph)
                                                      result["samples"].append({
                                                          "clip": clip, "node": node, "time": seconds,
                                                          "matrix": [float(value) for row in evaluated.matrix_basis.transposed() for value in row],
                                                          "euler": list(evaluated.rotation_euler),
                                                          "weights": [block.value for block in obj.data.shape_keys.key_blocks[1:]]
                                                      })
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536, "Readback exceeded its bounded receipt"
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    /// <summary>Reopens an actual blend and compares independently selected native actions with source sampling.</summary>
    /// <remarks>
    ///     Requires both explicit-test selection and MULTITOOL_BLENDER_PATH. Both owned processes run
    ///     in the background with deadlines, cancellation and memory limits; no Blender window is opened.
    /// </remarks>
    [Fact(Explicit = true)]
    public async Task SavedNativeActionsPreserveSourceSamplingAndIndependentPlacements()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to opt into actual headless Blender integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable),
            "MULTITOOL_BLENDER_PATH must be an absolute executable path.");
        Assert.True(File.Exists(executable), "MULTITOOL_BLENDER_PATH must name an installed Blender executable.");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var document = Document();
        var writer = BlendTestWriter.Create(tree);
        var bag = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable,
            ["blender-memory"] = "2",
            ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(bag, token);
        var plan = writer.Plan(document, environment, BlendTestWriter.Options(bag: bag), token);
        var blendPath = Path.Combine(tree.OutputDirectory, "native-animation.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        Assert.True(new FileInfo(blendPath).Length > 0);

        var scriptPath = Path.Combine(tree.Root, "readback.py");
        var receiptPath = Path.Combine(tree.Root, "readback.json");
        await File.WriteAllTextAsync(scriptPath, ReadbackScript, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python",
                     scriptPath, "--", blendPath, receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender animation readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var readback = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(readback.ExitCode == 0,
            $"Blender readback exited {readback.ExitCode}: {readback.StandardError}\n{Encoding.UTF8.GetString(readback.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 64 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        AssertReceipt(document, receipt.RootElement, token);
    }

    /// <summary>
    ///     Creates duplicate-named clips and placements with unequal intervals, independent axes and partial morph
    ///     drivers.
    /// </summary>
    private static ModelDocument Document()
    {
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [.125f, .625f, 2],
        [
            0, 0, 0, 1, 2, 3, 1.5f, -.25f, .75f,
            -.25f, .75f, .5f, 3, -1, 4, -2, .5f, 1,
            .5f, -1, .25f, -2, 1, 2, 0, 0, 0
        ], SceneInterpolation.Hermite);
        var scale = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, .5f, 2],
            [1, 1.5f, .75f, 1.25f, .8f, 1.5f, .8f, 1.2f, 1.1f], SceneInterpolation.Tbc,
            tbcParameters:
            [
                new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(.2f, -.35f, .45f),
                new SceneTbcParameters(0, 0, 0)
            ],
            tbcEndpoints: new SceneTbcEndpointTangents([.15f, .25f, -.1f], [-.2f, .1f, .05f]));
        var euler = new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz,
            new SceneCurve(1, [0, .5f, 2], [0, 2 * MathF.PI, 6 * MathF.PI]),
            new SceneCurve(1, [0, .75f, 2], [.125f, -.25f, .5f], SceneInterpolation.Step),
            new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [.375f]));
        var clips = new SceneAnimation[]
        {
            new("same", [], durationSeconds: 2,
                transformTracks:
                [
                    new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, .75f, 2],
                        [-3, 2, 1, -1, 3, 2, 2, -2, 4]),
                    translation, scale
                ],
                eulerRotationTracks: [euler],
                morphTargetTracks:
                [
                    new SceneMorphTargetTrack(1, 0, new SceneCurve(1, [0, .75f, 2], [.85f, .2f, .65f])),
                    new SceneMorphTargetTrack(0, 0,
                        new SceneCurve(1, [0, .5f, 2], [0, .1f, .6f, .2f, .9f, -.5f, -.1f, .3f, 0],
                            SceneInterpolation.Hermite))
                ]),
            new("same", [], durationSeconds: 2,
                transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
                        state: SceneAnimationChannelState.Constant,
                        staticValue: [.75f, 1.25f, 1.5f]),
                    new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, .75f, 2],
                        [4, 3, 2, -2, 5, 1, 1, 0, 3], SceneInterpolation.Step)
                ],
                morphTargetTracks:
                [
                    new SceneMorphTargetTrack(0, 1, new SceneCurve(1, [0, 1.25f, 2], [.3f, .8f, .4f])),
                    new SceneMorphTargetTrack(1, 1,
                        new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [.4f]))
                ])
        };
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            morphTargets:
            [
                new SceneMorphTarget("same", [Vector3.UnitX, Vector3.Zero, Vector3.Zero]),
                new SceneMorphTarget("same", [Vector3.Zero, Vector3.UnitY, Vector3.Zero])
            ]);
        return new ModelDocument("fixture", "headless native animation", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, Vector3.One),
                    meshIndex: 0),
                new SceneNode("same", new SceneTrs(new Vector3(-3, 2, 1), Quaternion.Identity, new Vector3(1, 2, 1)),
                    meshIndex: 0,
                    morphWeights: [.85f, .7f])
            ],
            [new SceneMesh("shared", [primitive], morphWeights: [.1f, .2f])], animations: clips,
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Checks persisted identities and actual evaluated values against Core, without deriving Blender handles.</summary>
    private static void AssertReceipt(ModelDocument document, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.True(receipt.GetProperty("independentMeshes").GetBoolean());
        Assert.True(receipt.GetProperty("independentShapeKeys").GetBoolean());
        var actions = receipt.GetProperty("actions").EnumerateArray().ToArray();
        Assert.Equal(8, actions.Length);
        Assert.Equal(8,
            actions.Select(action => action.GetProperty("identity").GetString()).Distinct(StringComparer.Ordinal)
                .Count());
        foreach (var action in actions)
        {
            var clip = action.GetProperty("clip").GetInt32();
            var node = action.GetProperty("node").GetInt32();
            var morph = action.GetProperty("morph").GetBoolean();
            Assert.InRange(clip, 0, 1);
            Assert.InRange(node, 0, 1);
            Assert.Equal("same", action.GetProperty("sourceName").GetString());
            Assert.True(action.GetProperty("fakeUser").GetBoolean());
            Assert.Equal(1, action.GetProperty("slots").GetInt32());
            var expected = SourceChannels(document.Animations[clip], node, morph).Order(StringComparer.Ordinal);
            var actual = action.GetProperty("channels").EnumerateArray()
                .Select(channel => string.Join("/", channel.EnumerateArray().Select(component => component.ToString())))
                .Order(StringComparer.Ordinal);
            Assert.Equal(expected, actual);
        }

        var owners = receipt.GetProperty("owners").EnumerateArray().ToArray();
        Assert.Equal(4, owners.Length);
        foreach (var owner in owners)
        {
            Assert.Equal(0, owner.GetProperty("activeClip").GetInt32());
            Assert.True(owner.GetProperty("allMuted").GetBoolean());
            Assert.Equal([0, 1], owner.GetProperty("stashedClips").EnumerateArray().Select(clip => clip.GetInt32()));
        }

        var evaluator = new ScenePoseEvaluator(document, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        var observations = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(24, observations.Length);
        var cursor = 0;
        foreach (var clip in new[] { 0, 1, 0 })
        foreach (var time in new[] { .0625f, .3125f, .9375f, 2.25f })
        {
            evaluator.EvaluateClip(workspace, clip, time, token);
            for (var node = 0; node < 2; node++)
            {
                var sample = observations[cursor++];
                Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
                Assert.Equal(node, sample.GetProperty("node").GetInt32());
                Assert.Equal(time, sample.GetProperty("time").GetSingle());
                var matrix = workspace.LocalMatrices.Span[node];
                float[] expectedMatrix =
                [
                    matrix.M11, matrix.M12, matrix.M13, matrix.M14,
                    matrix.M21, matrix.M22, matrix.M23, matrix.M24, matrix.M31, matrix.M32, matrix.M33, matrix.M34,
                    matrix.M41, matrix.M42, matrix.M43, matrix.M44
                ];
                AssertNear(expectedMatrix, sample.GetProperty("matrix"), 4e-5f);
                AssertNear(workspace.GetMorphWeights(node).Span, sample.GetProperty("weights"), 2e-5f);
                if (node == 0)
                {
                    var angles = new float[3];
                    if (clip == 0)
                    {
                        var track = document.Animations[clip].EulerRotationTracks[0];
                        track.X.Sample(time, angles.AsSpan(0, 1), token);
                        track.Y.Sample(time, angles.AsSpan(1, 1), token);
                        track.Z.Sample(time, angles.AsSpan(2, 1), token);
                    }

                    AssertNear(angles, sample.GetProperty("euler"), 2e-5f);
                    if (clip == 0 && time > .5f)
                    {
                        Assert.True(sample.GetProperty("euler")[0].GetSingle() > 2 * MathF.PI,
                            "Euler winding must survive instead of being wrapped to an equivalent orientation.");
                    }
                }
            }
        }
    }

    /// <summary>Enumerates original source identities independently from exporter channel generation.</summary>
    private static IEnumerable<string> SourceChannels(SceneAnimation clip, int node, bool morph)
    {
        if (morph)
        {
            for (var index = 0; index < clip.MorphTargetTracks.Count; index++)
            {
                if (clip.MorphTargetTracks[index] is { } track && track.NodeIndex == node)
                {
                    yield return $"morph-target-tracks/{index}/{node}/MorphWeights/{track.TargetIndex}/1";
                }
            }

            yield break;
        }

        for (var index = 0; index < clip.TransformTracks.Count; index++)
        {
            if (clip.TransformTracks[index] is { } track && track.NodeIndex == node)
            {
                yield return $"transform-tracks/{index}/{node}/{track.Property}/0/3";
            }
        }

        for (var index = 0; index < clip.EulerRotationTracks.Count; index++)
        {
            if (clip.EulerRotationTracks[index].NodeIndex == node)
            {
                for (var axis = 0; axis < 3; axis++)
                {
                    yield return $"euler-rotation-tracks/{index}/{node}/EulerRotation/{axis}/1";
                }
            }
        }
    }

    /// <summary>Allows Float32 native handle/evaluation rounding while rejecting interpolation or target errors.</summary>
    private static void AssertNear(ReadOnlySpan<float> expected, JsonElement actual, float tolerance)
    {
        Assert.Equal(expected.Length, actual.GetArrayLength());
        for (var component = 0; component < expected.Length; component++)
        {
            Assert.InRange(actual[component].GetSingle(), expected[component] - tolerance,
                expected[component] + tolerance);
        }
    }
}
