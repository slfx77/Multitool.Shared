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
///     Checks saved transmitting material graphs and independently animated texture occurrences in actual headless
///     Blender.
/// </summary>
public sealed class BlendTransmissionAnimationIntegrationTests
{
    private const string ReadbackScript = """
                                          import bpy
                                          import json
                                          import math
                                          import sys

                                          blend_path, receipt_path = sys.argv[sys.argv.index("--") + 1:]
                                          bpy.ops.wm.open_mainfile(filepath=blend_path)
                                          scene = bpy.context.scene
                                          materials = [m for m in bpy.data.materials if m.get("mt_material_index") == 0 and m.node_tree is not None]
                                          if len(materials) != 1:
                                              raise RuntimeError("expected one original material variant")
                                          material = materials[0]
                                          owner = material.node_tree
                                          principled = [n for n in owner.nodes if n.bl_idname == "ShaderNodeBsdfPrincipled"]
                                          if len(principled) != 1:
                                              raise RuntimeError("expected one Principled surface")

                                          def upstream(socket):
                                              found = {}
                                              pending = [link.from_node for link in socket.links]
                                              while pending:
                                                  node = pending.pop()
                                                  if node.name in found:
                                                      continue
                                                  found[node.name] = node
                                                  for source in node.inputs:
                                                      pending.extend(link.from_node for link in source.links)
                                              return list(found.values())

                                          weight = principled[0].inputs["Transmission Weight"]
                                          if len(weight.links) != 1:
                                              raise RuntimeError("transmission texture is not connected to Principled")
                                          weight_link = weight.links[0]
                                          if weight_link.from_node.bl_idname != "ShaderNodeSeparateXYZ" or weight_link.from_socket.name != "X":
                                              raise RuntimeError("transmission does not select the red component")
                                          transmitted = upstream(weight)
                                          colored = upstream(principled[0].inputs["Base Color"])
                                          transmission_layers = sorted(int(n["mt_layer_index"]) for n in transmitted if "mt_layer_index" in n)
                                          base_layers = sorted(int(n["mt_layer_index"]) for n in colored if "mt_layer_index" in n)
                                          if transmission_layers != [1] or base_layers != [0]:
                                              raise RuntimeError("base and transmission coordinate occurrences crossed or disappeared")
                                          data_textures = [n for n in transmitted if n.bl_idname == "ShaderNodeTexImage"]
                                          color_textures = [n for n in colored if n.bl_idname == "ShaderNodeTexImage"]
                                          if len(data_textures) != 1 or len(color_textures) != 1:
                                              raise RuntimeError("expected one independently sampled image per source role")
                                          data_image, color_image = data_textures[0].image, color_textures[0].image
                                          if data_image.get("mt_image_index") != 0 or color_image.get("mt_image_index") != 0:
                                              raise RuntimeError("source image identity changed")
                                          constants = [tuple(float(x) for x in socket.default_value) for node in transmitted
                                                       if node.bl_idname == "ShaderNodeVectorMath" and node.operation == "MULTIPLY"
                                                       for socket in list(node.inputs)[:2] if not socket.is_linked]
                                          if (.625, .625, .625) not in constants:
                                              raise RuntimeError("static source transmission factor is not in the connected weight chain")
                                          def group(node, name):
                                              return node.bl_idname == "ShaderNodeGroup" and node.node_tree.name == name

                                          def linked_node(socket):
                                              if len(socket.links) != 1:
                                                  raise RuntimeError("expected one connected color-domain input")
                                              return socket.links[0].from_node

                                          # Mixed images load as sRGB. The data role restores stored channels directly after sampling.
                                          data_corrections = [n for n in transmitted if group(n, "mt_srgb_encode")]
                                          data_corrected = (len(data_corrections) == 1 and
                                                            linked_node(data_corrections[0].inputs["Color"]) == data_textures[0])

                                          # The color role has its own legitimate display-space vertex-color round trip. It must decode
                                          # that product back to linear RGB; merely finding an encode group here is not data correction.
                                          base_decode = linked_node(principled[0].inputs["Base Color"])
                                          if not group(base_decode, "mt_srgb_decode"):
                                              raise RuntimeError("base display-space product is not decoded before Principled")
                                          base_product = linked_node(base_decode.inputs["Color"])
                                          if base_product.bl_idname != "ShaderNodeVectorMath" or base_product.operation != "MULTIPLY":
                                              raise RuntimeError("base color does not retain display-space vertex modulation")
                                          base_inputs = [linked_node(socket) for socket in list(base_product.inputs)[:2]]
                                          base_encodes = [node for node in base_inputs if group(node, "mt_srgb_encode")]
                                          vertex_colors = [node for node in base_inputs if node.bl_idname == "ShaderNodeVertexColor"]
                                          base_round_trip = (len(base_encodes) == 1 and len(vertex_colors) == 1 and
                                                             linked_node(base_encodes[0].inputs["Color"]) == color_textures[0])

                                          actions = [a for a in bpy.data.actions if a.get("mt_material_index") == 0 and "mt_animation_index" in a]
                                          factor = next(value[0] for value in constants if value == (.625, .625, .625))
                                          result = {"background": bpy.app.background, "fps": scene.render.fps, "factor": factor,
                                                    "weightChannel": weight_link.from_socket.name, "sharedImageSpace": data_image.colorspace_settings.name,
                                                    "baseImageSpace": color_image.colorspace_settings.name,
                                                    "independentOccurrences": data_textures[0] != color_textures[0],
                                                    "transmissionDataCorrection": data_corrected, "baseDisplaySpaceRoundTrip": base_round_trip,
                                                    "actions": len(actions), "samples": []}
                                          for clip in (0, 1, 2, 0):
                                              matches = [a for a in actions if a["mt_animation_index"] == clip]
                                              if len(matches) != 1:
                                                  raise RuntimeError("expected one saved material action per clip")
                                              owner.animation_data.action = matches[0]
                                              owner.animation_data.action_slot = matches[0].slots[0]
                                              for seconds in (1.5, .25, .875):
                                                  frame = seconds * scene.render.fps
                                                  scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                                  graph = bpy.context.evaluated_depsgraph_get()
                                                  graph.update()
                                                  evaluated = material.evaluated_get(graph).node_tree
                                                  layers = []
                                                  for node in evaluated.nodes:
                                                      if "mt_layer_index" not in node:
                                                          continue
                                                      location, rotation, scale = (node.inputs[name].default_value for name in ("Location", "Rotation", "Scale"))
                                                      layers.append([int(node["mt_layer_index"]), float(location[0]), float(location[1]),
                                                                     float(rotation[2]), float(scale[0]), float(scale[1])])
                                                  result["samples"].append({"clip": clip, "time": seconds, "layers": sorted(layers)})
                                          payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                          if len(payload.encode("utf-8")) > 65536:
                                              raise RuntimeError("receipt too large")
                                          with open(receipt_path, "w", encoding="utf-8") as stream:
                                              stream.write(payload)
                                          """;

