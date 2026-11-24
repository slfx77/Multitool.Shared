// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the entire direct action package against Blender's saved armature, skin, and editable action.</summary>
public sealed class BlendDirectRigIntegrationTests
{
    private const string Inspect = """
        import bpy, sys
        from mathutils import Vector

        def owners():
            rig, = [obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"]
            mesh, = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
            assert [modifier.type for modifier in mesh.modifiers] == ["ARMATURE", "NODES"]
            assert mesh.modifiers[0].object == rig
            assert len(rig.pose.bones) == 2 and all(not bone.constraints for bone in rig.pose.bones)
            return rig, mesh

        def positions(mesh, frame):
            bpy.context.scene.frame_set(frame)
            graph = bpy.context.evaluated_depsgraph_get()
            evaluated = mesh.evaluated_get(graph)
            vertices = evaluated.data.vertices
            assert len(vertices) == 4
            assert all((normal.vector - Vector((0, 0, 1))).length < 1e-5
                       for normal in evaluated.data.corner_normals)
            return [vertex.co.copy() for vertex in vertices]

        def source_hierarchy(rig, mesh):
            collection = bpy.data.collections["Source hierarchy"]
            source = {obj["mt_node_index"]: obj for obj in collection.objects}
            assert set(source) == {2, 3, 4} and all(obj.type == "EMPTY" for obj in source.values())
            carrier, helper, axis = source[2], source[3], source[4]
            root = rig.parent
            assert mesh.parent == root and axis.parent == root
            assert carrier.parent == helper and helper.parent == axis
            assert (helper.matrix_parent_inverse.translation - Vector((2, 3, 4))).length < 1e-6
            assert (axis.matrix_parent_inverse.translation - Vector((7, -2, 5))).length < 1e-6
            assert (carrier.matrix_world.translation - Vector((9, 1, 9))).length < 1e-6
            assert list(carrier["mt_source_world_matrix"])[12:15] == [9, 1, 9]
            assert carrier["mt_mesh_0000"] == mesh and mesh["mt_source_node"] == carrier
            assert helper["mt_rig_0000"] == rig and carrier["mt_rig_0000"] == rig
            assert helper["mt_joint_0000_0000"] == rig.pose.bones[0].name
            assert rig["mt_source_parent_0000"] == helper and rig["mt_source_mesh_0002"] == carrier
            assert rig.data.bones[0]["mt_source_parent_index"] == 3

        def location_curves(rig):
            animation = rig.animation_data
            action = animation.action
            assert action["mt_animation_index"] == 0 and len(action.slots) == 1
            bag = action.layers[0].strips[0].channelbag(animation.action_slot)
            path = rig.pose.bones[0].path_from_id("location")
            fixed = bag.groups["Static pose"]
            assert not fixed.show_expanded and not fixed.show_expanded_graph
            assert len(fixed.channels) and all(len(curve.keyframe_points) == 1 for curve in fixed.channels)
            curves = sorted((curve for curve in bag.fcurves if curve.data_path == path),
                            key=lambda curve: curve.array_index)
            assert len(curves) == 3
            assert all([point.co.x for point in curve.keyframe_points] == [0., 16., 32.] for curve in curves)
            return curves

        path, edited = sys.argv[sys.argv.index("--") + 1:]
        bpy.ops.wm.open_mainfile(filepath=path)
        assert bpy.context.scene["mt_package_version"] == 20
        rig, mesh = owners()
        base = positions(mesh, 0)
        source_hierarchy(rig, mesh)
        assert max((point - vertex.co - Vector((9, 1, 9))).length
                   for point, vertex in zip(base, mesh.data.vertices)) < 1e-5
        for frame, displacement in ((8, 0.5), (16, 1.0), (24, 1.5), (32, 2.0)):
            vertices = positions(mesh, frame)
            assert max((v - start - Vector((displacement, 0, 0))).length
                       for v, start in zip(vertices, base)) < 1e-5, (frame, vertices, base)
        curves = location_curves(rig)
        axis = max(range(3), key=lambda i: abs(curves[i].keyframe_points[-1].co.y - curves[i].keyframe_points[0].co.y))
        curve = curves[axis]
        curve.keyframe_points[1].co.x = 24
        curve.update()
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=edited)
        bpy.ops.wm.open_mainfile(filepath=edited)
        rig, mesh = owners()
        source_hierarchy(rig, mesh)
        moved = positions(mesh, 24)
        assert max((v - start - Vector((1, 0, 0))).length for v, start in zip(moved, base)) < 1e-5
        print("DIRECT_RIG_EDIT_VERIFIED")
        """;

