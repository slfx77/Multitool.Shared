// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;
using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises raw native preparation through public writer entry points with the real source coordinator.</summary>
/// <remarks>
///     The final Blender process alone is stubbed; these tests establish package and publication behavior, not
///     renderer parity.
/// </remarks>
public sealed class BlendNativeWriterIntegrationTests
{
    private const string Readback = """
                                    import bpy, json, math, sys
                                    path, receipt, mesh_node = sys.argv[sys.argv.index("--") + 1:]
                                    mesh_node = int(mesh_node)
                                    bpy.ops.wm.open_mainfile(filepath=path)
                                    scene = bpy.context.scene
                                    direct = scene.get("mt_package_type") == "multitool.blender-direct-rig/1"
                                    key = "mt_skin_index" if direct else "mt_node_index"
                                    actions = [a for a in bpy.data.actions if a.get(key) == 0 and "mt_animation_index" in a]
                                    owner = next(o for o in scene.objects if o.get(key) == 0
                                                 and o.animation_data is not None and o.animation_data.action in actions)
                                    geometry = next(o for o in scene.objects if o.type == "MESH" and o.get("mt_node_index") == mesh_node
                                                    and o.get("mt_primitive_index") == 0)
                                    raw_rest = (json.loads(scene["mt_direct_source_nodes"])[0]["granny2Transform"] if direct
                                                else json.loads(owner["mt_granny2_transform"]))
                                    result = {"background": bpy.app.background, "skinned": any(m.type == "ARMATURE" for m in geometry.modifiers),
                                              "rawRest": raw_rest, "samples": []}
                                    for clip in (-1, 0, 1, 0):
                                        if clip < 0:
                                            owner.animation_data.action = None
                                        else:
                                            action = next(a for a in actions if a["mt_animation_index"] == clip)
                                            owner.animation_data.action = action
                                            owner.animation_data.action_slot = action.slots[0]
                                        for seconds in ((0,) if clip < 0 else (0, .3125, 1)):
                                            frame = seconds * 32
                                            scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
                                            graph = bpy.context.evaluated_depsgraph_get()
                                            graph.update()
                                            evaluated = geometry.evaluated_get(graph)
                                            mesh = evaluated.to_mesh()
                                            try:
                                                normal_matrix = evaluated.matrix_world.to_3x3().inverted().transposed()
                                                result["samples"].append({"clip": clip, "time": seconds,
                                                    "positions": [list(evaluated.matrix_world @ v.co) for v in mesh.vertices],
                                                    "corners": [loop.vertex_index for loop in mesh.loops],
                                                    "normals": [list((normal_matrix @ n.vector).normalized()) for n in mesh.corner_normals]})
                                            finally:
                                                evaluated.to_mesh_clear()
                                    payload = json.dumps(result, separators=(",", ":"), allow_nan=False)
                                    assert len(payload.encode("utf-8")) <= 65536, "Native geometry readback exceeded its receipt allowance"
                                    with open(receipt, "w", encoding="utf-8") as stream:
                                        stream.write(payload)
                                    """;

