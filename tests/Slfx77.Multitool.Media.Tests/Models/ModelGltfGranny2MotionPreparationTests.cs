// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks that optional motion preparation is charged only after a useful raw-skin position rejection.</summary>
public sealed class ModelGltfGranny2MotionPreparationTests
{
    private static readonly float[] Times = [0, 1];
    private static readonly int[] Roots = [0, 1];
    private static readonly int[] Joint = [0];
    private static readonly int[] Slots = new int[12];
    private static readonly byte[] Bytes = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];

    /// <summary>An already acceptable interval spends exactly the unchanged original source admission work.</summary>
    [Fact]
    public void AcceptedRawWindowDoesNotPrepareOptionalMotion()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);

        var result = evidence.MeasureWindowForAdmission(fixture.Written, fixture.Map, 0, .5f, .500001f, 0, token);

        Assert.NotNull(result);
        Assert.InRange(result.MaximumPositionError, 0, .0005);
        Assert.InRange(result.MaximumNormalErrorDegrees, 0, .1);
        Assert.Equal(1, evidence.Attempts);
        var progress = Snapshot(evidence);
        Assert.Equal(3L, progress["visitedVertices"]);
        Assert.Equal(OriginalSourceWork(fixture.Source, .5f, .500001f, token), progress["sourceWork"]);
    }

    /// <summary>A completed normal rejection avoids motion graphs even when the raw position bound also fails.</summary>
    [Fact]
    public void NormalRejectionDoesNotSpendOptionalPositionWork()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(true, token);
        var complete = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var admission = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);

        var result = complete.MeasureWindow(fixture.Written, fixture.Map, 0, .25f, .75f, token);
        Assert.True(result.MaximumPositionError > .0005);
        Assert.True(result.MaximumNormalErrorDegrees > 89);
        Assert.Null(admission.MeasureWindowForAdmission(fixture.Written, fixture.Map, 0, .25f, .75f, 0, token));

        var expectedWork = OriginalSourceWork(fixture.Source, .25f, .75f, token);
        Assert.Equal(1, complete.Attempts);
        Assert.Equal(1, admission.Attempts);
        Assert.Equal(expectedWork, Snapshot(complete)["sourceWork"]);
        var rejected = Snapshot(admission);
        Assert.Equal(expectedWork, rejected["sourceWork"]);
        Assert.Equal(1L, rejected["visitedVertices"]);
        Assert.Equal(0, rejected["acceptedWindows"]);
    }

    /// <summary>A useful retry retains both charged attempts and visits all geometry before accepting common movement.</summary>
    [Fact]
    public void PositionRetryCompletesEveryVertexAndRetainsBothCharges()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);

        var result = evidence.MeasureWindowForAdmission(fixture.Written, fixture.Map, 0, .25f, .75f, 0, token);

        Assert.NotNull(result);
        Assert.InRange(result.MaximumPositionError, 0, .0005);
        Assert.InRange(result.MaximumNormalErrorDegrees, 0, .1);
        Assert.Equal(2, evidence.Attempts);
        var progress = Snapshot(evidence);
        Assert.Equal(4L, progress["visitedVertices"]);
        Assert.True(Assert.IsType<int>(progress["sourceWork"]) > OriginalSourceWork(fixture.Source, .25f, .75f, token));
        Assert.Equal(Bytes, fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>A complete vertex scan retains the first rejected original skin and copied slots after later buffer reuse.</summary>
    [Fact]
    public void PaletteRetryRetainsFirstRejectedVertexSlots()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token, varyVertexJoints: true);
        var written = OffsetWrittenTranslations(fixture.Written);
        const float first = .5f;
        var last = MathF.BitIncrement(first);
        var range = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(fixture.Source, token),
            0, first, last, cancellationToken: token);
        var output = ModelGltfHierarchyLocals.Output(fixture.Plan.Coordinates, token);
        var sourceNodes = Enumerable.Range(0, fixture.Source.Nodes.Count).ToArray();
        var nodes = ModelGltfWrittenHierarchyBounds.Enclose(written, sourceNodes, 0, first, last, output, token);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices, nodes, output, token);
        var indexed = sourceNodes.ToDictionary(node => node, node => hierarchy[node]);
        const int skinIndex = 1;
        Assert.Equal(skinIndex, fixture.Source.Nodes[1].SkinIndex);
        var skin = fixture.Source.Skins[skinIndex];
        var palette = SceneSkinPositionCertificate.PrepareSourcePalettes(
            skin.JointNodeIndices.Select(node => hierarchy[node]).ToArray(), skin.InverseBindMatrices,
            range.SkinMatrices[skinIndex], output, token);
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(sourceNodes.Length, 2, 12, 3));
        var measurement = new ModelGltfGranny2StaticMeasurement(fixture.Plan, written, range, indexed, output,
            progress, stopAfterExceededAllowance: false);

        measurement.VisitNodeRange(1, palette, range.SkinMatrices[skinIndex],
            new ModelGltfSkinInfluenceCache(palette), null, token);

        Assert.True(measurement.NeedsPositionMotion);
        Assert.False(measurement.Declined);
        Assert.True(measurement.MaximumPositionError > .0005);
        var snapshot = new OperationCanceledException();
        progress.Attach(snapshot);
        Assert.Equal(3L, Assert.IsType<Dictionary<string, object?>>(
            snapshot.Data[ModelGltfHierarchyProgress.DataKey])["visitedVertices"]);
        var firstCharges = new List<int>();
        var expected = SceneSourcePoseBounds.RefineNativePalette(range, skinIndex, [0, 0, 0, 0],
            chargeWork: firstCharges.Add, cancellationToken: token);
        var lastCharges = new List<int>();
        _ = SceneSourcePoseBounds.RefineNativePalette(range, skinIndex, [1, 1, 1, 1],
            chargeWork: lastCharges.Add, cancellationToken: token);
        var actualCharges = new List<int>();
        var actual = measurement.RefineRejectedNativePalette(SceneSourcePoseBounds.MaximumWorkItems, actualCharges.Add, token);

        Assert.NotEmpty(firstCharges);
        Assert.Empty(lastCharges);
        Assert.Equal(firstCharges, actualCharges);
        Assert.Same(fixture.Source, actual.Document);
        Assert.Same(range.SkinMatrices[0], actual.SkinMatrices[0]);
        Assert.Same(range.SkinMatrices[skinIndex][1], actual.SkinMatrices[skinIndex][1]);
        Assert.Equal(expected.SkinMatrices[skinIndex][0].Components, actual.SkinMatrices[skinIndex][0].Components);
    }

    /// <summary>A normal refusal remains a failure after the one allowed retry, while normal-only windows never retry.</summary>
    /// <param name="broad">Whether original raw position evidence already exceeds its allowance.</param>
    /// <param name="admission">Whether the caller permits early rejection instead of requiring complete maxima.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UnprovedNormalCannotBecomePartialEvidence(bool broad, bool admission)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var singular = SingularWrittenScale(fixture.Written);
        var baseline = new ModelGltfGranny2StaticEvidence(fixture.Plan, singular, token);
        var originalFailure = Assert.Throws<NotSupportedException>(() =>
            baseline.MeasureWindow(singular, fixture.Map, 0, .5f, .5f, token));
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, singular, token);
        var first = broad ? .25f : .5f;
        var last = broad ? .75f : .500001f;

        var failure = Assert.Throws<NotSupportedException>(() =>
        {
            if (admission) _ = evidence.MeasureWindowForAdmission(singular, fixture.Map, 0, first, last, 0, token);
            else _ = evidence.MeasureWindow(singular, fixture.Map, 0, first, last, token);
        });

        Assert.Equal(originalFailure.Message, failure.Message);
        Assert.Equal(broad ? 2 : 1, evidence.Attempts);
        var progress = Snapshot(evidence);
        Assert.Equal(broad ? 2L : 1L, progress["visitedVertices"]);
        Assert.Equal(0, progress["acceptedWindows"]);
        var originalWork = OriginalSourceWork(fixture.Source, first, last, token);
        var work = Assert.IsType<int>(progress["sourceWork"]);
        if (broad) Assert.True(work > originalWork);
        else Assert.Equal(originalWork, work);
    }

    /// <summary>A finite widened factor can refuse the first normal proof and succeed only with a fresh contracted palette.</summary>
    [Fact]
    public void FreshMotionPassResolvesDeferredNormalBoxRefusal()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var range = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(fixture.Source, token),
            0, .25f, .75f, cancellationToken: token);
        var output = ModelGltfHierarchyLocals.Output(fixture.Plan.Coordinates, token);
        var prepared = ModelGltfWrittenHierarchyBounds.Prepare(fixture.Written, Roots, 0, output, token);
        var nodes = prepared.Enclose(.25f, .75f, token, true).ToArray();
        var factors = nodes[0].DestinationFactors.ToArray();
        var lanes = factors[0].Components.ToArray();
        // This larger finite image still encloses the actual identity scale. Independent interval
        // normal inversion must refuse its zero-inclusive determinant until motion contracts it.
        lanes[0] = Bound.FromBounds(-.5, 2.5);
        factors[0] = new SceneAffineMatrixEnvelope(lanes);
        var parent = Assert.Single(Enumerable.Range(0, fixture.Written.Nodes.Count),
            node => fixture.Written.Nodes[node].Children.Contains(0));
        Assert.Equal(fixture.Plan.GrannySrt.Recipes[0].HelperNodeIndex, parent);
        int[] factorNodes = [0, parent];
        Assert.Equal(factors.Length, factorNodes.Length);
        var motions = factorNodes.Select(node => SceneTrsLocalMotion.TryCreate(fixture.Written.Nodes[node],
            fixture.Written.Animations[0].TransformTracks.Where(track => track.NodeIndex == node).ToArray(),
            .25f, .75f, token)).ToArray();
        Assert.All(motions, static motion => Assert.NotNull(motion));
        nodes[0] = new SceneHierarchyDestinationNode(nodes[0].ParentIndex, factors,
            motions.Select(static motion => motion!).ToArray());
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices, nodes, output, token);
        var indexed = new Dictionary<int, SceneHierarchyNodeError> { [0] = hierarchy[0], [1] = hierarchy[1] };
        Matrix4x4[] binds = [Matrix4x4.Identity];
        var firstPalette = SceneSkinPositionCertificate.PrepareSourcePalettes([hierarchy[0]], binds,
            range.SkinMatrices[0], output, token);
        var first = new ModelGltfGranny2StaticMeasurement(fixture.Plan, fixture.Written, range, indexed, output,
            stopAfterExceededAllowance: true) { AllowDeferredNormalRetry = true };

        first.VisitNodeRange(1, firstPalette, range.SkinMatrices[0], new ModelGltfSkinInfluenceCache(firstPalette), null, token);

        Assert.True(first.Declined);
        Assert.True(first.NeedsPositionMotion);
        Assert.NotNull(first.DeferredNormalFailure);
        Assert.IsType<NotSupportedException>(first.DeferredNormalFailure.SourceException);
        Assert.True(first.MaximumPositionError > .0005);
        var comparison = SceneGranny2MotionComparison.TryCreate(range, Roots, nodes, output,
            SceneSourcePoseBounds.MaximumWorkItems, _ => { }, token);
        Assert.NotNull(comparison);
        var retryPalette = SceneSkinPositionCertificate.PrepareSourcePalettes([hierarchy[0]], binds,
            range.SkinMatrices[0], output, token);
        var motion = comparison.TryPrepareSkin(0, Joint, binds, retryPalette, token);
        Assert.NotNull(motion);
        var retry = new ModelGltfGranny2StaticMeasurement(fixture.Plan, fixture.Written, range, indexed, output,
            stopAfterExceededAllowance: true) { PositionMotion = motion };

        retry.VisitNodeRange(1, retryPalette, range.SkinMatrices[0], new ModelGltfSkinInfluenceCache(retryPalette), null, token);

        Assert.False(retry.Declined);
        Assert.Null(retry.DeferredNormalFailure);
        Assert.InRange(retry.MaximumPositionError, 0, .0005);
        Assert.InRange(retry.MaximumNormalErrorDegrees, 0, .1);
    }

    /// <summary>Retains actual candidate channels and source identity while making every written scale singular.</summary>
    private static ModelDocument SingularWrittenScale(ModelDocument written)
    {
        var clip = written.Animations[0];
        var tracks = clip.TransformTracks.Select(track => track.Property == SceneTransformProperty.Scale
            ? new SceneTransformTrack(track.NodeIndex, track.Property, track.Times,
                new float[track.Values.Count], track.Interpolation) : track);
        return new ModelDocument(written.SourceFormat, written.Name, written.Scenes, written.Nodes, written.Meshes,
            animations: [new SceneAnimation(clip.Name, [], transformTracks: tracks, durationSeconds: clip.DurationSeconds)],
            skins: written.Skins, units: written.Units, sourceBasis: written.SourceBasis);
    }

    /// <summary>Offsets emitted translation channels so a small source window has a definite position-only mismatch.</summary>
    /// <param name="written">The existing prepared fixture document.</param>
    /// <returns>The same geometry and identities with translated ordinary animation values.</returns>
    private static ModelDocument OffsetWrittenTranslations(ModelDocument written)
    {
        var clip = written.Animations[0];
        var tracks = clip.TransformTracks.Select(track => track.Property == SceneTransformProperty.Translation
            ? new SceneTransformTrack(track.NodeIndex, track.Property, track.Times,
                track.Values.Select((value, lane) => lane % 3 == 0 ? value + .01f : value).ToArray(), track.Interpolation)
            : track);
        return new ModelDocument(written.SourceFormat, written.Name, written.Scenes, written.Nodes, written.Meshes,
            animations: [new SceneAnimation(clip.Name, [], transformTracks: tracks, durationSeconds: clip.DurationSeconds)],
            skins: written.Skins, units: written.Units, sourceBasis: written.SourceBasis);
    }

    /// <summary>Measures the original transform admission independently of optional destination or motion preparation.</summary>
    private static int OriginalSourceWork(ModelDocument source, float first, float last, CancellationToken token)
    {
        var work = 0;
        _ = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(source, token), 0, first, last,
            null, SceneSourcePoseBounds.MaximumWorkItems, count => work += count, token);
        return work;
    }

    /// <summary>Reads owned diagnostic counters without altering the evidence owner's state.</summary>
    private static Dictionary<string, object?> Snapshot(ModelGltfGranny2StaticEvidence evidence)
    {
        var snapshot = new OperationCanceledException();
        evidence.Progress.Attach(snapshot);
        return Assert.IsType<Dictionary<string, object?>>(snapshot.Data[ModelGltfHierarchyProgress.DataKey]);
    }

    /// <summary>Uses the existing native-sample, affine-factor, helper-channel and coordinate-root preparation pipeline.</summary>
    /// <param name="changeWrittenNormal">Whether the written normals intentionally differ.</param>
    /// <param name="token">Cancels fixture preparation.</param>
    /// <param name="varyVertexJoints">Adds an unrelated skin and a constant second joint used by later vertices.</param>
    /// <returns>Corresponding original, candidate, written and animation-map owners.</returns>
    private static Fixture Prepare(bool changeWrittenNormal, CancellationToken token, bool varyVertexJoints = false)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc53);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        int[] slots = varyVertexJoints ? [0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1] : Slots;
        var primitive = new ScenePrimitive("raw skin", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(slots, Bytes));
        var clip = new SceneAnimation("linear", [], matrixTracks:
            [new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                new SceneGrannyCurve(1, 3, Times, [0, 0, 0, 1, 0, 0]), null, null,
                SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token))], durationSeconds: 1);
        int[] roots = varyVertexJoints ? [3, 1] : Roots;
        SceneNode[] sourceNodes = varyVertexJoints
            ? [new SceneNode("joint", frame), new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 1),
                new SceneNode("constant joint", frame),
                new SceneNode("joint root", Matrix4x4.Identity, children: [0, 2])]
            : [new SceneNode("joint", frame), new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)];
        SceneSkin[] skins = varyVertexJoints
            ? [new SceneSkin("unrelated", [2], [Matrix4x4.Identity], 2),
                new SceneSkin("skin", [0, 2], [Matrix4x4.Identity, Matrix4x4.Identity])]
            : [new SceneSkin("skin", Joint, [Matrix4x4.Identity], 0)];
        var source = new ModelDocument("granny2", "motion preparation", [new SceneDefinition("scene", roots)],
            sourceNodes,
            [new SceneMesh("skin", [primitive])], animations: [clip],
            skins: skins,
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
        SceneValidation.ValidateStructure(source, token);
        var options = new ModelConvertOptions();
        var coordinates = ModelGltfCoordinates.Plan(source, options, token);
        var layers = ModelGltfLayers.Plan(source, options.Layers, token);
        var draw = ModelGltfDrawSelection.Plan(source, layers, token);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var recipes = new Dictionary<int, ModelGltfAffineNode> { [0] = new(source.Nodes.Count, identity, identity, 0, 0) };
        var track = clip.MatrixTracks[0];
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, token);
        var factors = new ModelGltfGrannySrtPlan(recipes,
            [new ModelGltfGrannySrtTrack(0, 0, track, ModelGltfAnimatedAffineConversion.Lower(input, token))], [], [0], source);
        var nodes = source.Nodes.Select(node => new SceneNode(node.Name, node.LocalTransform,
            node.Children, node.MeshIndex, skinIndex: node.SkinIndex)).ToArray();
        var writtenPrimitive = new ScenePrimitive(primitive.Name, vertices.Select(vertex => new SceneVertex(vertex.Position,
            changeWrittenNormal ? Vector3.UnitX : vertex.Normal, vertex.Color, vertex.TexCoord)), primitive.Indices,
            skinInfluences: new SceneSkinInfluences(4, primitive.SkinInfluences!.JointIndices, primitive.SkinInfluences.Weights));
        var candidate = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes,
            [new SceneMesh("skin", [writtenPrimitive])], animations:
            [new SceneAnimation(clip.Name, [], transformTracks:
                ModelGltfGrannySrtAnimation.Channels(source, 0, factors, [], token), durationSeconds: 1)],
            skins: source.Skins, units: source.Units, sourceBasis: source.SourceBasis);
        var plan = new ModelGlbPlan(source, new ModelGlbEnvironment(new ModelGlbWriter(), 1_048_576), options,
            coordinates, layers, draw, new Dictionary<int, ModelGltfMaterialPlan>(), new Dictionary<int, ModelGltfImagePlan>(),
            recipes, new ModelFidelityReport([], token), [], token) { Granny2StaticDestination = candidate, GrannySrt = factors };
        var written = ModelGltfCoordinates.Apply(ModelGltfAffineLowering.Apply(candidate, recipes, token), coordinates, token);
        SceneValidation.ValidateStructure(written, token);
        return new Fixture(source, plan, written, ModelGltfAnimationMap.Create(1, Joint, [], token));
    }

    /// <summary>Retains exact original, candidate and animation identities throughout each behavioral check.</summary>
    private sealed record Fixture(ModelDocument Source, ModelGlbPlan Plan, ModelDocument Written, ModelGltfAnimationMap Map);
}
