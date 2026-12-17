// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Compares reopened Blender constraints with the ideal normalized billboard contract.</summary>
/// <remarks>
///     This qualifies saved native evaluation for the literal fixture; it is not a source-engine Float32 oracle,
///     a general rendering certificate or evidence for degenerate camera and sheared-transform cases.
/// </remarks>
public sealed class BlendTypedBillboardIntegrationTests
{
    private const string ReadbackScript = """
                                          import bpy
                                          import json
                                          import math
                                          import sys
                                          from mathutils import Matrix, Vector

                                          blend_path, samples_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                          original_namespace = set(bpy.app.driver_namespace)
                                          bpy.ops.wm.open_mainfile(filepath=blend_path)
                                          scene = bpy.context.scene
                                          root = next(obj for obj in scene.objects if "mt_root_matrix" in obj)
                                          target = scene.objects[scene["mt_billboard_target"]]
                                          objects = sorted((obj for obj in scene.objects if obj.type == "MESH" and "mt_node_index" in obj
                                                            and obj.get("mt_primitive_index") == 0), key=lambda obj: obj["mt_node_index"])
                                          with open(samples_path, encoding="utf-8") as stream:
                                              samples = json.load(stream)
                                          result = {
                                              "background": bpy.app.background,
                                              "version": list(bpy.app.version),
                                              "autoexec": bpy.context.preferences.filepaths.use_scripts_auto_execute,
                                              "callbackCount": sum(len(getattr(bpy.app.handlers, name)) for name in
                                                                   ("frame_change_pre", "frame_change_post", "depsgraph_update_pre", "depsgraph_update_post")),
                                              "customDriverNamespace": sorted(set(bpy.app.driver_namespace) - original_namespace),
                                              "constraintCount": sum(len(obj.constraints) for obj in scene.objects),
                                              "allDriversSimpleAndValid": True,
                                              "samples": []
                                          }
                                          for sample_index, sample in enumerate(samples):
                                              # Set the target from the supplied normalized camera, not from a view inferred by Blender.
                                              # Euler assignment avoids matrix_world's intermediate quaternion decomposition near a gimbal set.
                                              right = Vector(sample["right"])
                                              up = Vector(sample["up"])
                                              front = -Vector(sample["forward"])
                                              basis = Matrix((right, up, front)).transposed()
                                              target.location = root.matrix_world @ Vector(sample["position"])
                                              target.rotation_mode = "XYZ"
                                              target.rotation_euler = (root.matrix_world.to_3x3().normalized() @ basis).to_euler("XYZ")
                                              target.scale = (1, 1, 1)
                                              frame = sample["seconds"] * 32
                                              scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                              graph = bpy.context.evaluated_depsgraph_get()
                                              graph.update()
                                              document_from_world = root.evaluated_get(graph).matrix_world.inverted()
                                              for obj in objects:
                                                  node = obj["mt_node_index"]
                                                  evaluated = obj.evaluated_get(graph)
                                                  matrix = document_from_world @ evaluated.matrix_world
                                                  mesh = evaluated.to_mesh()
                                                  try:
                                                      vertices = [list(matrix @ vertex.co) for vertex in mesh.vertices]
                                                  finally:
                                                      evaluated.to_mesh_clear()
                                                  determinant = matrix.to_3x3().determinant()
                                                  result["samples"].append({
                                                      "sample": sample_index, "node": node,
                                                      "matrix": [float(value) for row in matrix.transposed() for value in row],
                                                      "determinantSign": 1 if determinant > 0 else -1 if determinant < 0 else 0,
                                                      "vertices": vertices
                                                  })
                                              for obj in scene.objects:
                                                  if obj.animation_data is not None:
                                                      for channel in obj.animation_data.drivers:
                                                          driver = channel.driver
                                                          result["allDriversSimpleAndValid"] &= bool(driver.is_simple_expression and driver.is_valid)
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          assert len(payload.encode("utf-8")) <= 131072, "Readback exceeded its bounded receipt"
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    /// <summary>
    ///     Evaluates typed facing, declared fallbacks, changing handedness, animation and nesting without custom Python
    ///     playback state.
    /// </summary>
    /// <remarks>
    ///     One synthetic package and two bounded background processes cover every observation. The second process
    ///     disables automatic script execution and never imports the importer, installs callbacks or registers driver
    ///     functions.
    /// </remarks>
    [Fact(Explicit = true)]
    public async Task ReopenedNativeConstraintsFollowTypedFacingAcrossCameraChangesAndReseeks()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender 5.1 integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = Document();
        var samples = Samples();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Outcome == ModelFidelityOutcome.Dropped);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == BlendReasonCodes.BillboardUnresolved);
        var blendPath = Path.Combine(tree.OutputDirectory, "typed-billboards.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        Assert.True(new FileInfo(blendPath).Length > 0);

        var scriptPath = Path.Combine(tree.Root, "typed-billboard-readback.py");
        var samplesPath = Path.Combine(tree.Root, "typed-billboard-samples.json");
        var receiptPath = Path.Combine(tree.Root, "typed-billboard-readback.json");
        await File.WriteAllTextAsync(scriptPath, ReadbackScript, token);
        await WriteSamplesAsync(samplesPath, samples, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--disable-autoexec", "--python-exit-code", "1",
                     "--python", scriptPath, "--", blendPath, samplesPath, receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender typed billboard readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0,
            $"Readback exited {result.ExitCode}: {result.StandardError}\n{Encoding.UTF8.GetString(result.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 128 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        AssertReceipt(source, samples, receipt.RootElement, token);
    }

    /// <summary>Builds independent orthogonal facing cases, declared distance/cone fallbacks and a signed local scale control.</summary>
    /// <returns>A fourteen-node scene with thirteen placements of one asymmetric triangle and one source animation.</returns>
    private static ModelDocument Document()
    {
        var plane = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp);
        var lockedNode = new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, false, Vector3.Zero,
            Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, null, SceneBillboardAxisFrame.Node);
        var swung = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, new Vector3(.25f, -.3f, .1f),
            new Vector3(.2f, .1f, -.15f),
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.CameraSwung);
        var lockedDocument = new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, true,
            new Vector3(-.2f, .15f, .1f), new Vector3(.15f, -.2f, .25f), null, Vector3.UnitZ, Vector3.UnitY, null,
            SceneBillboardAxisFrame.Document, Vector3.UnitX);
        var nested = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, new Vector3(.1f, .2f, 0),
            new Vector3(.1f, -.1f, .2f),
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.CameraSwung);
        var fallback = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, new Vector3(.4f, -.3f, .2f),
            new Vector3(.75f, .5f, -.25f),
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.CameraSwung, null, Vector3.UnitX,
            .9, 4);
        SceneNode[] nodes =
        [
            new("animated parent",
                new SceneTrs(new Vector3(2, -1, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .2f),
                    new Vector3(1.25f)), [1, 2, 3]),
            new("plane node-up",
                    new SceneTrs(new Vector3(-4, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .15f),
                        new Vector3(1.5f)), [5], 0)
                { Billboard = plane },
            new("node lock",
                    new SceneTrs(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f),
                        new Vector3(.8f, 1.1f, 1.4f)), meshIndex: 0)
                { Billboard = lockedNode },
            new("swung",
                    new SceneTrs(new Vector3(4, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -.4f),
                        new Vector3(.7f, 1.3f, 1)), meshIndex: 0)
                { Billboard = swung },
            new("document lock reflected",
                    new SceneTrs(new Vector3(0, 4, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .1f),
                        new Vector3(1.1f, .8f, 1.4f)), meshIndex: 0)
                { Billboard = lockedDocument },
            new("nested swung", new SceneTrs(new Vector3(.5f, .2f, 2), Quaternion.Identity, new Vector3(.6f)),
                    meshIndex: 0)
                { Billboard = nested },
            new("cone and near-ball",
                    new SceneTrs(new Vector3(0, -4, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .35f),
                        new Vector3(1.2f, .8f, 1.1f)), meshIndex: 0)
                { Billboard = fallback },
            new("changing node handedness",
                    new SceneTrs(new Vector3(-5, 4, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2f),
                        new Vector3(-.9f, 1.1f, 1.4f)), meshIndex: 0)
                { Billboard = lockedNode },
            Additional("plane camera", new Vector3(-8, 3, 0), SceneBillboardAim.CameraPlane, true,
                SceneBillboardRoll.Camera),
            Additional("plane fixed up", new Vector3(-8, 0, 0), SceneBillboardAim.CameraPlane, true,
                SceneBillboardRoll.FixedUp,
                -Vector3.UnitX, Vector3.UnitY),
            Additional("position fixed up", new Vector3(-8, -3, 0), SceneBillboardAim.CameraPosition, true,
                SceneBillboardRoll.FixedUp),
            Additional("plane minimum arc", new Vector3(-12, 3, 0), SceneBillboardAim.CameraPlane, false, null),
            Additional("position minimum arc", new Vector3(-12, 0, 0), SceneBillboardAim.CameraPosition, false, null),
            Additional("position node up", new Vector3(-12, -3, 0), SceneBillboardAim.CameraPosition, true,
                SceneBillboardRoll.NodeUp)
        ];
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(new Vector3(-.7f, -.4f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(.8f, -.2f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(new Vector3(.1f, .9f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        return new ModelDocument("fixture", "typed native billboards",
            [new SceneDefinition("scene", [0, 4, 6, 7, 8, 9, 10, 11, 12, 13])], nodes,
            [new SceneMesh("asymmetric triangle", [primitive])], animations:
            [
                new SceneAnimation("independent source rotations", [], durationSeconds: 1, transformTracks:
                    [
                        new SceneTransformTrack(7, SceneTransformProperty.Scale, [0, .5f, 1],
                            [-.9f, 1.1f, 1.4f, .9f, 1.1f, 1.4f, -.9f, 1.1f, 1.4f], SceneInterpolation.Step)
                    ], eulerRotationTracks:
                    [
                        Rotation(0, true, .2f, .65f), Rotation(1, false, .15f, .6f),
                        Rotation(2, false, .3f, .8f), Rotation(4, true, .1f, .7f), Rotation(7, false, .2f, .65f)
                    ])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>
    ///     Places each remaining construction in the same saved-file fixture, with independent orthogonal scale and
    ///     rotation.
    /// </summary>
    /// <param name="name">Readable construction identity.</param>
    /// <param name="position">Document-space placement.</param>
    /// <param name="aim">Declared target direction.</param>
    /// <param name="rigid">Whether roll is reconstructed.</param>
    /// <param name="roll">Declared roll, absent for minimum arcs.</param>
    /// <param name="front">Optional nondefault local front.</param>
    /// <param name="up">Optional nondefault roll reference.</param>
    /// <returns>The source node using the shared asymmetric triangle.</returns>
    private static SceneNode Additional(string name, Vector3 position, SceneBillboardAim aim, bool rigid,
        SceneBillboardRoll? roll, Vector3? front = null, Vector3? up = null)
    {
        return new SceneNode(name,
            new SceneTrs(position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, .31f), new Vector3(.9f, 1.2f, 1.4f)),
            meshIndex: 0)
        {
            Billboard = new SceneBillboard(aim, null, rigid, Vector3.Zero, Vector3.Zero,
                front: front ?? Vector3.UnitZ, up: up ?? Vector3.UnitY, roll: roll)
        };
    }

    /// <summary>
    ///     Creates an exactly linear authored Euler rotation so quaternion curve approximation does not mask facing
    ///     errors.
    /// </summary>
    /// <param name="node">Original node identity.</param>
    /// <param name="aroundY">True animates local Y; false animates local Z.</param>
    /// <param name="start">Initial angle in radians.</param>
    /// <param name="stop">Final angle in radians.</param>
    /// <returns>The source rotation channel over one second.</returns>
    private static SceneEulerRotationTrack Rotation(int node, bool aroundY, float start, float stop)
    {
        var moving = new SceneCurve(1, [0, 1], [start, stop]);
        var constant = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [0]);
        return new SceneEulerRotationTrack(node, SceneEulerOrder.Xyz, constant,
            aroundY ? moving : constant, aroundY ? constant : moving);
    }

    /// <summary>Requests independent camera changes at one time and absolute forward/backward animation seeks.</summary>
    /// <returns>Fifteen observations, including repeated states and nonboundary cone/near-ball controls.</returns>
    private static (float Seconds, CameraFrame Camera)[] Samples()
    {
        var a = Frame(new Vector3(12, -8, 11), new Vector3(-.3f, .5f, -1), Vector3.UnitY);
        var b = Frame(new Vector3(-9, 7, 8), new Vector3(.4f, -.2f, -1), Vector3.UnitX);
        var c = Frame(new Vector3(5, 12, 9), new Vector3(-.2f, -.4f, -1), new Vector3(.3f, 1, .2f));
        var anchor = new Vector3(.75f, -3.5f, -.25f);
        var plane = Frame(anchor + new Vector3(1, 0, 10), -Vector3.UnitZ, Vector3.UnitY);
        var face = Frame(anchor + new Vector3(6, 0, 8), -Vector3.UnitZ, Vector3.UnitY);
        var nearPlane = Frame(anchor + new Vector3(0, 0, .5f), -Vector3.UnitZ, Vector3.UnitY);
        var nearFace = Frame(anchor + new Vector3(.5f, .25f, .25f), -Vector3.UnitZ, Vector3.UnitY);
        return
        [
            (0, a), (.5f, a), (1, a), (1, b), (1, a), (.25f, b), (0, a), (.5f, c), (.5f, a),
            (.5f, plane), (.5f, face), (.5f, nearPlane), (1, nearFace), (.5f, plane), (.5f, face)
        ];
    }

    /// <summary>Creates an explicitly normalized camera without inferring its pose from a source game.</summary>
    /// <param name="eye">Document-space eye.</param>
    /// <param name="forward">Viewing direction.</param>
    /// <param name="up">Roll reference.</param>
    /// <returns>The immutable pose and ordinary perspective lens used by the ideal oracle.</returns>
    private static CameraFrame Frame(Vector3 eye, Vector3 forward, Vector3 up)
    {
        return new CameraFrame(new CameraPose(eye, forward, up), CameraLens.Perspective(1, .1f, 100), 1);
    }

    /// <summary>Writes the same normalized camera requests consumed by the C# oracle and independent Blender process.</summary>
    /// <param name="path">Owned temporary request file.</param>
    /// <param name="samples">Ordered observations.</param>
    /// <param name="token">Cancellation for bounded serialization and file publication.</param>
    private static async Task WriteSamplesAsync(string path, IReadOnlyList<(float Seconds, CameraFrame Camera)> samples,
        CancellationToken token)
    {
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartArray();
            foreach (var (seconds, camera) in samples)
            {
                token.ThrowIfCancellationRequested();
                json.WriteStartObject();
                json.WriteNumber("seconds", seconds);
                WriteVector(json, "position", camera.Pose.Position);
                WriteVector(json, "right", camera.Pose.Right);
                WriteVector(json, "up", camera.Pose.Up);
                WriteVector(json, "forward", camera.Pose.Forward);
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        await File.WriteAllBytesAsync(path, bytes.ToArray(), token);
    }

    /// <summary>Stores one exact Float32 camera vector without reflection-based serialization.</summary>
    /// <param name="json">The borrowed writer.</param>
    /// <param name="name">Stable request property.</param>
    /// <param name="value">Normalized or positional vector.</param>
    private static void WriteVector(Utf8JsonWriter json, string name, Vector3 value)
    {
        json.WriteStartArray(name);
        json.WriteNumberValue(value.X);
        json.WriteNumberValue(value.Y);
        json.WriteNumberValue(value.Z);
        json.WriteEndArray();
    }

    /// <summary>Compares evaluated geometry and transforms to Core's explicitly ideal normalized facing contract.</summary>
    /// <param name="source">The original immutable scene.</param>
    /// <param name="samples">The exact requested cameras and times.</param>
    /// <param name="receipt">Saved-file observations from the separate Blender process.</param>
    /// <param name="token">Cancellation for source evaluation.</param>
    private static void AssertReceipt(ModelDocument source, (float Seconds, CameraFrame Camera)[] samples,
        JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(5, receipt.GetProperty("version")[0].GetInt32());
        Assert.Equal(1, receipt.GetProperty("version")[1].GetInt32());
        Assert.False(receipt.GetProperty("autoexec").GetBoolean());
        Assert.Equal(0, receipt.GetProperty("callbackCount").GetInt32());
        Assert.Equal(0, receipt.GetProperty("customDriverNamespace").GetArrayLength());
        Assert.True(receipt.GetProperty("allDriversSimpleAndValid").GetBoolean());
        Assert.True(receipt.GetProperty("constraintCount").GetInt32() > 0);
        var observed = receipt.GetProperty("samples").EnumerateArray().ToArray();
        var drawableCount = source.Nodes.Count - 1;
        Assert.Equal(samples.Length * drawableCount, observed.Length);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        var cursor = 0;
        for (var sampleIndex = 0; sampleIndex < samples.Length; sampleIndex++)
        {
            var (seconds, camera) = samples[sampleIndex];
            evaluator.EvaluateClip(pose, 0, seconds, token);
            presentation.Update(pose, camera, token);
            for (var node = 1; node < source.Nodes.Count; node++)
            {
                var row = observed[cursor++];
                Assert.Equal(sampleIndex, row.GetProperty("sample").GetInt32());
                Assert.Equal(node, row.GetProperty("node").GetInt32());
                var world = presentation.GetWorldTransform(node);
                float[] expected =
                [
                    world.M11, world.M12, world.M13, world.M14, world.M21, world.M22, world.M23, world.M24,
                    world.M31, world.M32, world.M33, world.M34, world.M41, world.M42, world.M43, world.M44
                ];
                AssertNear(expected, row.GetProperty("matrix"), .0003f, $"sample {sampleIndex}, node {node}, matrix");
                Assert.Equal(Math.Sign(world.GetDeterminant()), row.GetProperty("determinantSign").GetInt32());
                if (node == 6)
                {
                    // The near ball must bypass both pivot/anchor relocation and the post-facing reflection.
                    var near = sampleIndex is 11 or 12;
                    Assert.Equal(near ? 1 : -1, row.GetProperty("determinantSign").GetInt32());
                    if (near)
                    {
                        Assert.Equal(pose.WorldMatrices.Span[node], world);
                    }

                    if (sampleIndex is 9 or 10 or 13 or 14)
                    {
                        var actualMatrix = row.GetProperty("matrix");
                        var front = Vector3.Normalize(new Vector3(actualMatrix[8].GetSingle(),
                            actualMatrix[9].GetSingle(), actualMatrix[10].GetSingle()));
                        var desired = sampleIndex is 9 or 13 ? Vector3.UnitZ : new Vector3(.6f, 0, .8f);
                        Assert.InRange(Vector3.Distance(desired, front), 0, .0003f);
                    }
                }

                if (node == 7)
                {
                    Assert.Equal(seconds >= .5f && seconds < 1 ? 1 : -1, row.GetProperty("determinantSign").GetInt32());
                }

                var vertices = row.GetProperty("vertices");
                Assert.Equal(3, vertices.GetArrayLength());
                for (var vertex = 0; vertex < 3; vertex++)
                {
                    var point = Vector3.Transform(source.Meshes[0].Primitives[0].Vertices[vertex].Position, world);
                    AssertNear([point.X, point.Y, point.Z], vertices[vertex], .0005f,
                        $"sample {sampleIndex}, node {node}, vertex {vertex}");
                }
            }
        }

        foreach (var (first, repeated) in new[] { (0, 6), (1, 8), (2, 4), (9, 13), (10, 14) })
        {
            for (var nodeOffset = 0; nodeOffset < drawableCount; nodeOffset++)
            {
                Assert.Equal(observed[first * drawableCount + nodeOffset].GetProperty("matrix").GetRawText(),
                    observed[repeated * drawableCount + nodeOffset].GetProperty("matrix").GetRawText());
                Assert.Equal(observed[first * drawableCount + nodeOffset].GetProperty("vertices").GetRawText(),
                    observed[repeated * drawableCount + nodeOffset].GetProperty("vertices").GetRawText());
            }
        }
    }

    /// <summary>Checks finite saved values with an explicit Float32 constraint/storage allowance and useful failure identity.</summary>
    /// <param name="expected">Ideal contract components.</param>
    /// <param name="actual">Actual evaluated native components.</param>
    /// <param name="tolerance">Absolute fixture-space allowance.</param>
    /// <param name="identity">Original observation and owner.</param>
    private static void AssertNear(ReadOnlySpan<float> expected, JsonElement actual, float tolerance, string identity)
    {
        Assert.Equal(expected.Length, actual.GetArrayLength());
        for (var component = 0; component < expected.Length; component++)
        {
            var value = actual[component].GetSingle();
            Assert.True(float.IsFinite(value) && Math.Abs(value - expected[component]) <= tolerance,
                $"{identity}, component {component}: expected {expected[component]:R}, actual {value:R}, allowance {tolerance:R}");
        }
    }
}
