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

/// <summary>
///     Checks saved property actions (material factors, texture-layer occurrences and inherited node visibility) in the
///     actual Blender importer and dependency-graph evaluator against the original Core poses.
/// </summary>
public sealed class BlendPropertyAnimationIntegrationTests
{
    private const int NoDrawNode = 3;

    private const string ReadbackScript = """
                                          import bpy
                                          import json
                                          import math
                                          import sys

                                          blend_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                          bpy.ops.wm.open_mainfile(filepath=blend_path)
                                          scene = bpy.context.scene
                                          fps = scene.render.fps
                                          root = next(obj for obj in scene.objects if "mt_root_matrix" in obj)
                                          actions = [action for action in bpy.data.actions if "mt_animation_index" in action]
                                          materials = [material for material in bpy.data.materials
                                                       if "mt_material_index" in material and material.node_tree is not None]
                                          controllers = [obj for obj in scene.objects if "mt_node_index" in obj and "mt_primitive_index" not in obj
                                                         and obj.animation_data is not None and obj.animation_data.action is not None]
                                          visibility = [obj for obj in scene.objects if "mt_effective_visibility" in obj and "mt_primitive_index" not in obj]
                                          geometry = [obj for obj in scene.objects if "mt_visibility_node_index" in obj]


                                          def assign(owner, matches):
                                              if len(matches) != 1:
                                                  raise RuntimeError("expected one action for %s, found %d" % (owner.name, len(matches)))
                                              owner.animation_data.action = matches[0]
                                              owner.animation_data.action_slot = matches[0].slots[0]


                                          result = {"background": bpy.app.background, "fps": fps, "actions": len(actions), "materials": len(materials),
                                                    "samples": []}
                                          for clip in (0, 1, 0):
                                              for material in materials:
                                                  owner = material.node_tree
                                                  if owner.animation_data is None:
                                                      continue
                                                  assign(owner, [action for action in actions if action["mt_animation_index"] == clip
                                                                 and action.get("mt_material_index") == material["mt_material_index"]
                                                                 and action.get("mt_vertex_color_variant") == material.get("mt_vertex_color_variant")])
                                              for obj in controllers:
                                                  assign(obj, [action for action in actions if action["mt_animation_index"] == clip
                                                               and action.get("mt_node_index") == obj["mt_node_index"] and "mt_material_index" not in action])
                                              for seconds in (0, 0.25, 0.4375, 0.75, 1.0625, 1.25, 1.625, 1.9375):
                                                  frame = seconds * fps
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  sample = {"clip": clip, "time": seconds, "values": [], "layers": [], "nodes": [], "geometry": []}
                                                  for material in materials:
                                                      evaluated = material.evaluated_get(graph).node_tree
                                                      for node in evaluated.nodes:
                                                          if "mt_property_kind" in node:
                                                              sample["values"].append([int(node["mt_material_index"]), str(node["mt_property_kind"]),
                                                                                       int(node["mt_property_component"]), float(node.outputs[0].default_value)])
                                                          elif "mt_layer_index" in node:
                                                              location = node.inputs["Location"].default_value
                                                              rotation = node.inputs["Rotation"].default_value
                                                              scale = node.inputs["Scale"].default_value
                                                              sample["layers"].append([int(node["mt_material_index"]), int(node["mt_layer_index"]),
                                                                                       float(location[0]), float(location[1]), float(rotation[2]),
                                                                                       float(scale[0]), float(scale[1])])
                                                  for obj in visibility:
                                                      sample["nodes"].append([int(obj["mt_node_index"]),
                                                                              float(obj.evaluated_get(graph)["mt_effective_visibility"])])
                                                  root_inverse = root.evaluated_get(graph).matrix_world.inverted()
                                                  for obj in geometry:
                                                      evaluated = obj.evaluated_get(graph)
                                                      # A viewport-hidden object is left out of the evaluated depsgraph, so its own matrix_world is stale;
                                                      # place it through its evaluated parent (the visibility controller, which is never hidden).
                                                      parent = obj.parent.evaluated_get(graph)
                                                      world = root_inverse @ parent.matrix_world @ obj.matrix_parent_inverse @ obj.matrix_basis
                                                      mesh = obj.data
                                                      vertices = [[float(value) for value in world @ vertex.co] for vertex in mesh.vertices]
                                                      sample["geometry"].append({"node": int(obj["mt_visibility_node_index"]),
                                                                                 "hidden": bool(evaluated.hide_render), "vertices": vertices})
                                                  result["samples"].append(sample)
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          if len(payload.encode("utf-8")) > 262144:
                                              raise RuntimeError("receipt too large")
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly int[] ClipOrder = [0, 1, 0];

    // The clocked emissive color loops every 0.5 s. A Loop wrap is two keys one Float32 step apart
    // (docs/scene-animation-clock-lowering.md), and Blender's F-curve evaluation treats keys within its 0.01-frame search
    // threshold as one key, so a frame exactly on a wrap reads the pre-wrap value. As Shared's GLB clock tests do, no
    // sample sits on a discontinuity.
    private static readonly float[] SampleTimes = [0, .25f, .4375f, .75f, 1.0625f, 1.25f, 1.625f, 1.9375f];

    /// <summary>
    ///     Reopens a saved two-clip property document and measures every bound source factor, every animated layer Mapping
    ///     node and every visibility controller and geometry object over clips 0, 1 and 0 again. The document carries two
    ///     vertex-color variants of one material, two materials and two clips sharing one label, one layer object used
    ///     twice, a clocked emissive color, a static sheared parent whose visibility is animated over a child with its own
    ///     visibility, and a NoDraw node whose geometry must stay hidden while its parent toggles.
    /// </summary>
    /// <remarks>Headless Blender in the background with deadlines and memory limits; no Blender window is opened.</remarks>
    [Fact(Explicit = true)]
    public async Task SavedPropertyActionsMatchCorePosesAndRestoreBetweenClips()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender property integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = Document(true);
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var blendPath = Path.Combine(tree.OutputDirectory, "properties.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token)).Outcome);
        var scriptPath = Path.Combine(tree.Root, "property-readback.py");
        var receiptPath = Path.Combine(tree.Root, "property-readback.json");
        await File.WriteAllTextAsync(scriptPath, ReadbackScript, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", scriptPath, "--",
                     blendPath, receiptPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender property readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var process = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(process.ExitCode == 0,
            $"Readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 256 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        // The evaluator requires legacy node roles, so it evaluates the same document with the NoDraw role cleared; that
        // node's geometry is checked against the role instead of the pose.
        AssertReceipt(Document(false), receipt.RootElement, token);
        // Control: the same receipt compared with the other clip's poses must fail, so the comparison discriminates the
        // clip each action plays and the rest restored between them.
        Assert.ThrowsAny<Exception>(() => AssertReceipt(Document(false), receipt.RootElement, token, true));
    }

    /// <summary>Compares every sampled Blender value with the original evaluator at the same clip and time.</summary>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token,
        bool swapClips = false)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.Equal(3,
            receipt.GetProperty("materials").GetInt32()); // material 0 in two color variants, material 1 in one
        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SampleTimes.Length, samples.Length);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        double maximumValue = 0, maximumLayer = 0, maximumWorld = 0;
        int values = 0, layers = 0, hiddenStates = 0, visibleStates = 0;
        var kinds = new HashSet<string>(StringComparer.Ordinal);
        var cursor = 0;
        foreach (var clip in ClipOrder)
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, swapClips ? 1 - clip : clip, time, token);
            var sample = samples[cursor++];
            Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            foreach (var value in sample.GetProperty("values").EnumerateArray())
            {
                var material = value[0].GetInt32();
                var kind = value[1].GetString()!;
                var component = value[2].GetInt32();
                var expected = Factor(pose.GetMaterial(material), kind, component);
                var error = Math.Abs(value[3].GetDouble() - expected);
                if (error > 1e-4)
                {
                    TestContext.Current.TestOutputHelper?.WriteLine(
                        $"Factor mismatch: clip={clip}, time={time:R}, material={material}, {kind}[{component}] expected={expected:R} actual={value[3].GetDouble():R}.");
                }

                maximumValue = Math.Max(maximumValue, error);
                kinds.Add(kind);
                values++;
            }

            foreach (var layer in sample.GetProperty("layers").EnumerateArray())
            {
                var transform = pose.GetTextureLayerTransform(layer[0].GetInt32(), layer[1].GetInt32());
                float[] expected =
                    [transform.Offset.X, transform.Offset.Y, transform.Rotation, transform.Scale.X, transform.Scale.Y];
                for (var member = 0; member < expected.Length; member++)
                {
                    var error = Math.Abs(layer[2 + member].GetDouble() - expected[member]);
                    if (error > 1e-4)
                    {
                        TestContext.Current.TestOutputHelper?.WriteLine(
                            $"Layer mismatch: clip={clip}, time={time:R}, layer={layer.GetRawText()}, expected=[{string.Join(',', expected)}].");
                    }

                    maximumLayer = Math.Max(maximumLayer, error);
                }

                layers++;
            }

            foreach (var node in sample.GetProperty("nodes").EnumerateArray())
            {
                var index = node[0].GetInt32();
                Assert.Equal(EffectiveVisibility(source, pose, index) ? 1.0 : 0.0, node[1].GetDouble());
            }

            foreach (var geometry in sample.GetProperty("geometry").EnumerateArray())
            {
                var index = geometry.GetProperty("node").GetInt32();
                var hidden = geometry.GetProperty("hidden").GetBoolean();
                var expectedHidden = index == NoDrawNode || !EffectiveVisibility(source, pose, index);
                Assert.True(expectedHidden == hidden,
                    $"Geometry of node {index} at clip {clip}, {time:R} s: hidden={hidden}, expected {expectedHidden}.");
                if (hidden)
                {
                    hiddenStates++;
                }
                else
                {
                    visibleStates++;
                }

                var vertices = geometry.GetProperty("vertices");
                var triangle = BlendTestDocuments.Triangle();
                Assert.Equal(triangle.Length, vertices.GetArrayLength());
                for (var vertex = 0; vertex < triangle.Length; vertex++)
                {
                    var expected = Vector3.Transform(triangle[vertex].Position, pose.WorldMatrices.Span[index]);
                    var actual = new Vector3(vertices[vertex][0].GetSingle(), vertices[vertex][1].GetSingle(),
                        vertices[vertex][2].GetSingle());
                    var distance = Vector3.Distance(expected, actual);
                    if (distance > 1e-4 && clip == 0 && time == 0)
                    {
                        TestContext.Current.TestOutputHelper?.WriteLine(
                            $"Vertex mismatch: node={index}, vertex={vertex}, expected={expected}, actual={actual}.");
                    }

                    maximumWorld = Math.Max(maximumWorld, distance);
                }
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Measured property native maxima: factor={maximumValue:G9} over {values} values, layer={maximumLayer:G9} over {layers} layer occurrences, world vertex={maximumWorld:G9}; geometry hidden {hiddenStates} and visible {visibleStates} times.");
        Assert.Equal(
            [
                "MaterialAlpha", "MaterialBaseColor", "MaterialEmissiveColor", "MaterialEmissiveStrength",
                "MaterialSpecularColor"
            ],
            kinds.Order(StringComparer.Ordinal));
        Assert.True(layers >= ClipOrder.Length * SampleTimes.Length * 3,
            $"Only {layers} layer occurrences were sampled.");
        Assert.True(hiddenStates > 0 && visibleStates > 0, "Visibility never toggled geometry.");
        Assert.InRange(maximumValue, 0, 1e-4);
        Assert.InRange(maximumLayer, 0, 1e-4);
        Assert.InRange(maximumWorld, 0, 1e-4);
    }

    /// <summary>The published material factor a bound Value node carries.</summary>
    private static float Factor(SceneMaterialPose pose, string kind, int component)
    {
        return kind switch
        {
            "MaterialAlpha" => pose.BaseColor.W,
            "MaterialBaseColor" => component switch
            {
                0 => pose.BaseColor.X, 1 => pose.BaseColor.Y, _ => pose.BaseColor.Z
            },
            "MaterialEmissiveColor" => component switch
            {
                0 => pose.EmissiveColor.X, 1 => pose.EmissiveColor.Y, _ => pose.EmissiveColor.Z
            },
            "MaterialEmissiveStrength" => pose.EmissiveStrength,
            "MaterialSpecularColor" => component switch
            {
                0 => pose.SpecularColor.X, 1 => pose.SpecularColor.Y, _ => pose.SpecularColor.Z
            },
            _ => throw new InvalidDataException($"Unexpected bound property kind {kind}.")
        };
    }

    /// <summary>A node's inherited visibility: the product of the sampled local visibility of it and every ancestor.</summary>
    private static bool EffectiveVisibility(ModelDocument document, ScenePoseWorkspace pose, int node)
    {
        for (var current = node; current >= 0; current = Parent(document, current))
        {
            if (!pose.IsNodeVisible(current))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Finds the first node whose child list contains the requested node, or returns minus one if no parent is
    ///     present.
    /// </summary>
    /// <param name="document">Scene whose node child lists are searched.</param>
    /// <param name="node">Child node index to locate.</param>
    private static int Parent(ModelDocument document, int node)
    {
        for (var parent = 0; parent < document.Nodes.Count; parent++)
        {
            if (document.Nodes[parent].Children.Contains(node))
            {
                return parent;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Root 0 over the sheared, translated static parent 1, which holds the geometry child 2 (material 0 in float and
    ///     byte color variants, then material 1) and node 3 (material 1), NoDraw when <paramref name="noDrawRole" />.
    ///     Materials 0 and 1 share the label "same"; material 0 uses one layer object twice. Clips 0 and 1 share a label.
    /// </summary>
    private static ModelDocument Document(bool noDrawRole)
    {
        var layer = BlendTestScenes.Layer(SceneTextureLayerRole.BaseColor);

        // <summary>Creates a same-named material with fixed color channels and two references to the captured texture layer.</summary>
        SceneMaterial Material()
        {
            return SceneMaterial.FromSource("same", new SceneMaterialSource(new Vector4(.8f, .7f, .6f, .9f),
                false, SceneLightingModel.MetallicRoughness, [layer, layer], specularColor: new Vector3(.5f, .4f, .3f),
                emissiveColor: new Vector3(.1f, .2f, .3f), emissiveMultiplier: 1.5f));
        }

        var geometry = new SceneMesh("geometry", [
            new ScenePrimitive("float", BlendTestDocuments.Triangle(), [0, 1, 2], 0),
            new ScenePrimitive("byte", BlendTestDocuments.Triangle(), [0, 1, 2], 0,
                SceneColorEncoding.UnsignedByteNormalized),
            new ScenePrimitive("second", BlendTestDocuments.Triangle(), [0, 1, 2], 1)
        ]);
        var hidden = new SceneMesh("hidden",
            [new ScenePrimitive("hidden", BlendTestDocuments.Triangle(), [0, 1, 2], 1)]);
        var shear = new Matrix4x4(1, 0, 0, 0, .25f, 1, 0, 0, 0, 0, 1, 0, 0, .5f, 0, 1);
        SceneNode[] nodes =
        [
            new("root", Matrix4x4.Identity, [1]),
            new("parent", shear, [2, 3]) { Visible = false },
            new("child", Matrix4x4.Identity, meshIndex: 0),
            new("nodraw", Matrix4x4.Identity, meshIndex: 1) { Role = noDrawRole ? SceneNodeRole.NoDraw : null }
        ];
        var first = new SceneAnimation("same", [], propertyTracks:
        [
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                new SceneCurve(1, [0, 2], [.25f, .75f])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialBaseColor, 1),
                new SceneCurve(3, [0, 1, 2], [.1f, .2f, .3f, .9f, .8f, .7f, .4f, .5f, .6f])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialEmissiveColor, 0),
                new SceneCurve(3, [0, 1], [0, 0, 0, 1, .5f, .25f]),
                new SceneAnimationClock(2, 0, 0, 1, SceneAnimationCycle.Loop)),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 0),
                new SceneCurve(1, [0, 2], [0, .5f])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerRotation, 0, 1),
                new SceneCurve(1, [0, 2], [0, 1.5f])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 1),
                new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
        ], durationSeconds: 2);
        var second = new SceneAnimation("same", [], propertyTracks:
        [
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialEmissiveStrength, 0),
                new SceneCurve(1, [0, 2], [1, 3])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialSpecularColor, 1),
                new SceneCurve(3, [0, 2], [.5f, .5f, .5f, 1, .25f, 0])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerScaleV, 1, 0),
                new SceneCurve(1, [0, 2], [1, 2])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 2),
                new SceneCurve(1, [0, .5f, 1.5f], [0, 1, 0], SceneInterpolation.Step))
        ], durationSeconds: 2);
        return new ModelDocument("test", "document", [new SceneDefinition("scene", [0])], nodes, [geometry, hidden],
            [Material(), Material()], [BlendTestScenes.PngImage("same")],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], [first, second],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }
}