    /// <summary>The measured rest and original source keys reach the saved rig, and the saved-pose sampler passes
    /// the saved file. Moving one editable key changes the reloaded skin at that frame while the saved normal
    /// modifier keeps the original surface direction. Source helpers retain real links and static transforms
    /// without applying ancestry to the skin twice.</summary>
    [Fact(Explicit = true)]
    public async Task SavedActionDrivesSkinAndAnEditSurvivesReopen()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable), "Set MULTITOOL_BLENDER_PATH for native action readback.");
        Assert.NotNull(executable);
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable,
            ["blender-memory"] = "2",
            ["blender-timeout"] = "1"
        };
        var environment = Assert.IsType<BlendWriterEnvironment>(
            await BlendTestWriter.Create(tree).PreflightAsync(options, token));
        var document = Source();
        var direct = await BlendDirectRigSet.TryPrepareAsync(document, 1, environment, token);
        Assert.NotNull(direct);
        var request = new BlenderPackageRequest(document, BlendTestWriter.Options(), new ModelFidelityReport([]),
            [], null, null, directRigs: direct);
        var package = Path.Combine(tree.OutputDirectory, "action.zip");
        var output = Path.Combine(tree.OutputDirectory, "source.blend");
        var edited = Path.Combine(tree.OutputDirectory, "edited.blend");
        await BlenderPackageWriter.WriteAsync(request, package, cancellationToken: token);
        await BlenderRun.RunAsync(environment, package, output, token);
        // The writer's own saved-pose sampler reads this file and finds every vertex of every scheduled time within
        // the limit, so no clip would be reported as degraded.
        var check = BlendSavedPoseAcceptance.Create(direct, token);
        var sampled = await check.MeasureAsync(environment, null, output, tree.Root, token);
        Assert.Equal((false, 4 * check.Request.TimeCount), (sampled.ExceedsLimit, sampled.PairCount));
        Assert.Null(sampled.Degradation);
        var script = Path.Combine(tree.Root, "check-action.py");
        await File.WriteAllTextAsync(script, Inspect, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1",
                     "--python", script, "--", output, edited
                 })
        {
            start.ArgumentList.Add(argument);
        }
        var processOptions = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender editable action readback")
        {
            ExecutionLimits = environment.ExecutionLimits
        };
        var status = await MediaProcessRunner.RunAsync(start, processOptions, token);
        var log = Encoding.UTF8.GetString(status.StandardOutput.Span);
        Assert.True(status.ExitCode == 0, log + status.StandardError);
        Assert.Contains("DIRECT_RIG_EDIT_VERIFIED", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The normal writer takes the planned editable-action route without a proof, samples its saved file and
    ///     publishes the measured clip and world rows: the weighted joint and its ancestors carry the sampled worst
    ///     distance, while the unweighted joint and the skinned mesh carrier place no compared vertex and stay
    ///     unmeasured.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task PublicWriterPublishesQualifiedEditableActions()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable), "Set MULTITOOL_BLENDER_PATH for native action readback.");
        Assert.NotNull(executable);
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var writer = BlendTestWriter.Create(tree);
        var bag = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable,
            ["blender-memory"] = "2",
            ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(bag, token);
        var source = Source(.0001f, true);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: bag), token);
        var output = Path.Combine(tree.OutputDirectory, "public.blend");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.True(File.Exists(output));
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Select(static row => (row.Target, row.FeatureId)),
            result.Fidelity.Rows.Select(static row => (row.Target, row.FeatureId)));
        Assert.Equal(BlendExportRoute.DirectActions, Assert.IsType<BlendWritePlan>(plan).Route);
        Assert.Contains(result.Fidelity.Rows, static row => row.ReasonCode == BlendExportRouteSelection.DirectReason);
        Assert.Contains(result.Fidelity.Rows, static row => row.ReasonCode == "direct-bind-measured");
        var worlds = result.Fidelity.Rows.Where(static row => row.FeatureId == "transform/world-composition").ToArray();
        Assert.Equal(source.Nodes.Count, worlds.Length);
        foreach (var world in worlds)
        {
            var placing = world.Target.Index is 0 or 3 or 4;
            Assert.Equal(placing ? "direct-world-composition-sampled" : "direct-world-composition-unmeasured",
                world.ReasonCode);
            Assert.Equal(placing ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Metadata, world.Outcome);
        }

        var clip = Assert.Single(result.Fidelity.Rows,
            static row => row.ReasonCode == "direct-geometry-position-sampled");
        Assert.Equal(SceneElementKind.Animation, clip.Target.Kind);
        Assert.True(clip.Bounds!.IsWithinLimit);
        var rest = Assert.Single(result.Fidelity.Rows,
            static row => row.ReasonCode == "direct-geometry-rest-position-unmeasured");
        Assert.Equal(ModelFidelityOutcome.Metadata, rest.Outcome);
        Assert.Null(rest.Bounds);
        // Every measured position is within the limit and no row that is not measured is Degraded.
        Assert.DoesNotContain(result.Fidelity.Rows, static row => row.Outcome == ModelFidelityOutcome.Degraded &&
            (row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal) ||
             row.FeatureId == BlendSavedPoseRows.WorldFeature));
        Assert.DoesNotContain(result.Fidelity.Rows, static row =>
            (row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal) &&
             row.ReasonCode.EndsWith("-bounded", StringComparison.Ordinal)) ||
            row.ReasonCode.EndsWith("-sample-pending", StringComparison.Ordinal));
        var script = Path.Combine(tree.Root, "check-public-action.py");
        await File.WriteAllTextAsync(script, """
            import bpy, sys
            bpy.ops.wm.open_mainfile(filepath=sys.argv[-1])
            assert bpy.context.scene["mt_package_version"] == 20
            rig, = [obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"]
            mesh, = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
            assert mesh.modifiers[0].object == rig
            assert len(rig.pose.bones) == 2 and all(not bone.constraints for bone in rig.pose.bones)
            animation = rig.animation_data
            assert animation.action["mt_animation_index"] == 0
            bag = animation.action.layers[0].strips[0].channelbag(animation.action_slot)
            path = rig.pose.bones[0].path_from_id("location")
            curves = [curve for curve in bag.fcurves if curve.data_path == path]
            assert len(curves) == 3
            assert all([key.co.x for key in curve.keyframe_points] == [0., 16., 32.] for curve in curves)
            def point(frame):
                bpy.context.scene.frame_set(frame)
                graph = bpy.context.evaluated_depsgraph_get()
                return mesh.evaluated_get(graph).data.vertices[0].co.copy()
            first, last = point(0), point(32)
            assert abs((last - first).x - .0001) < 3e-6
            assert len(bpy.data.collections["Source hierarchy"].objects) == 3
            print("PUBLIC_DIRECT_RIG_REOPENED")
            """, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[] { "--background", "--factory-startup", "--python-exit-code", "1", "--python", script, "--", output })
        {
            start.ArgumentList.Add(argument);
        }
        var status = await MediaProcessRunner.RunAsync(start,
            new MediaProcessOptions(64 * 1024, diagnosticName: "Blender public writer action readback")
            {
                ExecutionLimits = Assert.IsType<BlendWriterEnvironment>(environment).ExecutionLimits
            }, token);
        var log = Encoding.UTF8.GetString(status.StandardOutput.Span);
        Assert.True(status.ExitCode == 0, log + status.StandardError);
        Assert.Contains("PUBLIC_DIRECT_RIG_REOPENED", log, StringComparison.Ordinal);
    }

    private static ModelDocument Source(float displacement = 2, bool originalWeights = false)
    {
        var position = new SceneGrannyCurve(1, 3, [0f, .5f, 1f], [0, 0, 0, displacement / 2, 0, 0, displacement, 0, 0]);
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, position, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var bone = new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), children: [1]);
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .37f);
        var childRest = new SceneGrannySrt(new Vector3(0, 3, 0), rotation, Matrix4x4.Identity);
        var frame = new SceneGranny2Frame(childRest,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation, SceneGranny2Precision.Pc24);
        var child = new SceneNode("rolled child", frame);
        var fixedPosition = new SceneGrannyCurve(0, 3, [0], [0, 4, 0]);
        var childCurve = new SceneGranny2SrtCurve(childRest, fixedPosition, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var mesh = new SceneNode("quad", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0);
        var helper = new SceneNode("Bip01_2", Matrix4x4.CreateTranslation(2, 3, 4), children: [0, 2]);
        var axis = new SceneNode("yup", Matrix4x4.CreateTranslation(7, -2, 5), children: [3]);
        Assert.True(Matrix4x4.Invert(frame.ToLocalMatrix(TestContext.Current.CancellationToken), out var childBind));
        var skin = new SceneSkin("rig", [0, 1], [Matrix4x4.Identity, childBind], 0);
        var influences = originalWeights
            ? SceneSkinInfluences.FromGranny2FourWeightSse(new int[16],
                Enumerable.Range(0, 16).Select(static index => (byte)(index % 4 == 0 ? 255 : 0)))
            : new SceneSkinInfluences(1, [0, 0, 0, 0], [1, 1, 1, 1]);
        var clip = new SceneAnimation("Move", [], matrixTracks: [new SceneMatrixTrack(0, curve), new SceneMatrixTrack(1, childCurve)], durationSeconds: 1);
        return new ModelDocument("granny2", "editable", [new SceneDefinition("scene", [4])], [bone, child, mesh, helper, axis],
            [new SceneMesh("quad", [BlendTestScenes.Quad(faces: !originalWeights, skinInfluences: influences)])], animations: [clip],
            skins: [skin], sourceBasis: BlendTestScenes.ZUp, units: new SceneUnits(1, SceneValueProvenance.Authored));
    }
}
