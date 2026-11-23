// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Exercises actual package mapping, measured bone storage, production import and saved animated normal
///     transport.
/// </summary>
public sealed class BlendSkinNormalPackageIntegrationTests
{
    private const double Tolerance = 2e-6;

    private const string ReadbackScript = """
                                          import bpy, json, math, sys
                                          path, receipt = sys.argv[sys.argv.index("--") + 1:]
                                          bpy.ops.wm.open_mainfile(filepath=path)
                                          assert tuple(bpy.app.version) == (5, 1, 1)
                                          assert "skin_normals" not in sys.modules
                                          obj = next(item for item in bpy.context.scene.objects
                                                     if item.type == "MESH" and item.get("mt_node_index") == 2 and item.get("mt_primitive_index") == 0)
                                          modifier = obj.modifiers["mt_skin_normal_transport"]
                                          rows = []
                                          for seconds in (0, .25, .5, 1, 0):
                                              frame = seconds * 32
                                              bpy.context.scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                              graph = bpy.context.evaluated_depsgraph_get()
                                              graph.update()
                                              evaluated = obj.evaluated_get(graph)
                                              mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=graph)
                                              try:
                                                  row = {"time": seconds, "corners": [list(normal.vector) for normal in mesh.corner_normals]}
                                                  for key, name in (("raw", "mt_skin_normal_raw"), ("custom", "custom_normal"), ("source", "mt_source_normal")):
                                                      attribute = mesh.attributes[name]
                                                      assert attribute.data_type == "FLOAT_VECTOR" and attribute.domain == "CORNER"
                                                      row[key] = [list(value.vector) for value in attribute.data]
                                                  row["joints"] = [[mesh.attributes["mt_skin_normal_joint_%d" % slot].data[corner].value
                                                                    for slot in range(4)] for corner in range(len(mesh.loops))]
                                                  row["weights"] = [[mesh.attributes["mt_skin_normal_weight_%d" % slot].data[corner].value
                                                                     for slot in range(4)] for corner in range(len(mesh.loops))]
                                                  drivers = modifier.node_group.animation_data.drivers
                                                  assert len(drivers) > 0
                                                  row["driversValid"] = all(curve.driver.is_valid and curve.driver.is_simple_expression for curve in drivers)
                                                  rows.append(row)
                                              finally:
                                                  evaluated.to_mesh_clear()
                                          payload = json.dumps({"version": bpy.context.scene["mt_package_version"], "rows": rows,
                                                                "modifiers": [value.type for value in obj.modifiers],
                                                                "withoutHelperModule": "skin_normals" not in sys.modules}, allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 65536
                                          with open(receipt, "x", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly double[] Times = [0, .25, .5, 1, 0];
    private static readonly string[] ModifierTypes = ["ARMATURE", "NODES"];

    /// <summary>
    ///     Measures static factors, imports a version-fifteen package and reopens authored rotation keys without Python
    ///     handlers.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedPackageNormalsFollowOriginalOrdinarySkinSlots()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH for actual packaged skin-normal readback.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = BlendSkinNormalPackageTests.Source(animated: true);
        var layout = BlendSkinNormalPackageTests.Layout(source);
        var curves = new BlendGrannySrtPreparation();
        var preparation = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, curves, 1, token);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment =
            Assert.IsType<BlendWriterEnvironment>(await BlendTestWriter.Create(tree).PreflightAsync(options, token));
        var measured =
            await BlendArmatureNativePreparation.PrepareAsync(layout, 1, environment, token, preparation.ChargeWork);
        var binding = Assert.Single(preparation.PrepareArmatures(measured, token));
        Assert.Same(measured[0], binding.StaticBounds);
        var hierarchy = preparation.Analyze(static (_, _, _, _) => true, token);
        Assert.Equal(2, hierarchy.PhaseCount);
        var report = new ModelFidelityReport(hierarchy.MaximumAbsoluteComponentErrors.Select((error, index) =>
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "transform/world-composition",
                ModelFidelityOutcome.Approximated, BlendReasonCodes.NodeWorldCompositionBounded,
                "Complete hierarchy window comparison.",
                new ModelFidelityBounds("output world", "matrix-component", error, error))), token);
        var request = new BlenderPackageRequest(source, BlendTestWriter.Options(), report, [], null, null,
            curves, layout, measured);
        var packagePath = Path.Combine(tree.OutputDirectory, "normal-package.zip");
        var blendPath = Path.Combine(tree.OutputDirectory, "normal-package.blend");
        var written = await BlenderPackageWriter.WriteAsync(request, packagePath, cancellationToken: token);
        Assert.Equal(BlenderPackageManifest.NormalTransportPackageVersion, written.Manifest.PackageVersion);
        Assert.Equal(1, Assert.Single(written.Manifest.Animations!).DurationSeconds);
        await BlenderRun.RunAsync(environment, packagePath, blendPath, token);
        Assert.True(File.Exists(blendPath));
        using var receipt = await ReadAsync(tree, executable, blendPath, token);
        var phase = BlendNativeHierarchyPhase.Prepare(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, 0, curves, 1, token);
        AssertReceipt(source.Meshes[0].Primitives[0], receipt.RootElement, binding, phase);
    }

    /// <summary>Checks saved values against both independent analytic rotations and the actual prepared graph bounds.</summary>
    private static void AssertReceipt(ScenePrimitive source, JsonElement receipt, BlendArmatureSceneBinding binding,
        BlendNativeHierarchyPhase phase)
    {
        Assert.Equal(15, receipt.GetProperty("version").GetInt32());
        Assert.True(receipt.GetProperty("withoutHelperModule").GetBoolean());
        Assert.Equal(ModifierTypes,
            receipt.GetProperty("modifiers").EnumerateArray().Select(static value => value.GetString()));
        var rows = receipt.GetProperty("rows");
        var influences = source.SkinInfluences!;
        var token = TestContext.Current.CancellationToken;
        Span<int> joints = stackalloc int[4];
        Span<float> weights = stackalloc float[4];
        Span<B> rawBounds = stackalloc B[3];
        Span<B> storedBounds = stackalloc B[3];
        Assert.Equal(Times.Length, rows.GetArrayLength());
        for (var sample = 0; sample < Times.Length; sample++)
        {
            var row = rows[sample];
            Assert.Equal(Times[sample], row.GetProperty("time").GetDouble());
            Assert.True(row.GetProperty("driversValid").GetBoolean());
            var window = phase.Enclose((float)Times[sample], (float)Times[sample], token);
            var palette = binding.Enclose(window, token);
            Assert.Equal(source.Indices.Count, row.GetProperty("raw").GetArrayLength());
            for (var corner = 0; corner < source.Indices.Count; corner++)
            {
                var vertex = source.Indices[corner];
                for (var slot = 0; slot < 4; slot++)
                {
                    joints[slot] = influences.JointIndices[vertex * 4 + slot];
                    weights[slot] = influences.Weights[vertex * 4 + slot];
                    Assert.Equal(influences.JointIndices[vertex * 4 + slot],
                        row.GetProperty("joints")[corner][slot].GetInt32());
                    Assert.Equal(BitConverter.SingleToInt32Bits(influences.Weights[vertex * 4 + slot]),
                        BitConverter.SingleToInt32Bits(row.GetProperty("weights")[corner][slot].GetSingle()));
                }

                for (var lane = 0; lane < 3; lane++)
                {
                    Assert.Equal(BitConverter.SingleToInt32Bits(source.Vertices[vertex].Normal[lane]),
                        BitConverter.SingleToInt32Bits(row.GetProperty("source")[corner][lane].GetSingle()));
                }

                BlendSkinNormalDestinationBounds.Enclose(source.Vertices[vertex].Normal, joints, weights,
                    palette, rawBounds, storedBounds, token);
                Encloses(rawBounds, row.GetProperty("raw")[corner]);
                Encloses(storedBounds, row.GetProperty("custom")[corner]);
                Encloses(storedBounds, row.GetProperty("corners")[corner]);
                var raw = Expected(source, vertex, Times[sample]);
                Contains(raw, row.GetProperty("raw")[corner]);
                var length = Math.Sqrt(raw.X * raw.X + raw.Y * raw.Y + raw.Z * raw.Z);
                Assert.True(length > 0);
                var normal = (raw.X / length, raw.Y / length, raw.Z / length);
                Contains(normal, row.GetProperty("custom")[corner]);
                Contains(normal, row.GetProperty("corners")[corner]);
            }
        }
    }

    /// <summary>Requires native saved-file components to remain inside the derived intervals without adding a tolerance.</summary>
    private static void Encloses(ReadOnlySpan<B> expected, JsonElement actual)
    {
        Assert.Equal(3, actual.GetArrayLength());
        for (var lane = 0; lane < 3; lane++)
        {
            Assert.InRange(actual[lane].GetDouble(), expected[lane].Low, expected[lane].High);
        }
    }

    /// <summary>Applies analytic Z-positive and Y-negative rotations to the unchanged original weighted normal slots.</summary>
    private static (double X, double Y, double Z) Expected(ScenePrimitive source, int corner, double time)
    {
        var normal = source.Vertices[corner].Normal;
        var cosine = Math.Cos(Math.PI * time / 2);
        var sine = Math.Sin(Math.PI * time / 2);
        double x = 0, y = 0, z = 0;
        var influences = source.SkinInfluences!;
        for (var slot = 0; slot < 4; slot++)
        {
            var offset = corner * 4 + slot;
            var weight = influences.Weights[offset];
            if (influences.JointIndices[offset] == 0)
            {
                x += weight * (cosine * normal.X - sine * normal.Y);
                y += weight * (sine * normal.X + cosine * normal.Y);
                z += weight * (double)normal.Z;
            }
            else
            {
                x += weight * (cosine * normal.X - sine * normal.Z);
                y += weight * (double)normal.Y;
                z += weight * (sine * normal.X + cosine * normal.Z);
            }
        }

        return (x, y, z);
    }

    /// <summary>Requires every stored component to agree within a small Float32 arithmetic allowance.</summary>
    private static void Contains((double X, double Y, double Z) expected, JsonElement actual)
    {
        Assert.Equal(3, actual.GetArrayLength());
        Assert.InRange(actual[0].GetDouble(), expected.X - Tolerance, expected.X + Tolerance);
        Assert.InRange(actual[1].GetDouble(), expected.Y - Tolerance, expected.Y + Tolerance);
        Assert.InRange(actual[2].GetDouble(), expected.Z - Tolerance, expected.Z + Tolerance);
    }

    /// <summary>Reopens only the saved file in a fresh bounded process and parses its bounded owned receipt.</summary>
    private static async Task<JsonDocument> ReadAsync(BlendTestTree tree, string executable, string blendPath,
        CancellationToken token)
    {
        var script = Path.Combine(tree.Root, "read-package-normals.py");
        var receipt = Path.Combine(tree.Root, "read-package-normals.json");
        await File.WriteAllTextAsync(script, ReadbackScript, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", script, "--",
                     blendPath, receipt
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender package skin-normal readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0, result.StandardError + Encoding.UTF8.GetString(result.StandardOutput.Span));
        Assert.InRange(new FileInfo(receipt).Length, 1, 64 * 1024);
        return JsonDocument.Parse(await File.ReadAllBytesAsync(receipt, token));
    }
}
