// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks saved native normal transport against independent rotation math and original per-corner skin slots.</summary>
public sealed class BlendSkinNormalIntegrationTests
{
    private const double Tolerance = 2e-6;

    private const string CreateScript = """
                                        import bpy, math, sys
                                        from pathlib import Path
                                        import numpy as np
                                        from mathutils import Matrix
                                        module_directory, output = sys.argv[sys.argv.index("--") + 1:]
                                        sys.dont_write_bytecode = True
                                        sys.path.insert(0, str(Path(module_directory).resolve()))
                                        import skin_normals
                                        assert tuple(bpy.app.version) == (5, 1, 1)
                                        bpy.ops.object.select_all(action="SELECT")
                                        bpy.ops.object.delete(use_global=False)
                                        root = bpy.data.objects.new("normal_root", None)
                                        bpy.context.scene.collection.objects.link(root)
                                        data = bpy.data.armatures.new("normal_armature")
                                        armature = bpy.data.objects.new("normal_armature", data)
                                        bpy.context.scene.collection.objects.link(armature)
                                        armature.parent = root
                                        bpy.context.view_layer.objects.active = armature
                                        armature.select_set(True)
                                        bpy.ops.object.mode_set(mode="EDIT")
                                        names = ("normal_z", "normal_y")
                                        for name in names:
                                            bone = data.edit_bones.new(name)
                                            bone.head, bone.tail = (0, 0, 0), (0, 1, 0)
                                        bpy.ops.object.mode_set(mode="OBJECT")
                                        assert all(bone.matrix_local == Matrix.Identity(4) for bone in data.bones)
                                        for index, name in enumerate(names):
                                            bone = armature.pose.bones[name]
                                            bone.rotation_mode = "XYZ"
                                            for frame in (0, 10):
                                                angle = math.pi * frame / 20
                                                bone.rotation_euler = (0, 0, angle) if index == 0 else (0, -angle, 0)
                                                bone.keyframe_insert(data_path="rotation_euler", frame=frame)
                                        action = armature.animation_data.action
                                        bag = action.layers[0].strips[0].channelbag(action.slots[0])
                                        for curve in bag.fcurves:
                                            for point in curve.keyframe_points:
                                                point.interpolation = "LINEAR"
                                        mesh = bpy.data.meshes.new("normal_mesh")
                                        mesh.from_pydata([(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)], [], [(0, 1, 2, 3)])
                                        mesh.update()
                                        for polygon in mesh.polygons:
                                            polygon.use_smooth = True
                                        obj = bpy.data.objects.new("normal_mesh", mesh)
                                        bpy.context.scene.collection.objects.link(obj)
                                        obj.parent = root
                                        obj.vertex_groups.new(name=names[0]).add([0, 1, 2, 3], 1.0, "REPLACE")
                                        obj.vertex_groups.new(name=names[1])
                                        topology = obj.modifiers.new("fixture_topology", "TRIANGULATE")
                                        modifier = obj.modifiers.new("positions_only", "ARMATURE")
                                        modifier.object = armature
                                        modifier.use_vertex_groups = True
                                        modifier.use_bone_envelopes = False
                                        modifier.use_deform_preserve_volume = False
                                        source = mesh.attributes.new("mt_source_normal", "FLOAT_VECTOR", "CORNER")
                                        originals = [(1, 0, 0), (1, 1, 0), (.2, -.3, .8), (1, 0, 0)]
                                        for row, normal in zip(source.data, originals):
                                            row.vector = normal
                                        joints = np.asarray([[0, 1, 0, 1]] * 4, dtype=np.int32)
                                        weights = np.asarray([[1, 0, 0, 0], [.25, .75, 0, 0], [.15, .1, .35, .4], [0, 0, 0, 0]], dtype=np.float32)
                                        handler_lists = (bpy.app.handlers.frame_change_pre, bpy.app.handlers.frame_change_post,
                                                         bpy.app.handlers.depsgraph_update_pre, bpy.app.handlers.depsgraph_update_post,
                                                         bpy.app.handlers.load_post)
                                        handlers = [tuple(values) for values in handler_lists]
                                        assert [item.type for item in obj.modifiers] == ["TRIANGULATE", "ARMATURE"]
                                        try:
                                            try:
                                                skin_normals.install(obj, armature, names, joints, weights)
                                            except skin_normals.SkinNormalError:
                                                pass
                                            else:
                                                raise AssertionError("Preceding topology modification was admitted")
                                            assert len(obj.modifiers) == 2
                                        finally:
                                            obj.modifiers.remove(topology)
                                        assert len(obj.modifiers) == 1 and obj.modifiers[0] == modifier
                                        count = len(obj.modifiers)
                                        try:
                                            skin_normals.install(obj, armature, names, joints, weights.astype(np.float64))
                                        except skin_normals.SkinNormalError:
                                            pass
                                        else:
                                            raise AssertionError("Non-Float32 original weights were admitted")
                                        assert len(obj.modifiers) == count
                                        obj.parent = None
                                        try:
                                            skin_normals.install(obj, armature, names, joints, weights)
                                        except skin_normals.SkinNormalError:
                                            pass
                                        else:
                                            raise AssertionError("Different mesh and armature parents were admitted")
                                        finally:
                                            obj.parent = root
                                        assert len(obj.modifiers) == count
                                        obj.location.x = 0.0
                                        obj.keyframe_insert(data_path="location", index=0, frame=0)
                                        obj.location.x = 1.0
                                        obj.keyframe_insert(data_path="location", index=0, frame=10)
                                        mesh_action = obj.animation_data.action
                                        bpy.context.scene.frame_set(0)
                                        bpy.context.view_layer.update()
                                        assert obj.matrix_basis == Matrix.Identity(4)
                                        try:
                                            try:
                                                skin_normals.install(obj, armature, names, joints, weights)
                                            except skin_normals.SkinNormalError:
                                                pass
                                            else:
                                                raise AssertionError("Animated object transform was admitted at an identity frame")
                                            assert len(obj.modifiers) == count
                                        finally:
                                            obj.animation_data_clear()
                                            if mesh_action.users == 0:
                                                bpy.data.actions.remove(mesh_action)
                                        assert obj.animation_data is None and armature.animation_data.action == action
                                        skin_normals.install(obj, armature, names, joints, weights)
                                        assert handlers == [tuple(values) for values in handler_lists]
                                        bpy.context.scene.frame_set(0)
                                        bpy.context.view_layer.update()
                                        bpy.ops.wm.save_as_mainfile(filepath=output, check_existing=False)
                                        """;

