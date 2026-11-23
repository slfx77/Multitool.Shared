// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks native observations against authored whole-window bounds and isolated same-frame parenting inputs.</summary>
/// <remarks>Native points can falsify these analytic enclosures; sampled agreement does not certify interpolation.</remarks>
public sealed class BlendDirectRigDestinationIntegrationTests
{
    private const string Inspect = """
        import bpy, json, sys

        def lanes(matrix):
            return [float(matrix[column][row]) for row in range(4) for column in range(4)]

        path, destination = sys.argv[sys.argv.index("--") + 1:]
        bpy.ops.wm.open_mainfile(filepath=path)
        rig, = [obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"]
        bones = sorted(rig.data.bones, key=lambda bone: bone["mt_joint_index"])
        assert len(bones) == 2 and bones[0].parent == bones[1]
        assert all(bone.inherit_scale == "FULL" and bone.use_local_location and bone.use_inherit_rotation
                   and not bone.use_connect and bone.bbone_segments == 1 for bone in bones)
        rows = []
        for frame in range(0, 33, 4):
            bpy.context.scene.frame_set(frame)
            evaluated = rig.evaluated_get(bpy.context.evaluated_depsgraph_get())
            poses = [evaluated.pose.bones[bone.name] for bone in bones]
            rows.append({"time": frame / 32, "local": [lanes(pose.matrix_basis) for pose in poses],
                         "pose": [lanes(pose.matrix) for pose in poses],
                         "channel": [lanes(pose.matrix_channel) for pose in poses]})
        with open(destination, "w", encoding="utf-8") as stream:
            json.dump(rows, stream, separators=(",", ":"), allow_nan=False)
        print("DIRECT_PARENTING_READBACK")
        """;

    /// <summary>Saved direct actions reproduce all observed native pose/channel lanes from exact same-frame basis inputs.</summary>
    [Fact(Explicit = true)]
    public async Task NativeChildBeforeParentMatricesFitSameFramePropagation()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable), "Set MULTITOOL_BLENDER_PATH for native parenting readback.");
        Assert.NotNull(executable);
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable,
            ["blender-memory"] = "2",
            ["blender-timeout"] = "1"
        };
        var environment = Assert.IsType<BlendWriterEnvironment>(await BlendTestWriter.Create(tree).PreflightAsync(options, token));
        var source = BlendDirectRigDestinationFixture.Source(new Vector3(1, 2, 3));
        var set = await BlendDirectRigSet.TryPrepareAsync(source, 1, environment, token);
        Assert.NotNull(set);
        Assert.NotNull(set.Rests[0].NativeParenting);
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var package = Path.Combine(tree.OutputDirectory, "parenting.zip");
        var output = Path.Combine(tree.OutputDirectory, "parenting.blend");
        var readback = Path.Combine(tree.OutputDirectory, "parenting.json");
        var script = Path.Combine(tree.Root, "parenting.py");
        var request = new BlenderPackageRequest(source, BlendTestWriter.Options(), new ModelFidelityReport([]), [], null, null, directRigs: set);
        await BlenderPackageWriter.WriteAsync(request, package, cancellationToken: token);
        await BlenderRun.RunAsync(environment, package, output, token);
        await File.WriteAllTextAsync(script, Inspect, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[] { "--background", "--factory-startup", "--python-exit-code", "1",
                     "--python", script, "--", output, readback })
        {
            start.ArgumentList.Add(argument);
        }
        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender direct parenting readback")
        {
            ExecutionLimits = environment.ExecutionLimits
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0, Encoding.UTF8.GetString(result.StandardOutput.Span) + result.StandardError);
        var bytes = await File.ReadAllBytesAsync(readback, token);
        using var json = JsonDocument.Parse(bytes);
        Assert.Equal(9, json.RootElement.GetArrayLength());
        var authoredWindow = binding.Enclose(evaluator, 0, 0, 1, token);
        foreach (var sample in json.RootElement.EnumerateArray())
        {
            var time = sample.GetProperty("time").GetSingle();
            var local = sample.GetProperty("local").EnumerateArray()
                .Select(static values => BlendMatrixEnvelope.FromMatrix(BlendDirectRigRest.ReadMatrix(values))).ToArray();
            var window = binding.Enclose(BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, time, time, local, token), token);
            Contains(window.Poses, sample.GetProperty("pose"));
            Contains(window.Palette.Channels, sample.GetProperty("channel"));
            Contains(authoredWindow.Local.Matrices, sample.GetProperty("local"));
            Contains(authoredWindow.Poses, sample.GetProperty("pose"));
            Contains(authoredWindow.Palette.Channels, sample.GetProperty("channel"));
            var authoredPoint = binding.Enclose(evaluator, 0, time, time, token);
            Contains(authoredPoint.Local.Matrices, sample.GetProperty("local"));
            Contains(authoredPoint.Poses, sample.GetProperty("pose"));
            Contains(authoredPoint.Palette.Channels, sample.GetProperty("channel"));
        }
    }

    private static void Contains(IReadOnlyList<BlendMatrixEnvelope> bounds, JsonElement measured)
    {
        Assert.Equal(bounds.Count, measured.GetArrayLength());
        for (var joint = 0; joint < bounds.Count; joint++)
        {
            Assert.Equal(16, measured[joint].GetArrayLength());
            for (var lane = 0; lane < 16; lane++)
            {
                var interval = bounds[joint].Components[lane];
                Assert.InRange(measured[joint][lane].GetDouble(), interval.Low, interval.High);
            }
        }
    }
}
