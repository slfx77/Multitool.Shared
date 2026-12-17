// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks declared output-root envelopes and actual evaluated, saved and reopened Blender root matrices.</summary>
public sealed class BlendRootPrecisionTests
{
    private const string Readback = """
                                    import bpy, json, math, os, runpy, sys
                                    importer, inputs, directory, receipt = sys.argv[sys.argv.index("--") + 1:]
                                    create_root = runpy.run_path(importer)["_make_root"]
                                    with open(inputs, encoding="utf-8") as stream:
                                        cases = json.load(stream)
                                    result = []
                                    for index, case in enumerate(cases):
                                        bpy.ops.wm.read_factory_settings(use_empty=True)
                                        root = create_root({"root": case})
                                        path = os.path.join(directory, "root-%d.blend" % index)
                                        bpy.ops.wm.save_as_mainfile(filepath=path)
                                        bpy.ops.wm.open_mainfile(filepath=path)
                                        root = next(obj for obj in bpy.context.scene.objects if "mt_root_matrix" in obj)
                                        graph = bpy.context.evaluated_depsgraph_get()
                                        graph.update()
                                        matrix = root.evaluated_get(graph).matrix_world
                                        result.append({"matrix": [float(matrix[row][column]) for column in range(4) for row in range(4)],
                                                       "bound": root["mt_root_component_error_bound"],
                                                       "observed": root["mt_root_component_error_observed"]})
                                    with open(receipt, "w", encoding="utf-8") as stream:
                                        json.dump(result, stream, allow_nan=False)
                                    """;

    /// <summary>Identity permits no unmeasured change, and nonidentity roots retain exact structural affine lanes.</summary>
    [Fact]
    public void RootEnvelopesKeepExactIdentityAndFiniteScaledBasisAllowance()
    {
        var identity = BlendRootPrecision.Context(BlendTestDocuments.Single(), 1);
        Assert.All(identity.MaximumRootComponentErrors, static error => Assert.Equal(0d, error));
        var document = BlendTestDocuments.Single(units: new SceneUnits(.01, SceneValueProvenance.Authored),
            basis: BlendTestScenes.YUp);
        var context = BlendRootPrecision.Context(document, 3.25);
        var root = BlenderPackageRootManifest.FromDocument(document, 3.25);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(root.Matrix[lane], context.IdealSourceTransform.Components[lane].Low);
            if ((lane & 3) == 3)
            {
                Assert.Equal(0d, context.MaximumRootComponentErrors[lane]);
            }
            else
            {
                Assert.InRange(context.MaximumRootComponentErrors[lane], 1e-6, 1.000001e-6);
            }

            Assert.InRange(root.Matrix[lane], context.ActualDestinationRoot.Components[lane].Low,
                context.ActualDestinationRoot.Components[lane].High);
        }
    }

    /// <summary>The built importer verifies roots that survive a real saved-file roundtrip inside their declared envelopes.</summary>
    [Fact(Explicit = true)]
    public async Task SavedEvaluatedRootsSatisfyDeclaredOutputEnvelope()
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable), "Set MULTITOOL_BLENDER_PATH for evaluated root checks.");
        Assert.NotNull(executable);
        Assert.True(File.Exists(executable));
        Assert.True(File.Exists(BlendTestPaths.OutputImportScript));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(2));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        ModelDocument[] documents =
        [
            BlendTestDocuments.Single(),
            BlendTestDocuments.Single(basis: BlendTestScenes.YUp),
            BlendTestDocuments.Single(units: new SceneUnits(.01, SceneValueProvenance.Authored),
                basis: BlendTestScenes.YUp),
            BlendTestDocuments.Single(basis: new SceneSourceBasis(new Vector3(1, 2, 3), Vector3.UnitX))
        ];
        var cases = new JsonArray();
        foreach (var document in documents)
        {
            cases.Add(JsonSerializer.SerializeToNode(BlenderPackageRootManifest.FromDocument(document, 1),
                BlenderPackageJsonContext.Default.BlenderPackageRootManifest));
        }

        var inputs = Path.Combine(tree.OutputDirectory, "roots.json");
        var script = Path.Combine(tree.Root, "root-readback.py");
        var receipt = Path.Combine(tree.Root, "root-readback.json");
        await File.WriteAllTextAsync(inputs, cases.ToJsonString(), token);
        await File.WriteAllTextAsync(script, Readback, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", script,
                     "--", BlendTestPaths.OutputImportScript, inputs, tree.OutputDirectory, receipt
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var process = await MediaProcessRunner.RunAsync(start,
            new MediaProcessOptions(64 * 1024, diagnosticName: "Blender root precision")
            {
                ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
            }, token);
        Assert.True(process.ExitCode == 0,
            $"Blender root check exited {process.ExitCode}: {process.StandardError}\n{Encoding.UTF8.GetString(process.StandardOutput.Span)}");
        Assert.InRange(new FileInfo(receipt).Length, 1, 64 * 1024);
        using var result = JsonDocument.Parse(await File.ReadAllBytesAsync(receipt, token));
        Assert.Equal(documents.Length, result.RootElement.GetArrayLength());
        for (var index = 0; index < documents.Length; index++)
        {
            var context = BlendRootPrecision.Context(documents[index], 1);
            var sample = result.RootElement[index];
            Assert.InRange(sample.GetProperty("observed").GetDouble(), 0, sample.GetProperty("bound").GetDouble());
            var values = sample.GetProperty("matrix").EnumerateArray().Select(static value => value.GetDouble())
                .ToArray();
            for (var lane = 0; lane < 16; lane++)
            {
                var bound = context.ActualDestinationRoot.Components[lane];
                Assert.InRange(values[lane], bound.Low, bound.High);
                Assert.InRange(Math.Abs(values[lane] - context.IdealSourceTransform.Components[lane].Low),
                    0, context.MaximumRootComponentErrors[lane]);
            }
        }
    }
}
