// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks which written clips the GLB saved-pose check samples. Sources with node roles, a billboard, a default
///     layer selection, non-unit normals, source geometry declarations, an identity clamp clock or rigid animation are
///     measured; a written clip the check cannot sample is named in an unmeasured row instead of being left silent.
/// </summary>
public sealed class ModelGlbSavedPoseCoverageTests : IDisposable
{
    private const string DirectoryPrefix = "mt-saved-pose-coverage-";

    // Keys at 0 and 1 s with a one-second clip give 2 key times and 31 steps between them.
    private const int ScheduledTimes = 33;
    private const int TriangleVertices = 3;

    // The index of the node whose role suppresses its own mesh in the skinned fixture.
    private const int SuppressedNode = 4;

    private static readonly float[] Times = [0, 1];

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), DirectoryPrefix + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only this test instance's resolved direct child of the system temporary directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive cleanup must reject an invalid ownership boundary before changing files.")]
    public void Dispose()
    {
        var resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_directory));
        var temporaryRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(resolved), temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith(DirectoryPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing to remove a directory outside this saved-pose coverage test's ownership.");
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }
    }

    /// <summary>
    ///     A skinned model whose joints carry the Joint role, as the Bethesda NIF reader marks every skin joint, is
    ///     sampled: the writer draws a Joint node like a Transform node, so the planned row is measured in the saved
    ///     file, and every vertex of the skinned triangle is compared at every scheduled time.
    /// </summary>
    [Fact]
    public async Task JointRolesAreSampledAndMeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Skinned(SceneNodeRole.Joint);

        var written = await WriteAsync(source);

        var measured = AssertMeasured(written);
        Assert.InRange(measured.Bounds!.ObservedError!.Value, 0, .0001);
        var scan = written.Acceptance(token).Sample(written.Bytes, token);
        Assert.Equal(ScheduledTimes * TriangleVertices, scan.PairCount);
    }

    /// <summary>
    ///     A node whose role suppresses its own mesh keeps its index, transform and channels in the file, so the rest
    ///     of the model is measured; its own mesh is not emitted and is therefore not compared.
    /// </summary>
    /// <param name="role">A role that suppresses the node's own mesh.</param>
    [Theory]
    [InlineData(SceneNodeRole.Helper)]
    [InlineData(SceneNodeRole.Marker)]
    [InlineData(SceneNodeRole.Collision)]
    [InlineData(SceneNodeRole.NoDraw)]
    public async Task SuppressedRoleIsNotComparedAndTheRestIsMeasured(SceneNodeRole role)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Skinned(SceneNodeRole.Joint, role);

        var written = await WriteAsync(source);

        Assert.Null(written.Plan.Draw.NodeMeshIndices[SuppressedNode]);
        AssertMeasured(written);
        var scan = written.Acceptance(token).Sample(written.Bytes, token);
        Assert.Equal(ScheduledTimes * TriangleVertices, scan.PairCount);
    }

    /// <summary>
    ///     A billboard is measured before facing: the writer stores its pre-facing rest transform and the source-space
    ///     evaluator retains the billboard without applying it, so the two poses correspond. The missing camera-facing
    ///     behaviour stays reported by its own presentation row.
    /// </summary>
    [Fact]
    public async Task BillboardIsMeasuredBeforeFacing()
    {
        var billboard = new SceneNode("billboard", Matrix4x4.Identity, meshIndex: 0)
        {
            Billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null)
        };
        var source = Document([Parent([1]), billboard], [new SceneMesh("mesh", [Triangle()])], [0],
            [Move(0, "move")]);

        var written = await WriteAsync(source);

        AssertMeasured(written);
        Assert.Contains(written.Plan.Fidelity.Rows, static row => row.FeatureId == "presentation/static");
    }

    /// <summary>
    ///     Vertex normals of length two are normalized by the writer and refused by the pose validator, but positions
    ///     never read a normal, so the comparison poses the source's positions and the file is measured.
    /// </summary>
    [Fact]
    public async Task NonUnitNormalsAreMeasuredBecauseOnlyPositionsAreCompared()
    {
        var source = Document([new SceneNode("moving", Identity(), meshIndex: 0)],
            [new SceneMesh("mesh", [Triangle(2)])], [0], [Move(0, "move")]);

        var written = await WriteAsync(source);

        AssertMeasured(written);
    }

    /// <summary>
    ///     A primitive with normal provenance, as every NIF primitive has, and a collision primitive beside it are
    ///     refused by the pose validator for declarations that never move a vertex. The comparison copies them as
    ///     positions-only primitives; the collision primitive is not emitted and is not compared.
    /// </summary>
    [Fact]
    public async Task SourceGeometryDeclarationsAreMeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var authored = Triangle();
        var render = new ScenePrimitive(authored.Name, authored.Vertices, authored.Indices)
        {
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };
        var collision = new ScenePrimitive(authored.Name, authored.Vertices, authored.Indices)
        {
            Purpose = ScenePrimitivePurpose.Collision
        };
        var source = Document([new SceneNode("moving", Identity(), meshIndex: 0)],
            [new SceneMesh("mesh", [render, collision])], [0], [Move(0, "move")]);

        var written = await WriteAsync(source);

        AssertMeasured(written);
        Assert.Equal(0, Assert.Single(written.Plan.Draw.KeptPrimitiveIndices[0]));
        var scan = written.Acceptance(token).Sample(written.Bytes, token);
        Assert.Equal(ScheduledTimes * TriangleVertices, scan.PairCount);
    }

    /// <summary>
    ///     An unskinned mesh node moved by its own channels is sampled: its vertices follow its world matrix in both
    ///     the source and the saved file. Measuring a model that moves ten times as far against the same saved file
    ///     shows the rigid motion is really compared.
    /// </summary>
    [Fact]
    public async Task RigidAnimatedNodeIsMeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Rigid(.002f);
        var farther = Rigid(.02f);

        var written = await WriteAsync(source);
        var (_, otherPlan) = await PlanAsync(farther);
        var map = ModelGltfLowering.Apply(otherPlan, 512L * 1024 * 1024, token).AnimationMap;
        var other = ModelGlbSavedPoseAcceptance.Create(otherPlan, map, token);

        var measured = AssertMeasured(written);
        Assert.InRange(measured.Bounds!.ObservedError!.Value, 0, .0001);
        var scan = written.Acceptance(token).Sample(written.Bytes, token);
        Assert.Equal(ScheduledTimes * TriangleVertices, scan.PairCount);
        Assert.NotNull(other);
        var degraded = other.MeasuredRow(written.Bytes, token);
        Assert.Equal(ModelFidelityOutcome.Degraded, degraded.Outcome);
        // At t = 1 s the farther model has moved 18 mm more than the saved file.
        Assert.InRange(degraded.Bounds!.ObservedError!.Value, .017, .019);
    }

    /// <summary>
    ///     A default layer selection is posed through the writer's own visibility selection: the omitted exclusive
    ///     alternative is pruned from the default scene on both sides, so only the selected branch is compared.
    /// </summary>
    [Fact]
    public async Task DefaultLayerSelectionIsMeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Branches();

        var written = await WriteAsync(source);

        Assert.Empty(written.Plan.Layers.InstanceChoices);
        AssertMeasured(written);
        var scan = written.Acceptance(token).Sample(written.Bytes, token);
        Assert.Equal(ScheduledTimes * TriangleVertices, scan.PairCount);
    }

    /// <summary>
    ///     Writing every layer alternative expands conflicting choices into separate node instances, which the
    ///     comparison does not pose. The file is written, and its row says the clip positions were not measured and
    ///     why, with no bound and no Degraded outcome; the row is the same in the plan, the result and the file.
    /// </summary>
    [Fact]
    public async Task LayerInstancesStayUnmeasuredAndSayWhy()
    {
        var options = new ModelConvertOptions(layers: new ModelLayerSelection(ModelLayerSelectionMode.All));

        var written = await WriteAsync(Branches(), options);

        Assert.NotEmpty(written.Plan.Layers.InstanceChoices);
        var row = AssertUnmeasured(written);
        Assert.Contains("Not sampled: clip 0 'move', because the source cannot be posed for the comparison: The " +
                        "layer choices are written as separate node instances", row.Description,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     A clip clock of frequency 2 maps clip time to twice its value, so the clip's key times are not clip times.
    ///     The clip is written and lowered as before, and its row states that it is not sampled instead of the export
    ///     being refused.
    /// </summary>
    [Fact]
    public async Task ClockedClipStaysUnmeasuredAndIsWritten()
    {
        var source = Rigid(.002f, Doubled());

        var written = await WriteAsync(source);

        var row = AssertUnmeasured(written);
        Assert.Contains("Not sampled: clip 0 'doubled', because each maps clip time through a clip or track clock " +
                        "other than an identity clamp", row.Description, StringComparison.Ordinal);
        Assert.Null(written.Result.Reason);
    }

    /// <summary>
    ///     A clock of frequency 1, phase 0 and the clamp cycle maps every clip time to itself within its interval, so
    ///     the raw key times are clip times and the clip is sampled.
    /// </summary>
    [Fact]
    public async Task IdentityClampClockIsMeasured()
    {
        var clamped = new SceneAnimation("clamped", [], transformTracks: [Translation(0, .002f)],
            clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));

        var written = await WriteAsync(Rigid(.002f, clamped));

        AssertMeasured(written);
    }

    /// <summary>
    ///     When one clip is sampled and another is not, the planned and the measured row both name the clip that is
    ///     not sampled, so a measurement of some clips is not read as a measurement of all of them.
    /// </summary>
    [Fact]
    public async Task MixedClipsNameTheUnsampledClipInThePlannedAndMeasuredRows()
    {
        var source = Rigid(.002f, Move(0, "plain"), Doubled());

        var written = await WriteAsync(source);

        var planned = Assert.Single(written.Resolved.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Contains("Not sampled: clip 1 'doubled'", planned.Description, StringComparison.Ordinal);
        var measured = AssertMeasured(written);
        Assert.Contains("over 1 sampled clip(s)", measured.Description, StringComparison.Ordinal);
        Assert.Contains("Not sampled: clip 1 'doubled'", measured.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("clip 0 'plain', because", measured.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Absolute morph positions are refused by the pose evaluator, and turning them into deltas is the writer's
    ///     own lowering, so the comparison does not do it: the row quotes the evaluator's refusal.
    /// </summary>
    [Fact]
    public async Task SourceTheEvaluatorRefusesStaysUnmeasuredWithItsReason()
    {
        var authored = Triangle();
        var lifted = authored.Vertices.Select(static vertex => vertex.Position + new Vector3(0, 0, .001f));
        var morphed = new ScenePrimitive(authored.Name, authored.Vertices, authored.Indices,
            morphTargets: [new SceneMorphTarget("lifted", [], absolutePositions: lifted)]);
        var source = Document([new SceneNode("moving", Identity(), meshIndex: 0)],
            [new SceneMesh("mesh", [morphed])], [0], [Move(0, "move")]);

        var (_, plan) = await PlanAsync(source, requireSupported: false);

        var row = AssertUnmeasuredRow(plan.Fidelity);
        Assert.Contains("Not sampled: clip 0 'move', because the source cannot be posed for the comparison: " +
                        "Absolute morph positions require explicit lowering", row.Description,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     A model whose only mesh is suppressed by its role emits no draw in the default scene, so nothing could be
    ///     compared: the row says so instead of the write being refused for comparing nothing.
    /// </summary>
    [Fact]
    public async Task NoEmittedDrawStaysUnmeasured()
    {
        var hidden = new SceneNode("hidden", Identity(), meshIndex: 0) { Role = SceneNodeRole.NoDraw };
        var source = Document([hidden], [new SceneMesh("mesh", [Triangle()])], [0], [Move(0, "move")]);

        var (_, plan) = await PlanAsync(source, requireSupported: false);

        var row = AssertUnmeasuredRow(plan.Fidelity);
        Assert.Contains("Not sampled: clip 0 'move', because the default scene emits no draw", row.Description,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     A clip whose schedule would exceed the dense-sampling bound is not sampled, and the row names the bound,
    ///     instead of the write failing on the schedule.
    /// </summary>
    [Fact]
    public async Task ClipBeyondTheSamplingBoundStaysUnmeasured()
    {
        // 9,000 keys need 9,000 + 8,999 x 31 times, more than the bound of 2^18.
        const int count = 9000;
        var times = Enumerable.Range(0, count).Select(static key => key / 30f).ToArray();
        var values = new float[count * 3];
        for (var key = 0; key < count; key++)
        {
            values[key * 3 + 1] = (key % 2) * .001f;
        }

        var lengthy = new SceneAnimation("long", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Translation, times, values)]);
        var source = Rigid(.002f, lengthy);

        var (_, plan) = await PlanAsync(source, requireSupported: false);

        var row = AssertUnmeasuredRow(plan.Fidelity);
        Assert.Contains("Not sampled: clip 0 'long', because each needs more sample times than the dense-sampling " +
                        "bound of 262144.", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A native Granny 2 model whose only written clip is not sampled no longer claims that its clip positions are
    ///     measured: its retention rows say they are not, and its saved-pose row says why.
    /// </summary>
    [Fact]
    public async Task UnmeasuredGranny2SourceDoesNotClaimClipMeasurement()
    {
        var token = TestContext.Current.CancellationToken;
        var animated = ModelGlbGranny2AnimationTests.CreateSource(token);
        var doubled = new SceneAnimation("same name", [], transformTracks:
            [
                new SceneTransformTrack(5, SceneTransformProperty.Translation, Times, [0, 0, 0, 0, .002f, 0])
            ],
            clock: new SceneAnimationClock(2, 0, 0, 1, SceneAnimationCycle.Clamp));
        var source = new ModelDocument(animated.SourceFormat, animated.Name, animated.Scenes, animated.Nodes,
            animated.Meshes, animations: [doubled], skins: animated.Skins, units: animated.Units,
            sourceBasis: animated.SourceBasis);

        var (_, plan) = await PlanAsync(source, requireSupported: false);

        var unmeasured = AssertUnmeasuredRow(plan.Fidelity);
        Assert.Contains("Not sampled: clip 0 'same name'", unmeasured.Description, StringComparison.Ordinal);
        var retained = plan.Fidelity.Rows
            .Where(static candidate => candidate.ReasonCode == "granny2.animated-source-retained").ToArray();
        Assert.NotEmpty(retained);
        Assert.All(retained, static candidate =>
        {
            Assert.DoesNotContain("are measured in the saved file", candidate.Description, StringComparison.Ordinal);
            Assert.Contains("Clip positions are not measured in the saved file; the saved-pose row states why.",
                candidate.Description, StringComparison.Ordinal);
        });
    }

    /// <summary>A native Granny 2 model whose clips are sampled states the measurement in its retention rows.</summary>
    [Fact]
    public async Task MeasuredGranny2SourceStatesItsMeasurement()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ModelGlbGranny2AnimationTests.CreateSource(token);

        var (_, plan) = await PlanAsync(source);

        var planned = Assert.Single(plan.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, planned.ReasonCode);
        var retained = plan.Fidelity.Rows.Where(static row => row.ReasonCode == "granny2.animated-source-retained")
            .ToArray();
        Assert.NotEmpty(retained);
        Assert.All(retained, static row => Assert.Contains(
            "Clip positions of the sampled clips are measured in the saved file and reported in the saved-pose row",
            row.Description, StringComparison.Ordinal));
    }

    /// <summary>Requires the written row to be the measured row of the planned one, within the limit.</summary>
    /// <param name="written">The completed write.</param>
    /// <returns>The measured saved-pose row.</returns>
    private static ModelFidelityRow AssertMeasured(Written written)
    {
        var planned = Assert.Single(written.Plan.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, planned.ReasonCode);
        var measured = ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(written.Resolved, written.Result.Fidelity);
        Assert.NotNull(measured);
        Assert.Equal(ModelFidelityOutcome.Approximated, measured.Outcome);
        Assert.Contains("Measured in the saved file at write time", measured.Description, StringComparison.Ordinal);
        return measured;
    }

    /// <summary>Requires an unmeasured row that the plan, the result and the file's carrier hold unchanged.</summary>
    /// <param name="written">The completed write.</param>
    /// <returns>The unmeasured saved-pose row.</returns>
    private static ModelFidelityRow AssertUnmeasured(Written written)
    {
        var row = AssertUnmeasuredRow(written.Plan.Fidelity);
        Assert.Null(ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(written.Resolved, written.Result.Fidelity));
        Assert.Equal(row, Assert.Single(written.Result.Fidelity.Rows,
            static candidate => candidate.FeatureId == ModelGlbSavedPoseFidelity.FeatureId));
        var carrier = ModelRoot.Load(written.Path).Extras["multitoolFidelity"]!["rows"]!.AsArray();
        var stored = Assert.Single(carrier,
            static candidate => candidate!["featureId"]!.GetValue<string>() == ModelGlbSavedPoseFidelity.FeatureId)!;
        Assert.Equal(ModelGlbSavedPoseFidelity.UnmeasuredReason, stored["reasonCode"]!.GetValue<string>());
        return row;
    }

    /// <summary>Requires the report's saved-pose row to state that no clip was measured, without a bound.</summary>
    /// <param name="report">A planned, resolved or written report.</param>
    /// <returns>The unmeasured saved-pose row.</returns>
    private static ModelFidelityRow AssertUnmeasuredRow(ModelFidelityReport report)
    {
        var row = Assert.Single(report.Rows,
            static candidate => candidate.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedPoseFidelity.Target, row.Target);
        Assert.Equal(ModelGlbSavedPoseFidelity.UnmeasuredReason, row.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
        Assert.Null(row.Bounds);
        Assert.StartsWith("Not measured: ", row.Description, StringComparison.Ordinal);
        Assert.Contains("nothing here is known to be wrong", row.Description, StringComparison.Ordinal);
        return row;
    }

    /// <summary>Preflights the GLB writer and plans one source.</summary>
    /// <param name="source">The source document.</param>
    /// <param name="options">The conversion options, or the defaults.</param>
    /// <param name="requireSupported">Whether the plan must be writable.</param>
    /// <returns>The writer that owns the plan, and the plan.</returns>
    private static async Task<(ModelGlbWriter Writer, ModelGlbPlan Plan)> PlanAsync(ModelDocument source,
        ModelConvertOptions? options = null, bool requireSupported = true)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        options ??= new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        if (requireSupported)
        {
            Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        }

        return (writer, plan);
    }

    /// <summary>Plans, resolves and writes one source through the public writer.</summary>
    /// <param name="source">The source document.</param>
    /// <param name="options">The conversion options, or the defaults.</param>
    /// <returns>The plan, its resolution, the write result, the file path and its bytes.</returns>
    private async Task<Written> WriteAsync(ModelDocument source, ModelConvertOptions? options = null)
    {
        var token = TestContext.Current.CancellationToken;
        var (writer, plan) = await PlanAsync(source, options);
        var resolved = writer.ResolveFidelity(plan, token);
        var path = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        return new Written(plan, resolved, result, path, await File.ReadAllBytesAsync(path, token));
    }

    /// <summary>
    ///     Builds a skinned triangle on two joints with the given role, bent and stretched by one clip; with a
    ///     suppressing role, a separately animated rigid triangle with that role sits under the skeleton root.
    /// </summary>
    /// <param name="jointRole">The role of both joints.</param>
    /// <param name="suppressed">The role of the extra rigid node, or null for none.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Skinned(SceneNodeRole jointRole, SceneNodeRole? suppressed = null)
    {
        var influences = new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1], [.75f, .25f, .5f, .5f, .25f, .75f]);
        var bend = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .05f);
        int[] skeleton = suppressed is null ? [1] : [1, SuppressedNode];
        var nodes = new List<SceneNode>
        {
            new("skeleton", Identity(), skeleton),
            new("joint A", Identity(), [2]) { Role = jointRole },
            new("joint B", new SceneTrs(Vector3.UnitX, Quaternion.Identity, Vector3.One)) { Role = jointRole },
            new("skinned", Identity(), meshIndex: 0, skinIndex: 0)
        };
        var tracks = new List<SceneTransformTrack>
        {
            new(1, SceneTransformProperty.Rotation, Times, [0, 0, 0, 1, bend.X, bend.Y, bend.Z, bend.W]),
            new(2, SceneTransformProperty.Translation, Times, [1, 0, 0, 1, .002f, 0])
        };
        if (suppressed is { } role)
        {
            nodes.Add(new SceneNode("suppressed", new SceneTrs(Vector3.UnitZ, Quaternion.Identity, Vector3.One),
                meshIndex: 1) { Role = role });
            tracks.Add(new SceneTransformTrack(SuppressedNode, SceneTransformProperty.Translation, Times,
                [0, 0, 1, 0, .25f, 1]));
        }

        return Document(nodes, [new SceneMesh("skin", [Triangle(influences: influences)]),
                new SceneMesh("rigid", [Triangle()])], [0, 3],
            [new SceneAnimation("bend", [], transformTracks: tracks, durationSeconds: 1)],
            [new SceneSkin("skin", [1, 2], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(-1, 0, 0)], 0)]);
    }

    /// <summary>Builds one rigid triangle node moved by its own channels.</summary>
    /// <param name="rise">How far the node rises along Y over the clip.</param>
    /// <param name="clips">The clips, or one move by the rise when none is given.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Rigid(float rise, params SceneAnimation[] clips)
    {
        return Document([new SceneNode("moving", Identity(), meshIndex: 0)], [new SceneMesh("mesh", [Triangle()])],
            [0], clips.Length == 0 ? [Move(0, "move", rise)] : clips);
    }

    /// <summary>
    ///     Builds a root with two equally meshed branches in an exclusive layer group, the first selected by default,
    ///     and one clip moving the root.
    /// </summary>
    /// <returns>The source document.</returns>
    private static ModelDocument Branches()
    {
        return Document(
            [
                Parent([1, 2]), new SceneNode("first", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 0),
                new SceneNode("second", Matrix4x4.CreateTranslation(-2, 0, 0), meshIndex: 0)
            ],
            [new SceneMesh("mesh", [Triangle()])], [0], [Move(0, "move")], layerSets:
            [
                new SceneLayerSet("A", "first", [1], true, "choice", "exclusive"),
                new SceneLayerSet("B", "second", [2], false, "choice", "exclusive")
            ]);
    }

    /// <summary>Builds one clip that moves a node through a clip clock of frequency 2.</summary>
    /// <returns>The clocked clip.</returns>
    private static SceneAnimation Doubled()
    {
        return new SceneAnimation("doubled", [], transformTracks: [Translation(0, .002f)],
            clock: new SceneAnimationClock(2, 0, 0, 1, SceneAnimationCycle.Clamp));
    }

    /// <summary>Builds a one-second clip that raises a node along Y.</summary>
    /// <param name="node">The node to move.</param>
    /// <param name="name">The clip name.</param>
    /// <param name="rise">How far the node rises.</param>
    /// <returns>The clip.</returns>
    private static SceneAnimation Move(int node, string name, float rise = .002f)
    {
        return new SceneAnimation(name, [], transformTracks: [Translation(node, rise)], durationSeconds: 1);
    }

    /// <summary>Builds a linear translation track from the origin to a rise along Y, keyed at 0 and 1 s.</summary>
    /// <param name="node">The node to move.</param>
    /// <param name="rise">How far the node rises.</param>
    /// <returns>The track.</returns>
    private static SceneTransformTrack Translation(int node, float rise)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Translation, Times, [0, 0, 0, 0, rise, 0]);
    }

    /// <summary>Builds an identity component node with the given children.</summary>
    /// <param name="children">The child node indices.</param>
    /// <returns>The node.</returns>
    private static SceneNode Parent(IEnumerable<int> children)
    {
        return new SceneNode("parent", Identity(), children);
    }

    /// <summary>The identity transform as explicit components, so translation channels may target the node.</summary>
    /// <returns>The identity components.</returns>
    private static SceneTrs Identity()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }

    /// <summary>Builds one unit triangle with normals of the given length.</summary>
    /// <param name="normalLength">The length of every vertex normal.</param>
    /// <param name="influences">Optional skin influences.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Triangle(float normalLength = 1, SceneSkinInfluences? influences = null)
    {
        var normal = Vector3.UnitZ * normalLength;
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, normal, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], skinInfluences: influences);
    }

    /// <summary>Builds a document in metres with a Y-up, -Z-forward right-handed source basis.</summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="meshes">The meshes.</param>
    /// <param name="roots">The scene roots.</param>
    /// <param name="animations">The clips.</param>
    /// <param name="skins">Optional skins.</param>
    /// <param name="layerSets">Optional layer sets.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneMesh> meshes,
        IEnumerable<int> roots, IEnumerable<SceneAnimation> animations, IEnumerable<SceneSkin>? skins = null,
        IEnumerable<SceneLayerSet>? layerSets = null)
    {
        return new ModelDocument("fixture", "saved-pose coverage", [new SceneDefinition("scene", roots)], nodes,
            meshes, animations: animations, skins: skins, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored), layerSets: layerSets);
    }

    /// <summary>One completed write and what a test needs to measure its file again.</summary>
    /// <param name="Plan">The writer plan.</param>
    /// <param name="Resolved">The plan's resolved fidelity, holding the planned saved-pose row.</param>
    /// <param name="Result">The write result, holding the measured or unmeasured row.</param>
    /// <param name="Path">The written file.</param>
    /// <param name="Bytes">The written file's bytes.</param>
    private sealed record Written(ModelGlbPlan Plan, ModelFidelityReport Resolved, ModelWriteResult Result,
        string Path, byte[] Bytes)
    {
        /// <summary>Creates the same check the write ran, for the same plan.</summary>
        /// <param name="token">Cancels the lowering and selection.</param>
        /// <returns>The check.</returns>
        internal ModelGlbSavedPoseAcceptance Acceptance(CancellationToken token)
        {
            var map = ModelGltfLowering.Apply(Plan, 512L * 1024 * 1024, token).AnimationMap;
            var acceptance = ModelGlbSavedPoseAcceptance.Create(Plan, map, token);
            Assert.NotNull(acceptance);
            return acceptance;
        }
    }
}
