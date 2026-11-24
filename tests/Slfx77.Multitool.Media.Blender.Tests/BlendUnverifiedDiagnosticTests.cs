// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Exercises the diagnostic-only unverified seam offline: every Blender process is a stub, and nothing here launches
///     Blender or changes a tolerance.
/// </summary>
/// <remarks>
///     The seam must never manufacture a passing bound: relabelled rows are Degraded, carry no observed error and state
///     the
///     refusal word for word, and every other row keeps its classification while gaining the same labelled refusal.
/// </remarks>
public sealed class BlendUnverifiedDiagnosticTests
{
    private const string Refusal = "fixture refusal";

    private const string UnverifiedDescription =
        "UNVERIFIED DIAGNOSTIC OUTPUT (internal test seam; not a product conversion). The native Blender proof refused: fixture refusal No bound was established for this feature.";

    private const string Suffix = " [UNVERIFIED DIAGNOSTIC OUTPUT: native Blender proof refused: fixture refusal]";

    private const string Reason =
        "UNVERIFIED DIAGNOSTIC OUTPUT: native Blender proof refused: fixture refusal No geometry or hierarchy bound was established.";

    private static readonly int[] Root = [0];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Positions = [0, 0, 0, 1f / 8192f, 0, 0];
    private static readonly byte[] BlendBytes = "BLENDER-v500"u8.ToArray();

    /// <summary>
    ///     A refused native preparation publishes a labelled package and result: no pending row remains, every planned
    ///     native row is an unverified Degraded row without an observed error, every other row keeps its bits with the
    ///     labelled suffix, clips are still packaged, and the temporary package and staged file are retired.
    /// </summary>
    [Fact]
    public async Task RefusedNativePreparationPublishesOnlyLabelledRows()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var writer = new ModelBlendWriter(tree.Settings);
        var plan = Assert.IsType<BlendWritePlan>(writer.Plan(Source(), LocatedEnvironment(tree),
            BlendTestWriter.Options(), token));
        var layout = Assert.IsType<BlendNativeHierarchyLayout>(plan.NativeLayout);
        Assert.Contains(plan.Fidelity.Rows, static row => row.IsPending);
        var attempt = new BlendNativeWriterPreparation.DiagnosticPreparation(null, layout, null,
            new NotSupportedException(Refusal));
        string? packagePath = null;
        string? stagedPath = null;
        var inspected = false;

        // <summary>Checks the labelled diagnostic package, records its paths and writes only the fixture Blender-header bytes before reporting a successful stub run.</summary>
        // <param name="environment">Environment required to be the exact planned instance.</param>
        // <param name="package">Diagnostic archive inspected by the stub.</param>
        // <param name="staged">Destination receiving fixture bytes, not a real Blender result.</param>
        // <param name="cancellation">Token forwarded to package assertions.</param>
        Task<BlenderRunResult> Stub(BlendWriterEnvironment environment, string package, string staged,
            CancellationToken cancellation)
        {
            Assert.Same(plan.BlendEnvironment, environment);
            packagePath = package;
            stagedPath = staged;
            using (var mapped = new BlendTestPackage(package))
            {
                AssertLabelledPackage(mapped, plan, cancellation);
            }

            inspected = true;
            File.WriteAllBytes(staged, BlendBytes);
            return Task.FromResult(new BlenderRunResult("", "", null));
        }

        var path = Path.Combine(tree.OutputDirectory, "reporter-unverified.blend");
        var result = await BlendUnverifiedDiagnosticWriter.WriteAsync(plan, new ModelWriteRequest(plan, path), attempt,
            new BlendUnverifiedDiagnostic(Wrapper(tree)), Stub, token);

