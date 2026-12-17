// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Measures saved Blender hierarchy playback against qualified source worlds and the published conversion bounds.</summary>
public sealed class BlendGrannySrtHierarchyIntegrationTests
{
    private const string Readback = """
                                    import bpy, json, math, sys
                                    path, receipt = sys.argv[sys.argv.index("--") + 1:]
                                    bpy.ops.wm.open_mainfile(filepath=path)
                                    scene = bpy.context.scene
                                    actions = [a for a in bpy.data.actions if "mt_animation_index" in a]
                                    owners = {index: next(o for o in scene.objects if o.get("mt_node_index") == index
                                                         and o.animation_data is not None and o.animation_data.action is not None
                                                         and o.animation_data.action.get("mt_node_index") == index) for index in ((0, 1) if actions else ())}
                                    nodes = sorted((o for o in scene.objects if "mt_node_index" in o and "mt_local_matrix" in o),
                                                   key=lambda o: o["mt_node_index"])
                                    result = {"samples": [], "actions": [], "sourceTrs": [json.loads(o["mt_source_trs"])
                                               if "mt_source_trs" in o else None for o in nodes],
                                              "bases": [[float(o.matrix_basis[row][column]) for column in range(4) for row in range(4)] for o in nodes]}
                                    for clip in ((0, 1, 0) if actions else (-1,)):
                                        for index, owner in owners.items():
                                            action = next(a for a in actions if a["mt_animation_index"] == clip and a["mt_node_index"] == index)
                                            owner.animation_data.action = action
                                            owner.animation_data.action_slot = action.slots[0]
                                            result["actions"].append([clip, index, action.name])
                                        for seconds in ((0, .3125, .75, .999997, 1) if actions else (0,)):
                                            frame = seconds * 32
                                            scene.frame_set(math.floor(frame), subframe=frame-math.floor(frame))
                                            graph = bpy.context.evaluated_depsgraph_get()
                                            graph.update()
                                            matrices = []
                                            for node in nodes:
                                                matrix = node.evaluated_get(graph).matrix_world
                                                matrices.append([float(matrix[row][column]) for column in range(4) for row in range(4)])
                                            result["samples"].append({"clip": clip, "time": seconds, "matrices": matrices})
                                    with open(receipt, "w", encoding="utf-8") as stream:
                                        json.dump(result, stream, allow_nan=False)
                                    """;

