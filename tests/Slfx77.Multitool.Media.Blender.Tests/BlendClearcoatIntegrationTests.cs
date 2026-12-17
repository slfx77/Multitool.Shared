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

/// <summary>Checks one real save/reopen of independent coat inputs; graph evidence is not rendered equivalence.</summary>
public sealed class BlendClearcoatIntegrationTests
{
    private const string Readback = """
                                    import bpy, json, runpy, sys
                                    blend, receipt, reader_path = sys.argv[sys.argv.index("--") + 1:]
                                    reader = runpy.run_path(reader_path)
                                    bpy.ops.wm.open_mainfile(filepath=blend, load_ui=False)
                                    scene = bpy.context.scene
                                    if scene.get("mt_package_version") != 18 or scene.get("mt_construction_version") != 2:
                                        raise RuntimeError("saved construction protocol differs")
                                    carrier = reader["read_source_carrier"](bpy, True)
                                    if not carrier["present"] or carrier["failures"]:
                                        raise RuntimeError("saved source carrier failed: " + str(carrier))
                                    def upstream(socket):
                                        found, pending = {}, [link.from_node for link in socket.links]
                                        while pending:
                                            node = pending.pop()
                                            if node.name in found:
                                                continue
                                            found[node.name] = node
                                            if len(found) > 128:
                                                raise RuntimeError("unexpected coat graph size")
                                            pending.extend(link.from_node for item in node.inputs for link in item.links)
                                        return list(found.values())
                                    def one(values, what):
                                        values = list(values)
                                        if len(values) != 1:
                                            raise RuntimeError("expected one " + what)
                                        return values[0]
                                    rows = []
                                    for index in (0, 1):
                                        material = one((m for m in bpy.data.materials if m.get("mt_material_index") == index), "material")
                                        p = one((n for n in material.node_tree.nodes if n.bl_idname == "ShaderNodeBsdfPrincipled"), "Principled")
                                        if p.inputs["Coat IOR"].default_value != 1.5 or tuple(p.inputs["Coat Tint"].default_value) != (1, 1, 1, 1):
                                            raise RuntimeError("coat IOR/tint differs")
                                        row = {"material": index, "portable": json.loads(material["mt_portable"])}
                                        if index == 0:
                                            if p.inputs["Coat Weight"].default_value != .625 or p.inputs["Coat Roughness"].default_value != .25:
                                                raise RuntimeError("scalar coat factors differ")
                                            if not p.inputs["Normal"].is_linked or p.inputs["Coat Normal"].is_linked:
                                                raise RuntimeError("unmapped coat inherited the base normal")
                                            row["unmappedCoatIndependent"] = True
                                        else:
                                            row["channels"] = {}
                                            for socket_name, channel, factor, image_index, offset in (
                                                    ("Coat Weight", "X", .75, 0, .125), ("Coat Roughness", "Y", .375, 0, .25)):
                                                socket = p.inputs[socket_name]
                                                multiply = one((link.from_node for link in socket.links), "coat multiply")
                                                if multiply.bl_idname != "ShaderNodeMath" or multiply.operation != "MULTIPLY":
                                                    raise RuntimeError("coat factor graph differs")
                                                constants = [item.default_value for item in multiply.inputs if item.enabled and not item.is_linked]
                                                if factor not in constants:
                                                    raise RuntimeError("coat multiplier differs")
                                                linked = one((link for item in multiply.inputs for link in item.links), "sample channel")
                                                if linked.from_node.bl_idname != "ShaderNodeSeparateXYZ" or linked.from_socket.name != channel:
                                                    raise RuntimeError("coat consumes the wrong sampled channel")
                                                texture = one((n for n in upstream(socket) if n.bl_idname == "ShaderNodeTexImage"), "coat texture")
                                                binding = json.loads(texture["mt_source_binding"])
                                                if (texture.image.get("mt_image_index") != image_index or texture.image.colorspace_settings.name != "Non-Color"
                                                        or binding["transform"]["offset"][0] != offset or texture.image.packed_file is None):
                                                    raise RuntimeError("coat binding or packed data image differs")
                                                row["channels"][socket_name] = {"channel": channel, "factor": factor, "binding": binding,
                                                                                "pixels": list(texture.image.pixels[:4])}
                                            base = one((link.from_node for link in p.inputs["Normal"].links), "base normal")
                                            coat = one((link.from_node for link in p.inputs["Coat Normal"].links), "coat normal")
                                            if base == coat or base.bl_idname != "ShaderNodeNormalMap" or coat.bl_idname != "ShaderNodeNormalMap":
                                                raise RuntimeError("base and coat normal ownership differs")
                                            base_image = one((n.image for n in upstream(p.inputs["Normal"]) if n.bl_idname == "ShaderNodeTexImage"), "base normal image")
                                            coat_image = one((n.image for n in upstream(p.inputs["Coat Normal"]) if n.bl_idname == "ShaderNodeTexImage"), "coat normal image")
                                            if base_image.get("mt_image_index") != 1 or coat_image.get("mt_image_index") != 2 or coat.uv_map != "uv0":
                                                raise RuntimeError("coat normal image or tangent domain differs")
                                            row["independentNormalImages"] = [1, 2]
                                        rows.append(row)
                                    dump = reader["build_dump"](bpy, "blend", False)
                                    result = {"schema": "multitool.clearcoat-readback/1", "packageVersion": 18, "constructionVersion": 2,
                                              "blenderVersion": list(bpy.app.version), "checks": rows, "carrier": carrier,
                                              "materials": dump["materials"], "images": dump["images"],
                                              "scope": "Saved graph, declared data maps and source preservation; rendered equivalence untested."}
                                    payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                    if len(payload.encode("utf-8")) > 512 * 1024:
                                        raise RuntimeError("clearcoat readback exceeds its allowance")
                                    with open(receipt, "w", encoding="utf-8") as stream:
                                        stream.write(payload)
                                    """;

