// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks the model GLB writer's Stage 1 handling of linear-slot nodes through actual GLB publication: a target is
///     written as its stored translation and scale with the slot's polar rotation beside its unchanged channels and is
///     reported by the shared linear-rest rows, while an undriven slot keeps its exact matrix. Expected values never come
///     from the code under test, and every control names the reading it rejects.
/// </summary>
/// <remarks>
///     The synthetic slot is the S1 oracle slot: the unnormalized rotation formula of a non-unit quaternion (squared
///     amplitude about 0.99932), whose polar quaternion bits were computed once with 80-digit decimal arithmetic
///     (<c>SceneLinearRestFidelityTests</c> in Core.Tests). Its departure from orthonormality is about 1e-3, the shape
///     of the Oblivion slaughterfish pelvis.
/// </remarks>
public sealed class ModelGltfLinearRestTests : IDisposable
{
    private const string Prefix = "mt-glb-linear-rest-";
    private const double MetersPerUnit = 0.01;
    private const string HierarchyLimitation = "The GLB hierarchy proof does not certify linear-slot nodes.";
    private const string ScaleFeature = "animation/linear-rest-scale/1";
    private static readonly float[] KeyTimes = [0, 1];
    private static readonly float[] TurnKeys = [0, 0, 0, 1, 0.6f, 0, 0, 0.8f];

    /// <summary>The oracle slot's nine stored words, row-major.</summary>
    private static readonly uint[] SlotWords =
    [
        0x3e600000, 0x3f0d3263, 0xbf4de5ca,
        0xbf6d3263, 0x3ec00000, 0x3bb36740,
        0x3e9bcb94, 0x3f3e9932, 0x3f180000
    ];

    /// <summary>The oracle's written polar quaternion for <see cref="SlotWords" />, XYZW bits.</summary>
    private static readonly uint[] WrittenPolarWords = [0xbe7ffde9, 0x3ebffe6e, 0x3efffde9, 0x3f3d51ce];

    /// <summary>The oracle slot node's stored translation; its tiny negative x must survive writing bit for bit.</summary>
    private static readonly Vector3 SlotTranslation = new(-1.5e-6f, 14.5f, 11.25f);

    private readonly string _directory = Directory.CreateTempSubdirectory(Prefix).FullName;