    private const string ReadScript = """
                                      import bpy, json, math, sys
                                      path, receipt = sys.argv[sys.argv.index("--") + 1:]
                                      bpy.ops.wm.open_mainfile(filepath=path)
                                      assert tuple(bpy.app.version) == (5, 1, 1)
                                      assert "skin_normals" not in sys.modules
                                      obj = bpy.data.objects["normal_mesh"]
                                      modifier = obj.modifiers["mt_skin_normal_transport"]
                                      rows = []
                                      for frame in (0, 2.5, 5, 10, 0):
                                          bpy.context.scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                          bpy.context.view_layer.update()
                                          evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
                                          mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=bpy.context.evaluated_depsgraph_get())
                                          try:
                                              row = {"frame": frame, "corners": [list(normal.vector) for normal in mesh.corner_normals]}
                                              for key, name in (("raw", "mt_skin_normal_raw"), ("custom", "custom_normal"),
                                                                ("source", "mt_source_normal")):
                                                  attribute = mesh.attributes[name]
                                                  assert attribute.data_type == "FLOAT_VECTOR" and attribute.domain == "CORNER"
                                                  row[key] = [list(value.vector) for value in attribute.data]
                                              drivers = modifier.node_group.animation_data.drivers
                                              assert len(drivers) > 0
                                              row["driversValid"] = all(curve.driver.is_valid and curve.driver.is_simple_expression for curve in drivers)
                                              rows.append(row)
                                          finally:
                                              evaluated.to_mesh_clear()
                                      result = {"rows": rows, "modifiers": [modifier.type for modifier in obj.modifiers],
                                                "source": [list(value.vector) for value in obj.data.attributes["mt_source_normal"].data],
                                                "withoutHelperModule": "skin_normals" not in sys.modules}
                                      with open(receipt, "x", encoding="utf-8") as stream:
                                          json.dump(result, stream, allow_nan=False)
                                      """;

    private static readonly double[] Frames = [0, 2.5, 5, 10, 0];
    private static readonly Vector3[] Normals = [new(1, 0, 0), new(1, 1, 0), new(.2f, -.3f, .8f), new(1, 0, 0)];

    private static readonly float[][] Weights =
        [[1, 0, 0, 0], [.25f, .75f, 0, 0], [.15f, .1f, .35f, .4f], [0, 0, 0, 0]];

    private static readonly string[] ModifierTypes = ["ARMATURE", "NODES"];