    private static readonly int[] Indices = [0, 1, 2];
    private static readonly int[] Roots = [0, 1];

    /// <summary>Saves to a fresh caller-owned evidence directory and reopens with a separate bounded Blender process.</summary>
    [Fact(Explicit = true)]
    public async Task SavedClearcoatPreservesIndependentPrincipledInputsAndVersion()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        var artifacts = Environment.GetEnvironmentVariable("MULTITOOL_CLEARCOAT_ARTIFACTS");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(artifacts),
            "Set MULTITOOL_BLENDER_PATH and a fresh absolute MULTITOOL_CLEARCOAT_ARTIFACTS directory.");
        Assert.NotNull(executable);
        Assert.NotNull(artifacts);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        Assert.True(Path.IsPathFullyQualified(artifacts));
        Assert.False(Path.Exists(artifacts));
        Directory.CreateDirectory(artifacts);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(options, token);
        var source = Document();
        var plan = writer.Plan(source, environment, BlendTestWriter.Options(bag: options), token);
        var blend = Path.Combine(artifacts, "clearcoat.blend");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, blend), token)).Outcome);
        var script = Path.Combine(tree.Root, "clearcoat-readback.py");
        var receipt = Path.Combine(artifacts, "readback.json");
        Directory.CreateDirectory(tree.Root);
        await File.WriteAllTextAsync(script, Readback, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python",
                     script, "--", blend, receipt, ReadbackPath()
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender clearcoat readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var process = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(process.ExitCode == 0,
            $"Readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receipt).Length, 1, 512 * 1024);
        using var json = JsonDocument.Parse(await File.ReadAllBytesAsync(receipt, token));
        var result = json.RootElement;
        Assert.Equal(18, result.GetProperty("packageVersion").GetInt32());
        Assert.Equal(2, result.GetProperty("constructionVersion").GetInt32());
        Assert.Equal(2, result.GetProperty("checks").GetArrayLength());
        Assert.Empty(result.GetProperty("carrier").GetProperty("failures").EnumerateArray());
        var original = result.GetProperty("carrier").GetProperty("sourceSnapshot").GetProperty("document")
            .GetProperty("materials");
        Assert.Equal(.625f, original[0].GetProperty("clearcoatFactor").GetSingle());
        Assert.Equal(.375f, original[1].GetProperty("clearcoatRoughnessFactor").GetSingle());
        Assert.Equal(.5f, original[1].GetProperty("clearcoatNormalScale").GetSingle());
    }

    /// <summary>Creates two drawn triangles and three authored one-pixel data maps, without external sources.</summary>
    /// <returns>The immutable source supplied to the real Blender writer.</returns>
    private static ModelDocument Document()
    {
        var normal = new SceneTextureBinding(1, 0);
        var weight = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new Vector2(.125f, 0), Vector2.One) };
        var roughness = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new Vector2(.25f, 0), Vector2.One) };
        SceneMaterial[] materials =
        [
            new("scalar", Vector4.One, unlit: false)
            {
                LightingModel = SceneLightingModel.MetallicRoughness,
                ClearcoatFactor = .625f, ClearcoatRoughnessFactor = .25f, NormalTexture = normal
            },
            new("mapped", Vector4.One, unlit: false)
            {
                LightingModel = SceneLightingModel.MetallicRoughness,
                ClearcoatFactor = .75f, ClearcoatRoughnessFactor = .375f, ClearcoatNormalScale = .5f,
                ClearcoatTexture = weight, ClearcoatRoughnessTexture = roughness,
                ClearcoatNormalTexture = new SceneTextureBinding(2, 0), NormalTexture = normal
            }
        ];
        var vertices = BlendTestDocuments.Triangle();
        return new ModelDocument("clearcoat saved graph", "synthetic", [new SceneDefinition("scene", Roots)],
            [
                new SceneNode("scalar", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("mapped", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 1)
            ],
            [
                new SceneMesh("scalar", [new ScenePrimitive("triangle", vertices, Indices, 0)]),
                new SceneMesh("mapped", [new ScenePrimitive("triangle", vertices, Indices, 1)])
            ], materials,
            [
                new SceneImage("coat data", BlendTestPng.Create(64, 192, 128)),
                new SceneImage("base normal", BlendTestPng.Create(128, 128, 255)),
                new SceneImage("coat normal", BlendTestPng.Create(192, 128, 255))
            ],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            units: new SceneUnits(1, SceneValueProvenance.Authored, "Synthetic meter fixture"));
    }

    /// <summary>Finds the maintained reader above the existing test output, without assuming a build-output depth.</summary>
    /// <returns>The existing repository reader path.</returns>
    private static string ReadbackPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "tools", "blender", "readback.py");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("The maintained Blender readback script was not found above the test payload.");
    }
}