    /// <summary>Deletes only this test's temporary output tree after checking its resolved root and owned name.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith(Prefix, StringComparison.Ordinal))
        {
            Assert.Fail("Refusing to remove a directory outside this test's ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>
    ///     A rotation-driven linear slot is written as TRS: the stored translation and unit scale bits with the oracle's
    ///     polar quaternion bits, no node matrix, and its rotation channel retained with the source key times. The source
    ///     document is unchanged. Controls: the node has no transform/matrix row and no static affine helper (rejects
    ///     "an animated slot is lowered like a static matrix"), and no scale or translation channel is invented for a
    ///     slot that is not reflected.
    /// </summary>
    [Fact]
    public async Task TargetIsWrittenAsItsWrittenComponentsBesideItsRotationChannel()
    {
        var token = TestContext.Current.CancellationToken;
        var source = PelvisDocument();
        SceneValidation.ValidateStructure(source, token);
        var (writer, environment, plan) = await PlanAsync(source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        int[] targets = [1];
        Assert.Equal(targets, plan.LinearRestTargets);
        Assert.Empty(plan.AffineNodes);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            static row => row.Target == NodeRef(1) && row.FeatureId == "transform/matrix");

        var output = Path.Combine(_directory, "pelvis.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        // The rigid rotation clip is now sampled in the saved file, so its saved-pose row is the one row the write
        // measures; every other row is written as resolved. This pinned the former skin-only selection.
        Assert.NotNull(ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(
            ModelGlbWriter.ResolvePlan(plan, environment, token), result.Fidelity));
        var graph = ModelRoot.Load(output);
        var expected = new SceneTrs(SlotTranslation, Rotation(WrittenPolarWords), Vector3.One);
        AssertStoredTrs(Nodes(graph)[1]!, expected);
        Assert.Equal(expected, SceneLinearRestFidelity.WrittenComponents(source.Nodes[1].LocalLinearTrs!.Value));
        var animation = Assert.Single(graph.LogicalAnimations);
        var rotation = animation.FindRotationChannel(graph.LogicalNodes[1]);
        Assert.NotNull(rotation);
        Assert.Equal(KeyTimes, rotation.GetRotationSampler().GetLinearKeys().Select(static key => key.Key));
        Assert.Null(animation.FindScaleChannel(graph.LogicalNodes[1]));
        Assert.Null(animation.FindTranslationChannel(graph.LogicalNodes[1]));
        Assert.Null(source.Nodes[1].LocalTrs);
        Assert.Equal(SlotWords, Words(source.Nodes[1].LocalLinearTrs!.Value.RotationSlot));
        Assert.Equal(SlotWords, Words(source.Nodes[1].LocalTransform));
    }

    /// <summary>
    ///     The writer's linear-rest rows are exactly the shared rows of
    ///     <see cref="SceneLinearRestFidelity.CreateRows" /> over the source measurement with the writer's rounded unit
    ///     factor, in plan and in the resolved report: an Approximated polar node row and an Approximated positions row.
    ///     Controls: the same rows without a unit factor differ in the document text (rejects "units are ignored"), and the
    ///     node row is not a transform/matrix row (rejects "the target keeps the affine report").
    /// </summary>
    [Fact]
    public async Task RowsEqualTheSharedMeasurementRows()
    {
        var token = TestContext.Current.CancellationToken;
        var source = PelvisDocument();
        var (_, environment, plan) = await PlanAsync(source);
        var measurement = SceneLinearRestFidelity.Measure(source, token);
        var factor = (double)(float)MetersPerUnit;

        var expected = SceneLinearRestFidelity.CreateRows(measurement, factor, token).ToArray();

        var planned = LinearRestRows(plan.Fidelity);
        Assert.Equal(expected, planned);
        Assert.Equal(expected, LinearRestRows(ModelGlbWriter.ResolvePlan(plan, environment, token)));
        Assert.Equal(2, planned.Length);
        Assert.Equal(NodeRef(1), planned[0].Target);
        Assert.Equal("transform/linear-rest", planned[0].FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, planned[0].Outcome);
        Assert.Equal("transform.linear-rest-polar", planned[0].ReasonCode);
        Assert.Equal(new SceneElementRef(SceneElementKind.Document), planned[1].Target);
        Assert.Equal(ModelFidelityOutcome.Approximated, planned[1].Outcome);
        Assert.Equal("transform.linear-rest-positions-measured", planned[1].ReasonCode);
        var unitless = SceneLinearRestFidelity.CreateRows(measurement, null, token).ToArray();
        Assert.NotEqual(unitless[1].Description, planned[1].Description);
        Assert.Contains(" m) at node ", planned[1].Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The static affine plan skips a target but keeps an undriven slot's helper: both nodes hold the same sheared
    ///     slot that no standard glTF node matrix can hold, the undriven one gets its two-TRS helper and Approximated
    ///     transform/matrix row and no linear-rest row, while the driven one is written as TRS with a Degraded linear-rest
    ///     row (16 degrees) and no matrix row, and the plan stays supported because a Degraded row is a report, never a
    ///     refusal. Controls: the target needs lowering by the matrix check (so skipping it is a decision, not a no-op), and
    ///     the undriven slot still receives its helper.
    /// </summary>
    [Fact]
    public async Task AffinePlanSkipsTargetsAndKeepsUndrivenSlotHelpers()
    {
        var token = TestContext.Current.CancellationToken;
        var sheared = new SceneLinearTrs(new Vector3(2, -3, 4), ShearSlot(), Vector3.One);
        var source = Document(
        [
            new SceneNode("root", Identity(), [1, 2]),
            new SceneNode("driven", sheared),
            new SceneNode("undriven", sheared, meshIndex: 0)
        ], [RotationClip(1)]);
        Assert.True(ModelGltfAffineLowering.RequiresLowering(source.Nodes[1]));
        Assert.True(ModelGltfAffineLowering.RequiresLowering(source.Nodes[2]));

        var (writer, _, plan) = await PlanAsync(source);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        int[] helpers = [2];
        Assert.Equal(helpers, plan.AffineNodes.Keys.Order());
        var matrix = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "transform/matrix");
        Assert.Equal(NodeRef(2), matrix.Target);
        Assert.Equal(ModelFidelityOutcome.Approximated, matrix.Outcome);
        Assert.Equal("transform.affine-two-trs", matrix.ReasonCode);
        var linear = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "transform/linear-rest");
        Assert.Equal(NodeRef(1), linear.Target);
        Assert.Equal(ModelFidelityOutcome.Degraded, linear.Outcome);
        Assert.InRange(linear.Bounds!.ObservedError!.Value, 16, 16.5);
        var output = Path.Combine(_directory, "sheared.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(output);
        AssertStoredTrs(Nodes(graph)[1]!, SceneLinearRestFidelity.WrittenComponents(sheared));
        Assert.Same(graph.LogicalNodes[plan.AffineNodes[2].HelperNodeIndex], graph.LogicalNodes[2].VisualParent);
        Assert.Same(graph.LogicalNodes[0], graph.LogicalNodes[1].VisualParent);
    }

    /// <summary>
    ///     An undriven decomposable slot is no target: it keeps the exact matrix path with its rest bits, receives no
    ///     linear-rest row and no helper. Control: the same node driven by a rotation clip is a target written as TRS
    ///     without a matrix, so the matrix path follows the driver, not the form (rejects "every linear-slot node is
    ///     lowered" and "no linear-slot node is").
    /// </summary>
    [Fact]
    public async Task UndrivenSlotIsWrittenAsTheExactMatrixWithoutALinearRestRow()
    {
        var token = TestContext.Current.CancellationToken;
        var slot = new SceneLinearTrs(new Vector3(1.25f, -4, 8),
            new Matrix4x4(0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1), new Vector3(1.5f, 1.5f, 1.5f));
        SceneNode[] nodes = [new("root", Identity(), [1]), new("slot", slot, meshIndex: 0)];
        var undriven = Document(nodes, []);

        var (writer, _, plan) = await PlanAsync(undriven);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Empty(plan.LinearRestTargets);
        Assert.Empty(plan.AffineNodes);
        Assert.Empty(LinearRestRows(plan.Fidelity));
        var output = Path.Combine(_directory, "undriven.glb");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, output), token)).Outcome);
        var graph = ModelRoot.Load(output);
        Assert.NotNull(Nodes(graph)[1]!["matrix"]);
        Assert.Equal(Words(undriven.Nodes[1].LocalTransform, 16), Words(graph.LogicalNodes[1].LocalMatrix, 16));

        var driven = Document(nodes, [RotationClip(1)]);
        var (drivenWriter, _, drivenPlan) = await PlanAsync(driven);
        int[] targets = [1];
        Assert.Equal(targets, drivenPlan.LinearRestTargets);
        var drivenOutput = Path.Combine(_directory, "driven.glb");
        Assert.Equal(ModelItemOutcome.Converted,
            (await drivenWriter.WriteAsync(new ModelWriteRequest(drivenPlan, drivenOutput), token)).Outcome);
        Assert.Null(Nodes(ModelRoot.Load(drivenOutput))[1]!["matrix"]);
    }

