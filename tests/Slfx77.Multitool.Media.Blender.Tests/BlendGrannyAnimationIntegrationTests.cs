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

/// <summary>Reopens native Blender actions and checks Granny component playback and retained raw source metadata.</summary>
public sealed class BlendGrannyAnimationIntegrationTests
{
    private const string Readback = """
                                    import bpy, json, math, sys
                                    blend_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                    bpy.ops.wm.open_mainfile(filepath=blend_path)
                                    scene = bpy.context.scene
                                    actions = [a for a in bpy.data.actions if "mt_animation_index" in a and a.get("mt_node_index") == 0]
                                    owner = next(o for o in scene.objects if o.get("mt_node_index") == 0 and o.animation_data is not None
                                                 and o.animation_data.action is not None and o.animation_data.action.get("mt_node_index") == 0)
                                    result = {"background": bpy.app.background, "fps": scene.render.fps,
                                              "sources": json.loads(scene["mt_animation_sources"]), "samples": []}
                                    for clip in (0, 1, 2, 0):
                                        action = next(a for a in actions if a["mt_animation_index"] == clip)
                                        owner.animation_data.action = action
                                        owner.animation_data.action_slot = action.slots[0]
                                        for seconds in (0, 0.1875, 0.4375, 0.8125, 1.0625, 1.4375, 1.75, 2):
                                            frame = seconds * 32
                                            scene.frame_set(math.floor(frame), subframe=frame-math.floor(frame))
                                            graph = bpy.context.evaluated_depsgraph_get()
                                            graph.update()
                                            evaluated = owner.evaluated_get(graph)
                                            result["samples"].append({"clip": clip, "seconds": seconds,
                                                "location": list(evaluated.location), "scale": list(evaluated.scale)})
                                    payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                    assert len(payload.encode("utf-8")) <= 65536
                                    with open(receipt_path, "w", encoding="utf-8") as stream:
                                        stream.write(payload)
                                    """;

    /// <summary>Measures saved degree-zero inclusive, linear and quadratic actions, including a clocked extrapolated range.</summary>
    [Fact(Explicit = true)]
    public async Task SavedNumericActionsRetainPlaybackAndOriginalControls()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH for native Granny readback.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        SceneGrannyCurve[] curves =
        [
            new(0, 3, [.5f, 1, 1.5f], [1, 2, 3, 2, 3, 4, 4, 5, 6],
                knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter),
            new(1, 3, [-2, 0, 2], [1, 2, 3, 2, 3, 4, 4, 5, 6]),
            new(2, 3, [-2, 0, 0, 2], [10, 1, 2, 20, 2, 3, 30, 3, 4, 50, 5, 6], 4)
        ];
        var clock = new SceneAnimationClock(1, 2, -4, 5, SceneAnimationCycle.Clamp);
        var clips = curves.Select((curve, index) =>
            BlendGrannyAnimationTests.Document(curve, index == 1 ? clock : null).Animations[0]).ToArray();
        var source = BlendTestDocuments.Single(animations: clips,
            nodes: [new SceneNode("actor", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        var path = Path.Combine(tree.OutputDirectory, "granny.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, path), token)).Outcome);
        var script = Path.Combine(tree.Root, "granny-readback.py");
        var receiptPath = Path.Combine(tree.Root, "granny-readback.json");
        await File.WriteAllTextAsync(script, Readback, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", script, "--", path,
                     receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender Granny readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var process = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(process.ExitCode == 0,
            $"Readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 64 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        var root = receipt.RootElement;
        Assert.True(root.GetProperty("background").GetBoolean());
        Assert.Equal(32, root.GetProperty("fps").GetInt32());
        foreach (var clip in root.GetProperty("sources").EnumerateArray())
        foreach (var declaration in clip.GetProperty("metadata").GetProperty("channels").EnumerateArray())
        {
            BlendGrannyAnimationTests.AssertSource(curves[clip.GetProperty("sourceIndex").GetInt32()],
                declaration.GetProperty("grannyCurve"));
        }

        Assert.Equal(32, root.GetProperty("samples").GetArrayLength());
        var expected = new float[3];
        foreach (var sample in root.GetProperty("samples").EnumerateArray())
        {
            var clip = sample.GetProperty("clip").GetInt32();
            var seconds = sample.GetProperty("seconds").GetSingle();
            curves[clip].Sample(clip == 1 ? clock.Map(seconds) : seconds, expected, token);
            foreach (var field in new[] { "location", "scale" })
            {
                var actual = sample.GetProperty(field).EnumerateArray().Select(static value => value.GetSingle())
                    .ToArray();
                for (var component = 0; component < 3; component++)
                {
                    Assert.InRange(Math.Abs(actual[component] - expected[component]), 0,
                        .00005 * Math.Max(1, Math.Abs(expected[component])));
                }
            }
        }
    }
}