    /// <summary>Saved drivers transport all four original slots at fractional frames without helper code or live handlers.</summary>
    [Fact(Explicit = true)]
    public async Task SavedNormalGraphPreservesOriginalSlotsAndAnimatedDirections()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH for saved Blender skin-normal readback.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        var moduleDirectory = Path.GetDirectoryName(BlenderRun.ResolveScriptPath())!;
        Assert.True(File.Exists(Path.Combine(moduleDirectory, "skin_normals.py")));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var output = Path.Combine(tree.OutputDirectory, "skin-normals.blend");
        var receipt = Path.Combine(tree.Root, "skin-normals.json");
        await RunAsync(executable, Path.Combine(tree.Root, "create-normals.py"), CreateScript, moduleDirectory, output,
            token);
        Assert.True(File.Exists(output));
        await RunAsync(executable, Path.Combine(tree.Root, "read-normals.py"), ReadScript, output, receipt, token);
        var info = new FileInfo(receipt);
        Assert.InRange(info.Length, 1, 64 * 1024);
        using var document = JsonDocument.Parse(await File.ReadAllBytesAsync(receipt, token));
        var root = document.RootElement;
        Assert.True(root.GetProperty("withoutHelperModule").GetBoolean());
        Assert.Equal(ModifierTypes,
            root.GetProperty("modifiers").EnumerateArray().Select(static value => value.GetString()));
        SourceUnchanged(root.GetProperty("source"));
        var rows = root.GetProperty("rows");
        Assert.Equal(Frames.Length, rows.GetArrayLength());
        for (var sample = 0; sample < Frames.Length; sample++)
        {
            var row = rows[sample];
            Assert.Equal(Frames[sample], row.GetProperty("frame").GetDouble());
            Assert.True(row.GetProperty("driversValid").GetBoolean());
            SourceUnchanged(row.GetProperty("source"));
            Assert.Equal(Normals.Length, row.GetProperty("custom").GetArrayLength());
            Assert.Equal(Normals.Length, row.GetProperty("raw").GetArrayLength());
            Assert.Equal(Normals.Length, row.GetProperty("corners").GetArrayLength());
            for (var corner = 0; corner < Normals.Length; corner++)
            {
                var expected = Expected(corner, Frames[sample]);
                Contains(expected, row.GetProperty("raw")[corner]);
                var length = Math.Sqrt(expected.X * expected.X + expected.Y * expected.Y + expected.Z * expected.Z);
                if (corner == Normals.Length - 1)
                {
                    Assert.Equal(0d, length);
                    Assert.All(row.GetProperty("raw")[corner].EnumerateArray(),
                        static lane => Assert.Equal(0d, lane.GetDouble()));
                    Assert.All(row.GetProperty("custom")[corner].EnumerateArray(),
                        static lane => Assert.Equal(0d, lane.GetDouble()));
                    continue;
                }

                var normalized = (expected.X / length, expected.Y / length, expected.Z / length);
                Contains(normalized, row.GetProperty("custom")[corner]);
                Contains(normalized, row.GetProperty("corners")[corner]);
            }
        }
    }

    /// <summary>Computes Rz(+angle) and Ry(-angle) in binary64, using each original slot and stored source amplitude.</summary>
    private static (double X, double Y, double Z) Expected(int corner, double frame)
    {
        var normal = Normals[corner];
        var angle = Math.PI * frame / 20;
        var cosine = Math.Cos(angle);
        var sine = Math.Sin(angle);
        var z = (X: cosine * normal.X - sine * normal.Y, Y: sine * normal.X + cosine * normal.Y, Z: (double)normal.Z);
        var y = (X: cosine * normal.X - sine * normal.Z, Y: (double)normal.Y, Z: sine * normal.X + cosine * normal.Z);
        double x = 0, vertical = 0, depth = 0;
        for (var slot = 0; slot < 4; slot++)
        {
            var rotated = slot % 2 == 0 ? z : y;
            var weight = Weights[corner][slot];
            x += weight * rotated.X;
            vertical += weight * rotated.Y;
            depth += weight * rotated.Z;
        }

        return (x, vertical, depth);
    }

    /// <summary>Requires unchanged Float32 source attribute values in original corner order.</summary>
    private static void SourceUnchanged(JsonElement rows)
    {
        Assert.Equal(Normals.Length, rows.GetArrayLength());
        for (var corner = 0; corner < Normals.Length; corner++)
        for (var lane = 0; lane < 3; lane++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(Normals[corner][lane]),
                BitConverter.SingleToInt32Bits(rows[corner][lane].GetSingle()));
        }
    }

    /// <summary>Compares the independent analytic vector with three actual stored native components.</summary>
    private static void Contains((double X, double Y, double Z) expected, JsonElement actual)
    {
        Assert.Equal(3, actual.GetArrayLength());
        Assert.InRange(actual[0].GetDouble(), expected.X - Tolerance, expected.X + Tolerance);
        Assert.InRange(actual[1].GetDouble(), expected.Y - Tolerance, expected.Y + Tolerance);
        Assert.InRange(actual[2].GetDouble(), expected.Z - Tolerance, expected.Z + Tolerance);
    }

    /// <summary>Runs one owned script under bounded process output, memory, deadline and cancellation limits.</summary>
    private static async Task RunAsync(string executable, string script, string contents, string first, string second,
        CancellationToken token)
    {
        await File.WriteAllTextAsync(script, contents, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", script, "--", first,
                     second
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender saved skin-normal transport")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0, result.StandardError);
    }
}
