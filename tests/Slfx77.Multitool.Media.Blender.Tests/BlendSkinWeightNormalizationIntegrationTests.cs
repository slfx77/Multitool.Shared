// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Measures what Blender's armature modifier does with vertex weights that do not sum to one, the premise of the
///     animated-skin weight tolerance and its relative-position fidelity row.
/// </summary>
/// <remarks>
///     The source (<see cref="ScenePoseEvaluator" />) applies stored weights as they are: D = sum of w_i M_i p. Three
///     destination behaviors are distinguishable: dividing by the sum s (D / s), blending the missing weight with the rest
///     position (p + sum of w_i (M_i p - p)), or reproducing D. The first test builds an armature directly with bpy so
///     that
///     sums far from one (0.5) can be measured; the second goes through the writer at the admitted boundary.
/// </remarks>
public sealed class BlendSkinWeightNormalizationIntegrationTests
{
    private const string RawArmatureScript = """
                                             import bpy
                                             import json
                                             import sys

                                             spec_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                             with open(spec_path, encoding="utf-8") as stream:
                                                 spec = json.load(stream)
                                             scene = bpy.context.scene
                                             for obj in list(scene.objects):
                                                 bpy.data.objects.remove(obj, do_unlink=True)
                                             data = bpy.data.armatures.new("armature")
                                             armature = bpy.data.objects.new("armature", data)
                                             scene.collection.objects.link(armature)
                                             bpy.context.view_layer.objects.active = armature
                                             bpy.ops.object.mode_set(mode="EDIT")
                                             for name in ("A", "B"):
                                                 bone = data.edit_bones.new(name)
                                                 bone.head = (0.0, 0.0, 0.0)
                                                 bone.tail = (0.0, 1.0, 0.0)
                                                 bone.roll = 0.0
                                             bpy.ops.object.mode_set(mode="OBJECT")
                                             rests = [[list(row) for row in data.bones[name].matrix_local] for name in ("A", "B")]
                                             for name, translation in zip(("A", "B"), spec["bones"]):
                                                 armature.pose.bones[name].location = translation
                                             mesh = bpy.data.meshes.new("mesh")
                                             mesh.from_pydata([tuple(p) for p in spec["positions"]], [], [(0, 1, 2), (0, 2, 3)])
                                             mesh.update()
                                             obj = bpy.data.objects.new("mesh", mesh)
                                             scene.collection.objects.link(obj)
                                             groups = [obj.vertex_groups.new(name=name) for name in ("A", "B")]
                                             for vertex, lanes in enumerate(spec["lanes"]):
                                                 for bone, weight in lanes:
                                                     groups[bone].add([vertex], weight, "REPLACE")
                                             modifier = obj.modifiers.new(name="Armature", type="ARMATURE")
                                             modifier.object = armature
                                             modifier.use_vertex_groups = True
                                             modifier.use_bone_envelopes = False
                                             modifier.use_deform_preserve_volume = False
                                             bpy.context.view_layer.update()
                                             graph = bpy.context.evaluated_depsgraph_get()
                                             evaluated = obj.evaluated_get(graph)
                                             deformed = evaluated.to_mesh()
                                             try:
                                                 vertices = [list(vertex.co) for vertex in deformed.vertices]
                                             finally:
                                                 evaluated.to_mesh_clear()
                                             weights = [[[group.group, group.weight] for group in vertex.groups] for vertex in obj.data.vertices]
                                             result = {"background": bpy.app.background, "version": list(bpy.app.version),
                                                       "rests": rests, "vertices": vertices, "weights": weights}
                                             with open(receipt_path, "w", encoding="utf-8") as stream:
                                                 stream.write(json.dumps(result, separators=(",", ":"), allow_nan=False))
                                             """;

