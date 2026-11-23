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

/// <summary>Qualifies saved native affine skin deformation against an independent full-influence double-precision oracle.</summary>
public sealed class BlendAffineSkinIntegrationTests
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
                                          meshes = [next(obj for obj in scene.objects if obj.get("mt_node_index") == node
                                                         and obj.get("mt_primitive_index") == 0) for node in (7, 8)]
                                          result = {
                                              "background": bpy.app.background, "fps": scene.render.fps,
                                              "independentShapeKeys": meshes[0].data.shape_keys != meshes[1].data.shape_keys,
                                              "weightGroups": [len(obj.vertex_groups) for obj in meshes],
                                              "armatureModifiers": sum(mod.type == "ARMATURE" for obj in meshes for mod in obj.modifiers),
                                              "actions": sum("mt_animation_index" in action for action in bpy.data.actions), "samples": []
                                          }
                                          for seconds in (0.0, 0.25, 0.5, 0.75, 1.0, 1.5, 2.0, 0.5):
                                              frame = seconds * 32
                                              scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                              graph = bpy.context.evaluated_depsgraph_get()
                                              graph.update()
                                              undo_basis = root.evaluated_get(graph).matrix_world.inverted()
                                              for node, obj in zip((7, 8), meshes):
                                                  evaluated = obj.evaluated_get(graph)
                                                  mesh = evaluated.to_mesh()
                                                  try:
                                                      source_world = undo_basis @ evaluated.matrix_world
                                                      vertices = [list(source_world @ vertex.co) for vertex in mesh.vertices]
                                                      result["samples"].append({"node": node, "time": seconds, "vertices": vertices})
                                                  finally:
                                                      evaluated.to_mesh_clear()
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536, "Readback exceeded its bounded receipt"
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly float[] SampleTimes = [0, .25f, .5f, .75f, 1, 1.5f, 2, .5f];

    /// <summary>
    ///     Reopens an actual blend and checks shear, reflection, scale sign changes and rank loss through evaluated
    ///     vertices.
    /// </summary>
    /// <param name="singularBind">Includes a singular inverse bind in the six-joint palette.</param>
    /// <param name="zeroRest">Includes a zero rest scale component in the joint hierarchy.</param>
    [Theory(Explicit = true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SavedAffineSkinMatchesFullSourceDeformation(bool singularBind, bool zeroRest)
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to opt into actual headless Blender integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = BlendAffineSkinAnimationTests.Document(singularBind, zeroRest);
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        var blendPath = Path.Combine(tree.OutputDirectory, "affine-skin.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        var scriptPath = Path.Combine(tree.Root, "affine-readback.py");
        var receiptPath = Path.Combine(tree.Root, "affine-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender affine skin readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0,
            $"Readback exited {result.ExitCode}: {result.StandardError}\n{Encoding.UTF8.GetString(result.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 64 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        AssertReceipt(source, receipt.RootElement);
    }

    /// <summary>
    ///     Checks every posed vertex, complete weight groups, independent morph owners and repeat sampling after zero
    ///     crossings.
    /// </summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.True(receipt.GetProperty("independentShapeKeys").GetBoolean());
        Assert.Equal([6, 6], receipt.GetProperty("weightGroups").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal(2, receipt.GetProperty("armatureModifiers").GetInt32());
        Assert.Equal(5, receipt.GetProperty("actions").GetInt32());
        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(SampleTimes.Length * 2, samples.Length);
        var cursor = 0;
        foreach (var time in SampleTimes)
        foreach (var node in new[] { 7, 8 })
        {
            var sample = samples[cursor++];
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            Assert.Equal(node, sample.GetProperty("node").GetInt32());
            var expected = ExpectedVertices(source, node, time);
            var actual = sample.GetProperty("vertices");
            Assert.Equal(expected.Length, actual.GetArrayLength());
            for (var vertex = 0; vertex < expected.Length; vertex++)
            {
                var dx = actual[vertex][0].GetDouble() - expected[vertex][0];
                var dy = actual[vertex][1].GetDouble() - expected[vertex][1];
                var dz = actual[vertex][2].GetDouble() - expected[vertex][2];
                Assert.InRange(Math.Sqrt(dx * dx + dy * dy + dz * dz), 0, .02);
            }
        }
    }

    /// <summary>
    ///     Evaluates original TRS, shortest-arc quaternion motion, morphs and every source weight using double affine
    ///     arithmetic.
    /// </summary>
    /// <param name="source">The immutable fixture; no helper matrices or destination streams are consulted.</param>
    /// <param name="nodeIndex">The exact skinned mesh placement whose morph curve is selected.</param>
    /// <param name="time">The requested source time, without mutation or accumulated deformation.</param>
    /// <returns>
    ///     Document-space positions; the skinned mesh node's own placement is intentionally absent from the skin
    ///     equation.
    /// </returns>
    internal static double[][] ExpectedVertices(ModelDocument source, int nodeIndex, float time)
    {
        var parents = Enumerable.Repeat(-1, source.Nodes.Count).ToArray();
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            foreach (var child in source.Nodes[node].Children)
            {
                parents[child] = node;
            }
        }

        var worlds = new double[source.Nodes.Count][];
        var clip = source.Animations[0];
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            var rest = source.Nodes[node].LocalTrs!.Value;
            double[] translation = [rest.Translation.X, rest.Translation.Y, rest.Translation.Z];
            double[] scale = [rest.Scale.X, rest.Scale.Y, rest.Scale.Z];
            double[] rotation = [rest.Rotation.X, rest.Rotation.Y, rest.Rotation.Z, rest.Rotation.W];
            foreach (var track in clip.TransformTracks.Where(track => track.NodeIndex == node))
            {
                if (track.Property == SceneTransformProperty.Rotation)
                {
                    rotation = Slerp(track, time);
                }
                else if (track.Property == SceneTransformProperty.Scale)
                {
                    scale = Linear(track.Times, track.Values, 3, time);
                }
                else
                {
                    translation = Linear(track.Times, track.Values, 3, time);
                }
            }

            var local = Trs(translation, rotation, scale);
            worlds[node] = parents[node] < 0 ? local : Multiply(local, worlds[parents[node]]);
        }

        var placement = source.Nodes[nodeIndex];
        var primitive = source.Meshes[placement.MeshIndex!.Value].Primitives[0];
        var skin = source.Skins[placement.SkinIndex!.Value];
        var influences = primitive.SkinInfluences!;
        var morph = Assert.Single(clip.MorphTracks, track => track.NodeIndex == nodeIndex);
        var amount = Linear(morph.Times, morph.Weights, 1, time)[0];
        var result = new double[primitive.Vertices.Count][];
        for (var vertex = 0; vertex < result.Length; vertex++)
        {
            var position = primitive.Vertices[vertex].Position;
            var delta = primitive.MorphTargets[0].PositionDeltas[vertex];
            double[] input =
                [position.X + amount * delta.X, position.Y + amount * delta.Y, position.Z + amount * delta.Z];
            var output = new double[3];
            for (var lane = 0; lane < influences.InfluencesPerVertex; lane++)
            {
                var offset = vertex * influences.InfluencesPerVertex + lane;
                var joint = influences.JointIndices[offset];
                var local = Transform(input, Matrix(skin.InverseBindMatrices[joint]));
                var posed = Transform(local, worlds[skin.JointNodeIndices[joint]]);
                for (var component = 0; component < 3; component++)
                {
                    output[component] += influences.Weights[offset] * posed[component];
                }
            }

            result[vertex] = output;
        }

        return result;
    }

    /// <summary>Samples original ordinary linear numeric keys with held endpoints and independent source intervals.</summary>
    private static double[] Linear(IReadOnlyList<float> times, IReadOnlyList<float> values, int width, float time)
    {
        var left = 0;
        while (left + 1 < times.Count && times[left + 1] <= time)
        {
            left++;
        }

        var right = Math.Min(left + 1, times.Count - 1);
        var u = right == left ? 0 : Math.Clamp(((double)time - times[left]) / (times[right] - times[left]), 0, 1);
        var output = new double[width];
        for (var component = 0; component < width; component++)
        {
            output[component] = values[left * width + component] * (1 - u) + values[right * width + component] * u;
        }

        return output;
    }

    /// <summary>Evaluates the original unit quaternion keys with independent double shortest-arc spherical interpolation.</summary>
    private static double[] Slerp(SceneTransformTrack track, float time)
    {
        var u = Math.Clamp(((double)time - track.Times[0]) / (track.Times[1] - track.Times[0]), 0, 1);
        var dot = Enumerable.Range(0, 4).Sum(index => (double)track.Values[index] * track.Values[index + 4]);
        var sign = dot < 0 ? -1 : 1;
        var angle = Math.Acos(Math.Clamp(Math.Abs(dot), 0, 1));
        var a = angle < .00001 ? 1 - u : Math.Sin((1 - u) * angle) / Math.Sin(angle);
        var b = angle < .00001 ? u : Math.Sin(u * angle) / Math.Sin(angle);
        return Enumerable.Range(0, 4).Select(index => a * track.Values[index] + sign * b * track.Values[index + 4])
            .ToArray();
    }

    /// <summary>Builds a row-vector scale/rotation/translation matrix directly from source components without decomposition.</summary>
    private static double[] Trs(double[] t, double[] q, double[] s)
    {
        var x = q[0];
        var y = q[1];
        var z = q[2];
        var w = q[3];
        return
        [
            s[0] * (1 - 2 * (y * y + z * z)), s[0] * 2 * (x * y + z * w), s[0] * 2 * (x * z - y * w), 0,
            s[1] * 2 * (x * y - z * w), s[1] * (1 - 2 * (x * x + z * z)), s[1] * 2 * (y * z + x * w), 0,
            s[2] * 2 * (x * z + y * w), s[2] * 2 * (y * z - x * w), s[2] * (1 - 2 * (x * x + y * y)), 0,
            t[0], t[1], t[2], 1
        ];
    }

    /// <summary>Composes two source row-affine matrices in double without inverting singular scales or binds.</summary>
    private static double[] Multiply(double[] left, double[] right)
    {
        var result = new double[16];
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        for (var inner = 0; inner < 4; inner++)
        {
            result[row * 4 + column] += left[row * 4 + inner] * right[inner * 4 + column];
        }

        return result;
    }

    /// <summary>Applies one complete source affine map to a double point.</summary>
    private static double[] Transform(double[] point, double[] m)
    {
        return
        [
            point[0] * m[0] + point[1] * m[4] + point[2] * m[8] + m[12],
            point[0] * m[1] + point[1] * m[5] + point[2] * m[9] + m[13],
            point[0] * m[2] + point[1] * m[6] + point[2] * m[10] + m[14]
        ];
    }

    /// <summary>Copies exact original Float32 affine coefficients into a double row-major array.</summary>
    private static double[] Matrix(Matrix4x4 m)
    {
        return
        [
            m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43,
            m.M44
        ];
    }
}
