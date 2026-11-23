// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Reopens real saved files and independently reconstructs carriers, with mutations that retain plausible counts
///     and hashes.
/// </summary>
public sealed class BlendSourceCarrierIntegrationTests
{
    private const string Sampler = """
                                   import base64, bpy, hashlib, json, os, runpy, struct, sys
                                   blend, package, original_dump, reader_path, receipt = sys.argv[sys.argv.index("--") + 1:]
                                   reader = runpy.run_path(reader_path)
                                   read = reader["read_source_carrier"]
                                   required = reader["_source_required_bindings"]
                                   binding0, binding1 = {"image": 0, "sampler": 0}, {"image": 1, "sampler": 0}
                                   # Independent source literals: portable aliases are not extra native requirements under a source declaration.
                                   policy_controls = {
                                       "source-supersedes-portable": list(required({"texture": binding0,
                                           "source": {"layers": [{"binding": binding1}]}}, [{}, {}])) == [binding1],
                                       "source-only-portable-alias": list(required({"texture": binding0,
                                           "source": {"layers": []}}, [{}])) == [],
                                       "missing-image-has-no-native-pointer": list(required({"texture": binding0}, [{"missing": "absent"}])) == [],
                                       "repeated-bindings-retain-occurrences": list(required({"source": {"layers": [
                                           {"binding": binding1}, {"binding": binding1}]}}, [{}, {}])) == [binding1, binding1]
                                   }
                                   if not all(policy_controls.values()):
                                       raise RuntimeError("native binding selection disagrees with literal source declarations")
                                   bpy.ops.wm.open_mainfile(filepath=blend, load_ui=False)
                                   baseline = read(bpy, True, package, original_dump)
                                   if baseline["failures"]:
                                       raise RuntimeError(str(baseline["failures"]))
                                   source = baseline["geometry"][0]
                                   mesh = next(item for item in bpy.data.meshes if item.get("mt_mesh_index") == 0)
                                   summary = {"sourceIdentity": baseline["sourceIdentity"], "faces": source["orderedFaces"],
                                              "faceValues": source["streams"]["attributes/0/stream"]["values"],
                                              "cornerValues": source["streams"]["attributes/1/stream"]["values"],
                                              "pointCount": source["pointCount"],
                                              "nativeFaces": len(mesh.polygons), "materialCount": len(baseline["materials"]),
                                              "imageCount": len(baseline["images"]), "failures": baseline["failures"],
                                              "sourceDocument": baseline["sourceSnapshot"]["document"], "policyControls": policy_controls}
                                   cases = ["duplicate-corner-source", "face-attribute", "corner-attribute", "unused-surface-map",
                                            "unused-image-bytes", "source-identity", "unused-material-owner", "unbound-image-owner",
                                            "native-unused-image-map", "invented-mesh-binding", "aggregate-limit", "duplicate-chunk",
                                            "original-image-bytes", "original-corners", "original-attribute", "palette-bytes",
                                            "native-bytes", "legacy-color", "original-source-identity",
                                            "native-unused-texture-node", "native-unused-empty-node-tree", "native-unused-null-image",
                                            "native-same-count-binding-swap"]
                                   failures = {}
                                   for case in cases:
                                       bpy.ops.wm.open_mainfile(filepath=blend, load_ui=False)
                                       index_text = bpy.data.texts[bpy.context.scene["mt_source_carrier"]]
                                       index = json.loads(index_text.as_string())
                                       entries = {entry["path"]: entry for entry in index["entries"]}
                                       def get(path):
                                           return b"".join(base64.b64decode(bpy.data.texts[name].as_string(), validate=True)
                                                           for name in entries[path]["chunks"])
                                       def put(path, data):
                                           entry = entries[path]
                                           if len(entry["chunks"]) != 1 or len(data) > 65536:
                                               raise RuntimeError("fixture requires one bounded chunk")
                                           text = bpy.data.texts[entry["chunks"][0]]
                                           text.clear()
                                           text.write(base64.b64encode(data).decode("ascii"))
                                           # Deliberately update self-reported hashes: the independent original must still reject this.
                                           entry["byteLength"] = len(data)
                                           entry["sha256"] = hashlib.sha256(data).hexdigest()
                                       manifest = json.loads(get("manifest.json"))
                                       primitive = manifest["meshes"][0]["primitives"][0]
                                       if case == "duplicate-corner-source":
                                           primitive["faces"] = {"faceCount": 2, "cornerCount": 7}
                                           put("manifest.json", json.dumps(manifest, separators=(",", ":")).encode("utf-8"))
                                       elif case in ("face-attribute", "corner-attribute"):
                                           attribute = 0 if case == "face-attribute" else 1
                                           path = primitive["attributes"][attribute]["stream"]["path"]
                                           data = bytearray(get(path))
                                           struct.pack_into("<i", data, 0, 999)
                                           put(path, data)
                                       elif case == "unused-surface-map":
                                           manifest["materials"][1]["texture"]["image"] = 0
                                           put("manifest.json", json.dumps(manifest, separators=(",", ":")).encode("utf-8"))
                                       elif case == "unused-image-bytes":
                                           path = manifest["images"][1]["path"]
                                           data = bytearray(get(path))
                                           data[-1] ^= 1
                                           put(path, data)
                                       elif case in ("original-image-bytes", "original-corners", "original-attribute", "palette-bytes",
                                                     "native-bytes", "legacy-color", "original-source-identity"):
                                           path = manifest["sourceSnapshotPath"]
                                           data = get(path)
                                           replacements = {
                                               "original-image-bytes": (b'"content":"KXjI/w=="', b'"content":"KHjI/w=="'),
                                               "original-corners": (b'"cornerIndices":[0,1,2,0,1,1,2]', b'"cornerIndices":[1,0,2,0,1,1,2]'),
                                               "original-attribute": (b'"data":"CwAAAB0AAAA="', b'"data":"DAAAAB0AAAA="'),
                                               "palette-bytes": (b'"originalContent":"AQIDBw=="', b'"originalContent":"AAIDBw=="'),
                                               "native-bytes": (b'"rawContent":"HxEE"', b'"rawContent":"HhEE"'),
                                               "legacy-color": (b'"color":[0.25,0.5,0.75,1]', b'"color":[0.75,0.5,0.75,1]'),
                                               "original-source-identity": (b'"sourceIdentity":"shadowkey-fixture/source.sur#ordered"',
                                                                            b'"sourceIdentity":"shadowkey-fixture/source.sur#swapped"')
                                           }
                                           old, new = replacements[case]
                                           if old not in data:
                                               raise RuntimeError("literal original source mutation target missing: " + case)
                                           put(path, data.replace(old, new, 1))
                                       elif case == "source-identity":
                                           manifest["sourceIdentity"] = "different/source.sur#ordered"
                                           put("manifest.json", json.dumps(manifest, separators=(",", ":")).encode("utf-8"))
                                       elif case == "unused-material-owner":
                                           for material in list(bpy.data.materials):
                                               if material.get("mt_material_index") == 1:
                                                   bpy.data.materials.remove(material)
                                       elif case == "unbound-image-owner":
                                           for image in list(bpy.data.images):
                                               if image.get("mt_image_index") == 2:
                                                   bpy.data.images.remove(image)
                                       elif case == "native-unused-image-map":
                                           material = next(item for item in bpy.data.materials if item.get("mt_material_index") == 1)
                                           wrong = next(item for item in bpy.data.images if item.get("mt_image_index") == 0)
                                           node = next(item for item in material.node_tree.nodes if item.bl_idname == "ShaderNodeTexImage")
                                           node.image = wrong
                                       elif case in ("native-unused-texture-node", "native-unused-empty-node-tree", "native-unused-null-image"):
                                           material = next(item for item in bpy.data.materials if item.get("mt_material_index") == 1)
                                           node = next(item for item in material.node_tree.nodes if item.bl_idname == "ShaderNodeTexImage")
                                           if case == "native-unused-texture-node":
                                               material.node_tree.nodes.remove(node)
                                           elif case == "native-unused-empty-node-tree":
                                               for item in list(material.node_tree.nodes):
                                                   material.node_tree.nodes.remove(item)
                                           else:
                                               node.image = None
                                       elif case == "native-same-count-binding-swap":
                                           left = next(item for item in bpy.data.materials if item.get("mt_material_index") == 0)
                                           right = next(item for item in bpy.data.materials if item.get("mt_material_index") == 1)
                                           left_node = next(item for item in left.node_tree.nodes if item.bl_idname == "ShaderNodeTexImage")
                                           right_node = next(item for item in right.node_tree.nodes if item.bl_idname == "ShaderNodeTexImage")
                                           left_node.image, right_node.image = right_node.image, left_node.image
                                       elif case == "invented-mesh-binding":
                                           mesh = next(item for item in bpy.data.meshes if item.get("mt_mesh_index") == 0)
                                           mesh.materials[0] = next(item for item in bpy.data.materials if item.get("mt_material_index") == 1)
                                       elif case == "aggregate-limit":
                                           entry = entries["manifest.json"]
                                           entry["byteLength"] = 128 * 1024 * 1024 + 1
                                           entry["chunks"] = [entry["chunks"][0]] * 2049
                                       elif case == "duplicate-chunk":
                                           other = next(entry for path, entry in entries.items() if path != "manifest.json" and entry["chunks"])
                                           other["chunks"][0] = entries["manifest.json"]["chunks"][0]
                                       index_text.clear()
                                       index_text.write(json.dumps(index, separators=(",", ":")))
                                       changed = os.path.join(os.path.dirname(receipt), case + ".blend")
                                       bpy.ops.wm.save_as_mainfile(filepath=changed, check_existing=False, compress=True)
                                       bpy.ops.wm.open_mainfile(filepath=changed, load_ui=False)
                                       failures[case] = read(bpy, True, package, original_dump)["failures"]
                                   with open(receipt, "w", encoding="utf-8") as stream:
                                       json.dump({"baseline": summary, "mutations": failures}, stream)
                                   """;

