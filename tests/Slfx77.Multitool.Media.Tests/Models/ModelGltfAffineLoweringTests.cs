// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks static affine lowering through actual GLB publication and decoded hierarchy, skin and morph data.</summary>
public sealed class ModelGltfAffineLoweringTests : IDisposable, IProgress<ModelWriteProgress>
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-affine-").FullName;
    private readonly List<string> _phases = [];
    private CancellationTokenSource? _cancelAtStage;

    /// <summary>Deletes only this test's temporary output tree after checking its resolved root and owned name.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-glb-affine-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to remove a directory outside this affine test's ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>Records synchronous writer phases and cancels only at the publication boundary requested by the test.</summary>
    /// <param name="value">The current invariant writer phase.</param>
    void IProgress<ModelWriteProgress>.Report(ModelWriteProgress value)
    {
        _phases.Add(value.Phase);
        if (value.Phase == "stage")
        {
            _cancelAtStage?.Cancel();
        }
    }

    /// <summary>
    ///     Actual validator-rejected matrices are lowered, measured and serialized as two TRS nodes without source
    ///     changes.
    /// </summary>
    /// <param name="probeIndex">The node in the independently validated PSP matrix probe.</param>
    [Theory]
    [InlineData(21)]
    [InlineData(22)]
    [InlineData(226)]
    [InlineData(464)]
    [InlineData(465)]
    public async Task ValidatorRejectedMatricesUseMeasuredTrsHelpers(int probeIndex)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = ModelGltfMatrixAdmissionTests.PspMatrix(probeIndex);
        var source = Document([new SceneNode("PSP", matrix, meshIndex: 0)], [Triangle()]);
        // Direct graph construction consumes legacy-interpreted coordinates; the writer below converts the declared source.
        var legacy = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            source.Meshes, source.Materials);
        var refusal = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(legacy, GltfExportIntent.Interchange, token));
        Assert.Contains("authored local matrix", refusal.Message, StringComparison.Ordinal);
        var viewer = SceneGltfBuilder.Build(legacy, GltfExportIntent.Viewer, token).Model;
        Assert.Equal(Matrix4x4.Identity, viewer.LogicalNodes[0].LocalMatrix);
        Assert.NotNull(viewer.Extras!["multitoolNodeMatrices"]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var recipe = Assert.Single(plan.AffineNodes);
        Assert.Equal(0, recipe.Key);
        Assert.InRange(recipe.Value.RelativeElementError, 0, ModelGltfAffineLowering.MaximumRelativeError);
        var output = Path.Combine(_directory, "psp-" + probeIndex + ".glb");

        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
        var graph = ModelRoot.Load(output);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        AssertMeasured(plan.Fidelity, result.Fidelity, options.Scale);
        AssertCarriers(source, plan, graph);
        AssertWorldVertices(source.Meshes[0], matrix, graph.LogicalNodes[0], 0.0005);
        Assert.Equal(matrix, source.Nodes[0].LocalTransform);
        Assert.Null(source.Nodes[0].LocalTrs);
    }

    /// <summary>The new admission path cannot bypass the existing static position budget on large source geometry.</summary>
    [Fact]
    public async Task ValidatorRejectedMatrixStillRequiresTheExistingPositionBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = ModelGltfMatrixAdmissionTests.PspMatrix(21);
        var source = Document([new SceneNode("large PSP", matrix, meshIndex: 0)],
            [Triangle(largeCoordinates: true)]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Single(plan.AffineNodes);
        var output = Path.Combine(_directory, "previous-large-psp.glb");
        byte[] previous = [2, 4, 8, 16];
        await File.WriteAllBytesAsync(output, previous, token);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output), token));

        Assert.Equal(previous, await File.ReadAllBytesAsync(output, token));
        Assert.Equal(output, Assert.Single(Directory.GetFiles(_directory, "*", SearchOption.AllDirectories)));
    }

    /// <summary>
    ///     Nested reflected shear keeps indexed instances and scene roots while recording original matrices and measured
    ///     bounds.
    /// </summary>
    [Fact]
    public async Task NestedReflectedInstancesRetainSceneMembershipAndMatrixEvidence()
    {
        var first = Shear();
        var reflected = Matrix4x4.CreateScale(-1, 2, 0.75f) * Shear();
        SceneNode[] nodes =
        [
            new("same", first, [1]),
            new("same", reflected, [2], 0),
            new("same", new SceneTrs(new Vector3(1, -2, 3), Quaternion.Identity, Vector3.One), meshIndex: 0),
            new("same", new SceneTrs(new Vector3(-3, 4, 2), Quaternion.Identity, Vector3.One), meshIndex: 0)
        ];
        var source = Document(nodes, [Triangle()],
            [new SceneDefinition("both", [0, 3]), new SceneDefinition("shared root", [0])], metersPerUnit: 0.01);
        var originalMatrices = source.Nodes.Select(node => node.LocalTransform).ToArray();
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(scale: 2, overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options,
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Equal(2, plan.AffineNodes.Count);
        Assert.Equal(4, plan.AffineNodes[0].HelperNodeIndex);
        Assert.Equal(5, plan.AffineNodes[1].HelperNodeIndex);
        Assert.Null(PositionRow(plan.Fidelity).Outcome);
        Assert.Null(PositionRow(plan.Fidelity).Bounds!.ObservedError);
        foreach (var index in plan.AffineNodes.Keys)
        {
            var row = Assert.Single(plan.Fidelity.Rows,
                row => row.Target == new SceneElementRef(SceneElementKind.Node, index) &&
                       row.FeatureId == "transform/matrix");
            Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
            Assert.True(row.Bounds!.IsWithinLimit);
        }

        var resolved = ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "nested.GLB");
        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        var graph = ModelRoot.Load(output);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(resolved.Rows, result.Fidelity.Rows);
        AssertMeasured(plan.Fidelity, result.Fidelity, options.Scale);
        Assert.Equal(8, graph.LogicalNodes.Count);
        Assert.Single(graph.LogicalMeshes);
        foreach (var index in new[] { 1, 2, 3 })
        {
            Assert.Same(graph.LogicalMeshes[0], graph.LogicalNodes[index].Mesh);
        }

        Assert.Same(graph.LogicalNodes[4], graph.LogicalNodes[0].VisualParent);
        Assert.Same(graph.LogicalNodes[0], graph.LogicalNodes[5].VisualParent);
        Assert.Same(graph.LogicalNodes[5], graph.LogicalNodes[1].VisualParent);
        Assert.Same(graph.LogicalNodes[1], graph.LogicalNodes[2].VisualParent);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        int[] firstRoots = [6, 7], secondRoots = [6];
        Assert.Equal(firstRoots, Integers(json["scenes"]![0]!["nodes"]!));
        Assert.Equal(secondRoots, Integers(json["scenes"]![1]!["nodes"]!));
        Assert.Equal(4, Assert.Single(graph.LogicalNodes[6].VisualChildren).LogicalIndex);
        Assert.Equal(3, Assert.Single(graph.LogicalNodes[7].VisualChildren).LogicalIndex);
        var outputScale = Matrix4x4.CreateScale(0.02f);
        AssertWorldVertices(source.Meshes[0], reflected * first * outputScale, graph.LogicalNodes[1], 0.001);
        AssertWorldVertices(source.Meshes[0], nodes[2].LocalTransform * reflected * first * outputScale,
            graph.LogicalNodes[2], 0.001);
        AssertWorldVertices(source.Meshes[0], nodes[3].LocalTransform * outputScale, graph.LogicalNodes[3], 0.001);
        Assert.True(graph.LogicalNodes[1].WorldMatrix.GetDeterminant() < 0);
        AssertCarriers(source, plan, graph);
        Assert.Equal(originalMatrices, source.Nodes.Select(node => node.LocalTransform));
        Assert.Null(source.Nodes[0].LocalTrs);
        Assert.Null(source.Nodes[1].LocalTrs);
        Assert.Equal(4, source.Nodes.Count);
        Assert.Null(PositionRow(plan.Fidelity).Outcome);
    }

    /// <summary>
    ///     Joint and skeleton identities survive factoring, all authored inverse binds remain exact, and rigid children
    ///     retain mesh ancestry.
    /// </summary>
    [Fact]
    public async Task ShearedSkinRootsPreservePalettesWeightedWorldPositionsAndRigidChildren()
    {
        var meshTransform = Shear();
        meshTransform.M41 = 1000;
        var jointTransform = Matrix4x4.CreateScale(-1, 1.5f, 1) * Shear();
        SceneNode[] nodes =
        [
            new("same", meshTransform, [3], 0, skinIndex: 0),
            new("same", jointTransform, [2]) { Role = SceneNodeRole.Joint },
            new("same", new SceneTrs(new Vector3(2, 1, -3), Quaternion.Identity, Vector3.One))
                { Role = SceneNodeRole.Joint },
            new("same", new SceneTrs(new Vector3(0, 2, 0), Quaternion.Identity, Vector3.One), meshIndex: 1)
        ];
        var influences = new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1], [0.25f, 0.75f, 0.25f, 0.75f, 0.25f, 0.75f]);
        Matrix4x4[] binds = [Matrix4x4.CreateTranslation(-0.25f, 0.5f, 1), Matrix4x4.CreateScale(0.75f, 1, 1.25f)];
        var source = Document(nodes, [Triangle(influences), Triangle()],
            [new SceneDefinition("scene", [0, 1])], [new SceneSkin("same", [2, 1], binds, 1)]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options,
            TestContext.Current.CancellationToken));
        var output = Path.Combine(_directory, "skin.glb");

        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        var graph = ModelRoot.Load(output);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        AssertMeasured(plan.Fidelity, result.Fidelity, options.Scale);
        var skin = Assert.Single(graph.LogicalSkins);
        int[] palette = [2, 1];
        Assert.Equal(palette, skin.Joints.Select(joint => joint.LogicalIndex));
        Assert.Equal(binds, skin.InverseBindMatrices);
        Assert.Same(graph.LogicalNodes[1], skin.Skeleton);
        Assert.Same(skin, graph.LogicalNodes[0].Skin);
        Assert.Same(graph.LogicalNodes[0], graph.LogicalNodes[3].VisualParent);
        var primitive = graph.LogicalNodes[0].Mesh!.Primitives[0];
        var positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        var joints = primitive.GetVertexAccessor("JOINTS_0").AsVector4Array();
        var weights = primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array();
        for (var vertex = 0; vertex < positions.Count; vertex++)
        {
            Assert.Equal(new Vector4(0, 1, 0, 0), joints[vertex]);
            Assert.Equal(new Vector4(0.25f, 0.75f, 0, 0), weights[vertex]);
            var position = source.Meshes[0].Primitives[0].Vertices[vertex].Position;
            var expected = Vector3.Transform(position, binds[0] * nodes[2].LocalTransform * jointTransform) * 0.25f +
                           Vector3.Transform(position, binds[1] * jointTransform) * 0.75f;
            var actual = Vector3.Zero;
            for (var lane = 0; lane < 2; lane++)
            {
                var joint = (int)joints[vertex][lane];
                actual += Vector3.Transform(positions[vertex], skin.InverseBindMatrices[joint] *
                                                               skin.Joints[joint].WorldMatrix) * weights[vertex][lane];
            }

            AssertPosition(expected, actual, 0.0005);
        }

        AssertWorldVertices(source.Meshes[1], nodes[3].LocalTransform * meshTransform, graph.LogicalNodes[3], 0.0005);
        AssertCarriers(source, plan, graph);
        Assert.Equal(binds, source.Skins[0].InverseBindMatrices);
        Assert.Equal(meshTransform, source.Nodes[0].LocalTransform);
    }

    /// <summary>
    ///     Default morph displacement is measured and standard weight channels continue targeting the original mesh
    ///     instance.
    /// </summary>
    [Fact]
    public async Task MorphDefaultsAndChannelsStayOnTheOriginalNode()
    {
        var delta = new Vector3(0.2f, -0.3f, 0.7f);
        var target = new SceneMorphTarget("idle", [delta, delta, delta]);
        var mesh = Triangle(targets: [target], defaults: [0.25f]);
        var track = new SceneMorphTrack(0, 1, [0, 1], [0.1f, 0.8f]);
        var source = Document([new SceneNode("actor", Shear(), meshIndex: 0, morphWeights: [0.6f])], [mesh],
            animations: [new SceneAnimation("expression", [track])]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options,
            TestContext.Current.CancellationToken));
        var output = Path.Combine(_directory, "morph.glb");

        var result =
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
        var graph = ModelRoot.Load(output);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        AssertMeasured(plan.Fidelity, result.Fidelity, options.Scale);
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        Assert.Equal(0.25f, Assert.Single(json["meshes"]![0]!["weights"]!.AsArray())!.GetValue<float>());
        Assert.Equal(0.6f, Assert.Single(json["nodes"]![0]!["weights"]!.AsArray())!.GetValue<float>());
        var primitive = graph.LogicalMeshes[0].Primitives[0];
        Assert.Equal(target.PositionDeltas, primitive.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array());
        var animation = Assert.Single(graph.LogicalAnimations);
        var channel = animation.FindMorphChannel(graph.LogicalNodes[0]);
        Assert.NotNull(channel);
        var keys = channel.GetMorphSampler().GetLinearKeys().ToArray();
        Assert.Equal(track.Times, keys.Select(key => key.Key));
        Assert.Equal(track.Weights, keys.SelectMany(key => key.Value));
        Assert.Null(animation.FindMorphChannel(graph.LogicalNodes[plan.AffineNodes[0].HelperNodeIndex]));
        var positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        var deltas = primitive.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array();
        for (var vertex = 0; vertex < positions.Count; vertex++)
        {
            AssertPosition(Vector3.Transform(mesh.Primitives[0].Vertices[vertex].Position + delta * 0.6f, Shear()),
                Vector3.Transform(positions[vertex] + deltas[vertex] * 0.6f, graph.LogicalNodes[0].WorldMatrix),
                0.0005);
        }

        Assert.Equal(0, source.Animations[0].MorphTracks[0].NodeIndex);
        AssertCarriers(source, plan, graph);
    }

    /// <summary>
    ///     Unsupported singular matrices and full matrix animation leave a previous output untouched rather than
    ///     publishing partial geometry.
    /// </summary>
    /// <param name="matrixAnimation">Selects unsupported animated matrices instead of a singular static transform.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnsupportedTransformsPreserveThePreviousOutput(bool matrixAnimation)
    {
        var matrix = Shear();
        if (!matrixAnimation)
        {
            matrix.M11 = 0;
            matrix.M12 = 0;
            matrix.M13 = 0;
        }

        var animations = matrixAnimation
            ? new[]
            {
                new SceneAnimation("matrix", [], matrixTracks:
                [
                    new SceneMatrixTrack(0, [0, 1], [matrix, matrix * Matrix4x4.CreateTranslation(1, 0, 0)],
                        SceneMatrixInterpolation.LinearClamped)
                ])
            }
            : [];
        var source = Document([new SceneNode("mesh", matrix, meshIndex: 0)], [Triangle()], animations: animations);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options,
            TestContext.Current.CancellationToken));
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == (matrixAnimation
            ? "animation.extension-unsupported"
            : "transform.affine-factorization-unsupported"));
        var output = Path.Combine(_directory, "previous.glb");
        byte[] previous = [7, 19, 31, 43];
        await File.WriteAllBytesAsync(output, previous, TestContext.Current.CancellationToken);

        Assert.Throws<NotSupportedException>(() =>
            ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken));

        Assert.Equal(previous, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal(output, Assert.Single(Directory.GetFiles(_directory, "*", SearchOption.AllDirectories)));
        Assert.Equal(matrix, source.Nodes[0].LocalTransform);
    }

    /// <summary>
    ///     A small mesh with very large coordinates exposes accumulated float32 error and cannot pass with only a local
    ///     matrix bound.
    /// </summary>
    [Fact]
    public async Task ExcessiveStaticPositionErrorFailsResolutionAndPreservesOutput()
    {
        var source = Document([new SceneNode("large", Shear(), meshIndex: 0)], [Triangle(largeCoordinates: true)]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options,
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.True(plan.AffineNodes[0].MaximumElementError > 0);
        var output = Path.Combine(_directory, "previous.glb");
        byte[] previous = [2, 4, 6, 8];
        await File.WriteAllBytesAsync(output, previous, TestContext.Current.CancellationToken);

        var resolutionError = Assert.Throws<InvalidDataException>(() =>
            ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken));
        Assert.Contains("static output-position budget", resolutionError.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken));

        Assert.Null(PositionRow(plan.Fidelity).Outcome);
        Assert.Null(PositionRow(plan.Fidelity).Bounds!.ObservedError);
        Assert.Equal(previous, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal(output, Assert.Single(Directory.GetFiles(_directory, "*", SearchOption.AllDirectories)));
    }

    /// <summary>
    ///     Cancellation before work creates no destination and cancellation after lowering preserves an existing output
    ///     and reusable plan.
    /// </summary>
    [Fact]
    public async Task CanceledResolutionAndPublicationPreserveSourceAndDestination()
    {
        var source = Document([new SceneNode("mesh", Shear(), meshIndex: 0)], [Triangle()]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => writer.Plan(source, environment, options, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGlbWriter.ResolvePlan(plan, environment, canceled.Token));
        var untouched = Path.Combine(_directory, "uncreated", "canceled.glb");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, untouched), canceled.Token));
        Assert.False(Directory.Exists(Path.GetDirectoryName(untouched)));
        var output = Path.Combine(_directory, "previous.glb");
        byte[] previous = [1, 3, 5, 7];
        await File.WriteAllBytesAsync(output, previous, TestContext.Current.CancellationToken);
        using var atStage = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _cancelAtStage = atStage;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, output, this), atStage.Token));

        string[] expectedPhases = ["lower", "stage"];
        Assert.Equal(expectedPhases, _phases);
        Assert.Equal(previous, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal(output, Assert.Single(Directory.GetFiles(_directory, "*", SearchOption.AllDirectories)));
        Assert.Equal(Shear(), source.Nodes[0].LocalTransform);
        AssertMeasured(plan.Fidelity,
            ModelGlbWriter.ResolvePlan(plan, environment, TestContext.Current.CancellationToken), options.Scale);
    }

    /// <summary>Creates one immutable, declared-coordinate document without image payloads or external prerequisites.</summary>
    /// <param name="nodes">The indexed source hierarchy.</param>
    /// <param name="meshes">Shared three-vertex mesh definitions.</param>
    /// <param name="scenes">Optional exact scene roots; omitted means only node zero is a root.</param>
    /// <param name="skins">Optional complete source palettes.</param>
    /// <param name="animations">Optional standard or explicitly unsupported test clips.</param>
    /// <param name="metersPerUnit">Authored physical scale applied once by the writer.</param>
    /// <returns>An owned source with deterministic provenance and an ordinary unlit material.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneMesh> meshes,
        IEnumerable<SceneDefinition>? scenes = null, IEnumerable<SceneSkin>? skins = null,
        IEnumerable<SceneAnimation>? animations = null, double metersPerUnit = 1)
    {
        return new ModelDocument("fixture", "affine", scenes ?? [new SceneDefinition("scene", [0])], nodes, meshes,
                [new SceneMaterial("unlit", Vector4.One)], animations: animations, skins: skins,
                units: new SceneUnits(metersPerUnit, SceneValueProvenance.Authored),
                sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored))
            { SourceProvenance = new SceneSourceProvenance("models/affine.fixture", new string('a', 64)) };
    }

    /// <summary>
    ///     Builds a bounded triangle with optional influences, morph targets, or large coordinates without increasing
    ///     allocation size.
    /// </summary>
    /// <param name="influences">Optional complete two-joint vertex influences.</param>
    /// <param name="targets">Optional relative morph targets.</param>
    /// <param name="defaults">Optional mesh default weights.</param>
    /// <param name="largeCoordinates">Uses independent large axis positions to reveal matrix rounding.</param>
    /// <returns>One reusable mesh with exact original vertex and index order.</returns>
    private static SceneMesh Triangle(SceneSkinInfluences? influences = null,
        IEnumerable<SceneMorphTarget>? targets = null,
        IEnumerable<float>? defaults = null, bool largeCoordinates = false)
    {
        Vector3[] positions = largeCoordinates
            ? [new Vector3(1e10f, 0, 0), new Vector3(0, 1e10f, 0), new Vector3(0, 0, 1e10f)]
            : [Vector3.Zero, Vector3.UnitX, Vector3.UnitY];
        var vertices =
            positions.Select(position => new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero));
        return new SceneMesh("triangle", [
            new ScenePrimitive("triangle", vertices, [0, 1, 2], 0,
                morphTargets: targets, skinInfluences: influences)
        ], morphWeights: defaults);
    }

    /// <summary>Returns a finite invertible affine matrix with multiple coupled shear axes and translation.</summary>
    /// <returns>A non-TRS matrix whose float32 two-TRS reconstruction requires measured rounding.</returns>
    private static Matrix4x4 Shear()
    {
        return new Matrix4x4(1, 0.35f, 0, 0, 0, 1, -0.2f, 0, 0.1f, 0, 1, 0, 2, -3, 4, 1);
    }

    /// <summary>Finds the unique document-level static position evidence without relying on report row order.</summary>
    /// <param name="report">The original or resolved fixed-key report.</param>
    /// <returns>The exact affine static-position row.</returns>
    private static ModelFidelityRow PositionRow(ModelFidelityReport report)
    {
        return Assert.Single(report.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Document) &&
                   row.FeatureId == "transform/static-world-positions");
    }

    /// <summary>Requires actual finite static evidence, preserved feature identities and an unchanged pending plan.</summary>
    /// <param name="planned">The metadata-only report retained by the request.</param>
    /// <param name="resolved">The report produced by actual lowering.</param>
    /// <param name="scale">The caller's output multiplier used in the admitted bound.</param>
    private static void AssertMeasured(ModelFidelityReport planned, ModelFidelityReport resolved, double scale)
    {
        Assert.Equal(planned.Rows.Select(row => (row.Target, row.FeatureId)),
            resolved.Rows.Select(row => (row.Target, row.FeatureId)));
        Assert.Null(PositionRow(planned).Outcome);
        Assert.Equal(0, resolved.PendingCount);
        var row = PositionRow(resolved);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("transform.affine-static-measured", row.ReasonCode);
        Assert.NotNull(row.Bounds);
        Assert.Equal("output-coordinate units", row.Bounds.Unit);
        Assert.Equal(0.0005 * scale, row.Bounds.MaximumError);
        Assert.True(row.Bounds.IsWithinLimit);
        Assert.True(double.IsFinite(row.Bounds.ObservedError!.Value));
    }

    /// <summary>Checks exact source matrix carriers against the serialized ordinary helper hierarchy.</summary>
    /// <param name="source">The unchanged source-node domain.</param>
    /// <param name="plan">The recorded deterministic helper mapping.</param>
    /// <param name="graph">The GLB parsed from its published file.</param>
    private static void AssertCarriers(ModelDocument source, ModelGlbPlan plan, ModelRoot graph)
    {
        var carrier = graph.Extras!["multitoolAffineTransforms"]!;
        var serializedNodes = JsonNode.Parse(graph.GetJsonPreview())!["nodes"]!;
        Assert.Equal(1, carrier["version"]!.GetValue<int>());
        var rows = carrier["nodes"]!.AsArray();
        Assert.Equal(plan.AffineNodes.Count, rows.Count);
        Assert.Equal(plan.AffineNodes.Keys.Order(), rows.Select(row => row!["sourceNode"]!.GetValue<int>()));
        foreach (var row in rows)
        {
            var sourceIndex = row!["sourceNode"]!.GetValue<int>();
            var recipe = plan.AffineNodes[sourceIndex];
            Assert.Equal(sourceIndex, row["outputNode"]!.GetValue<int>());
            Assert.Equal(recipe.HelperNodeIndex, row["helperNode"]!.GetValue<int>());
            Assert.Equal(Components(source.Nodes[sourceIndex].LocalTransform),
                row["matrix"]!.AsArray().Select(component => component!.GetValue<float>()));
            Assert.Equal(recipe.MaximumElementError, row["maximumElementError"]!.GetValue<double>());
            Assert.Equal(recipe.Child.ToMatrix(), graph.LogicalNodes[sourceIndex].LocalMatrix);
            Assert.Equal(recipe.Parent.ToMatrix(), graph.LogicalNodes[recipe.HelperNodeIndex].LocalMatrix);
            AssertStoredTrs(serializedNodes[sourceIndex]!, recipe.Child);
            AssertStoredTrs(serializedNodes[recipe.HelperNodeIndex]!, recipe.Parent);
            Assert.Same(graph.LogicalNodes[recipe.HelperNodeIndex], graph.LogicalNodes[sourceIndex].VisualParent);
            Assert.Null(graph.LogicalNodes[recipe.HelperNodeIndex].Mesh);
            Assert.Null(graph.LogicalNodes[recipe.HelperNodeIndex].Skin);
        }
    }

    /// <summary>Checks serialized float32 TRS coefficients, allowing only glTF's exact default-component omission.</summary>
    /// <param name="node">One parsed GLB node object.</param>
    /// <param name="expected">The exact recipe whose float32 matrix supplied the measured bound.</param>
    private static void AssertStoredTrs(JsonNode node, SceneTrs expected)
    {
        Assert.Null(node["matrix"]);
        if (node["translation"] is { } translation)
        {
            float[] values = [expected.Translation.X, expected.Translation.Y, expected.Translation.Z];
            Assert.Equal(values, translation.AsArray().Select(value => value!.GetValue<float>()));
        }
        else
        {
            Assert.Equal(Vector3.Zero, expected.Translation);
        }

        if (node["rotation"] is { } rotation)
        {
            float[] values = [expected.Rotation.X, expected.Rotation.Y, expected.Rotation.Z, expected.Rotation.W];
            Assert.Equal(values, rotation.AsArray().Select(value => value!.GetValue<float>()));
        }
        else
        {
            Assert.Equal(Quaternion.Identity, expected.Rotation);
        }

        if (node["scale"] is { } scale)
        {
            float[] values = [expected.Scale.X, expected.Scale.Y, expected.Scale.Z];
            Assert.Equal(values, scale.AsArray().Select(value => value!.GetValue<float>()));
        }
        else
        {
            Assert.Equal(Vector3.One, expected.Scale);
        }
    }

    /// <summary>Reads integer scene membership from the actual serialized JSON array.</summary>
    /// <param name="node">The array containing root indices.</param>
    /// <returns>Ordered decoded source-independent root indices.</returns>
    private static IEnumerable<int> Integers(JsonNode node)
    {
        return node.AsArray().Select(value => value!.GetValue<int>());
    }

    /// <summary>Lists a matrix's exact float32 row-major coefficients for provenance comparison.</summary>
    /// <param name="matrix">The original source matrix.</param>
    /// <returns>Sixteen coefficients in declared carrier order.</returns>
    private static float[] Components(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }

    /// <summary>Compares source positions and order with decoded GLB vertices under independently composed world matrices.</summary>
    /// <param name="source">The original rigid mesh.</param>
    /// <param name="expectedWorld">The independently composed original world including output scale.</param>
    /// <param name="node">The original-index output instance.</param>
    /// <param name="maximumError">The accepted output-coordinate position budget.</param>
    private static void AssertWorldVertices(SceneMesh source, Matrix4x4 expectedWorld, Node node, double maximumError)
    {
        var primitive = node.Mesh!.Primitives[0];
        var positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        Assert.Equal(source.Primitives[0].Vertices.Select(vertex => vertex.Position), positions);
        Assert.Equal(source.Primitives[0].Indices,
            primitive.GetIndexAccessor().AsIndicesArray().Select(index => checked((int)index)));
        for (var vertex = 0; vertex < positions.Count; vertex++)
        {
            AssertPosition(Vector3.Transform(source.Primitives[0].Vertices[vertex].Position, expectedWorld),
                Vector3.Transform(positions[vertex], node.WorldMatrix), maximumError);
        }
    }

    /// <summary>Checks Euclidean output position error without accepting nonfinite arithmetic.</summary>
    /// <param name="expected">The original independently evaluated position.</param>
    /// <param name="actual">The position evaluated from the reloaded GLB.</param>
    /// <param name="maximumError">The admitted bound in output-coordinate units.</param>
    private static void AssertPosition(Vector3 expected, Vector3 actual, double maximumError)
    {
        var error = Vector3.Distance(expected, actual);
        Assert.True(float.IsFinite(error));
        Assert.InRange(error, 0, maximumError);
    }
}
