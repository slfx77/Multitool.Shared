// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Reopens actual guarded bone storage, including parented, reflected, sheared and singular source binds.</summary>
public sealed class BlendArmatureStaticIntegrationTests
{
    private const string Readback = """
                                    import bpy, json, sys
                                    path, receipt = sys.argv[sys.argv.index("--") + 1:]
                                    bpy.ops.wm.open_mainfile(filepath=path)
                                    armature = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE" and o.get("mt_skin_index") == 0)
                                    def lanes(matrix):
                                        return [float(matrix[row][column]) for column in range(4) for row in range(4)]
                                    rows = []
                                    for bone in sorted(armature.data.bones, key=lambda b: b["mt_joint_index"]):
                                        target = armature.pose.bones[bone.name].constraints["mt_joint"].target
                                        rows.append({"joint": bone["mt_joint_index"], "rest": lanes(bone.matrix_local),
                                                     "helper": lanes(target.matrix_parent_inverse),
                                                     "parent": bone.parent["mt_joint_index"] if bone.parent else -1})
                                    with open(receipt, "w", encoding="utf-8") as stream:
                                        json.dump({"version": bpy.context.scene["mt_package_version"], "bones": rows}, stream, allow_nan=False)
                                    """;

    private static readonly int[] DirectNodes = [0];

    /// <summary>Checks generated conditional bounds after a real save/reopen and proves a mismatched bound prevents saving.</summary>
    [Fact(Explicit = true)]
    public async Task SavedBonesAndHelpersSatisfyGeneratedBoundsAndRejectAFalseCondition()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH for actual guarded armature readback.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = Fixture();
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var preparation = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, new BlendGrannySrtPreparation(), 1, token);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment =
            Assert.IsType<BlendWriterEnvironment>(await BlendTestWriter.Create(tree).PreflightAsync(options, token));
        var measured =
            await BlendArmatureNativePreparation.PrepareAsync(layout, 1, environment, token, preparation.ChargeWork);
        var binding = Assert.Single(preparation.PrepareArmatures(measured, token));
        Assert.Same(binding, Assert.Single(preparation.PrepareArmatures(measured, token)));
        var hierarchy = preparation.Analyze((_, _, _, window) =>
        {
            _ = binding.Enclose(window, token);
            return true;
        }, token);
        var report = new ModelFidelityReport(hierarchy.MaximumAbsoluteComponentErrors.Select((error, index) =>
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "transform/world-composition",
                ModelFidelityOutcome.Approximated, BlendReasonCodes.NodeWorldCompositionBounded,
                "Complete static hierarchy bound.",
                new ModelFidelityBounds("output world", "matrix-component", error, error))));
        var path = Path.Combine(tree.OutputDirectory, "guarded.blend");
        var request = new BlenderPackageRequest(source, BlendTestWriter.Options(), report, [], null, null,
            nativeHierarchyLayout: layout, staticArmatureBounds: new[] { binding.StaticBounds });
        await ImportAsync(request, environment, Path.Combine(tree.OutputDirectory, "guarded.zip"), path, token);
        Assert.True(File.Exists(path));
        var receipt = await ReadAsync(tree, executable, path, token);
        using var document = JsonDocument.Parse(receipt);
        Assert.Equal(17, document.RootElement.GetProperty("version").GetInt32());
        var rows = document.RootElement.GetProperty("bones");
        Assert.Equal(3, rows.GetArrayLength());
        for (var joint = 0; joint < 3; joint++)
        {
            Assert.Equal(joint, rows[joint].GetProperty("joint").GetInt32());
            Assert.Equal(joint - 1, rows[joint].GetProperty("parent").GetInt32());
            Contains(binding.StaticBounds.RestMatrices[joint], rows[joint].GetProperty("rest"));
            Contains(binding.StaticBounds.HelperParentInverses[joint], rows[joint].GetProperty("helper"));
        }

        var falseRests = binding.StaticBounds.RestMatrices.ToArray();
        falseRests[0] = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 1, 1));
        var falseBounds = BlendArmatureStaticBounds.Create(source, 0, 1, falseRests,
            binding.StaticBounds.HelperParentInverses, token);
        var rejected = Path.Combine(tree.OutputDirectory, "rejected.blend");
        var falseRequest = new BlenderPackageRequest(source, BlendTestWriter.Options(), report, [], null, null,
            nativeHierarchyLayout: layout, staticArmatureBounds: new[] { falseBounds });
        var failure = await Assert.ThrowsAsync<InvalidDataException>(() => ImportAsync(falseRequest, environment,
            Path.Combine(tree.OutputDirectory, "rejected.zip"), rejected, token));
        Assert.Contains("static bound", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(rejected));
    }

    /// <summary>Packages an unchanged scene and imports one complete static condition with bounded native execution.</summary>
    private static async Task ImportAsync(BlenderPackageRequest request, BlendWriterEnvironment environment,
        string package, string output, CancellationToken token)
    {
        await BlenderPackageWriter.WriteAsync(request, package, cancellationToken: token);
        await BlenderRun.RunAsync(environment, package, output, token);
    }

    /// <summary>Creates a compact parented skin with different proper-rest projection and singular fallback cases.</summary>
    private static ModelDocument Fixture()
    {
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var shear = new Matrix4x4(1, .25f, 0, 0, 0, 2, .125f, 0, 0, 0, 1, 0, 2, -1, .5f, 1);
        return new ModelDocument("fixture", "native static guards", [new SceneDefinition("same", [0])],
            [new SceneNode("same", rest, [1]), new SceneNode("same", rest, [2]), new SceneNode("same", rest)], [],
            skins:
            [
                new SceneSkin("same", [0, 1, 2],
                    [Matrix4x4.CreateScale(-1, 1, 1), shear, Matrix4x4.CreateScale(0, 1, 1)])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }

    /// <summary>Compares all saved Float32 components with the generated closed envelope, retaining exact affine lanes.</summary>
    private static void Contains(SceneAffineMatrixEnvelope envelope, JsonElement values)
    {
        Assert.Equal(16, values.GetArrayLength());
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(values[lane].GetDouble(), envelope.Components[lane].Low, envelope.Components[lane].High);
        }
    }

    /// <summary>Reopens the saved file in a separate bounded process and returns only the compact storage receipt.</summary>
    private static async Task<string> ReadAsync(BlendTestTree tree, string executable, string path,
        CancellationToken token)
    {
        var script = Path.Combine(tree.Root, "read-static.py");
        var receipt = Path.Combine(tree.Root, "read-static.json");
        await File.WriteAllTextAsync(script, Readback, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", script, "--", path,
                     receipt
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender static armature readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0, result.StandardError);
        return await File.ReadAllTextAsync(receipt, token);
    }
}