    private const string SavedReadbackScript = """
                                               import bpy
                                               import json
                                               import math
                                               import sys

                                               blend_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                               bpy.ops.wm.open_mainfile(filepath=blend_path)
                                               scene = bpy.context.scene
                                               root = next(obj for obj in scene.objects if "mt_root_matrix" in obj)
                                               mesh = next(obj for obj in scene.objects if obj.get("mt_node_index") == 2 and obj.get("mt_primitive_index") == 0)
                                               joints = [next(obj for obj in scene.objects if obj.get("mt_node_index") == node
                                                              and "mt_primitive_index" not in obj) for node in (0, 1)]
                                               actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                               for node, owner in enumerate(joints):
                                                   matching = [action for action in actions if action["mt_animation_index"] == 0
                                                               and action["mt_node_index"] == node and "mt_primitive_index" not in action]
                                                   assert len(matching) == 1, "Missing exact animation owner"
                                                   owner.animation_data.action = matching[0]
                                                   owner.animation_data.action_slot = matching[0].slots[0]
                                               result = {"background": bpy.app.background, "samples": []}
                                               for seconds in (0.0, 0.5, 1.25, 2.0):
                                                   frame = seconds * 32
                                                   scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                   graph = bpy.context.evaluated_depsgraph_get()
                                                   graph.update()
                                                   undo_basis = root.evaluated_get(graph).matrix_world.inverted()
                                                   evaluated = mesh.evaluated_get(graph)
                                                   deformed = evaluated.to_mesh()
                                                   try:
                                                       source_world = undo_basis @ evaluated.matrix_world
                                                       vertices = [list(source_world @ vertex.co) for vertex in deformed.vertices]
                                                   finally:
                                                       evaluated.to_mesh_clear()
                                                   result["samples"].append({"time": seconds, "vertices": vertices})
                                               with open(receipt_path, "w", encoding="utf-8") as stream:
                                                   stream.write(json.dumps(result, separators=(",", ":"), allow_nan=False))
                                               """;

    private static readonly Vector3[] Positions = [new(1, 0, 0), new(0, 1, 0), new(0, 0, 1), new(1, 1, 1)];
    private static readonly Vector3 BoneA = new(0, 0, 1);

    private static readonly Vector3 BoneB = new(1, 0, 0);

    // Stored lanes per vertex as (bone, weight): sums 0.5, 0.5, 1 - 1e-6 (Float32) and exactly 1.
    private static readonly (int Bone, float Weight)[][] Lanes =
    [
        [(0, .5f)], [(0, .25f), (1, .25f)], [(0, .999999f)], [(0, 1f)]
    ];

    private static readonly float[] SampleTimes = [0, .5f, 1.25f, 2];

    /// <summary>
    ///     A raw Blender armature divides each deformation by the vertex's weight sum; it neither reproduces the
    ///     stored-weight sum nor blends the missing weight with the rest position.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task BlenderArmatureDividesDeformationByTheWeightSum()
    {
        var executable = RequireBlender();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        Directory.CreateDirectory(tree.Root);
        var specPath = Path.Combine(tree.Root, "normalization-spec.json");
        var scriptPath = Path.Combine(tree.Root, "normalization.py");
        var receiptPath = Path.Combine(tree.Root, "normalization.json");

        // JsonNode, not reflection serialization: this test project disables reflection-based JSON.
        // <summary>Creates a three-component JSON array directly from the vector without reflection-based serialization.</summary>
        // <param name="value">Vector encoded in X, Y, Z order.</param>
        static JsonArray Vector(Vector3 value)
        {
            return new JsonArray(JsonValue.Create(value.X), JsonValue.Create(value.Y), JsonValue.Create(value.Z));
        }

        var spec = new JsonObject
        {
            ["positions"] = new JsonArray(Positions.Select(static p => (JsonNode?)Vector(p)).ToArray()),
            ["bones"] = new JsonArray(Vector(BoneA), Vector(BoneB)),
            ["lanes"] = new JsonArray(Lanes.Select(static vertex => (JsonNode?)new JsonArray(vertex
                .Select(static lane =>
                    (JsonNode?)new JsonArray(JsonValue.Create(lane.Bone), JsonValue.Create(lane.Weight)))
                .ToArray())).ToArray())
        };
        await File.WriteAllTextAsync(specPath, spec.ToJsonString(), token);
        await File.WriteAllTextAsync(scriptPath, RawArmatureScript, token);
        using var receipt = await RunAsync(executable, [scriptPath, "--", specPath, receiptPath], receiptPath,
            "Blender armature normalization", token);
        var root = receipt.RootElement;
        Assert.True(root.GetProperty("background").GetBoolean());
        var storedWeights = root.GetProperty("weights").EnumerateArray().ToArray();
        Assert.Equal(Lanes.Length, storedWeights.Length);
        for (var vertex = 0; vertex < Lanes.Length; vertex++)
        {
            Assert.Equal(Lanes[vertex].Select(static lane => lane.Weight),
                storedWeights[vertex].EnumerateArray().Select(static pair => pair[1].GetSingle()));
        }

        // Both bones rest at identity, so a pose location is an armature-space translation.
        foreach (var rest in root.GetProperty("rests").EnumerateArray())
        {
            for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                Assert.InRange(rest[row][column].GetDouble(), (row == column ? 1 : 0) - 1e-6,
                    (row == column ? 1 : 0) + 1e-6);
            }
        }