        Assert.True(inspected);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(Reason, result.Reason);
        Assert.StartsWith("UNVERIFIED DIAGNOSTIC OUTPUT", result.Reason, StringComparison.Ordinal);
        Assert.Equal(BlendBytes, await File.ReadAllBytesAsync(path, token));
        Assert.Equal(BlendBytes.Length, result.BytesWritten);
        AssertLabelledReport(plan, result.Fidelity);
        Assert.Contains(plan.Fidelity.Rows, static row => row.IsPending);
        Assert.NotNull(packagePath);
        Assert.NotNull(stagedPath);
        Assert.False(File.Exists(stagedPath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(packagePath)));
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(tree.OutputDirectory)));
    }

    /// <summary>
    ///     Without the marker, a layout request without completed evidence keeps the product's raw Granny 2 refusal; with
    ///     the marker it builds; and the marker is refused without a layout, with blank text, or beside completed evidence.
    /// </summary>
    [Fact]
    public void ManifestMarkerAdmitsOnlyAnUnverifiedLayoutRequest()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var environment = ModelBlendWriter.PreflightPackage(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<BlendWritePlan>(BlendTestWriter.Create(tree).Plan(Source(), environment,
            BlendTestWriter.Options(), token));
        var layout = Assert.IsType<BlendNativeHierarchyLayout>(plan.NativeLayout);
        var recipe = plan.Recipe;
        var displays = recipe.Materials.Select(static material => material?.Display).ToArray();
        var report = BlendUnverifiedDiagnosticWriter.Relabel(plan, Refusal, token);

        // <summary>Builds a package request from the captured recipe and supplied evidence without an unverified-output marker.</summary>
        // <param name="fidelity">Report assigned to the request.</param>
        // <param name="nativeLayout">Optional native layout to retain.</param>
        // <param name="hierarchy">Optional completed hierarchy evidence.</param>
        // <param name="geometry">Optional completed geometry evidence.</param>
        BlenderPackageRequest Unmarked(ModelFidelityReport fidelity, BlendNativeHierarchyLayout? nativeLayout,
            BlendNativeHierarchyResult? hierarchy, BlendNativeSceneGeometryResult? geometry)
        {
            return new BlenderPackageRequest(plan.Document, plan.Options, fidelity, recipe.ImagePacking,
                recipe.BindProjections, displays,
                recipe.GrannySrtPreparation, nativeLayout, null, hierarchy, geometry);
        }

        // <summary>Builds the same test request with a supplied unverified-refusal marker for manifest admission checks.</summary>
        // <param name="fidelity">Report assigned to the request.</param>
        // <param name="nativeLayout">Optional native layout to retain.</param>
        // <param name="hierarchy">Optional completed hierarchy evidence.</param>
        // <param name="geometry">Optional completed geometry evidence.</param>
        // <param name="refusal">Marker text assigned without validation by this helper.</param>
        BlenderPackageRequest Marked(ModelFidelityReport fidelity, BlendNativeHierarchyLayout? nativeLayout,
            BlendNativeHierarchyResult? hierarchy, BlendNativeSceneGeometryResult? geometry, string refusal)
        {
            return new BlenderPackageRequest(plan.Document, plan.Options, fidelity, recipe.ImagePacking,
                recipe.BindProjections, displays,
                recipe.GrannySrtPreparation, nativeLayout, null, hierarchy, geometry)
            {
                UnverifiedRefusal = refusal
            };
        }

        var unmarked = Unmarked(report, layout, null, null);
        Assert.Null(unmarked.UnverifiedRefusal);
        var refused = Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(unmarked, token));
        Assert.Contains("raw Granny 2 SRT", refused.Message, StringComparison.Ordinal);

        var marked = Marked(report, layout, null, null, Refusal);
        Assert.Equal(Refusal, marked.UnverifiedRefusal);
        var manifest = BlenderPackageWriter.BuildManifest(marked, token);
        Assert.Equal(BlenderPackageManifest.NativeHierarchyLayoutPackageVersion, manifest.PackageVersion);
        Assert.Equal(2,
            Assert.IsAssignableFrom<IReadOnlyList<BlenderPackageAnimationManifest>>(manifest.Animations).Count);
        Assert.Equal(report.Rows.Count, manifest.Fidelity.Count);
        Assert.DoesNotContain(manifest.Fidelity, static row => row.Pending);
        Assert.DoesNotContain(manifest.Fidelity, static row =>
            row.Outcome == nameof(ModelFidelityOutcome.Approximated) &&
            (row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal) ||
             row.FeatureId == "transform/world-composition"));

        // Each refused marker sits on a request that is itself valid without the marker.
        Assert.Null(Unmarked(report, null, null, null).NativeHierarchyLayout);
        Assert.Throws<ArgumentException>(() => Marked(report, null, null, null, Refusal));
        Assert.Throws<ArgumentException>(() => Marked(report, layout, null, null, " "));
        var completed = BlendNativeWriterPreparation.PrepareWithoutNativeProcess(plan, token);
        var resolved = BlendAdmission.Resolve(plan, completed, token);
        var hierarchy = Assert.IsType<BlendNativeHierarchyResult>(completed.NativeHierarchyResult);
        var geometry = Assert.IsType<BlendNativeSceneGeometryResult>(completed.NativeGeometryResult);
        Assert.Same(geometry, Unmarked(resolved, layout, hierarchy, geometry).NativeGeometryResult);
        Assert.Throws<ArgumentException>(() => Marked(resolved, layout, hierarchy, geometry, Refusal));
        Assert.Same(hierarchy, Unmarked(resolved, layout, hierarchy, null).NativeHierarchyResult);
        Assert.Throws<ArgumentException>(() => Marked(resolved, layout, hierarchy, null, Refusal));
    }

    /// <summary>
    ///     With the seam set, a native write publishes the product output: the writer no longer runs the native
    ///     proof, so it never consults the seam. No reason, no unverified row, the same sampled report and a
    ///     byte-identical package to a write without the seam.
    /// </summary>
    [Fact]
    public async Task UnverifiedSeamIsInertWhenTheNativeProofPasses()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var wrapper = Wrapper(tree);
        var (seamResult, seamPackage) =
            await WriteAsync(tree, new BlendUnverifiedDiagnostic(wrapper), "seam.blend", token);
        var (productResult, productPackage) = await WriteAsync(tree, null, "product.blend", token);

        Assert.Equal(ModelItemOutcome.Converted, seamResult.Outcome);
        Assert.Null(seamResult.Reason);
        Assert.Null(productResult.Reason);
        Assert.DoesNotContain(seamResult.Fidelity.Rows, static row => row.IsPending ||
                                                                      row.ReasonCode == BlendUnverifiedDiagnosticWriter
                                                                          .ReasonCode ||
                                                                      row.Description.Contains(
                                                                          BlendUnverifiedDiagnosticWriter.Label,
                                                                          StringComparison.Ordinal));
        Assert.Contains(seamResult.Fidelity.Rows, static row => row.FeatureId == "geometry/native-position" &&
                                                                row.Outcome == ModelFidelityOutcome.Approximated &&
                                                                row.Bounds is { IsWithinLimit: true });
        Assert.Equal(productResult.Fidelity.Rows.Count, seamResult.Fidelity.Rows.Count);
        for (var index = 0; index < productResult.Fidelity.Rows.Count; index++)
        {
            var expected = productResult.Fidelity.Rows[index];
            var actual = seamResult.Fidelity.Rows[index];
            Assert.Equal(expected.Target, actual.Target);
            Assert.Equal(expected.FeatureId, actual.FeatureId);
            Assert.Equal(expected.Outcome, actual.Outcome);
            Assert.Equal(expected.ReasonCode, actual.ReasonCode);
            Assert.Equal(expected.Description, actual.Description);
            AssertSameBounds(expected.Bounds, actual.Bounds);
        }

        Assert.Equal(Convert.ToHexString(SHA256.HashData(productPackage)),
            Convert.ToHexString(SHA256.HashData(seamPackage)));
    }

    /// <summary>
    ///     The seam data requires an existing fully qualified wrapper and is constructible by reflection; the diagnostic
    ///     preparation carries exactly one outcome, refuses ordinary plans and returns the product recipe when the proof
    ///     passes.
    /// </summary>
    [Fact]
    public async Task SeamDataAndPreparationRefuseInconsistentInputs()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        Assert.Throws<ArgumentException>(() => new BlendUnverifiedDiagnostic("unverified_import.py"));
        Assert.Throws<ArgumentException>(() => new BlendUnverifiedDiagnostic(Path.Combine(tree.Root, "missing.py")));
        var wrapper = Wrapper(tree);
        Assert.Equal(wrapper, new BlendUnverifiedDiagnostic(wrapper).ImporterWrapperPath);
        var created = Activator.CreateInstance(typeof(BlendUnverifiedDiagnostic), wrapper);
        Assert.Equal(wrapper, Assert.IsType<BlendUnverifiedDiagnostic>(created).ImporterWrapperPath);

        var writer = BlendTestWriter.Create(tree);
        var ordinary = Assert.IsType<BlendWritePlan>(writer.Plan(BlendTestDocuments.Single(),
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestWriter.Options(), token));
        Assert.Null(ordinary.NativeLayout);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            BlendNativeWriterPreparation.PrepareForDiagnosticAsync(ordinary, BlendInverseProfile.Admitted, token));

        var plan = Assert.IsType<BlendWritePlan>(writer.Plan(Source(), LocatedEnvironment(tree),
            BlendTestWriter.Options(), token));
        var layout = Assert.IsType<BlendNativeHierarchyLayout>(plan.NativeLayout);
        var refusal = new NotSupportedException(Refusal);
        Assert.Throws<ArgumentException>(() =>
            new BlendNativeWriterPreparation.DiagnosticPreparation(null, layout, null, null));
        var attempt =
            await BlendNativeWriterPreparation.PrepareForDiagnosticAsync(plan, BlendInverseProfile.Admitted, token);
        Assert.Null(attempt.Refusal);
        Assert.Same(layout, attempt.Layout);
        Assert.Null(attempt.Bindings);
        var recipe = Assert.IsType<BlendRecipe>(attempt.Recipe);
        Assert.NotNull(recipe.NativeGeometryResult);
        Assert.Same(layout, recipe.NativeHierarchyLayout);
        Assert.Throws<ArgumentException>(() =>
            new BlendNativeWriterPreparation.DiagnosticPreparation(recipe, layout, null, refusal));
        await Assert.ThrowsAsync<ArgumentException>(() => BlendUnverifiedDiagnosticWriter.WriteAsync(plan,
            new ModelWriteRequest(plan, Path.Combine(tree.OutputDirectory, "passing.blend")), attempt,
            new BlendUnverifiedDiagnostic(wrapper), null, token));
        Assert.Empty(Directory.EnumerateFiles(tree.OutputDirectory));
    }

    /// <summary>Checks the serialized rows, raw rest layout and retained native clip keys of the labelled package.</summary>
    private static void AssertLabelledPackage(BlendTestPackage package, BlendWritePlan plan, CancellationToken token)
    {
        var root = package.Root;
        Assert.Equal(BlenderPackageManifest.NativeHierarchyLayoutPackageVersion,
            root.GetProperty("packageVersion").GetInt32());
        Assert.True(root.GetProperty("nodes")[0].GetProperty("directMatrix").GetBoolean());
        Assert.Equal(2, root.GetProperty("animationCount").GetInt32());
        var animations = root.GetProperty("animations");
        Assert.Equal(2, animations.GetArrayLength());
        Assert.Empty(animations[1].GetProperty("channels").EnumerateArray());
        var channel = Assert.Single(animations[0].GetProperty("channels").EnumerateArray());
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(plan.Document.Animations[0]));
        var candidate = plan.Recipe.GrannySrtPreparation.GetGranny2(curve, token);
        Assert.Equal(candidate.Destination.Times,
            package.Floats(channel.GetProperty("times").GetProperty("path").GetString()!));
        Assert.Equal(candidate.Destination.Values,
            package.Floats(channel.GetProperty("values").GetProperty("path").GetString()!));

        var rows = root.GetProperty("fidelity");
        Assert.Equal(plan.Fidelity.Rows.Count, rows.GetArrayLength());
        for (var index = 0; index < plan.Fidelity.Rows.Count; index++)
        {
            var planned = plan.Fidelity.Rows[index];
            var row = rows[index];
            Assert.Equal(planned.FeatureId, row.GetProperty("featureId").GetString());
            Assert.Equal(planned.Target.Kind.ToString(), row.GetProperty("target").GetProperty("kind").GetString());
            Assert.False(row.GetProperty("pending").GetBoolean());
            var feature = planned.FeatureId;
            if (feature.StartsWith("geometry/native-", StringComparison.Ordinal) ||
                feature == "transform/world-composition")
            {
                Assert.NotEqual(nameof(ModelFidelityOutcome.Approximated), row.GetProperty("outcome").GetString());
            }

            if (planned.IsPending)
            {
                Assert.Equal(nameof(ModelFidelityOutcome.Degraded), row.GetProperty("outcome").GetString());
                Assert.Equal(BlendUnverifiedDiagnosticWriter.ReasonCode, row.GetProperty("reasonCode").GetString());
                Assert.Equal(UnverifiedDescription, row.GetProperty("description").GetString());
                Assert.False(row.TryGetProperty("observedError", out _));
                if (feature == "geometry/native-position")
                {
                    AssertPackagedLimit(row, "position", "m",
                        BlendFidelityBounds.PositionMaximumMeters * plan.Options.Scale);
                }
                else if (feature == "geometry/native-normal")
                {
                    AssertPackagedLimit(row, "angle", "deg", BlendFidelityBounds.AngleMaximumDegrees);
                }
                else
                {
                    Assert.False(row.TryGetProperty("boundsDomain", out _));
                    Assert.False(row.TryGetProperty("maximumError", out _));
                }

                continue;
            }

            Assert.Equal(planned.Outcome!.Value.ToString(), row.GetProperty("outcome").GetString());
            Assert.Equal(planned.ReasonCode, row.GetProperty("reasonCode").GetString());
            Assert.Equal(planned.Description + Suffix, row.GetProperty("description").GetString());
            if (planned.Bounds is { } bounds)
            {
                Assert.Equal(BitConverter.DoubleToInt64Bits(bounds.MaximumError),
                    BitConverter.DoubleToInt64Bits(row.GetProperty("maximumError").GetDouble()));
                if (bounds.ObservedError is { } observed)
                {
                    Assert.Equal(BitConverter.DoubleToInt64Bits(observed),
                        BitConverter.DoubleToInt64Bits(row.GetProperty("observedError").GetDouble()));
                }
                else
                {
                    Assert.False(row.TryGetProperty("observedError", out _));
                }
            }
        }

        Assert.Contains(rows.EnumerateArray(), static row => row.GetProperty("featureId").GetString() == "clip");
        Assert.Contains(rows.EnumerateArray(),
            static row => row.GetProperty("featureId").GetString() == "transform/world-composition");
    }

    /// <summary>Checks a relabelled geometry row's unchanged fixed limit, serialized without an observation.</summary>
    private static void AssertPackagedLimit(JsonElement row, string domain, string unit, double maximum)
    {
        Assert.Equal(domain, row.GetProperty("boundsDomain").GetString());
        Assert.Equal(unit, row.GetProperty("boundsUnit").GetString());
        Assert.Equal(BitConverter.DoubleToInt64Bits(maximum),
            BitConverter.DoubleToInt64Bits(row.GetProperty("maximumError").GetDouble()));
    }

    /// <summary>Checks the committed report against the plan: identical identities, unverified native rows, labelled others.</summary>
    private static void AssertLabelledReport(BlendWritePlan plan, ModelFidelityReport report)
    {
        Assert.Equal(0, report.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Count, report.Rows.Count);
        for (var index = 0; index < report.Rows.Count; index++)
        {
            var planned = plan.Fidelity.Rows[index];
            var row = report.Rows[index];
            Assert.Equal(planned.Target, row.Target);
            Assert.Equal(planned.FeatureId, row.FeatureId);
            Assert.Contains(Refusal, row.Description, StringComparison.Ordinal);
            if (!planned.IsPending)
            {
                Assert.Equal(planned.Outcome, row.Outcome);
                Assert.Equal(planned.ReasonCode, row.ReasonCode);
                Assert.Equal(planned.Description + Suffix, row.Description);
                Assert.Same(planned.Bounds, row.Bounds);
                continue;
            }

            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Equal(BlendUnverifiedDiagnosticWriter.ReasonCode, row.ReasonCode);
            Assert.Equal(UnverifiedDescription, row.Description);
            Assert.False(row.Bounds?.IsWithinLimit == true);
            Assert.Null(row.Bounds?.ObservedError);
            var expected = row.FeatureId switch
            {
                "geometry/native-position" => BlendFidelityBounds.Position(plan.Options.Scale),
                "geometry/native-normal" => BlendFidelityBounds.Angle(),
                _ => null
            };
            AssertSameBounds(expected, row.Bounds);
        }

        Assert.DoesNotContain(report.Rows, static row => row.ReasonCode == BlendUnverifiedDiagnosticWriter.ReasonCode &&
                                                         row.Outcome == ModelFidelityOutcome.Approximated);
    }

    /// <summary>Compares exact bound bits, including an absent observation.</summary>
    private static void AssertSameBounds(ModelFidelityBounds? expected, ModelFidelityBounds? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.Domain, actual.Domain);
        Assert.Equal(expected.Unit, actual.Unit);
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.MaximumError),
            BitConverter.DoubleToInt64Bits(actual.MaximumError));
        Assert.Equal(expected.ObservedError.HasValue, actual.ObservedError.HasValue);
        if (expected.ObservedError is { } observed)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(observed),
                BitConverter.DoubleToInt64Bits(actual.ObservedError!.Value));
        }
    }

    /// <summary>
    ///     Writes the fixture through the public writer with an optional seam, capturing the exact package bytes; the
    ///     saved-file sampling is stubbed with a measurement in which every clip matches its source.
    /// </summary>
    private static async Task<(ModelWriteResult Result, byte[] Package)> WriteAsync(BlendTestTree tree,
        BlendUnverifiedDiagnostic? diagnostic, string name, CancellationToken token)
    {
        byte[]? package = null;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            UnverifiedDiagnostic = diagnostic,
            RunOverride = (_, packagePath, staged, _) =>
            {
                package = File.ReadAllBytes(packagePath);
                File.WriteAllBytes(staged, BlendBytes);
                return Task.FromResult(new BlenderRunResult("", "", null));
            },
            SampleOverride = BlendSavedPoseStub.Matching
        };
        var plan = writer.Plan(Source(), LocatedEnvironment(tree), BlendTestWriter.Options(), token);
        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(tree.OutputDirectory, name)), token);
        return (result, Assert.IsType<byte[]>(package));
    }

    /// <summary>Creates the inert wrapper file the seam data requires; the stubbed process never reads it.</summary>
    private static string Wrapper(BlendTestTree tree)
    {
        Directory.CreateDirectory(tree.Root);
        var path = Path.Combine(tree.Root, "unverified_import.py");
        if (!File.Exists(path))
        {
            File.WriteAllText(path, "# Inert fixture; the offline tests replace Blender with a stub.\n");
        }

        return path;
    }

    /// <summary>Supplies qualified metadata for the inert executable consumed only by the writer's final-process seam.</summary>
    private static BlendWriterEnvironment LocatedEnvironment(BlendTestTree tree)
    {
        return new BlendWriterEnvironment(BlendWriterOptions.Parse(new Dictionary<string, string>()),
            new ExternalToolLocation(tree.CreateExecutable("native-runtime"), ExternalToolSource.Explicit,
                new ExternalToolVersionResult(new Version(5, 1, 1), ExternalToolVersionEvidence.FileVersionResource,
                    "fixture")));
    }

    /// <summary>
    ///     The unskinned raw native fixture of <see cref="BlendNativeWriterIntegrationTests" />: raw rest, a tiny exactly
    ///     representable native motion and a separate same-named absent-track clip. Its proof passes offline.
    /// </summary>
    private static ModelDocument Source()
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, Times, Positions), null,
            null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var node = new SceneNode("root", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), meshIndex: 0);
        return new ModelDocument("granny2", "raw native writer", [new SceneDefinition("scene", Root)], [node],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), Triangle)])],
            animations:
            [
                new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1),
                new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
