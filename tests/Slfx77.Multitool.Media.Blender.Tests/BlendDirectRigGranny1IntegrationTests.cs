// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Writes the synthetic Granny 1 split rig through the public writer on the direct route and reopens it.</summary>
/// <remarks>
///     Opt-in: set MULTITOOL_BLENDER_PATH. Any Blender 5.0 or newer may run it; run it once on 5.1.1 and once with the
///     path pointing at 5.3, and the runtime row names the Blender that wrote the file.
/// </remarks>
public sealed class BlendDirectRigGranny1IntegrationTests
{
    private const string Inspect = """
        import bpy, sys
        bpy.ops.wm.open_mainfile(filepath=sys.argv[-1])
        scene = bpy.context.scene
        assert scene["mt_package_version"] == 20
        rig, = [obj for obj in scene.objects if obj.type == "ARMATURE"]
        assert len(rig.pose.bones) == 2 and all(not bone.constraints for bone in rig.pose.bones)
        joint = next(bone for bone in rig.pose.bones if bone["mt_node_index"] == 2)
        child = next(bone for bone in rig.pose.bones if bone["mt_node_index"] == 3)
        assert child.parent == joint, "the folded split node must make joint 1 a child of joint 0"
        assert "GRANNY1_1_2B_PC53_BIND" in joint["mt_granny1_bind"]
        assert rig.data.bones[joint.name]["mt_granny1_bind"] == joint["mt_granny1_bind"]
        assert not any(obj.get("mt_node_index") == 1 for obj in scene.objects), "a folded node has no object"
        animation = rig.animation_data
        bag = animation.action.layers[0].strips[0].channelbag(animation.action_slot)
        curves = [curve for curve in bag.fcurves if curve.data_path == joint.path_from_id("location")]
        assert len(curves) == 3
        for curve in curves:
            frames = [point.co.x for point in curve.keyframe_points]
            assert len(frames) == 4 and all(abs(a - b) < 1e-5 for a, b in zip(frames, (0, .32, .64, 32))), frames
            assert [point.interpolation for point in curve.keyframe_points][:3] == ["BEZIER"] * 3
        print("GRANNY1_DIRECT_RIG_REOPENED")
        """;

    /// <summary>
    ///     The candidate takes the direct route: one editable pose-bone action keyed at the source knots, every clip
    ///     position within 0.5 mm and every compared corner normal within 0.1 degree of the source, no granny-srt rows,
    ///     the held scale/shear statement and the runtime that wrote the file.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task PublicWriterWritesTheSplitRigAsEditableActions()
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
            ["blender-timeout"] = "2"
        };
        var environment = Assert.IsType<BlendWriterEnvironment>(await writer.PreflightAsync(bag, token));
        var plan = writer.Plan(BlendDirectRigGranny1Fixture.Source(), environment, BlendTestWriter.Options(bag: bag),
            token);
        Assert.Equal(BlendExportRoute.DirectActions, Assert.IsType<BlendWritePlan>(plan).Route);
        var output = Path.Combine(tree.OutputDirectory, "split-rig.blend");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);

        Assert.True(result.Outcome == ModelItemOutcome.Converted, result.Reason);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Select(static row => (row.Target, row.FeatureId)),
            result.Fidelity.Rows.Select(static row => (row.Target, row.FeatureId)));
        Assert.DoesNotContain(result.Fidelity.Rows, static row => row.Outcome == ModelFidelityOutcome.Degraded);
        // The s13 per-track rows are animation/matrix-tracks/{k}/granny-srt/{part}; the held row is not one of them.
        Assert.DoesNotContain(result.Fidelity.Rows,
            static row => row.FeatureId.StartsWith("animation/matrix-tracks/", StringComparison.Ordinal) &&
                          row.FeatureId.Contains("/granny-srt/", StringComparison.Ordinal));
        var position = Single(result, BlendSavedPoseRows.PositionFeature);
        Assert.Equal((ModelFidelityOutcome.Approximated, "direct-geometry-position-sampled"),
            (position.Outcome!.Value, position.ReasonCode));
        Assert.True(position.Bounds!.IsWithinLimit);
        var normal = Single(result, BlendSavedPoseRows.NormalFeature);
        Assert.Equal((ModelFidelityOutcome.Approximated, "direct-geometry-normal-sampled"),
            (normal.Outcome!.Value, normal.ReasonCode));
        Assert.True(normal.Bounds!.IsWithinLimit);
        var held = Single(result, BlendDirectRigGranny1Source.HeldFeature);
        Assert.Equal((ModelFidelityOutcome.Metadata, BlendDirectRigGranny1Source.HeldReason),
            (held.Outcome!.Value, held.ReasonCode));
        Assert.Contains("(track 0, row 0)", held.Description, StringComparison.Ordinal);
        Assert.All(result.Fidelity.Rows.Where(static row => row.FeatureId.EndsWith("/components",
                StringComparison.Ordinal) || row.FeatureId == "clip"),
            static row => Assert.Equal("direct-native-actions", row.ReasonCode));
        var runtime = Assert.Single(result.Fidelity.Rows, static row => row.FeatureId == "export/blender-runtime");
        Assert.Equal("blend-runtime-reported", runtime.ReasonCode);
        var version = environment.ExecutableVersion!;
        Assert.StartsWith(FormattableString.Invariant($"Blender {version.Major}.{version.Minor}."),
            runtime.Description, StringComparison.Ordinal);

        var script = Path.Combine(tree.Root, "check-granny1-action.py");
        await File.WriteAllTextAsync(script, Inspect, token);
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
            new MediaProcessOptions(64 * 1024, diagnosticName: "Blender Granny 1 direct action readback")
            {
                ExecutionLimits = environment.ExecutionLimits
            }, token);
        var log = Encoding.UTF8.GetString(status.StandardOutput.Span);
        Assert.True(status.ExitCode == 0, log + status.StandardError);
        Assert.Contains("GRANNY1_DIRECT_RIG_REOPENED", log, StringComparison.Ordinal);
    }

    private static ModelFidelityRow Single(ModelWriteResult result, string feature) =>
        Assert.Single(result.Fidelity.Rows, row => row.FeatureId == feature &&
                                                   row.Target.Kind == SceneElementKind.Animation &&
                                                   row.Target.Index == 0);
}