        // The Core evaluator samples the same scene with each vertex's weights divided by its sum: N = D / s.
        var evaluator = new ScenePoseEvaluator(OracleDocument(), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var normalized = pose.GetWorldPositions(0).ToArray();
        var actual = root.GetProperty("vertices").EnumerateArray()
            .Select(static value => new Vector3(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle()))
            .ToArray();
        Assert.Equal(Positions.Length, actual.Length);
        var report = new StringBuilder();
        for (var vertex = 0; vertex < Positions.Length; vertex++)
        {
            double sum = 0;
            foreach (var lane in Lanes[vertex])
            {
                sum += lane.Weight;
            }

            var stored = (float)sum * normalized[vertex];
            var blended = Positions[vertex] + (float)sum * (normalized[vertex] - Positions[vertex]);
            var toNormalized = Vector3.Distance(actual[vertex], normalized[vertex]);
            report.Append(FormattableString.Invariant(
                $"v{vertex} s={sum:R}: Blender {actual[vertex]}, D/s {normalized[vertex]}, D {stored}, rest blend {blended}, |B-D/s|={toNormalized:G9}; "));
            Assert.True(toNormalized <= 1e-5, "Blender does not divide by the weight sum: " + report);
            if (Math.Abs(sum - 1) > .1)
            {
                Assert.True(Vector3.Distance(actual[vertex], stored) > .1,
                    "Blender reproduced the stored-weight sum: " + report);
                Assert.True(Vector3.Distance(actual[vertex], blended) > .1,
                    "Blender blended with the rest position: " + report);
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine("Measured armature normalization: " + report);
    }

    /// <summary>
    ///     Through the writer, a skin at the admitted two-lane boundary (s = 1 - 2^-16) plays as the source position
    ///     divided by s, within the relative bound its fidelity row reports and measurably away from the stored-weight sum.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedNearUnitWeightsPlayWithinTheReportedRelativeBound()
    {
        var executable = RequireBlender();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = NearUnitDocument();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/weightNormalization");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.WeightsArmatureNormalized);
        var bound = row.Bounds!.ObservedError!.Value;
        var blendPath = Path.Combine(tree.OutputDirectory, "near-unit-weights.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token)).Outcome);
        var scriptPath = Path.Combine(tree.Root, "near-unit-readback.py");
        var receiptPath = Path.Combine(tree.Root, "near-unit-readback.json");
        await File.WriteAllTextAsync(scriptPath, SavedReadbackScript, token);
        using var receipt = await RunAsync(executable, [scriptPath, "--", blendPath, receiptPath], receiptPath,
            "Blender near-unit weight readback", token);
        var samples = receipt.RootElement.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(SampleTimes.Length, samples.Length);
        var weights = source.Meshes[0].Primitives[0].SkinInfluences!.Weights;
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        double largestToNormalized = 0, smallestBoundaryShift = double.MaxValue;
        for (var index = 0; index < SampleTimes.Length; index++)
        {
            var sample = samples[index];
            Assert.Equal(SampleTimes[index], sample.GetProperty("time").GetSingle());
            evaluator.EvaluateClip(pose, 0, SampleTimes[index], token);
            var expected = pose.GetWorldPositions(0).Span;
            var vertices = sample.GetProperty("vertices");
            Assert.Equal(expected.Length, vertices.GetArrayLength());
            for (var vertex = 0; vertex < expected.Length; vertex++)
            {
                var sum = (double)weights[vertex * 2] + weights[vertex * 2 + 1];
                var stored = expected[vertex];
                var normalized = new Vector3((float)(stored.X / sum), (float)(stored.Y / sum), (float)(stored.Z / sum));
                var actual = new Vector3(vertices[vertex][0].GetSingle(), vertices[vertex][1].GetSingle(),
                    vertices[vertex][2].GetSingle());
                var toNormalized = Vector3.Distance(actual, normalized);
                var toStored = Vector3.Distance(actual, stored);
                largestToNormalized = Math.Max(largestToNormalized, toNormalized);
                Assert.True(toNormalized <= 5e-5,
                    FormattableString.Invariant(
                        $"t={SampleTimes[index]}, v{vertex}: Blender {actual} is {toNormalized:G9} from D/s {normalized}."));
                Assert.True(toStored <= stored.Length() * bound + 5e-5,
                    FormattableString.Invariant(
                        $"t={SampleTimes[index]}, v{vertex}: {toStored:G9} exceeds the reported relative bound {bound:R} of |D| = {stored.Length():R}."));
                if (vertex == 0)
                {
                    smallestBoundaryShift = Math.Min(smallestBoundaryShift, toStored);
                }
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(FormattableString.Invariant(
            $"Near-unit weights: max |Blender - D/s| = {largestToNormalized:G9}; boundary vertex min |Blender - D| = {smallestBoundaryShift:G9}; reported relative bound {bound:R}."));
        // Vertex 0 sits about 30 units from the origin, so dividing by 1 - 2^-16 moves it about 4.6e-4; stored-weight
        // playback would not move it at all. This is what makes the comparison discriminate.
        Assert.True(smallestBoundaryShift >= 2e-4,
            "The boundary vertex did not move by its weight-sum factor; normalization is not established.");
    }

    /// <summary>Locates the opted-in Blender executable or skips.</summary>
    private static string RequireBlender()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender weight normalization measurements.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        return executable;
    }

    /// <summary>Runs one bounded background Blender script and parses its receipt.</summary>
    private static async Task<JsonDocument> RunAsync(string executable, string[] scriptArguments, string receiptPath,
        string name, CancellationToken token)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { "--background", "--factory-startup", "--python-exit-code", "1", "--python" })
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var argument in scriptArguments)
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: name)
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var process = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(process.ExitCode == 0,
            $"{name} exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 64 * 1024);
        return JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
    }

    /// <summary>The raw armature scene as a Core document whose weights are each vertex's stored lanes divided by their sum.</summary>
    private static ModelDocument OracleDocument()
    {
        var joints = new List<int>();
        var weights = new List<float>();
        foreach (var vertex in Lanes)
        {
            double sum = 0;
            foreach (var lane in vertex)
            {
                sum += lane.Weight;
            }

            for (var bone = 0; bone < 2; bone++)
            {
                joints.Add(bone);
                var lane = vertex.FirstOrDefault(value => value.Bone == bone);
                weights.Add(lane.Weight > 0 ? (float)(lane.Weight / sum) : 0);
            }
        }

        var primitive = new ScenePrimitive("quad",
            Positions.Select(static p => new SceneVertex(p, Vector3.UnitZ, Vector4.One, Vector2.Zero)).ToArray(),
            [0, 1, 2, 0, 2, 3], skinInfluences: new SceneSkinInfluences(2, joints, weights));
        var skin = new SceneSkin("skin", [0, 1], [Matrix4x4.Identity, Matrix4x4.Identity], 0);
        return new ModelDocument("fixture", "armature normalization oracle", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("A", new SceneTrs(BoneA, Quaternion.Identity, Vector3.One), [1]),
                new SceneNode("B", new SceneTrs(BoneB - BoneA, Quaternion.Identity, Vector3.One)),
                new SceneNode("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive])], skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>
    ///     Two translated joints and a triangle whose vertex 0 sums to 1 - 2^-16 over two lanes, vertex 1 to one and
    ///     vertex 2 to 1 + 2^-24, about 30 source units from the origin so the division is measurable.
    /// </summary>
    private static ModelDocument NearUnitDocument()
    {
        var half = .5f - 1f / 131_072;
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1],
                [half, half, 1, 0, MathF.BitIncrement(.5f), .5f]));
        var skin = new SceneSkin("skin", [0, 1], [Matrix4x4.Identity, Matrix4x4.Identity], 0);
        var clip = new SceneAnimation("same", [], transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [10, 20, 30, 12, 18, 33]),
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 2], [-25, -15, -5, -23, -12, -10])
        ], durationSeconds: 2);
        return new ModelDocument("fixture", "near-unit weights", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("joint", new SceneTrs(new Vector3(10, 20, 30), Quaternion.Identity, Vector3.One), [1]),
                new SceneNode("joint", new SceneTrs(new Vector3(-25, -15, -5), Quaternion.Identity, Vector3.One)),
                new SceneNode("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive])], animations: [clip], skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }
}