    /// <summary>
    ///     A layer selection that removes a target's own draw copies the node, and the copy keeps the stored components
    ///     bit for bit, so the writer still writes the target as TRS. Control: the copy is a new node object (the layer
    ///     path ran); a copy rebuilt from the matrix would drop the form and the written document would refuse the
    ///     rotation channel ("Transform channels require explicit authored base components").
    /// </summary>
    [Fact]
    public async Task LayerCopyKeepsTheLinearSlotForm()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(
            [
                new SceneNode("root", Identity(), [1, 3]),
                new SceneNode("pelvis", Pelvis(), [2]),
                new SceneNode("tail", At(0.5f, 1, 0), meshIndex: 0),
                new SceneNode("far", At(0, 0, 400))
            ], [RotationClip(1)],
            [
                new SceneLayerSet("hidden", "hidden", [1], false, "opaque"),
                new SceneLayerSet("shown", "shown", [2], true, "opaque")
            ]);

        var layers = ModelGltfLayers.Plan(source, new ModelLayerSelection(), token);
        var layered = ModelGltfLayers.Apply(source, layers, token);

        Assert.NotSame(source.Nodes[1], layered.Nodes[1]);
        var copy = Assert.NotNull(layered.Nodes[1].LocalLinearTrs);
        Assert.Equal(SlotWords, Words(copy.RotationSlot));
        Assert.Equal(Words(source.Nodes[1].LocalTransform, 16), Words(layered.Nodes[1].LocalTransform, 16));
        Assert.Equal(Bits(SlotTranslation), Bits(copy.Translation));
        Assert.Null(layered.Nodes[1].LocalTrs);
        SceneValidation.ValidateStructure(layered, token);
        var (writer, _, plan) = await PlanAsync(source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var output = Path.Combine(_directory, "layered.glb");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, output), token)).Outcome);
        AssertStoredTrs(Nodes(ModelRoot.Load(output))[1]!,
            new SceneTrs(SlotTranslation, Rotation(WrittenPolarWords), Vector3.One));
    }

    /// <summary>
    ///     A non-standard world composition engages the GLB hierarchy proof, which does not certify linear-slot targets, so
    ///     the plan carries the limitation and the composed node's row states it. Control: the same document with standard
    ///     composition is supported without that limitation (rejects "every target is a limitation").
    /// </summary>
    [Fact]
    public async Task EngagedHierarchyProofAddsTheLinearSlotLimitation()
    {
        var native = new SceneNode("native", Identity()) { WorldComposition = SceneWorldComposition.Granny1Pc53 };
        var engaged = HierarchyDocument(native);

        var (_, _, plan) = await PlanAsync(engaged);

        Assert.False(plan.IsSupported);
        Assert.Contains(HierarchyLimitation, plan.Limitations);
        var row = Assert.Single(plan.Fidelity.Rows,
            row => row.Target == NodeRef(3) && row.FeatureId == "transform/world-composition");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("node.world-composition-unsupported", row.ReasonCode);
        Assert.Equal(HierarchyLimitation, row.Description);
        var (_, _, standard) = await PlanAsync(HierarchyDocument(new SceneNode("native", Identity())));
        Assert.True(standard.IsSupported, string.Join(" ", standard.Limitations));
        Assert.DoesNotContain(HierarchyLimitation, standard.Limitations);
    }

    /// <summary>
    ///     A reflected slot's written scale carries the reflection, so the writer keys the stored scale once at time zero in
    ///     a clip that replaces the slot without driving scale (clip 0), negates the scale keys of a clip that drives scale
    ///     and keeps the slot (clip 1), and leaves a clip that drives both (clip 2) or only translation (clip 3) unchanged;
    ///     each derived channel has a Converted row. At time zero the written poses of clips 0 and 1 equal the source
    ///     evaluator's local linear parts exactly. Controls: composing clip 0's rotation with the written scale gives the
    ///     point mirror of the source pose (rejects "the written components serve every clip"), and a non-reflected twin
    ///     gets no derived keys and no rows (rejects "every target is re-keyed").
    /// </summary>
    [Fact]
    public async Task ReflectedTargetsKeyTheStoredScaleOrNegateScaleKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var scale = new Vector3(1.5f, 2, 0.75f);
        var source = ReflectedDocument(Diagonal(-1, 1, 1), scale);
        var (writer, _, plan) = await PlanAsync(source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var stored = Assert.Single(plan.LinearRestStoredScales);
        Assert.Equal((0, 1), stored.Key);
        Assert.Equal(scale, stored.Value);
        Assert.Equal((1, 1), Assert.Single(plan.LinearRestNegatedScales));
        var rows = plan.Fidelity.Rows.Where(static row => row.FeatureId == ScaleFeature).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), rows[0].Target);
        Assert.Equal("animation.linear-rest-stored-scale", rows[0].ReasonCode);
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 1), rows[1].Target);
        Assert.Equal("animation.linear-rest-negated-scale", rows[1].ReasonCode);
        Assert.All(rows, static row => Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome));

        var output = Path.Combine(_directory, "reflected.glb");
        Assert.Equal(ModelItemOutcome.Converted,
            (await writer.WriteAsync(new ModelWriteRequest(plan, output), token)).Outcome);
        var graph = ModelRoot.Load(output);
        // The written components are the shared oracle's, bit for bit; the oracle keeps the signs its quaternion
        // formulas produce (no sign canonicalization), so this half turn about X carries -0 in y and z. By value it is
        // the hand-computed proper factor with every stored scale component negated.
        var written = SceneLinearRestFidelity.WrittenComponents(source.Nodes[1].LocalLinearTrs!.Value);
        Assert.Equal(new SceneTrs(new Vector3(1.25f, -4, 8), new Quaternion(1, 0, 0, 0), -scale), written);
        AssertStoredTrs(Nodes(graph)[1]!, written);
        Assert.Equal(4, graph.LogicalAnimations.Count);
        var node = graph.LogicalNodes[1];
        (float Key, Vector3 Value)[] keyed = [(0f, scale)];
        Assert.Equal(keyed, ScaleKeys(graph.LogicalAnimations[0], node));
        Assert.Equal(AnimationInterpolationMode.STEP,
            graph.LogicalAnimations[0].FindScaleChannel(node)!.GetScaleSampler().InterpolationMode);
        Vector3[] negated = [-Vector3.One, new(-2)];
        Assert.Equal(negated, ScaleKeys(graph.LogicalAnimations[1], node).Select(static key => key.Value));
        Assert.Null(graph.LogicalAnimations[1].FindRotationChannel(node));
        Vector3[] unchanged = [Vector3.One, new(2)];
        Assert.Equal(unchanged, ScaleKeys(graph.LogicalAnimations[2], node).Select(static key => key.Value));
        Assert.Null(graph.LogicalAnimations[3].FindScaleChannel(node));

        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        var replacing = Upper(pose.LocalMatrices.Span[1]);
        var firstRotation = graph.LogicalAnimations[0].FindRotationChannel(node)!.GetRotationSampler()
            .GetLinearKeys().First().Value;
        Assert.Equal(replacing, Upper(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(firstRotation)));
        Assert.Equal(replacing.Select(static value => -value),
            Upper(Matrix4x4.CreateScale(written.Scale) * Matrix4x4.CreateFromQuaternion(firstRotation)));
        evaluator.EvaluateClip(pose, 1, 0, token);
        Assert.Equal(Upper(pose.LocalMatrices.Span[1]),
            Upper(Matrix4x4.CreateScale(-Vector3.One) * Matrix4x4.CreateFromQuaternion(written.Rotation)));

        var twin = ReflectedDocument(Diagonal(1.001f, 1, 0.999f), scale);
        var (twinWriter, _, twinPlan) = await PlanAsync(twin);
        Assert.Empty(twinPlan.LinearRestStoredScales);
        Assert.Empty(twinPlan.LinearRestNegatedScales);
        Assert.DoesNotContain(twinPlan.Fidelity.Rows, static row => row.FeatureId == ScaleFeature);
        var twinOutput = Path.Combine(_directory, "twin.glb");
        Assert.Equal(ModelItemOutcome.Converted,
            (await twinWriter.WriteAsync(new ModelWriteRequest(twinPlan, twinOutput), token)).Outcome);
        var twinGraph = ModelRoot.Load(twinOutput);
        Assert.Null(twinGraph.LogicalAnimations[0].FindScaleChannel(twinGraph.LogicalNodes[1]));
        Assert.Equal(unchanged,
            ScaleKeys(twinGraph.LogicalAnimations[1], twinGraph.LogicalNodes[1]).Select(static key => key.Value));
    }

    /// <summary>Plans one document through the actual writer and preflight.</summary>
    /// <param name="source">The source document.</param>
    /// <returns>The writer, its environment and the GLB plan.</returns>
    private static async Task<(ModelGlbWriter Writer, ModelWriterEnvironment Environment, ModelGlbPlan Plan)>
        PlanAsync(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        return (writer, environment, Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token)));
    }

    /// <summary>
    ///     A root, the oracle slot under it with one child near it, and a far drawn node that sets the rest extent, so the
    ///     written rotation moves rest positions by a tiny fraction of the extent.
    /// </summary>
    /// <returns>The source document with one rotation clip on the slot.</returns>
    private static ModelDocument PelvisDocument()
    {
        return Document(
        [
            new SceneNode("root", Identity(), [1, 3]),
            new SceneNode("pelvis", Pelvis(), [2]),
            new SceneNode("tail", At(0.5f, 1, 0)),
            new SceneNode("far", At(0, 0, 400), meshIndex: 0)
        ], [RotationClip(1)]);
    }

    /// <summary>A target with a drawn sibling, plus a separate root that may engage the hierarchy proof.</summary>
    /// <param name="native">The separate root, with standard or native world composition.</param>
    /// <returns>The source document with one rotation clip on the slot.</returns>
    private static ModelDocument HierarchyDocument(SceneNode native)
    {
        return Document(
        [
            new SceneNode("root", Identity(), [1, 2]),
            new SceneNode("pelvis", Pelvis()),
            new SceneNode("drawn", At(0, 0, 400), meshIndex: 0),
            native
        ], [RotationClip(1)], roots: [0, 3]);
    }

    /// <summary>
    ///     A slot under a root beside a drawn node, driven by four clips: rotation only, scale only, rotation and scale,
    ///     and translation only.
    /// </summary>
    /// <param name="slot">The stored slot.</param>
    /// <param name="scale">The stored scale.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument ReflectedDocument(Matrix4x4 slot, Vector3 scale)
    {
        return Document(
            [
                new SceneNode("root", Identity(), [1, 2]),
                new SceneNode("slot", new SceneLinearTrs(new Vector3(1.25f, -4, 8), slot, scale)),
                new SceneNode("drawn", At(0, 0, 40), meshIndex: 0)
            ],
            [
                new SceneAnimation("rotation", [], transformTracks: [RotationTrack(1)]),
                new SceneAnimation("scale", [], transformTracks: [ScaleTrack(1)]),
                new SceneAnimation("rotation and scale", [], transformTracks: [RotationTrack(1), ScaleTrack(1)]),
                new SceneAnimation("translation", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [0, 0, 0])])
            ]);
    }

    /// <summary>Creates one declared-coordinate document with one triangle mesh and an unlit material.</summary>
    /// <param name="nodes">The indexed source hierarchy.</param>
    /// <param name="clips">The source clips.</param>
    /// <param name="layerSets">Optional layer declarations.</param>
    /// <param name="roots">Optional scene roots; node zero alone by default.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneAnimation> clips,
        IEnumerable<SceneLayerSet>? layerSets = null, IEnumerable<int>? roots = null)
    {
        return new ModelDocument("fixture", "linear rest", [new SceneDefinition("scene", roots ?? [0])], nodes,
                [Triangle()], [new SceneMaterial("unlit", Vector4.One)], animations: clips,
                units: new SceneUnits(MetersPerUnit, SceneValueProvenance.Authored),
                sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored), layerSets: layerSets)
            { SourceProvenance = new SceneSourceProvenance("models/linear-rest.fixture", new string('b', 64)) };
    }

    /// <summary>One unit triangle.</summary>
    /// <returns>The mesh.</returns>
    private static SceneMesh Triangle()
    {
        Vector3[] positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY];
        var vertices = positions.Select(static position =>
            new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero));
        return new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)]);
    }

    /// <summary>A clip driving one node's rotation with two plain linear keys.</summary>
    /// <param name="node">The target node.</param>
    /// <returns>The clip.</returns>
    private static SceneAnimation RotationClip(int node)
    {
        return new SceneAnimation("rotation", [], transformTracks: [RotationTrack(node)]);
    }

    /// <summary>Two plain linear rotation keys, identity then a turn about X.</summary>
    /// <param name="node">The target node.</param>
    /// <returns>A new track.</returns>
    private static SceneTransformTrack RotationTrack(int node)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Rotation, KeyTimes, TurnKeys);
    }

    /// <summary>Two plain linear scale keys, (1, 1, 1) then (2, 2, 2).</summary>
    /// <param name="node">The target node.</param>
    /// <returns>A new track.</returns>
    private static SceneTransformTrack ScaleTrack(int node)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Scale, KeyTimes, [1, 1, 1, 2, 2, 2]);
    }

    /// <summary>The oracle slot's components: stored translation, the oracle slot and unit scale.</summary>
    /// <returns>The components.</returns>
    private static SceneLinearTrs Pelvis()
    {
        var entries = SlotWords.Select(FromBits).ToArray();
        return new SceneLinearTrs(SlotTranslation,
            new Matrix4x4(entries[0], entries[1], entries[2], 0, entries[3], entries[4], entries[5], 0,
                entries[6], entries[7], entries[8], 0, 0, 0, 0, 1), Vector3.One);
    }

    /// <summary>The upper linear part of the affine test's coupled shear, which no standard glTF node matrix holds.</summary>
    /// <returns>Rows (1, 0.35, 0), (0, 1, -0.2), (0.1, 0, 1).</returns>
    private static Matrix4x4 ShearSlot()
    {
        return new Matrix4x4(1, 0.35f, 0, 0, 0, 1, -0.2f, 0, 0.1f, 0, 1, 0, 0, 0, 0, 1);
    }

    /// <summary>A diagonal slot.</summary>
    /// <param name="x">The first diagonal entry.</param>
    /// <param name="y">The second diagonal entry.</param>
    /// <param name="z">The third diagonal entry.</param>
    /// <returns>diag(x, y, z) with the affine border.</returns>
    private static Matrix4x4 Diagonal(float x, float y, float z)
    {
        return new Matrix4x4(x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1);
    }

    /// <summary>Authored identity components.</summary>
    /// <returns>The identity TRS.</returns>
    private static SceneTrs Identity()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }

    /// <summary>Authored components translated by (x, y, z).</summary>
    /// <param name="x">The x translation.</param>
    /// <param name="y">The y translation.</param>
    /// <param name="z">The z translation.</param>
    /// <returns>The TRS.</returns>
    private static SceneTrs At(float x, float y, float z)
    {
        return new SceneTrs(new Vector3(x, y, z), Quaternion.Identity, Vector3.One);
    }

    /// <summary>A node element reference.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The reference.</returns>
    private static SceneElementRef NodeRef(int index)
    {
        return new SceneElementRef(SceneElementKind.Node, index);
    }

    /// <summary>The shared linear-rest rows of a report, in report order.</summary>
    /// <param name="report">A planned or resolved report.</param>
    /// <returns>Every row whose feature is transform/linear-rest or transform/linear-rest-positions.</returns>
    private static ModelFidelityRow[] LinearRestRows(ModelFidelityReport report)
    {
        return report.Rows.Where(static row =>
                row.FeatureId.StartsWith("transform/linear-rest", StringComparison.Ordinal))
            .ToArray();
    }

    /// <summary>Reads a clip's scale keys for one node.</summary>
    /// <param name="animation">The decoded clip.</param>
    /// <param name="node">The decoded node.</param>
    /// <returns>The keys in time order.</returns>
    private static (float Key, Vector3 Value)[] ScaleKeys(Animation animation, Node node)
    {
        var channel = animation.FindScaleChannel(node);
        Assert.NotNull(channel);
        return channel.GetScaleSampler().GetLinearKeys().ToArray();
    }

    /// <summary>The serialized nodes array of a decoded graph.</summary>
    /// <param name="graph">The decoded graph.</param>
    /// <returns>The JSON nodes array.</returns>
    private static JsonArray Nodes(ModelRoot graph)
    {
        return JsonNode.Parse(graph.GetJsonPreview())!["nodes"]!.AsArray();
    }

    /// <summary>Checks serialized Float32 TRS bits, allowing only glTF's exact default-component omission.</summary>
    /// <param name="node">One parsed GLB node object.</param>
    /// <param name="expected">The expected components.</param>
    private static void AssertStoredTrs(JsonNode node, SceneTrs expected)
    {
        Assert.Null(node["matrix"]);
        if (node["translation"] is { } translation)
        {
            Assert.Equal(Bits(expected.Translation), Floats(translation).Select(BitConverter.SingleToInt32Bits));
        }
        else
        {
            Assert.Equal(Vector3.Zero, expected.Translation);
        }

        if (node["rotation"] is { } rotation)
        {
            Assert.Equal(
                new[] { expected.Rotation.X, expected.Rotation.Y, expected.Rotation.Z, expected.Rotation.W }
                    .Select(BitConverter.SingleToInt32Bits),
                Floats(rotation).Select(BitConverter.SingleToInt32Bits));
        }
        else
        {
            Assert.Equal(Quaternion.Identity, expected.Rotation);
        }

        if (node["scale"] is { } scale)
        {
            Assert.Equal(Bits(expected.Scale), Floats(scale).Select(BitConverter.SingleToInt32Bits));
        }
        else
        {
            Assert.Equal(Vector3.One, expected.Scale);
        }
    }

    /// <summary>Reads a JSON number array as Float32 values.</summary>
    /// <param name="array">The array node.</param>
    /// <returns>The values.</returns>
    private static float[] Floats(JsonNode array)
    {
        return array.AsArray().Select(static value => value!.GetValue<float>()).ToArray();
    }

    /// <summary>The bits of a vector's components.</summary>
    /// <param name="value">The vector.</param>
    /// <returns>Three IEEE single bit patterns.</returns>
    private static int[] Bits(Vector3 value)
    {
        return
        [
            BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y),
            BitConverter.SingleToInt32Bits(value.Z)
        ];
    }

    /// <summary>A quaternion from XYZW bit patterns.</summary>
    /// <param name="words">Four IEEE single bit patterns.</param>
    /// <returns>The quaternion.</returns>
    private static Quaternion Rotation(uint[] words)
    {
        return new Quaternion(FromBits(words[0]), FromBits(words[1]), FromBits(words[2]), FromBits(words[3]));
    }

    /// <summary>The bit patterns of a matrix's upper 3x3 (count 9) or of all sixteen entries (count 16), row-major.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <param name="count">Nine or sixteen.</param>
    /// <returns>The words.</returns>
    private static uint[] Words(Matrix4x4 matrix, int count = 9)
    {
        float[] all =
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
        var values = count == 16 ? all : Upper(matrix);
        return values.Select(static value => unchecked((uint)BitConverter.SingleToInt32Bits(value))).ToArray();
    }

    /// <summary>A matrix's upper 3x3, row-major.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>Nine entries.</returns>
    private static float[] Upper(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23, matrix.M31, matrix.M32, matrix.M33
        ];
    }

    /// <summary>Reinterprets IEEE single bits.</summary>
    /// <param name="bits">The bits.</param>
    /// <returns>The value.</returns>
    private static float FromBits(uint bits)
    {
        return BitConverter.Int32BitsToSingle(unchecked((int)bits));
    }
}
