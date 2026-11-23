// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Measures saved Gamebryo Squad actions in real Blender against the original Core poses, within each track's own
///     certificate bound.
/// </summary>
/// <remarks>
///     Clip 0 carries the RE-24 receipt's keys and inner points on a timeline four times its authored 0.1333 seconds:
///     at the authored timing the certificate's threshold-straddling box leaves are 2^-15 of the segment, about 1.3e-4
///     frame at
///     32 FPS, which the Blender admission refuses as closer than twice Blender's key-search threshold (the portable
///     <c>KeysCloserThanTwiceTheSearchThresholdRefuse</c> pins that refusal). The power-of-two scale keeps every time
///     exact and
///     changes no quaternion. Clip 1 is a 120-degree segment over one second whose inner points turn 30 degrees either
///     way.
/// </remarks>
public sealed class BlendGamebryoSquadIntegrationTests
{
    private const int SamplesPerClip = 16;
    private const double BoundSlackDegrees = 1e-4;

    private const string ReadbackScript = """
                                          import bpy
                                          import json
                                          import math
                                          import sys

                                          blend_path, times_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                          with open(times_path, "r", encoding="utf-8") as stream:
                                              times = json.load(stream)
                                          bpy.ops.wm.open_mainfile(filepath=blend_path)
                                          scene = bpy.context.scene
                                          obj = next(obj for obj in scene.objects if obj.get("mt_node_index") == 1 and obj.get("mt_primitive_index") == 0)
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                          assert len(actions) == 2
                                          result = {"background": bpy.app.background, "fps": scene.render.fps,
                                                    "actionClips": sorted(action["mt_animation_index"] for action in actions),
                                                    "sources": json.loads(scene["mt_animation_sources"]), "samples": []}
                                          for clip in (0, 1, 0):
                                              matching = [action for action in actions if action["mt_animation_index"] == clip and action["mt_node_index"] == 1]
                                              assert len(matching) == 1
                                              obj.animation_data.action = matching[0]
                                              obj.animation_data.action_slot = matching[0].slots[0]
                                              for seconds in times[clip]:
                                                  frame = seconds * 32
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  evaluated = obj.evaluated_get(graph)
                                                  orientation = evaluated.matrix_basis.to_quaternion().normalized()
                                                  result["samples"].append({"clip": clip, "time": seconds,
                                                      "rotation": [orientation.x, orientation.y, orientation.z, orientation.w]})
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly int[] ClipOrder = [0, 1, 0];

    /// <summary>
    ///     Reopens the saved clips, plays them in the order 0, 1, 0 at leaf midpoints and compares Blender's evaluated
    ///     rotation with <see cref="ScenePoseEvaluator" />; the same receipt compared against the other clip must fail.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedSquadActionsStayWithinTheCertificateBound()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender Squad integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = Document();
        var bounds = source.Animations
            .Select(clip => SceneGamebryoSquadCertificate.Analyze(clip.TransformTracks[0], token)).ToArray();
        Assert.All(bounds, analysis => Assert.True(analysis.IsSupported, analysis.Reason));
        var times = source.Animations.Select(clip => SampleTimes(clip.TransformTracks[0], token)).ToArray();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var rows = plan.Fidelity.Rows.Where(row => row.ReasonCode == BlendReasonCodes.AnimationGamebryoSquad).ToArray();
        Assert.Equal(2, rows.Length);
        for (var clip = 0; clip < rows.Length; clip++)
        {
            Assert.Equal(bounds[clip].MaximumErrorDegrees,
                Assert.Single(rows, row => row.Target.Index == clip).Bounds!.ObservedError);
        }

        var blendPath = Path.Combine(tree.OutputDirectory, "squad-animation.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token)).Outcome);
        var scriptPath = Path.Combine(tree.Root, "squad-readback.py");
        var timesPath = Path.Combine(tree.Root, "squad-times.json");
        var receiptPath = Path.Combine(tree.Root, "squad-readback.json");
        await File.WriteAllTextAsync(scriptPath, ReadbackScript, token);
        await File.WriteAllTextAsync(timesPath, TimesJson(times), token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", scriptPath, "--",
                     blendPath, timesPath, receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender Squad readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var process = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(process.ExitCode == 0,
            $"Readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 64 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        AssertReceipt(source, times, bounds, receipt.RootElement, token);
        // Control: the same receipt compared with the other clip's poses must fail, so the comparison discriminates the clip
        // each action plays.
        Assert.ThrowsAny<Exception>(() => AssertReceipt(source, times, bounds, receipt.RootElement, token, true));
    }

    /// <summary>Chooses leaf midpoints spread over a track's accepted leaves, each at least half a leaf from any key.</summary>
    /// <param name="track">The clock-free source track.</param>
    /// <param name="token">Cancels the certificate traversal.</param>
    /// <returns>Sample times in source seconds, away from key and leaf boundaries.</returns>
    private static float[] SampleTimes(SceneTransformTrack track, CancellationToken token)
    {
        var leaves = SceneGamebryoSquadCertificate.Leaves(track, token);
        Assert.True(leaves.Count >= SamplesPerClip);
        var result = new float[SamplesPerClip];
        for (var index = 0; index < SamplesPerClip; index++)
        {
            var (start, stop, _) = leaves[index * (leaves.Count - 1) / (SamplesPerClip - 1)];
            result[index] = (float)(((double)start + stop) / 2);
            Assert.True(result[index] > start && result[index] < stop);
        }

        return result;
    }

    /// <summary>Writes the sample times as one JSON array per clip, each value the exact double of its Float32 time.</summary>
    /// <param name="times">The sample times per clip.</param>
    /// <returns>The JSON text the readback script loads.</returns>
    private static string TimesJson(float[][] times)
    {
        return "[" + string.Join(",", times.Select(static clip =>
            "[" + string.Join(",",
                clip.Select(static value => ((double)value).ToString("R", CultureInfo.InvariantCulture))) + "]")) + "]";
    }

    /// <summary>Two clips on one child node: the time-scaled receipt and the 120-degree segment, with a static parent.</summary>
    /// <returns>A source with explicit units and basis whose node 1 carries both Squad rotations.</returns>
    private static ModelDocument Document()
    {
        var receipt = BlendGamebryoSquadAdmissionTests.ReceiptTrack(4);
        var segment = BlendGamebryoSquadAdmissionTests.SegmentTrack();
        return new ModelDocument("fixture", "Gamebryo Squad", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same",
                    new SceneTrs(new Vector3(2, -.5f, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f),
                        new Vector3(1.25f, .75f, 1)), [1]),
                new SceneNode("same",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f), Vector3.One),
                    meshIndex: 0)
            ],
            [new SceneMesh("same", [new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            animations:
            [
                new SceneAnimation("same", [], transformTracks: [OnNode(receipt, 1)]),
                new SceneAnimation("same", [], transformTracks: [OnNode(segment, 1)])
            ], units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Moves a Squad track to another node without changing its payload or policy.</summary>
    /// <param name="track">The node-zero track.</param>
    /// <param name="node">The target node.</param>
    /// <returns>The same keys, inner points and policy on the given node.</returns>
    private static SceneTransformTrack OnNode(SceneTransformTrack track, int node)
    {
        return new SceneTransformTrack(node, track.Property, track.Times, track.Values,
            track.Interpolation, gamebryoSquadPolicy: track.GamebryoSquadPolicy);
    }

    /// <summary>Compares every sampled Blender rotation with the original evaluator within that clip's certificate bound.</summary>
    /// <param name="source">The original document.</param>
    /// <param name="times">The sample times per clip.</param>
    /// <param name="bounds">The certificate analysis per clip.</param>
    /// <param name="receipt">The Blender readback.</param>
    /// <param name="token">Cancels evaluation.</param>
    /// <param name="swapClips">Evaluates the other clip, the discriminating control.</param>
    private static void AssertReceipt(ModelDocument source, float[][] times, SceneGamebryoSquadAnalysis[] bounds,
        JsonElement receipt,
        CancellationToken token, bool swapClips = false)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.Equal([0, 1], receipt.GetProperty("actionClips").EnumerateArray().Select(value => value.GetInt32()));
        var persisted = receipt.GetProperty("sources").EnumerateArray().ToArray();
        Assert.Equal([0, 1], persisted.Select(value => value.GetProperty("sourceIndex").GetInt32()));
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            var declaration = Assert.Single(
                persisted[clip].GetProperty("metadata").GetProperty("channels").EnumerateArray(), value =>
                    value.GetProperty("property").GetString() == "Rotation" &&
                    value.GetProperty("sourceTrack").GetInt32() == 0);
            BlendGamebryoSquadAdmissionTests.AssertDeclaration(source.Animations[clip].TransformTracks[0], declaration);
        }

        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SamplesPerClip, samples.Length);
        var cursor = 0;
        foreach (var clip in ClipOrder)
        {
            var limit = bounds[clip].MaximumErrorDegrees + BoundSlackDegrees;
            var maximum = 0d;
            foreach (var time in times[clip])
            {
                evaluator.EvaluateClip(pose, swapClips ? 1 - clip : clip, time, token);
                var sample = samples[cursor++];
                Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
                Assert.Equal(time, sample.GetProperty("time").GetSingle());
                Assert.True(Matrix4x4.Decompose(pose.LocalMatrices.Span[1], out _, out var expected, out _));
                var actual = sample.GetProperty("rotation");
                var degrees = BlendQuaternionPolynomialTests.AngleDegrees(expected,
                    new Quaternion(actual[0].GetSingle(), actual[1].GetSingle(), actual[2].GetSingle(),
                        actual[3].GetSingle()));
                maximum = Math.Max(maximum, degrees);
                Assert.True(degrees <= limit,
                    $"clip {clip} at {time:R} s: {degrees:G9} degrees exceeds the certificate bound {limit:G9}");
            }

            if (!swapClips)
            {
                TestContext.Current.TestOutputHelper?.WriteLine(
                    $"Measured Blender Squad clip {clip}: {maximum:G9} degrees against {limit:G9}.");
            }
        }
    }
}