    private static readonly int[] ClipOrder = [0, 1, 2, 0];
    private static readonly float[] SampleTimes = [1.5f, .25f, .875f];

    /// <summary>Reopens the saved file and checks exact graph routing, color/data interpretation and clip/rest UV restoration.</summary>
    /// <remarks>Uses bounded background processes; graph and action evidence does not establish rendered appearance parity.</remarks>
    [Fact(Explicit = true)]
    public async Task SavedTransmissionGraphPreservesDataSamplingAndIndependentTextureActions()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run actual headless Blender transmission integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var source = Document();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var blendPath = Path.Combine(tree.OutputDirectory, "transmission-actions.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token)).Outcome);
        var scriptPath = Path.Combine(tree.Root, "transmission-readback.py");
        var receiptPath = Path.Combine(tree.Root, "transmission-readback.json");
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

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender transmission readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var process = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(process.ExitCode == 0,
            $"Readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receiptPath).Length, 1, 64 * 1024);
        using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(receiptPath, token));
        AssertReceipt(source, receipt.RootElement, token);
    }

    /// <summary>
    ///     Compares saved graph evidence and sampled Mapping sockets to the original source pose, including backwards
    ///     seeks.
    /// </summary>
    /// <param name="source">The exact source document supplied to the writer.</param>
    /// <param name="receipt">Readback from a new Blender process reopening the saved output.</param>
    /// <param name="token">Cancellation for the independent Core pose evaluation.</param>
    private static void AssertReceipt(ModelDocument source, JsonElement receipt, CancellationToken token)
    {
        Assert.True(receipt.GetProperty("background").GetBoolean());
        Assert.Equal(32, receipt.GetProperty("fps").GetInt32());
        Assert.Equal(.625f, receipt.GetProperty("factor").GetSingle());
        Assert.Equal("X", receipt.GetProperty("weightChannel").GetString());
        Assert.Equal("sRGB", receipt.GetProperty("sharedImageSpace").GetString());
        Assert.Equal("sRGB", receipt.GetProperty("baseImageSpace").GetString());
        Assert.Equal("sRGB", receipt.GetProperty("baseImageSpace").GetString());
        Assert.True(receipt.GetProperty("independentOccurrences").GetBoolean());
        Assert.True(receipt.GetProperty("transmissionDataCorrection").GetBoolean());
        Assert.True(receipt.GetProperty("baseDisplaySpaceRoundTrip").GetBoolean());
        Assert.Equal(3, receipt.GetProperty("actions").GetInt32());
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = receipt.GetProperty("samples").EnumerateArray().ToArray();
        Assert.Equal(ClipOrder.Length * SampleTimes.Length, samples.Length);
        var cursor = 0;
        double maximum = 0;
        foreach (var clip in ClipOrder)
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, clip, time, token);
            var sample = samples[cursor++];
            Assert.Equal(clip, sample.GetProperty("clip").GetInt32());
            Assert.Equal(time, sample.GetProperty("time").GetSingle());
            var layers = sample.GetProperty("layers");
            Assert.Equal(2, layers.GetArrayLength());
            for (var index = 0; index < 2; index++)
            {
                var transform = pose.GetTextureLayerTransform(0, index);
                float[] expected =
                    [transform.Offset.X, transform.Offset.Y, transform.Rotation, transform.Scale.X, transform.Scale.Y];
                Assert.Equal(index, layers[index][0].GetInt32());
                for (var component = 0; component < expected.Length; component++)
                {
                    maximum = Math.Max(maximum,
                        Math.Abs(expected[component] - layers[index][component + 1].GetDouble()));
                }
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Saved transmission/base UV maximum error {maximum:G9} over {samples.Length * 2} occurrence samples.");
        Assert.InRange(maximum, 0, 1e-4);
    }