    private static readonly int[] Root = [0];
    private static readonly int[] SkinRoots = [0, 1];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] SkinSlots = new int[12];
    private static readonly int[] NormalSlots = new int[4];
    private static readonly byte[] NormalWeights = [128, 127, 0, 0];
    private static readonly byte[] SkinWeights = [128, 127, 0, 0, 128, 127, 0, 0, 128, 127, 0, 0];
    private static readonly Matrix4x4[] InverseBinds = [Matrix4x4.Identity];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Positions = [0, 0, 0, 1f / 8192f, 0, 0];

    private static readonly string[] GeometryFeatures =
    [
        "geometry/native-position", "geometry/native-normal", "geometry/native-normal-amplitude",
        "geometry/native-zero-normals"
    ];

    private static readonly byte[] BlendBytes = "BLENDER-v500"u8.ToArray();
    private static readonly byte[] PriorBytes = [8, 6, 7, 5, 3, 0, 9];

    /// <summary>
    ///     A real save/reopen preserves source vertices, custom normal directions and absent-track resets across original
    ///     clips.
    /// </summary>
    /// <param name="skinned">
    ///     Whether actual static armature preparation and repeated positive four-byte source slots are
    ///     exercised.
    /// </param>
    [Theory(Explicit = true)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedRawNativeGeometryMatchesOriginalSourceAfterClipSwitching(bool skinned)
    {
        var executable = Environment.GetEnvironmentVariable("MULTITOOL_BLENDER_PATH");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(executable),
            "Set MULTITOOL_BLENDER_PATH to run real raw-native writer and saved geometry readback.");
        Assert.NotNull(executable);
        Assert.True(Path.IsPathFullyQualified(executable) && File.Exists(executable));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        var token = cancellation.Token;
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var source = Source(skinned);
        var bag = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blender"] = executable, ["blender-memory"] = "2", ["blender-timeout"] = "1"
        };
        var environment = await writer.PreflightAsync(bag, token);
        var options = BlendTestWriter.Options(bag: bag);
        var scale = options.Scale;
        var plan = writer.Plan(source, environment, options, token);
        var path = Path.Combine(tree.OutputDirectory, "saved-native.blend");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        Assert.DoesNotContain(written.Fidelity.Rows, static row => row.IsPending);

        using var receipt = await ReadSavedGeometryAsync(tree, executable, path, skinned, token);
        Assert.True(receipt.RootElement.GetProperty("background").GetBoolean());
        Assert.Equal(skinned, receipt.RootElement.GetProperty("skinned").GetBoolean());
        AssertRawRest(source.Nodes[0].Granny2Transform!.Value, receipt.RootElement.GetProperty("rawRest"));
        var samples = receipt.RootElement.GetProperty("samples");
        Assert.Equal(10, samples.GetArrayLength());
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        var vertices = source.Meshes[0].Primitives[0].Vertices;
        foreach (var sample in samples.EnumerateArray())
        {
            var clip = sample.GetProperty("clip").GetInt32();
            if (clip < 0)
            {
                evaluator.EvaluateRest(workspace, token);
            }
            else
            {
                evaluator.EvaluateClip(workspace, clip, sample.GetProperty("time").GetSingle(), token);
            }

            var world = workspace.WorldMatrices.Span[skinned ? 1 : 0];
            Assert.True(Matrix4x4.Invert(world, out var inverse));
            var positions = sample.GetProperty("positions");
            var normals = sample.GetProperty("normals");
            var corners = sample.GetProperty("corners");
            Assert.Equal(vertices.Count, positions.GetArrayLength());
            Assert.Equal(3, normals.GetArrayLength());
            Assert.Equal(Triangle, corners.EnumerateArray().Select(static value => value.GetInt32()));
            var positionBound = PhaseBound(written.Fidelity, clip, "geometry/native-position",
                BlendFidelityBounds.PositionMaximumMeters * scale);
            var normalBound = PhaseBound(written.Fidelity, clip, "geometry/native-normal",
                BlendFidelityBounds.AngleMaximumDegrees);
            for (var vertex = 0; vertex < vertices.Count; vertex++)
            {
                var expected = workspace.GetWorldPositions(0).Span[vertex];
                var actual = positions[vertex];
                var x = expected.X - actual[0].GetDouble();
                var y = expected.Y - actual[1].GetDouble();
                var z = expected.Z - actual[2].GetDouble();
                Assert.InRange(Math.Sqrt(x * x + y * y + z * z), 0, positionBound);
            }

            for (var corner = 0; corner < normals.GetArrayLength(); corner++)
            {
                var normal = vertices[corners[corner].GetInt32()].Normal;
                var expected = Vector3.Normalize(skinned
                    ? SceneGranny2SkinMath.TransformDirection(normal, NormalSlots, NormalWeights,
                        workspace.GetSkinMatrices(0).Span, token)
                    : Vector3.TransformNormal(normal, Matrix4x4.Transpose(inverse)));
                var actual = normals[corner];
                var x = actual[0].GetDouble();
                var y = actual[1].GetDouble();
                var z = actual[2].GetDouble();
                var cosine = (expected.X * x + expected.Y * y + expected.Z * z) / Math.Sqrt(x * x + y * y + z * z);
                Assert.InRange(Math.Acos(Math.Clamp(cosine, -1, 1)) * 180 / Math.PI, 0, normalBound);
            }
        }

        Assert.Equal(Positions[3], samples[3].GetProperty("positions")[0][0].GetSingle());
        Assert.Equal(0f, samples[6].GetProperty("positions")[0][0].GetSingle());
        Assert.Equal(Positions[3], samples[9].GetProperty("positions")[0][0].GetSingle());
    }

    /// <summary>
    ///     Pure planning stays pending; the public package path writes the matrix-controller route's rows in the form
    ///     the writer packages before it samples a saved file, and writes the retained native keys unrefined.
    /// </summary>
    [Fact]
    public async Task PublicPackagePreparesRawRestAndEveryOriginalClipWithoutBlender()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var source = Source();
        var environment = ModelBlendWriter.PreflightPackage(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<BlendWritePlan>(writer.Plan(source, environment, BlendTestWriter.Options(), token));
        Assert.Same(source, plan.Document);
        Assert.NotNull(plan.NativeLayout);
        Assert.Same(source, plan.NativeLayout.Source);
        Assert.Contains(plan.Fidelity.Rows, static row => row.IsPending);
        Assert.Throws<InvalidOperationException>(() => ModelBlendWriter.ResolvePlan(plan, environment, token));
        var path = Path.Combine(tree.OutputDirectory, "native.zip");

        await ModelBlendWriter.WritePackageAsync(plan, path, token);

        using var package = new BlendTestPackage(path);
        AssertCompletedPackage(package, plan, token);
        Assert.Contains(plan.Fidelity.Rows, static row => row.IsPending);
        Assert.Equal(Positions, source.Animations[0].MatrixTracks[0].Granny2Srt!.Translation!.ControlPoints);
        Assert.Single(Directory.EnumerateFiles(tree.OutputDirectory));
    }

    /// <summary>A prepared ordinary request still requires every original feature identity before packaging can begin.</summary>
    [Fact]
    public void PreparedRequestRejectsMissingOrSubstitutedPlannedFeature()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(BlendTestWriter.Create(tree).Plan(BlendTestDocuments.Single(),
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestWriter.Options(), token));
        Assert.Same(plan.Document,
            BlenderPackageRequest.FromPreparedPlan(plan, plan.Recipe, plan.Fidelity, token).Document);
        var missing = new ModelFidelityReport(plan.Fidelity.Rows.Skip(1), token);
        Assert.Throws<InvalidDataException>(() =>
            BlenderPackageRequest.FromPreparedPlan(plan, plan.Recipe, missing, token));
        var rows = plan.Fidelity.Rows.ToArray();
        var original = rows[0];
        rows[0] = new ModelFidelityRow(original.Target, "fixture/unrelated", original.Outcome, original.ReasonCode,
            original.Description, original.Bounds);
        var substituted = new ModelFidelityReport(rows, token);
        Assert.Throws<InvalidDataException>(() =>
            BlenderPackageRequest.FromPreparedPlan(plan, plan.Recipe, substituted, token));
    }

    /// <summary>Only a skinned native write pins the located executable, and only an exact measured entry qualifies it.</summary>
    [Fact]
    public async Task SkinnedNativeWritesPinOnlyAnExactMeasuredExecutable()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Executable leases qualify Windows images only.");
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var environment = LocatedEnvironment(tree);
        var executable = Assert.IsType<string>(environment.ExecutablePath);
        var bytes = await File.ReadAllBytesAsync(executable, token);
        var entry = new BlendRuntimeQualification.Entry("5.1.1", "b70da489d7f4", bytes.Length,
            Convert.ToHexStringLower(SHA256.HashData(bytes)), BlendInverseReciprocalSchedule.Division, "test fixture");
        var measured = new ModelBlendWriter(tree.Settings) { QualificationTable = [entry] };
        var unmeasured = new ModelBlendWriter(tree.Settings);
        var skinned =
            Assert.IsType<BlendWritePlan>(measured.Plan(Source(true), environment, BlendTestWriter.Options(), token));
        var unskinned =
            Assert.IsType<BlendWritePlan>(measured.Plan(Source(), environment, BlendTestWriter.Options(), token));
        Assert.NotNull(skinned.NativeLayout);
        Assert.NotNull(unskinned.NativeLayout);

        using (var lease = await measured.AcquireInverseLeaseAsync(skinned, executable, token))
        {
            var held = Assert.IsType<BlendExecutableLease>(lease);
            Assert.Equal(BlendInverseReciprocalSchedule.Division, held.Profile.Schedule);
            Assert.Equal(entry.Sha256, held.Profile.ExecutableSha256);
            Assert.ThrowsAny<IOException>(() => File.Move(executable, executable + ".moved"));
        }

        Assert.Null(await measured.AcquireInverseLeaseAsync(unskinned, executable, token));
        Assert.Null(await unmeasured.AcquireInverseLeaseAsync(skinned, executable, token));
        File.Move(executable, executable + ".moved");
    }

    /// <summary>
    ///     The public blend path packages the rows pending its saved-file sample before its final process, samples the
    ///     staged file (stubbed here) and commits the same identities with each pending row replaced by its
    ///     measurement and every other row unchanged.
    /// </summary>
    [Fact]
    public async Task PublicBlendWriteUsesCompletedPackageAndResolvedReport()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        BlendWritePlan? plan = null;
        string? packagePath = null;
        string? stagedPath = null;
        JsonElement? packagedRows = null;
        var sampled = 0;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, package, staged, cancellation) =>
            {
                packagePath = package;
                stagedPath = staged;
                using var mapped = new BlendTestPackage(package);
                AssertCompletedPackage(mapped, Assert.IsType<BlendWritePlan>(plan), cancellation);
                packagedRows = mapped.Root.GetProperty("fidelity").Clone();
                File.WriteAllBytes(staged, BlendBytes);
                return Task.FromResult(new BlenderRunResult("", "", null));
            },
            SampleOverride = (check, staged, cancellation) =>
            {
                sampled++;
                Assert.Equal(BlendExportRoute.MatrixControllers, check.Route);
                Assert.Equal(2, check.Request.Clips.Count);
                return BlendSavedPoseStub.Matching(check, staged, cancellation);
            }
        };
        plan = Assert.IsType<BlendWritePlan>(writer.Plan(Source(), LocatedEnvironment(tree), BlendTestWriter.Options(),
            token));
        var path = Path.Combine(tree.OutputDirectory, "native.blend");

        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(BlendBytes, await File.ReadAllBytesAsync(path, token));
        Assert.DoesNotContain(result.Fidelity.Rows, static row => row.IsPending);
        Assert.Contains(plan.Fidelity.Rows, static row => row.IsPending);
        var rows = Assert.IsType<JsonElement>(packagedRows);
        Assert.Equal(result.Fidelity.Rows.Select(static row => row.FeatureId),
            rows.EnumerateArray().Select(static row => row.GetProperty("featureId").GetString()));
        Assert.Equal(1, sampled);
        var replaced = 0;
        foreach (var row in result.Fidelity.Rows)
        {
            var packaged = Assert.Single(rows.EnumerateArray(),
                value => Matches(value, row.FeatureId, row.Target.Kind, row.Target.Index));
            var reason = packaged.GetProperty("reasonCode").GetString()!;
            if (reason.EndsWith("-sample-pending", StringComparison.Ordinal))
            {
                // Each clip position row and each placing node's world row is measured after the save.
                Assert.Equal(nameof(ModelFidelityOutcome.Degraded), packaged.GetProperty("outcome").GetString());
                Assert.False(packaged.TryGetProperty("observedError", out _));
                Assert.Equal(reason.Replace("-sample-pending", "-sampled", StringComparison.Ordinal), row.ReasonCode);
                Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
                Assert.True(row.Bounds!.IsWithinLimit);
                replaced++;
                continue;
            }

            Assert.Equal(row.ReasonCode, reason);
            Assert.Equal(row.Outcome!.Value.ToString(), packaged.GetProperty("outcome").GetString());
            if (row.Bounds is { ObservedError: { } observed })
            {
                Assert.Equal(BitConverter.DoubleToInt64Bits(observed),
                    BitConverter.DoubleToInt64Bits(packaged.GetProperty("observedError").GetDouble()));
            }
        }

        // Two clip position rows and the world row of the one node that carries the triangle.
        Assert.Equal(3, replaced);
        Assert.Contains(result.Fidelity.Rows, static row => row.ReasonCode == BlendExportRouteSelection.MatrixReason);
        AssertRetired(packagePath, stagedPath);
    }

    /// <summary>
    ///     Cancellation precedes native preparation, output staging and process invocation at both public write entry
    ///     points.
    /// </summary>
    /// <param name="packageOnly">Whether the public package entry point is selected instead of the blend writer.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CanceledPublicWriteCreatesNoOutput(bool packageOnly)
    {
        using var tree = new BlendTestTree();
        var invoked = false;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, _, _, _) =>
            {
                invoked = true;
                throw new InvalidOperationException("Canceled native preparation must not reach Blender.");
            }
        };
        var plan = writer.Plan(Source(), LocatedEnvironment(tree), BlendTestWriter.Options(),
            TestContext.Current.CancellationToken);
        var directory = Path.Combine(tree.Root, "not-created");
        var path = Path.Combine(directory, packageOnly ? "native.zip" : "native.blend");
        var canceled = new CancellationToken(true);

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => packageOnly
            ? ModelBlendWriter.WritePackageAsync(plan, path, canceled)
            : writer.WriteAsync(new ModelWriteRequest(plan, path), canceled));

        Assert.Equal(canceled, failure.CancellationToken);
        Assert.False(invoked);
        Assert.False(Directory.Exists(directory));
    }

    /// <summary>
    ///     A cancellation or candidate revision after the final process preserves an existing output and retires all
    ///     staged files.
    /// </summary>
    /// <param name="cancel">Cancellation instead of a successful refinement of the exact source clip's retained candidate.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FinalRunnerFailureCannotPublishCompletedNativeOutput(bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        BlendWritePlan? plan = null;
        string? packagePath = null;
        string? stagedPath = null;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, package, staged, _) =>
            {
                packagePath = package;
                stagedPath = staged;
                File.WriteAllBytes(staged, BlendBytes);
                if (cancel)
                {
                    cancellation.Cancel();
                }
                else
                {
                    var current = Assert.IsType<BlendWritePlan>(plan);
                    var curve = Assert.Single(BlendAnimationCurves.Enumerate(current.Document.Animations[0]));
                    var preparation = current.Recipe.GrannySrtPreparation;
                    var candidate = preparation.GetGranny2(curve, token);
                    var midpoint = (float)(((double)candidate.Samples.Times[0] + candidate.Samples.Times[1]) / 2);
                    Assert.DoesNotContain(midpoint, candidate.Samples.Times);
                    var revision = preparation.NativeRevision;
                    preparation.RefineGranny2(curve, [midpoint], token);
                    Assert.True(preparation.NativeRevision > revision);
                }

                return Task.FromResult(new BlenderRunResult("", "", null));
            }
        };
        plan = Assert.IsType<BlendWritePlan>(writer.Plan(Source(), LocatedEnvironment(tree),
            BlendTestWriter.Options(overwrite: true), token));
        var path = Path.Combine(tree.OutputDirectory, "native.blend");
        await File.WriteAllBytesAsync(path, PriorBytes, token);

        var request = new ModelWriteRequest(plan, path);
        if (cancel)
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                writer.WriteAsync(request, cancellation.Token));
            Assert.Equal(cancellation.Token, error.CancellationToken);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => writer.WriteAsync(request, cancellation.Token));
        }

        Assert.Equal(PriorBytes, await File.ReadAllBytesAsync(path, token));
        AssertRetired(packagePath, stagedPath);
        Assert.Single(Directory.EnumerateFiles(tree.OutputDirectory));
    }

    /// <summary>
    ///     Checks real serialized identities, native candidate buffers and fixed geometry allowances for every source
    ///     phase.
    /// </summary>
    private static void AssertCompletedPackage(BlendTestPackage package, BlendWritePlan plan, CancellationToken token)
    {
        var root = package.Root;
        Assert.Equal(BlenderPackageManifest.NativeHierarchyLayoutPackageVersion,
            root.GetProperty("packageVersion").GetInt32());
        Assert.True(root.GetProperty("nodes")[0].GetProperty("directMatrix").GetBoolean());
        AssertRawRest(plan.Document.Nodes[0].Granny2Transform!.Value,
            root.GetProperty("nodes")[0].GetProperty("granny2Transform"));
        Assert.Equal(2, root.GetProperty("animationCount").GetInt32());
        var originals = root.GetProperty("animationSources");
        Assert.Equal(2, originals.GetArrayLength());
        for (var index = 0; index < originals.GetArrayLength(); index++)
        {
            Assert.Equal(index, originals[index].GetProperty("sourceIndex").GetInt32());
            Assert.Equal("same", originals[index].GetProperty("name").GetString());
        }

        Assert.Equal(2, root.GetProperty("animations").GetArrayLength());
        Assert.Empty(root.GetProperty("animations")[1].GetProperty("channels").EnumerateArray());
        var animation = Assert.Single(root.GetProperty("animations").EnumerateArray(),
            static item => item.GetProperty("sourceIndex").GetInt32() == 0);
        Assert.Equal(0, animation.GetProperty("sourceIndex").GetInt32());
        var channel = Assert.Single(animation.GetProperty("channels").EnumerateArray());
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(plan.Document.Animations[0]));
        var candidate = plan.Recipe.GrannySrtPreparation.GetGranny2(curve, token);
        Assert.Same(plan.Document.Animations[0], candidate.Samples.Clip);
        Assert.Same(plan.Document.Animations[0].MatrixTracks[0], candidate.Samples.Track);
        Assert.Equal(candidate.Destination.Times,
            package.Floats(channel.GetProperty("times").GetProperty("path").GetString()!));
        Assert.Equal(candidate.Destination.Values,
            package.Floats(channel.GetProperty("values").GetProperty("path").GetString()!));
        var rows = root.GetProperty("fidelity");
        Assert.All(rows.EnumerateArray(), static row => Assert.False(row.GetProperty("pending").GetBoolean()));
        for (var phase = -1; phase < plan.Document.Animations.Count; phase++)
        {
            var kind = phase < 0 ? SceneElementKind.Document : SceneElementKind.Animation;
            int? index = phase < 0 ? null : phase;
            foreach (var feature in GeometryFeatures)
            {
                Assert.Single(rows.EnumerateArray(), row => Matches(row, feature, kind, index));
            }

            if (phase < 0)
            {
                AssertUnmeasured("geometry/native-position", "native-geometry-rest-position-unmeasured");
            }
            else
            {
                AssertBound("geometry/native-position", BlendFidelityBounds.PositionMaximumMeters * plan.Options.Scale,
                    "native-geometry-position-sample-pending");
            }

            AssertUnmeasured("geometry/native-normal", "native-geometry-normal-unmeasured");
            AssertUnmeasured("geometry/native-normal-amplitude", "native-geometry-normal-amplitude-unmeasured");

            // <summary>
            // Checks that the selected manifest row is pending its sample: the exact Double threshold bits, the
            // expected reason, a Degraded outcome and no observed error, because nothing is measured before saving.
            // </summary>
            // <param name="feature">Feature on the captured element identity.</param>
            // <param name="maximum">Exact expected maximum.</param>
            // <param name="reason">The expected pre-sampling reason code.</param>
            void AssertBound(string feature, double maximum, string reason)
            {
                var row = Assert.Single(rows.EnumerateArray(), value => Matches(value, feature, kind, index));
                Assert.Equal(BitConverter.DoubleToInt64Bits(maximum),
                    BitConverter.DoubleToInt64Bits(row.GetProperty("maximumError").GetDouble()));
                Assert.Equal(reason, row.GetProperty("reasonCode").GetString());
                Assert.Equal(nameof(ModelFidelityOutcome.Degraded), row.GetProperty("outcome").GetString());
                Assert.False(row.TryGetProperty("observedError", out _));
            }

            // <summary>
            // Checks that the selected manifest row states that it is not measured: the expected reason, a Metadata
            // outcome and no bound or observed error, so it reads as neither a passed nor a missed measurement.
            // </summary>
            // <param name="feature">Feature on the captured element identity.</param>
            // <param name="reason">The expected reason code.</param>
            void AssertUnmeasured(string feature, string reason)
            {
                var row = Assert.Single(rows.EnumerateArray(), value => Matches(value, feature, kind, index));
                Assert.Equal(reason, row.GetProperty("reasonCode").GetString());
                Assert.Equal(nameof(ModelFidelityOutcome.Metadata), row.GetProperty("outcome").GetString());
                Assert.StartsWith("Not measured: ", row.GetProperty("description").GetString(),
                    StringComparison.Ordinal);
                foreach (var name in new[] { "boundsDomain", "boundsUnit", "maximumError", "observedError" })
                {
                    Assert.True(!row.TryGetProperty(name, out var field) || field.ValueKind == JsonValueKind.Null,
                        name);
                }
            }
        }

        Assert.Single(rows.EnumerateArray(), static row =>
            row.GetProperty("reasonCode").GetString() == BlendExportRouteSelection.MatrixReason);
    }

    /// <summary>Matches report rows by original target identity, never their duplicate display names.</summary>
    private static bool Matches(JsonElement row, string feature, SceneElementKind kind, int? index)
    {
        var target = row.GetProperty("target");
        var actual = target.TryGetProperty("index", out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetInt32()
            : (int?)null;
        return row.GetProperty("featureId").GetString() == feature &&
               target.GetProperty("kind").GetString() == kind.ToString() && actual == index;
    }

    /// <summary>Checks original raw frame metadata independently of the executable local matrix and quaternion interpretation.</summary>
    private static void AssertRawRest(SceneGranny2Frame frame, JsonElement metadata)
    {
        Assert.Equal(1, metadata.GetProperty("version").GetInt32());
        Assert.Equal("GRANNY2_2_4_0_10_NATIVE_FRAME", metadata.GetProperty("policy").GetString());
        Assert.Equal("sourceMetadataOnly", metadata.GetProperty("execution").GetString());
        Assert.Equal("RowVector", metadata.GetProperty("matrixConvention").GetString());
        Assert.Equal("Float32Int32Bits", metadata.GetProperty("scalarEncoding").GetString());
        Assert.Equal((int)frame.Components, metadata.GetProperty("components").GetInt32());
        Assert.Equal(frame.Precision.ToString(), metadata.GetProperty("precision").GetString());
        var transform = frame.Transform;
        var p = transform.Translation;
        var q = transform.Rotation;
        var s = transform.ScaleShear;
        float[] components =
            [p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W, s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33];
        Assert.Equal(components.Select(BitConverter.SingleToInt32Bits),
            metadata.GetProperty("frameBits").EnumerateArray().Select(static value => value.GetInt32()));
    }

    /// <summary>
    ///     Uses the producer's sampled clip position error where the write measured one. The rest phase and normals are
    ///     not sampled, so their rows are Metadata without bounds and this independent readback holds them to the
    ///     writer's fixed limit, never a larger test-created tolerance.
    /// </summary>
    /// <param name="report">The write result's report.</param>
    /// <param name="clip">The sampled clip, or a negative value for the rest phase.</param>
    /// <param name="feature">The phase feature.</param>
    /// <param name="limit">The writer's fixed limit for the feature, in the row's unit.</param>
    private static double PhaseBound(ModelFidelityReport report, int clip, string feature, double limit)
    {
        var kind = clip < 0 ? SceneElementKind.Document : SceneElementKind.Animation;
        int? index = clip < 0 ? null : clip;
        var row = Assert.Single(report.Rows,
            row => row.FeatureId == feature && row.Target.Kind == kind && row.Target.Index == index);
        if (row.Bounds is not { } bounds)
        {
            Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
            return limit;
        }

        return bounds.ObservedError ?? bounds.MaximumError;
    }

    /// <summary>Reopens the actual saved output in a separate bounded process and loads only its small geometry receipt.</summary>
    private static async Task<JsonDocument> ReadSavedGeometryAsync(BlendTestTree tree, string executable, string path,
        bool skinned,
        CancellationToken token)
    {
        var script = Path.Combine(tree.Root, "read-native-geometry.py");
        var receipt = Path.Combine(tree.Root, "read-native-geometry.json");
        await File.WriteAllTextAsync(script, Readback, token);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "--background", "--factory-startup", "--python-exit-code", "1", "--python", script, "--", path,
                     receipt, skinned ? "1" : "0"
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender raw native geometry readback")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromMinutes(1), 2L << 30)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.InRange(new FileInfo(receipt).Length, 1, 64 * 1024);
        return JsonDocument.Parse(await File.ReadAllBytesAsync(receipt, token));
    }

    /// <summary>Checks that the writer retired both the final stage and its private package tree.</summary>
    private static void AssertRetired(string? packagePath, string? stagedPath)
    {
        Assert.NotNull(packagePath);
        Assert.NotNull(stagedPath);
        Assert.False(File.Exists(stagedPath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(packagePath)));
    }

    /// <summary>Supplies qualified metadata for the inert executable consumed only by the existing final-process seam.</summary>
    private static BlendWriterEnvironment LocatedEnvironment(BlendTestTree tree)
    {
        return new BlendWriterEnvironment(BlendWriterOptions.Parse(new Dictionary<string, string>()),
            new ExternalToolLocation(tree.CreateExecutable("native-runtime"), ExternalToolSource.Explicit,
                new ExternalToolVersionResult(new Version(5, 1, 1), ExternalToolVersionEvidence.FileVersionResource,
                    "fixture")));
    }

    /// <summary>
    ///     Retains raw rest, a tiny exactly representable native motion and a separate same-named absent-track original
    ///     clip.
    /// </summary>
    /// <param name="skinned">Whether the triangle uses repeated raw slots and a separately placed identity-bind mesh.</param>
    private static ModelDocument Source(bool skinned = false)
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, Times, Positions), null,
            null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var node = new SceneNode("root", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), meshIndex: skinned ? null : 0);
        List<SceneNode> nodes = [node];
        if (skinned)
        {
            nodes.Add(new SceneNode("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                skinIndex: 0));
        }

        var influences = skinned ? SceneSkinInfluences.FromGranny2FourWeightSse(SkinSlots, SkinWeights) : null;
        return new ModelDocument("granny2", "raw native writer",
            [new SceneDefinition("scene", skinned ? SkinRoots : Root)], nodes,
            [
                new SceneMesh("triangle",
                [
                    new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), Triangle, skinInfluences: influences)
                ])
            ],
            skins: skinned ? [new SceneSkin("skin", Root, InverseBinds)] : null,
            animations:
            [
                new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1),
                new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