    /// <summary>
    ///     Validates real persistence, source selection and twenty-three independent saved-file corruption or limit
    ///     controls.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task SavedCarrierReconstructsSourceAndRejectsSameCountMutations()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH for saved source-carrier integration.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(4));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var packagePath = Path.Combine(tree.OutputDirectory, "original.zip");
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (settings, package, staged, runToken) =>
            {
                File.Copy(package, packagePath);
                return BlenderRun.RunAsync(settings, package, staged, runToken);
            }
        };
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "2"
        };
        var environment = await writer.PreflightAsync(options, token);
        var document = BlendSourceCarrierTests.Document();
        var originalDump = Path.Combine(tree.OutputDirectory, "original.json");
        using (var original = File.Create(originalDump))
        {
            ModelDocumentJsonWriter.Write(original, document, token);
        }

        var plan = writer.Plan(document, environment, BlendTestWriter.Options(bag: options), token);
        var blendPath = Path.Combine(tree.OutputDirectory, "source.blend");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, blendPath), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var script = Path.Combine(tree.Root, "source-carrier-readback.py");
        var receipt = Path.Combine(tree.Root, "source-carrier-readback.json");
        await File.WriteAllTextAsync(script, Sampler, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python",
                     script, "--", blendPath, packagePath, originalDump, ReadbackPath(), receipt
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var process = await MediaProcessRunner.RunAsync(start, new MediaProcessOptions(64 * 1024,
            diagnosticName: "Blender saved source carrier readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(2), 2L << 30)
        }, token);
        Assert.True(process.ExitCode == 0,
            $"Readback exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        using var json = JsonDocument.Parse(await File.ReadAllBytesAsync(receipt, token));
        var baseline = json.RootElement.GetProperty("baseline");
        Assert.Empty(baseline.GetProperty("failures").EnumerateArray());
        Assert.Equal("shadowkey-fixture/source.sur#ordered", baseline.GetProperty("sourceIdentity").GetString());
        Assert.Equal(1, baseline.GetProperty("nativeFaces").GetInt32());
        Assert.Equal(5, baseline.GetProperty("pointCount").GetInt32());
        Assert.Equal(2, baseline.GetProperty("materialCount").GetInt32());
        Assert.Equal(3, baseline.GetProperty("imageCount").GetInt32());
        Assert.Equal([0, 1, 2], Values(baseline.GetProperty("faces")[0]));
        Assert.Equal([0, 1, 1, 2], Values(baseline.GetProperty("faces")[1]));
        Assert.Equal([11, 29], baseline.GetProperty("faceValues").EnumerateArray().Select(row => row[0].GetInt32()));
        Assert.Equal([101, 102, 103, 104, 105, 106, 107],
            baseline.GetProperty("cornerValues").EnumerateArray().Select(row => row[0].GetInt32()));
        BlendSourceCarrierTests.AssertSourceLiterals(baseline.GetProperty("sourceDocument"));
        var policyControls = baseline.GetProperty("policyControls").EnumerateObject().ToArray();
        Assert.Equal(4, policyControls.Length);
        Assert.All(policyControls, control => Assert.True(control.Value.GetBoolean(), control.Name));
        var mutations = json.RootElement.GetProperty("mutations").EnumerateObject().ToArray();
        Assert.Equal(23, mutations.Length);
        Assert.All(mutations, mutation => Assert.NotEmpty(mutation.Value.EnumerateArray()));
        Assert.All(mutations.Where(mutation => mutation.Name is "native-unused-texture-node" or
                "native-unused-empty-node-tree" or "native-unused-null-image" or "native-same-count-binding-swap"),
            mutation =>
            {
                Assert.Contains(mutation.Value.EnumerateArray(), failure =>
                    failure.GetString()!.Contains("lost a required native source binding", StringComparison.Ordinal));
                Assert.DoesNotContain(mutation.Value.EnumerateArray(), failure =>
                    failure.GetString() == "original ModelDocument bytes differ" ||
                    failure.GetString()!.StartsWith("original package bytes differ:", StringComparison.Ordinal));
            });
        Assert.Contains(mutations.Single(mutation => mutation.Name == "duplicate-corner-source").Value.EnumerateArray(),
            failure => failure.GetString()!.Contains("duplicate geometry", StringComparison.Ordinal));
        Assert.All(mutations.Where(mutation => mutation.Name is "face-attribute" or
                "corner-attribute" or "unused-surface-map" or "unused-image-bytes" or "source-identity"),
            mutation => Assert.Contains(mutation.Value.EnumerateArray(), failure =>
                failure.GetString()!.StartsWith("original package bytes differ:", StringComparison.Ordinal)));
        Assert.All(mutations.Where(mutation => mutation.Name is "original-image-bytes" or "original-corners" or
                "original-attribute" or "palette-bytes" or "native-bytes" or "legacy-color"
                or "original-source-identity"),
            mutation => Assert.Contains(mutation.Value.EnumerateArray(), failure =>
                failure.GetString() == "original ModelDocument bytes differ"));
    }

    /// <summary>Reads literal ordered integers without an importer projection.</summary>
    private static int[] Values(JsonElement values)
    {
        return values.EnumerateArray().Select(value => value.GetInt32()).ToArray();
    }

    /// <summary>Finds the actual independent reader by parent walking, without assuming a fixed build-output depth.</summary>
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

        throw new FileNotFoundException(
            "The independent tools/blender/readback.py was not found above the test binary.");
    }
}