    /// <summary>Authors equal image bindings with distinct roles and clips that alternate their transforms, then restore both.</summary>
    /// <returns>One transmitting triangle; static transmission is independent of the animated texture occurrences.</returns>
    private static ModelDocument Document()
    {
        var binding = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new Vector2(.125f, -.25f), new Vector2(2, 3), .375f) };
        var equation =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero, clamp: false);
        var material = SceneMaterial.FromSource("transmission", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.MetallicRoughness,
                [
                    Layer(SceneTextureLayerRole.BaseColor, binding, equation),
                    Layer(SceneTextureLayerRole.Transmission, binding, equation)
                ], transmissionFactor: .625f),
            new SceneRenderState(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false)));
        SceneAnimation[] clips =
        [
            new("base", [],
                propertyTracks:
                [
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 0),
                        new SceneCurve(1, [0, 2], [0, .5f]))
                ], durationSeconds: 2),
            new("transmission", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 1),
                    new SceneCurve(1, [0, 2], [.75f, -.25f])),
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerRotation, 0, 1),
                    new SceneCurve(1, [0, 2], [-.5f, .5f]))
            ], durationSeconds: 2),
            new("rest UV", [],
                propertyTracks:
                [
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                        new SceneCurve(1, [0, 2], [1, 1]))
                ], durationSeconds: 2)
        ];
        return BlendTestDocuments.Single(new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2], 0),
            [material], [new SceneImage("shared color and data", BlendTestPng.Create(64, 192, 255))],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], clips,
            new SceneUnits(1, SceneValueProvenance.Authored), BlendTestScenes.YUp);
    }

    /// <summary>Creates an independent role occurrence over a shared source-image binding.</summary>
    /// <param name="role">The role whose own transform is animated.</param>
    /// <param name="binding">The original image, sampler and transform.</param>
    /// <param name="equation">Unclamped source-times-accumulator algebra.</param>
    /// <returns>An exact source layer with no additional tint.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneBlendEquation equation)
    {
        return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, equation, equation, Vector4.One,
            Vector4.One);
    }
}
