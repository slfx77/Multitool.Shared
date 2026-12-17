// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises complete raw Granny 2 clips through production planning, publication and GLB readback.</summary>
public sealed class ModelGlbGranny2AnimationTests : IDisposable
{
    private const string DirectoryPrefix = "mt-granny2-animated-";
    private static readonly float[] Times = [0, 1];
    private static readonly float[] SingularTimes = [0, .5f, 1];
    private static readonly int[] JointNodes = [1, 2, 3, 4];
    private static readonly int[] Slots = [0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2, 3];
    private static readonly byte[] WeightBytes = [128, 64, 32, 31, 128, 64, 32, 31, 128, 64, 32, 31];

    private static readonly byte[] ExistingBytes =
        [71, 76, 66, 32, 111, 119, 110, 101, 100, 32, 98, 121, 116, 101, 115];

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
                "Refusing to remove a directory outside this animated Granny 2 test's ownership.");
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }
    }

    /// <summary>Both complete native clips and ordinary descendant tracks retain their identities, geometry and original bits.</summary>
    [Fact]
    public async Task CompleteNativeAndOrdinaryClipsSurviveProductionGlbReadback()
    {
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(token);
        var originalNodes = source.Nodes.ToArray();
        var originalClips = source.Animations.ToArray();
        var originalSkins = source.Skins.ToArray();
        var originalVertices = source.Meshes[0].Primitives[0].Vertices.ToArray();
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Same(source, plan.Document);
        Assert.Same(source, plan.Layers.Source);
        var resolved = writer.ResolveFidelity(plan, token);
        var path = Path.Combine(_directory, "complete.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        // Only the saved-pose row differs: resolution keeps it as planned and the write measures the saved file.
        var measured = ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity);
        Assert.NotNull(measured);
        Assert.DoesNotContain(result.Fidelity.Rows, static row => row.ReasonCode == "animation.granny2-unsupported");

        var graph = ModelRoot.Load(path);
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.All(graph.LogicalAnimations, static clip => Assert.Equal("same name", clip.Name));
        Assert.Equal(source.Skins[0].JointNodeIndices,
            Assert.Single(graph.LogicalSkins).Joints.Select(static node => node.LogicalIndex));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var rest = CompareGeometry(source, pose, graph, null, 0, token);
        AssertRestBounds(result.Fidelity, rest);

        // The fixture's knots are 0 and 1 s, so the writer's schedule samples these same 33 times per clip. Its helper
        // channels are CUBICSPLINE; SharpGLTF's sampler does not scale tangents by the key interval, which is right
        // here only because that interval is one second.
        double worst = 0;
        for (var sourceClip = 1; sourceClip < source.Animations.Count; sourceClip++)
        {
            var animation = graph.LogicalAnimations[sourceClip - 1];
            evaluator.EvaluateClip(pose, sourceClip, 0, token);
            var initialNormal = RawNormal(source, pose, 0, token);
            double position = 0, normal = 0;
            for (var sample = 0; sample <= 32; sample++)
            {
                var seconds = sample / 32f;
                evaluator.EvaluateClip(pose, sourceClip, seconds, token);
                var observed = CompareGeometry(source, pose, graph, animation, seconds, token);
                position = Math.Max(position, observed.Position);
                normal = Math.Max(normal, observed.Normal);
            }

            Assert.True(AngleDegrees(initialNormal, RawNormal(source, pose, 0, token)) > 5);
            // Clip normals are no longer bounded by a row; this independent reading still keeps them close.
            Assert.InRange(normal, 0, .1);
            worst = Math.Max(worst, position);
        }

        AssertSavedPose(measured, worst);
        Assert.DoesNotContain(result.Fidelity.Rows, static row => row.FeatureId.StartsWith(
            "transform/granny2-animated-", StringComparison.Ordinal));
        AssertMetadata(graph, source);
        Assert.Equal(originalNodes, source.Nodes);
        Assert.Equal(originalClips, source.Animations);
        Assert.Equal(originalSkins, source.Skins);
        Assert.Equal(originalVertices, source.Meshes[0].Primitives[0].Vertices);
        Assert.Equal(WeightBytes, source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
        Assert.All(source.Animations.Skip(1), static clip => Assert.Empty(clip.MatrixTracks[0].Matrices));
        Assert.Equal("retained metadata event", source.Animations[0].Events[0].Text);
    }

    /// <summary>
    ///     A clip whose written keys miss the source between keys is published as degraded through the shared
    ///     registry: it replaces the existing output, the result is Converted with the saved-pose row Degraded and
    ///     naming the clip, vertex and time, and the reason states the miss. The planned feature census holds, and the
    ///     file's own carrier keeps the planned row. Resolution writes no file and succeeds.
    /// </summary>
    [Fact]
    public async Task MotionMissedBetweenKeysIsPublishedAsDegraded()
    {
        var token = TestContext.Current.CancellationToken;
        // One linear span whose blended quaternion passes within 0.26 of zero: the source turns the long way, 300
        // degrees about z, and the exact span conversion refuses it, so its LINEAR keys are refined by sampled error.
        // The refinement holds the root's local deviation to the limit at the root's rest reach, about one unit. The
        // clip also carries the ordinary descendant's triangle 100 units out, so the refined keys still leave its
        // vertices millimetres from the source between keys (about 17 mm at the probes of the refined intervals,
        // s12 python/blend_refinement.py), and the saved-pose row measures that miss. (A linear quarter turn and then
        // this blend with no lever, the former sources of this miss, are now written within the limit.)
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, Times, [0, 0, 0, 1, 0, 0, .5f, -.8660254f]), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var source = CreateSource(token, new SceneAnimation("same name", [], transformTracks:
            [
                new SceneTransformTrack(5, SceneTransformProperty.Translation, Times, [100, 0, 0, 100, 0, 0])
            ],
            matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1));
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await registry.PreflightAsync(options, token);
        var plan = Assert.IsType<ModelGlbPlan>(registry.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var resolved = registry.ResolveFidelity(plan, token);
        var planned = Assert.Single(resolved.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, planned.ReasonCode);
        var path = CreateExistingOutput();

        var result = await registry.WriteAsync(new ModelWriteRequest(plan, path), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.NotEqual(ExistingBytes, File.ReadAllBytes(path));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
        var measured = ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity, degraded: true);
        Assert.NotNull(measured);
        Assert.True(measured.Bounds!.ObservedError > measured.Bounds.MaximumError);
        Assert.Contains("beyond the limit of 0.5 mm, in clip 1 'same name' at t = 0.", measured.Description,
            StringComparison.Ordinal);
        Assert.Contains(", vertex ", measured.Description, StringComparison.Ordinal);
        Assert.Contains("published as degraded", measured.Description, StringComparison.Ordinal);
        Assert.Equal(resolved.Count(ModelFidelityOutcome.Degraded) + 1,
            result.Fidelity.Count(ModelFidelityOutcome.Degraded));
        Assert.NotNull(result.Reason);
        Assert.StartsWith("Saved file exceeds 0.5 mm at instance ", result.Reason, StringComparison.Ordinal);
        Assert.Contains("clip 1 'same name'", result.Reason, StringComparison.Ordinal);
        // Both ends are native keys and match exactly; the miss lies strictly between them.
        Assert.Contains("t = 0.", result.Reason, StringComparison.Ordinal);

        var carrier = ModelRoot.Load(path).Extras["multitoolFidelity"]!["rows"]!.AsArray();
        var written = Assert.Single(carrier,
            static row => row!["featureId"]!.GetValue<string>() == ModelGlbSavedPoseFidelity.FeatureId)!;
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, written["reasonCode"]!.GetValue<string>());
    }

    /// <summary>
    ///     A quadratic rotation that turns fast inside one knot span, the design's miniature of the Reporter defect, is
    ///     written within the limit: its helper rotation is CUBICSPLINE with keys at the knots, where one chord per
    ///     span would leave it about 0.21 units from its source at this one-metre fixture.
    /// </summary>
    [Fact]
    public async Task MotionInsideAKnotSpanIsWithinTheLimit()
    {
        var token = TestContext.Current.CancellationToken;
        var half = MathF.Sqrt(.5f);
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(2, 4, [0, 1, 2, 3], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, half, half, 0, 0, half, half], 3),
            null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var source = CreateSource(token, new SceneAnimation("same name", [],
            matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 3));
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var resolved = writer.ResolveFidelity(plan, token);
        var path = Path.Combine(_directory, "knot-span.glb");

        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var measured = ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity);
        Assert.NotNull(measured);
        Assert.Equal(ModelGlbSavedPoseFidelity.MeasuredReason, measured.ReasonCode);
        Assert.InRange(measured.Bounds!.ObservedError!.Value, 0, .0005);
        var graph = ModelRoot.Load(path);
        var helper = graph.LogicalNodes[0].VisualParent;
        var sampler = graph.LogicalAnimations[0].FindRotationChannel(helper).GetRotationSampler();
        Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
        Assert.Equal(new float[] { 0, 1, 2, 3 }, sampler.GetCubicKeys().Select(static key => key.Key));
    }

    /// <summary>
    ///     A clip whose native normal becomes undefined between keys is published when its positions match: the saved
    ///     file is checked for positions only, and no step checks clip normals any more.
    /// </summary>
    /// <remarks>
    ///     The scale/shear rows move the first row from x to -x and back, so the frame is singular at 0.25 and 0.75 s.
    ///     At the native keys the frames are identity and a reflection, which factor into the scales (1, 1, 1) and
    ///     (-1, 1, 1); the written linear scale channel then follows the source's linear rows, singular points
    ///     included. The chord lowering still refuses it (lane C follow-up); this test pins that until it is changed.
    /// </remarks>
    [Fact]
    public async Task InteriorSingularityIsStillRefusedByChordLowering()
    {
        var token = TestContext.Current.CancellationToken;
        SceneGrannyCurve[] rows =
        [
            new(1, 3, SingularTimes, [1, 0, 0, -1, 0, 0, 1, 0, 0]),
            new(1, 3, SingularTimes, [0, 1, 0, 0, 1, 0, 0, 1, 0]),
            new(1, 3, SingularTimes, [0, 0, 1, 0, 0, 1, 0, 0, 1])
        ];
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, rows,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var source = CreateSource(token, new SceneAnimation("same name", [],
            matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 1, 0, token);
        Assert.True(RawNormal(source, pose, 0, token).Length() > 1);
        evaluator.EvaluateClip(pose, 1, .25f, token);
        Assert.Equal(Vector3.Zero, RawNormal(source, pose, 0, token));
        evaluator.EvaluateClip(pose, 1, 1, token);
        Assert.True(RawNormal(source, pose, 0, token).Length() > 1);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        // Open item of lane C: the chord lowering kept by step 3 still certifies factor continuity, so planning
        // refuses this clip before the saved-pose check could measure it.
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, static limitation => limitation.Contains(
            "factor continuity cannot be certified", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Unsupported duplicate slots cannot be silently merged: native static lowering refuses them at planning, so
    ///     neither resolution nor writing reaches the saved-file check.
    /// </summary>
    [Fact]
    public async Task DuplicatePositiveRawSlotsCannotReplaceAnExistingOutput()
    {
        var slots = Slots.ToArray();
        slots[1] = slots[0];
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(token, slots: slots);
        await AssertRefusedWithoutPublicationAsync(source, token);
        Assert.Equal(slots, source.Meshes[0].Primitives[0].SkinInfluences!.JointIndices);
    }

    /// <summary>Malformed original palette indices fail structural planning before creating any output.</summary>
    [Fact]
    public async Task OutOfDomainRawSlotsCannotCreateOutput()
    {
        var token = TestContext.Current.CancellationToken;
        var slots = Slots.ToArray();
        slots[0] = JointNodes.Length;
        var source = CreateSource(token, slots: slots);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        Assert.Throws<InvalidDataException>(() => writer.Plan(source, environment, options, token));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>A complete native key domain exceeding the candidate ceiling is refused instead of truncating playback.</summary>
    [Fact]
    public async Task ExcessiveOriginalKnotsCannotReplaceAnExistingOutput()
    {
        var token = TestContext.Current.CancellationToken;
        var count = ModelGltfAnimatedAffineConversion.MaximumKeys + 1;
        var times = new float[count];
        var values = new float[count * 3];
        for (var key = 0; key < count; key++)
        {
            times[key] = (float)key / (count - 1);
            values[key * 3] = times[key] * .003f;
        }

        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, times, values),
            null, null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var source = CreateSource(token, new SceneAnimation("same name", [],
            matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1));
        await AssertRefusedWithoutPublicationAsync(source, token);
        Assert.Equal(count, source.Animations[1].MatrixTracks[0].Granny2Srt!.Translation!.Times.Count);
        Assert.Equal(1f, source.Animations[1].MatrixTracks[0].Granny2Srt!.Translation!.Times[^1]);
    }

    /// <summary>Cancellation before work or after complete preparation leaves existing bytes and staging contents unchanged.</summary>
    /// <param name="atStage">Whether to cancel when the writer reaches staging rather than before invocation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationCannotPublishPartialAnimatedOutput(bool atStage)
    {
        var token = TestContext.Current.CancellationToken;
        var source = CreateSource(token);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var path = CreateExistingOutput();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var progress = new CancelAtStage(cancellation);
        if (!atStage)
        {
            await cancellation.CancelAsync();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(
            new ModelWriteRequest(plan, path, progress), cancellation.Token));
        Assert.Equal(atStage, progress.ReachedStage);
        AssertExistingOutput(path);
        Assert.Equal(WeightBytes, source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>Checks both public completion paths and preserves the exact preexisting destination on refusal.</summary>
    private async Task AssertRefusedWithoutPublicationAsync(ModelDocument source, CancellationToken token)
    {
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var path = CreateExistingOutput();
        var plan = writer.Plan(source, environment, options, token);
        Assert.Throws<NotSupportedException>(() => writer.ResolveFidelity(plan, token));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), token));
        AssertExistingOutput(path);
    }

    /// <summary>Creates a small existing artifact whose identity must survive any failed overwrite.</summary>
    private string CreateExistingOutput()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "existing.glb");
        File.WriteAllBytes(path, ExistingBytes);
        return path;
    }

    /// <summary>Checks both final bytes and absence of any leftover staging file or subdirectory.</summary>
    private void AssertExistingOutput(string path)
    {
        Assert.Equal(ExistingBytes, File.ReadAllBytes(path));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
    }

    /// <summary>Builds a native animated palette beside a driven ordinary descendant and a preceding metadata-only clip.</summary>
    /// <remarks>Internal so the saved-pose acceptance tests use the same small synthetic fixture.</remarks>
    internal static ModelDocument CreateSource(CancellationToken token, SceneAnimation? firstRaw = null,
        int[]? slots = null)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc53);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitX * 2, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitX * 2, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitX * 2, Vector4.One, Vector2.UnitY)
        ];
        var skinned = new ScenePrimitive("raw skin", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(slots ?? Slots, WeightBytes));
        var unskinned = new ScenePrimitive("ordinary descendant", vertices.Select(static vertex =>
            new SceneVertex(vertex.Position, Vector3.UnitX, vertex.Color, vertex.TexCoord)), [0, 1, 2]);
        Matrix4x4[] binds =
        [
            Matrix4x4.Identity, Matrix4x4.CreateTranslation(.003f, 0, 0),
            Matrix4x4.CreateTranslation(0, .005f, 0), Matrix4x4.CreateTranslation(0, 0, .007f)
        ];
        return new ModelDocument("granny2", "complete raw animation", [new SceneDefinition("scene", [0, 6])],
            [
                new SceneNode("animated root", frame, [1, 2, 3, 4, 5]), new SceneNode("joint", frame),
                new SceneNode("joint", frame), new SceneNode("joint", frame), new SceneNode("joint", frame),
                new SceneNode("ordinary descendant", identity, meshIndex: 1),
                new SceneNode("skinned", identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("skin", [skinned]), new SceneMesh("ordinary", [unskinned])], animations:
            [
                new SceneAnimation("same name", [], durationSeconds: 1,
                    events: [new SceneAnimationEvent(0, "retained metadata event")]),
                firstRaw ?? RawClip(1, token), RawClip(-1, token)
            ],
            skins: [new SceneSkin("original palette", JointNodes, binds, 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Preserves raw quaternion/translation controls while an independent ordinary track also affects geometry.</summary>
    private static SceneAnimation RawClip(float direction, CancellationToken token)
    {
        var rawRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, direction * .1f);
        var ordinaryRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, direction * .025f);
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, Times, [0, 0, 0, direction * .003f, 0, 0]),
            new SceneGrannyCurve(1, 4, Times, [0, 0, 0, 1, rawRotation.X, rawRotation.Y, rawRotation.Z, rawRotation.W]),
            null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        return new SceneAnimation("same name", [], transformTracks:
            [
                new SceneTransformTrack(5, SceneTransformProperty.Translation, Times,
                    [0, 0, 0, 0, direction * .002f, 0]),
                new SceneTransformTrack(5, SceneTransformProperty.Rotation, Times,
                    [0, 0, 0, 1, ordinaryRotation.X, ordinaryRotation.Y, ordinaryRotation.Z, ordinaryRotation.W])
            ],
            matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1);
    }

    /// <summary>Independently decodes each written draw and compares actual source positions and source normal arithmetic.</summary>
    private static (double Position, double Normal) CompareGeometry(ModelDocument source, ScenePoseWorkspace pose,
        ModelRoot graph, Animation? animation, float seconds, CancellationToken token)
    {
        double positionError = 0, normalError = 0;
        for (var instance = 0; instance < pose.Instances.Count; instance++)
        {
            var placement = pose.Instances[instance];
            var node = graph.LogicalNodes[placement.NodeIndex];
            var primitive = node.Mesh.Primitives[placement.PrimitiveIndex];
            var original = source.Meshes[placement.MeshIndex].Primitives[placement.PrimitiveIndex];
            var positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
            var normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
            var indices = placement.SkinIndex is null ? null : primitive.GetVertexAccessor("JOINTS_0").AsVector4Array();
            var weights = placement.SkinIndex is null
                ? null
                : primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array();
            for (var vertex = 0; vertex < positions.Count; vertex++)
            {
                var writtenMap = World(node, animation, seconds);
                if (placement.SkinIndex is not null)
                {
                    writtenMap = default;
                    for (var lane = 0; lane < 4; lane++)
                    {
                        var joint = (int)indices![vertex][lane];
                        writtenMap += node.Skin.InverseBindMatrices[joint] *
                                      World(node.Skin.Joints[joint], animation, seconds) * weights![vertex][lane];
                    }
                }

                var actual = Vector3.Transform(positions[vertex], writtenMap);
                positionError = Math.Max(positionError,
                    Vector3.Distance(pose.GetWorldPositions(instance).Span[vertex], actual));
                var sourceNormal = placement.SkinIndex is not null
                    ? RawNormal(source, pose, vertex, token)
                    : TransformNormal(original.Vertices[vertex].Normal, pose.WorldMatrices.Span[placement.NodeIndex]);
                normalError = Math.Max(normalError,
                    AngleDegrees(sourceNormal, TransformNormal(normals[vertex], writtenMap)));
            }
        }

        return (positionError, normalError);
    }

    /// <summary>Reads a source normal using the original ordered byte slots and actual published native palette.</summary>
    private static Vector3 RawNormal(ModelDocument source, ScenePoseWorkspace pose, int vertex, CancellationToken token)
    {
        var primitive = source.Meshes[0].Primitives[0];
        var skin = primitive.SkinInfluences!;
        return SceneGranny2SkinMath.TransformDirection(primitive.Vertices[vertex].Normal,
            skin.JointIndices.Skip(vertex * 4).Take(4).ToArray(),
            skin.Granny2FourWeightBytes!.Skip(vertex * 4).Take(4).ToArray(), pose.GetSkinMatrices(0).Span, token);
    }

    /// <summary>Selects actual decoded rest or animated worlds without depending on source certificates.</summary>
    private static Matrix4x4 World(Node node, Animation? animation, float seconds)
    {
        return animation is null ? node.WorldMatrix : node.GetWorldMatrix(animation, seconds);
    }

    /// <summary>Evaluates the ordinary inverse-transpose normal schedule of the decoded complete transform.</summary>
    private static Vector3 TransformNormal(Vector3 normal, Matrix4x4 map)
    {
        Assert.True(Matrix4x4.Invert(map, out var inverse));
        return Vector3.Normalize(Vector3.TransformNormal(normal, Matrix4x4.Transpose(inverse)));
    }

    /// <summary>Measures angular difference without confusing the original raw amplitude with normalized output.</summary>
    private static double AngleDegrees(Vector3 first, Vector3 last)
    {
        var x = (double)first.Y * last.Z - (double)first.Z * last.Y;
        var y = (double)first.Z * last.X - (double)first.X * last.Z;
        var z = (double)first.X * last.Y - (double)first.Y * last.X;
        var dot = (double)first.X * last.X + (double)first.Y * last.Y + (double)first.Z * last.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * (180 / Math.PI);
    }

    /// <summary>Requires the proven rest rows to bound the independently decoded rest geometry and amplitude.</summary>
    private static void AssertRestBounds(ModelFidelityReport report, (double Position, double Normal) observed)
    {
        var target = new SceneElementRef(SceneElementKind.Document);
        var position = Assert.Single(report.Rows,
            row => row.Target == target && row.FeatureId == "transform/granny2-static-position");
        var normal = Assert.Single(report.Rows,
            row => row.Target == target && row.FeatureId == "transform/granny2-static-normal");
        var length = Assert.Single(report.Rows,
            row => row.Target == target && row.FeatureId == "transform/granny2-static-normal-length");
        Assert.True(position.Bounds!.IsWithinLimit);
        Assert.True(normal.Bounds!.IsWithinLimit);
        Assert.Equal(.0005, position.Bounds.MaximumError);
        Assert.Equal(.1, normal.Bounds.MaximumError);
        Assert.InRange(observed.Position, 0, position.Bounds.ObservedError!.Value);
        Assert.InRange(observed.Normal, 0, normal.Bounds.ObservedError!.Value);
        Assert.Equal(ModelFidelityOutcome.Degraded, length.Outcome);
        Assert.InRange(length.Bounds!.ObservedError!.Value, .9999, 1.001);
    }

    /// <summary>
    ///     Requires the measured saved-pose row to state the limit and the same worst distance that an independent
    ///     SharpGLTF reading of the saved file finds at the same times.
    /// </summary>
    /// <param name="measured">The written report's saved-pose row.</param>
    /// <param name="independent">The largest distance this test decoded over every clip and sample.</param>
    private static void AssertSavedPose(ModelFidelityRow? measured, double independent)
    {
        Assert.NotNull(measured);
        Assert.Equal(ModelFidelityOutcome.Approximated, measured.Outcome);
        Assert.Equal(ModelGlbSavedPoseFidelity.MeasuredReason, measured.ReasonCode);
        Assert.Equal(.0005, measured.Bounds!.MaximumError);
        Assert.InRange(independent, 0, .0005);
        // Two readers of the same file differ only by float rounding, far below this tolerance.
        Assert.InRange(measured.Bounds.ObservedError!.Value, independent - .00001, independent + .00001);
        Assert.Contains("Measured in the saved file at write time", measured.Description, StringComparison.Ordinal);
        Assert.Contains(" mm from its source (limit 0.5 mm) in clip ", measured.Description, StringComparison.Ordinal);
        Assert.Contains("(node ", measured.Description, StringComparison.Ordinal);
    }

    /// <summary>Checks the saved nonexecuting source carrier, exact native controls, weights, normals and clip correspondence.</summary>
    private static void AssertMetadata(ModelRoot graph, ModelDocument source)
    {
        var metadata = graph.Extras[ModelGltfGranny2StaticMetadata.ExtrasName]!;
        Assert.Equal(3, metadata["version"]!.GetValue<int>());
        Assert.Equal("sourceMetadataOnly", metadata["execution"]!.GetValue<string>());
        Assert.Equal(source.Animations.Count, metadata["sourceAnimationCount"]!.GetValue<int>());
        var bytes = graph.LogicalBufferViews[metadata["binaryBufferView"]!.GetValue<int>()].Content.AsSpan();
        var clips = metadata["clips"]!.AsArray();
        Assert.Equal(source.Animations.Count, clips.Count);
        for (var index = 0; index < clips.Count; index++)
        {
            var clip = clips[index]!;
            Assert.Equal(index, clip["sourceAnimation"]!.GetValue<int>());
            Assert.Equal("same name", clip["name"]!.GetValue<string>());
            Assert.Equal(index == 0 ? null : index - 1, clip["preparedAnimation"]?.GetValue<int>());
            Assert.Equal(index == 0 ? null : index - 1, clip["outputAnimation"]?.GetValue<int>());
            AssertFloatBits(bytes, clip["durationByteOffset"]!.GetValue<int>(),
                source.Animations[index].DurationSeconds!.Value);
            if (index == 0)
            {
                Assert.Empty(clip["tracks"]!.AsArray());
                var retainedEvent = Assert.Single(clip["events"]!.AsArray())!;
                Assert.Equal(source.Animations[0].Events[0].Text, retainedEvent["text"]!.GetValue<string>());
                AssertFloatBits(bytes, retainedEvent["timeByteOffset"]!.GetValue<int>(),
                    source.Animations[0].Events[0].TimeSeconds);
                continue;
            }

            var track = Assert.Single(clip["tracks"]!.AsArray())!;
            Assert.Equal(0, track["sourceTrack"]!.GetValue<int>());
            Assert.Equal(0, track["sourceNode"]!.GetValue<int>());
            Assert.Equal(0, track["outputNode"]!.GetValue<int>());
            var helper = track["helperNode"]!.GetValue<int>();
            Assert.Equal(helper, graph.LogicalNodes[0].VisualParent.LogicalIndex);
            var raw = source.Animations[index].MatrixTracks[0].Granny2Srt!;
            Assert.Equal((int)raw.Components, track["components"]!.GetValue<int>());
            Assert.Equal(raw.BindingPrecision.ToString(), track["bindingPrecision"]!.GetValue<string>());
            Assert.Equal(raw.SamplingPrecision.ToString(), track["samplingPrecision"]!.GetValue<string>());
            Assert.Equal(raw.QuaternionMode.ToString(), track["quaternionMode"]!.GetValue<string>());
            AssertFrame(bytes, track["bindFrameByteOffset"]!.GetValue<int>(), raw.BindFrame);
            AssertCurve(bytes, track["translation"]!, raw.Translation!);
            AssertCurve(bytes, track["rotation"]!, raw.Rotation!);
        }

        var nodes = metadata["nodes"]!.AsArray();
        Assert.Equal(5, nodes.Count);
        foreach (var encoded in nodes)
        {
            var node = encoded!;
            var frame = source.Nodes[node["sourceNode"]!.GetValue<int>()].Granny2Transform!.Value;
            Assert.Equal((int)frame.Components, node["components"]!.GetValue<int>());
            AssertFrame(bytes, node["frameByteOffset"]!.GetValue<int>(), frame.Transform);
        }

        var primitive = Assert.Single(metadata["primitives"]!.AsArray(),
            static value => value!["sourceMesh"]!.GetValue<int>() == 0)!;
        var weights = primitive["weightByteOffset"]!.GetValue<int>();
        Assert.Equal(WeightBytes, bytes.Slice(weights, WeightBytes.Length).ToArray());
        AssertFloatBits(bytes, primitive["normalByteOffset"]!.GetValue<int>(), 2);
    }

    /// <summary>Checks every retained original knot and control bit rather than matching only counts or filenames.</summary>
    private static void AssertCurve(ReadOnlySpan<byte> bytes, JsonNode encoded, SceneGrannyCurve source)
    {
        Assert.Equal(source.Degree, encoded["degree"]!.GetValue<int>());
        Assert.Equal(source.ComponentCount, encoded["width"]!.GetValue<int>());
        var knots = encoded["knotsByteOffset"]!.GetValue<int>();
        var controls = encoded["controlsByteOffset"]!.GetValue<int>();
        for (var key = 0; key < source.Times.Count; key++)
        {
            AssertFloatBits(bytes, knots + key * sizeof(float), source.Times[key]);
        }

        for (var lane = 0; lane < source.ControlPoints.Count; lane++)
        {
            AssertFloatBits(bytes, controls + lane * sizeof(float), source.ControlPoints[lane]);
        }
    }

    /// <summary>Checks complete original translation, quaternion amplitude and scene-row scale/shear storage.</summary>
    private static void AssertFrame(ReadOnlySpan<byte> bytes, int offset, SceneGrannySrt frame)
    {
        var scale = frame.ScaleShear;
        ReadOnlySpan<float> values =
        [
            frame.Translation.X, frame.Translation.Y, frame.Translation.Z,
            frame.Rotation.X, frame.Rotation.Y, frame.Rotation.Z, frame.Rotation.W,
            scale.M11, scale.M12, scale.M13, scale.M21, scale.M22, scale.M23, scale.M31, scale.M32, scale.M33
        ];
        for (var lane = 0; lane < values.Length; lane++)
        {
            AssertFloatBits(bytes, offset + lane * sizeof(float), values[lane]);
        }
    }

    /// <summary>Compares an original Float32 lane against the exact little-endian source payload.</summary>
    private static void AssertFloatBits(ReadOnlySpan<byte> bytes, int offset, float expected)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(expected),
            BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(offset, sizeof(float))));
    }

    /// <summary>Cancels synchronously at the real final staging boundary after the geometry and metadata were prepared.</summary>
    private sealed class CancelAtStage(CancellationTokenSource cancellation) : IProgress<ModelWriteProgress>
    {
        internal bool ReachedStage { get; private set; }

        /// <summary>Cancels only the requested final staging boundary and records that it was actually reached.</summary>
        public void Report(ModelWriteProgress value)
        {
            if (value.Phase != "stage")
            {
                return;
            }

            ReachedStage = true;
            cancellation.Cancel();
        }
    }
}
