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

/// <summary>Reopens actual Blender camera output and checks data identity, hierarchy, units and projection matrices.</summary>
public sealed class BlendCameraIntegrationTests
{
    private const string ReadbackScript = """
                                          import bpy, json, sys
                                          args = sys.argv[sys.argv.index("--") + 1:]
                                          bpy.ops.wm.open_mainfile(filepath=args[0])
                                          bpy.context.view_layer.update()
                                          graph = bpy.context.evaluated_depsgraph_get()
                                          instances = sorted((obj for obj in bpy.data.objects if obj.type == "CAMERA"), key=lambda obj: obj["mt_node_index"])
                                          data = sorted((item for item in bpy.data.cameras if "mt_camera_index" in item), key=lambda item: item["mt_camera_index"])
                                          rows = []
                                          for obj in instances:
                                              # Apply each retained authored aspect deliberately: it is scene-global, not silently invented on import.
                                              x, y = (1600, 900) if obj.data.type == "PERSP" else (2000, 1000)
                                              projection = obj.calc_matrix_camera(graph, x=x, y=y, scale_x=1, scale_y=1)
                                              rows.append({"node": obj["mt_node_index"], "parentNode": obj.parent["mt_node_index"],
                                                           "translation": list(obj.matrix_world.translation),
                                                           "projection": [projection[0][0], projection[1][1]]})
                                          payload = {"background": bpy.app.background, "noInventedActiveCamera": bpy.context.scene.camera is None,
                                                     "scenes": json.loads(bpy.context.scene["mt_scenes"]),
                                                     "sharedData": instances[0].data == instances[1].data, "instances": rows,
                                                     "data": [{"index": item["mt_camera_index"], "near": item.clip_start, "far": item.clip_end,
                                                               "aspect": item.get("mt_camera_aspect_ratio"), "fakeUser": item.use_fake_user,
                                                               "source": json.loads(item["mt_camera"])} for item in data]}
                                          with open(args[1], "w", encoding="utf-8") as stream:
                                              json.dump(payload, stream)
                                          """;

    /// <summary>
    ///     Checks saved native perspective/orthographic instances, unused data, exact metadata and known lens
    ///     limitations.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedCamerasRetainInstancesAndProjectInConvertedUnits()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender camera integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(Document(), environment, BlendTestWriter.Options(bag: options), token);
        var blendPath = Path.Combine(tree.OutputDirectory, "cameras.blend");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var scriptPath = Path.Combine(tree.Root, "camera-readback.py");
        var receiptPath = Path.Combine(tree.Root, "camera-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender camera readback")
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
        var scene = Assert.Single(root.GetProperty("scenes").EnumerateArray());
        Assert.Equal("scene", scene.GetProperty("name").GetString());
        Assert.Equal(new[] { 0, 2, 3 }, scene.GetProperty("rootNodes").EnumerateArray().Select(node => node.GetInt32()));
        Assert.True(root.GetProperty("noInventedActiveCamera").GetBoolean());
        Assert.True(root.GetProperty("sharedData").GetBoolean());
        Assert.Equal(3, root.GetProperty("data").GetArrayLength());
        var instances = root.GetProperty("instances");
        Assert.Equal(3, instances.GetArrayLength());
        Assert.Equal([1, 2, 3], instances.EnumerateArray().Select(row => row.GetProperty("node").GetInt32()));
        Assert.All(instances.EnumerateArray(),
            row => Assert.Equal(row.GetProperty("node").GetInt32(), row.GetProperty("parentNode").GetInt32()));
        // Source (2,3,4) receives the existing +Y-to-+Z root and centimeter conversion once.
        var translation = instances[0].GetProperty("translation");
        Assert.InRange(Math.Abs(translation[0].GetDouble() - .02), 0, 1e-7);
        Assert.InRange(Math.Abs(translation[1].GetDouble() + .04), 0, 1e-7);
        Assert.InRange(Math.Abs(translation[2].GetDouble() - .03), 0, 1e-7);
        var perspective = instances[0].GetProperty("projection");
        var cotangent = 1 / Math.Tan(Math.PI / 6);
        Assert.InRange(Math.Abs(perspective[0].GetDouble() - cotangent / (16.0 / 9)), 0, 1e-5);
        Assert.InRange(Math.Abs(perspective[1].GetDouble() - cotangent), 0, 1e-5);
        var orthographic = instances[2].GetProperty("projection");
        Assert.InRange(Math.Abs(orthographic[0].GetDouble() - 50), 0, 1e-4);
        Assert.InRange(Math.Abs(orthographic[1].GetDouble() - 100), 0, 1e-4);
        var data = root.GetProperty("data");
        Assert.Equal(16.0 / 9, data[0].GetProperty("aspect").GetDouble());
        Assert.InRange(Math.Abs(data[0].GetProperty("near").GetDouble() - .0025), 0, 1e-9);
        Assert.InRange(Math.Abs(data[0].GetProperty("far").GetDouble() - 1), 0, 1e-6);
        Assert.Equal(0, data[1].GetProperty("source").GetProperty("orthographic").GetProperty("nearPlane").GetDouble());
        Assert.InRange(data[1].GetProperty("near").GetDouble(), .999999e-6, 1.000001e-6);
        Assert.False(data[2].GetProperty("source").GetProperty("perspective").TryGetProperty("farPlane", out _));
        Assert.True(data[2].GetProperty("fakeUser").GetBoolean());
        Assert.InRange(data[2].GetProperty("far").GetDouble(), .999999e30, 1.000001e30);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "camera-infinite-far" && row.Bounds is null);
        Assert.Contains(plan.Fidelity.Rows,
            row => row.ReasonCode == "camera-render-aspect" && row.Outcome == ModelFidelityOutcome.Degraded);
    }

    /// <summary>
    ///     Two source instances share one perspective camera; a third uses orthographic and an uninstantiated lens
    ///     remains authored.
    /// </summary>
    private static ModelDocument Document()
    {
        return BlendTestDocuments.Single(
            nodes:
            [
                new SceneNode("parent", Matrix4x4.CreateTranslation(2, 0, 0), [1]),
                new SceneNode("same", Matrix4x4.CreateTranslation(0, 3, 4), meshIndex: 0, cameraIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(-3, 0, 0), cameraIndex: 0),
                new SceneNode("ortho", Matrix4x4.Identity, cameraIndex: 1)
            ],
            cameras:
            [
                new SceneCamera("same", new ScenePerspectiveCamera(Math.PI / 3, .25, 100, 16.0 / 9, "{\"lens\":1}")),
                new SceneCamera("same", orthographic: new SceneOrthographicCamera(2, 1, 0, 100)),
                new SceneCamera("unused", new ScenePerspectiveCamera(.5, .1))
            ],
            units: new SceneUnits(.01, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }
}