    /// <summary>
    ///     Checks raw quaternion amplitude, shear, parent policies, output basis and undriven rest through clip
    ///     switching.
    /// </summary>
    /// <param name="animated">Whether clips execute instead of static rest only.</param>
    /// <param name="authoredTrsAncestor">
    ///     Whether an AWE-shaped authored Y-up ancestor and authored child rest use the direct
    ///     native layout.
    /// </param>
    [Theory(Explicit = true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task SavedWorldMatricesStayWithinPublishedBoundsAfterClipSwitching(bool animated,
        bool authoredTrsAncestor)
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH for saved hierarchy readback.");
        Assert.NotNull(executable);
        Assert.True(File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var document = Fixture(animated, authoredTrsAncestor, token);
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(document, environment, BlendTestWriter.Options(bag: options), token);
        var bounds = Enumerable.Range(0, document.Nodes.Count).Select(index =>
        {
            var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(index), "transform/world-composition");
            Assert.NotEqual(BlendReasonCodes.NodeWorldCompositionUnsupported, row.ReasonCode);
            Assert.NotNull(row.Bounds);
            return row.Bounds.MaximumError;
        }).ToArray();
        var path = Path.Combine(tree.OutputDirectory, "hierarchy.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, path), token)).Outcome);
        var receipt = await ReadAsync(tree, executable, path, token);
        using var result = JsonDocument.Parse(receipt);
        Assert.Equal(animated ? 6 : 0, result.RootElement.GetProperty("actions").GetArrayLength());
        if (authoredTrsAncestor)
        {
            foreach (var index in new[] { 0, 3 })
            {
                var expectedTrs = Assert.IsType<SceneTrs>(document.Nodes[index].LocalTrs);
                var retained = result.RootElement.GetProperty("sourceTrs")[index];
                Assert.Equal(new[] { expectedTrs.Translation.X, expectedTrs.Translation.Y, expectedTrs.Translation.Z },
                    retained.GetProperty("translation").EnumerateArray().Select(static value => value.GetSingle()));
                Assert.Equal(
                    new[]
                    {
                        expectedTrs.Rotation.X, expectedTrs.Rotation.Y, expectedTrs.Rotation.Z, expectedTrs.Rotation.W
                    },
                    retained.GetProperty("rotation").EnumerateArray().Select(static value => value.GetSingle()));
                Assert.Equal(new[] { expectedTrs.Scale.X, expectedTrs.Scale.Y, expectedTrs.Scale.Z },
                    retained.GetProperty("scale").EnumerateArray().Select(static value => value.GetSingle()));
                Assert.Equal(Enumerable.Range(0, 16).Select(static lane => lane % 5 == 0 ? 1f : 0f),
                    result.RootElement.GetProperty("bases")[index].EnumerateArray()
                        .Select(static value => value.GetSingle()));
            }
        }

        var samples = result.RootElement.GetProperty("samples");
        Assert.Equal(animated ? 15 : 1, samples.GetArrayLength());
        // Evaluate the unchanged source matrices in their original numeric coordinate space.
        // ApplyRoot below then applies the declared units/basis once, after native parent composition.
        // The pose evaluator intentionally rejects unlowered output-coordinate and polygon declarations.
        // This oracle compares matrices only; the exported input retains the original polygon mesh.
        var poseNodes = document.Nodes.Select(static node =>
        {
            return node.LocalTrs is { } trs
                ? new SceneNode(node.Name, trs, node.Children) { WorldComposition = node.WorldComposition }
                : new SceneNode(node.Name, node.LocalTransform, node.Children)
                    { WorldComposition = node.WorldComposition };
        });
        var sourcePose = new ModelDocument(document.SourceFormat, document.Name, document.Scenes,
            poseNodes, [], animations: document.Animations);
        var evaluator = new ScenePoseEvaluator(sourcePose, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        var root = BlenderPackageRootManifest.FromDocument(document, plan.Options.Scale).Matrix;
        foreach (var sample in samples.EnumerateArray())
        {
            if (animated)
            {
                evaluator.EvaluateClip(workspace, sample.GetProperty("clip").GetInt32(),
                    sample.GetProperty("time").GetSingle(), token);
            }
            else
            {
                evaluator.EvaluateRest(workspace, token);
            }

            for (var node = 0; node < document.Nodes.Count; node++)
            {
                var expected = ApplyRoot(workspace.WorldMatrices.Span[node], root);
                var actual = sample.GetProperty("matrices")[node].EnumerateArray()
                    .Select(static lane => lane.GetDouble()).ToArray();
                Assert.Equal(16, actual.Length);
                for (var lane = 0; lane < 16; lane++)
                {
                    Assert.True(Math.Abs(expected[lane] - actual[lane]) <= bounds[node],
                        $"Node {node}, lane {lane}, clip {sample.GetProperty("clip")}, time {sample.GetProperty("time")}: " +
                        $"expected {expected[lane]:R}, actual {actual[lane]:R}, bound {bounds[node]:R}.");
                }
            }
        }
    }

    /// <summary>Builds a three-node chain whose second same-name clip leaves the parent at its actual authored rest.</summary>
    private static ModelDocument Fixture(bool animated, bool authoredTrsAncestor, CancellationToken token)
    {
        var parent = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 2, -1, 4]),
            new SceneGrannyCurve(1, 4, [0, 1], [0, .1f, .2f, 1.1f, .2f, .1f, .3f, .9f]),
            [
                new SceneGrannyCurve(1, 3, [0, 1], [1, .125f, 0, 1.25f, .25f, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 1, .25f, 0, .75f, .125f]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 1, 0, 0, 1])
            ], token);
        var child = new SceneGranny1SrtCurve(new SceneGrannySrt(new Vector3(2, 0, 0),
                new Quaternion(.1f, -.2f, .25f, 1.2f), Matrix4x4.Identity),
            new SceneGrannyCurve(1, 3, [0, 1], [2, 0, 0, 2, 1, 0]), null, cancellationToken: token);
        var first = authoredTrsAncestor
            ? new SceneNode("same", new SceneTrs(new Vector3(-2, 1, 0), Quaternion.Identity, Vector3.One), [1])
                { WorldComposition = SceneWorldComposition.Granny1Pc53 }
            : new SceneNode("same", Matrix4x4.CreateTranslation(-2, 1, 0), [1])
                { WorldComposition = SceneWorldComposition.Granny1Pc53 };
        List<SceneNode> nodes =
        [
            first,
            new("same", Matrix4x4.CreateTranslation(0, -2, 1), [2])
                { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("same", Matrix4x4.CreateTranslation(0, 0, 3), meshIndex: 0)
                { WorldComposition = SceneWorldComposition.Granny1Pc53 }
        ];
        if (authoredTrsAncestor)
        {
            nodes.Add(new SceneNode("yup", new SceneTrs(Vector3.Zero,
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2), Vector3.One), [0]));
        }

        return new ModelDocument("granny1", "same-name hierarchy",
            [new SceneDefinition("scene", [authoredTrsAncestor ? 3 : 0])], nodes,
            [new SceneMesh("mesh", [BlendTestScenes.Quad()])],
            animations: animated
                ?
                [
                    new SceneAnimation("same", [],
                        matrixTracks: [new SceneMatrixTrack(0, parent), new SceneMatrixTrack(1, child)],
                        durationSeconds: 1),
                    new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(1, child)], durationSeconds: 1)
                ]
                : [],
            units: new SceneUnits(.1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>
    ///     Applies the stored output comparison basis in double precision without charging source-side Float32
    ///     multiplication.
    /// </summary>
    private static double[] ApplyRoot(Matrix4x4 world, IReadOnlyList<float> root)
    {
        double[] source =
        [
            world.M11, world.M12, world.M13, world.M14, world.M21, world.M22, world.M23, world.M24,
            world.M31, world.M32, world.M33, world.M34, world.M41, world.M42, world.M43, world.M44
        ];
        var result = new double[16];
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        for (var inner = 0; inner < 4; inner++)
        {
            result[row * 4 + column] += source[row * 4 + inner] * root[inner * 4 + column];
        }

        return result;
    }

    /// <summary>Runs one bounded background Blender process to reopen the exact exported file and read evaluated matrices.</summary>
    private static async Task<byte[]> ReadAsync(BlendTestTree tree, string executable, string path,
        CancellationToken token)
    {
        var script = Path.Combine(tree.Root, "hierarchy-readback.py");
        var receipt = Path.Combine(tree.Root, "hierarchy-readback.json");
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

        var process = await MediaProcessRunner.RunAsync(start,
            new MediaProcessOptions(64 * 1024, diagnosticName: "Blender hierarchy readback")
            {
                ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
            }, token);
        Assert.True(process.ExitCode == 0,
            $"Hierarchy readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receipt).Length, 1, 64 * 1024);
        return await File.ReadAllBytesAsync(receipt, token);
    }
}
