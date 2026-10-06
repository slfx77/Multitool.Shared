// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks synchronized raw geometry windows against the actual factored and encoded candidate.</summary>
public sealed class ModelGltfGranny2WindowEvidenceTests
{
    private static readonly float[] Times = [0, 1];
    private static readonly float[] PointTime = [0];
    private static readonly float[] ZeroTranslation = [0, 0, 0];
    private static readonly float[] InteriorTimes = [0, .5f, 1];
    private static readonly int[] PreparedSources = [1, 2];
    private static readonly int[] WrongPreparedSources = [0, 1];
    private static readonly int[] JointNodes = [1, 2, 3, 4];
    private static readonly int[] Slots = [0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2, 3];
    private static readonly byte[] WeightBytes = [128, 64, 32, 31, 128, 64, 32, 31, 128, 64, 32, 31];
    private static readonly byte[] ZeroSlotWeightBytes = [128, 96, 31, 0, 128, 96, 31, 0, 128, 96, 31, 0];
    private static readonly int[] DrawnNodes = [5, 6];
    private static readonly string[] AnimatedFeatures =
        ["transform/granny2-animated-position", "transform/granny2-animated-normal", "transform/granny2-animated-normal-length"];
    private static readonly string[] UnverifiedReasons =
    [
        ModelGltfUnverifiedDiagnostic.PositionReason, ModelGltfUnverifiedDiagnostic.NormalReason,
        ModelGltfUnverifiedDiagnostic.LengthReason
    ];

    /// <summary>Missing prepared clips and duplicate names cannot confuse the original and encoded playback identities.</summary>
    [Fact]
    public void AnimatedRawSkinAndUnskinnedDescendantUseTheMappedWrittenClip()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(fixture.Written, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(fixture.Source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.All(graph.LogicalAnimations, static clip => Assert.Equal("same name", clip.Name));
        Assert.Null(fixture.Map.PreparedIndex(0));

        for (var sourceClip = 1; sourceClip <= 2; sourceClip++)
        {
            var window = evidence.MeasureWindow(fixture.Written, fixture.Map, sourceClip, .5f, .500001f, token);
            Assert.Equal(sourceClip, window.SourceAnimationIndex);
            Assert.Equal(sourceClip - 1, window.PreparedAnimationIndex);
            Assert.Equal(.5f, window.StartSeconds);
            Assert.Equal(.500001f, window.StopSeconds);
            Assert.InRange(window.MaximumPositionError, 0, .0005);
            Assert.InRange(window.MaximumNormalErrorDegrees, 0, .1);
            Assert.InRange(window.MaximumRawNormalLengthChange, .99999, 1.0001);
            var animation = graph.LogicalAnimations[sourceClip - 1];
            foreach (var seconds in new[] { window.StartSeconds, window.StopSeconds })
            {
                evaluator.EvaluateClip(pose, sourceClip, seconds, token);
                Assert.InRange(Math.Abs(pose.WorldMatrices.Span[0].M41 - (sourceClip == 1 ? seconds : -seconds)), 0, 1e-6);
                foreach (var node in DrawnNodes)
                {
                    var instance = Assert.Single(Enumerable.Range(0, pose.Instances.Count),
                        index => pose.Instances[index].NodeIndex == node);
                    var primitive = Assert.Single(graph.LogicalNodes[node].Mesh.Primitives);
                    var positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
                    for (var vertex = 0; vertex < positions.Count; vertex++)
                    {
                        var actual = node == 5
                            ? Vector3.Transform(positions[vertex], graph.LogicalNodes[node].GetWorldMatrix(animation, seconds))
                            : ReadSkinPosition(graph.LogicalNodes[node].Skin, primitive, animation, vertex, seconds);
                        Assert.InRange(Vector3.Distance(pose.GetWorldPositions(instance).Span[vertex], actual),
                            0, window.MaximumPositionError);
                    }
                }
            }
        }

        Assert.Equal(2, evidence.Attempts);
        Assert.Same(fixture.Source, fixture.Plan.Document);
        Assert.Same(fixture.Source, fixture.Plan.Layers.Source);
        Assert.NotNull(fixture.Source.Nodes[0].Granny2Transform);
        Assert.Equal(WeightBytes, fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
        Assert.Empty(fixture.Source.Animations[1].MatrixTracks[0].Matrices);
        Assert.Equal(1f, fixture.Source.Animations[1].MatrixTracks[0].Granny2Srt!.Translation!.ControlPoints[3]);
    }

    /// <summary>Refinement reduces broad bounds, actual changed output increases error, and failed attempts remain charged.</summary>
    [Fact]
    public void RefinementRetainsFailedAttemptsAndReadsActualWrittenControls()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var broad = evidence.MeasureWindow(fixture.Written, fixture.Map, 1, 0, 1, token);
        Assert.Equal(1, evidence.Attempts);
        var first = evidence.MeasureWindow(fixture.Written, fixture.Map, 1, .5f, .5f, token);
        var narrow = evidence.MeasureWindow(fixture.Written, fixture.Map, 1, .5f, .500001f, token);
        Assert.True(broad.MaximumPositionError > .5);
        Assert.True(broad.MaximumPositionError > narrow.MaximumPositionError);
        Assert.True(narrow.MaximumPositionError >= first.MaximumPositionError);

        var changed = ChangeWrittenTranslation(fixture.Written, .01f);
        var changedWindow = evidence.MeasureWindow(changed, fixture.Map, 1, .5f, .5f, token);
        Assert.True(changedWindow.MaximumPositionError > .009);
        Assert.True(changedWindow.MaximumPositionError > first.MaximumPositionError);
        Assert.Equal(4, evidence.Attempts);
        var singular = ChangeWrittenScaleToZero(fixture.Written);
        Assert.Throws<NotSupportedException>(() => evidence.MeasureWindow(singular, fixture.Map, 1, .5f, .5f, token));
        Assert.Equal(5, evidence.Attempts);
        var repeated = evidence.MeasureWindow(fixture.Written, fixture.Map, 1, .5f, .5f, token);
        Assert.Equal(first.MaximumPositionError, repeated.MaximumPositionError);
        Assert.Equal(first.MaximumNormalErrorDegrees, repeated.MaximumNormalErrorDegrees);
        Assert.Equal(6, evidence.Attempts);
    }

    /// <summary>Clip identities, positions and written normals are independently checked on every candidate attempt.</summary>
    [Fact]
    public void ClipIdentityAndGeometryChangesCannotReuseEarlierEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var wrong = ModelGltfAnimationMap.Create(3, WrongPreparedSources, [], token);
        Assert.True(evidence.MeasureWindow(fixture.Written, wrong, 1, .5f, .5f, token).MaximumPositionError > .9);
        var wrongCount = ModelGltfAnimationMap.Create(4, PreparedSources, [], token);
        Assert.Throws<InvalidDataException>(() => evidence.MeasureWindow(fixture.Written, wrongCount, 1, .5f, .5f, token));

        var meshes = fixture.Written.Meshes.ToArray();
        var original = meshes[0].Primitives[0];
        var vertices = original.Vertices.ToArray();
        var vertex = vertices[0];
        vertices[0] = new SceneVertex(vertex.Position + Vector3.UnitX, vertex.Normal, vertex.Color, vertex.TexCoord);
        meshes[0] = new SceneMesh("changed", [new ScenePrimitive(original.Name, vertices, original.Indices,
            skinInfluences: original.SkinInfluences)]);
        var changed = Copy(fixture.Written, meshes: meshes);
        Assert.Throws<NotSupportedException>(() => evidence.MeasureWindow(changed, fixture.Map, 1, .5f, .5f, token));
        vertices[0] = new SceneVertex(vertex.Position, Vector3.UnitX, vertex.Color, vertex.TexCoord);
        meshes[0] = new SceneMesh("changed normal", [new ScenePrimitive(original.Name, vertices, original.Indices,
            skinInfluences: original.SkinInfluences)]);
        var changedNormal = Copy(fixture.Written, meshes: meshes);
        Assert.True(evidence.MeasureWindow(changedNormal, fixture.Map, 1, .5f, .5f, token).MaximumNormalErrorDegrees > 89);
        Assert.InRange(evidence.MeasureWindow(fixture.Written, fixture.Map, 1, .5f, .5f, token).MaximumPositionError, 0, .0005);
    }

    /// <summary>Pre-cancellation returns no window, preserves source storage and leaves the owner usable afterward.</summary>
    [Fact]
    public void CancellationDoesNotPublishOrPoisonTheNextWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            evidence.MeasureWindow(fixture.Written, fixture.Map, 1, .5f, .5f, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(1, data["clip"]);
        Assert.Equal("admission", data["stage"]);
        Assert.Collection(Assert.IsType<float[]>(data["window"]), first => Assert.Equal(.5f, first), last => Assert.Equal(.5f, last));
        Assert.Equal(0, data["attempts"]);
        Assert.Null(data["node"]);
        Assert.Equal(0, evidence.Attempts);
        Assert.InRange(evidence.MeasureWindow(fixture.Written, fixture.Map, 1, .5f, .5f, token).MaximumPositionError, 0, .0005);
        Assert.Equal(1, evidence.Attempts);
        Assert.Equal(WeightBytes, fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>Real source, written hierarchy and vertex visits feed diagnostics without accepting a partial clip.</summary>
    [Fact]
    public void WindowProgressUsesOriginalGeometryAndClearsItBeforeCanceledRest()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        _ = evidence.MeasureWindow(fixture.Written, fixture.Map, 2, .5f, .5f, 3, token);
        var snapshot = new OperationCanceledException();
        evidence.Progress.Attach(snapshot);
        var data = Assert.IsType<Dictionary<string, object?>>(snapshot.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(2, data["clip"]);
        Assert.Equal(3, data["pendingSiblings"]);
        Assert.Equal("geometry", data["stage"]);
        Assert.Equal(6, data["node"]);
        Assert.Equal(0, data["primitive"]);
        Assert.Equal(2, data["vertex"]);
        Assert.Equal(6L, data["visitedVertices"]);
        Assert.True(Assert.IsType<int>(data["sourceWork"]) > 0);
        Assert.Equal(0, data["acceptedWindows"]);

        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() => evidence.MeasureRest(fixture.Written, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        var rest = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(-1, rest["clip"]);
        Assert.Null(rest["window"]);
        Assert.Equal("source", rest["stage"]);
        Assert.Null(rest["node"]);
        Assert.Null(rest["primitive"]);
        Assert.Null(rest["vertex"]);
        Assert.Equal(2, rest["attempts"]);
        Assert.Equal(1, data["attempts"]);
        Assert.Equal(WeightBytes, fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>Broad and singleton admission failures stop geometry visits without exposing incomplete maxima.</summary>
    [Fact]
    public void RejectedAdmissionStopsVisitsWhileCompleteMeasurementRetainsAllVertices()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(token);
        var complete = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var admission = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        Assert.True(complete.MeasureWindow(fixture.Written, fixture.Map, 1, 0, 1, token).MaximumPositionError > .0005);
        Assert.Null(admission.MeasureWindowForAdmission(fixture.Written, fixture.Map, 1, 0, 1, 0, token));
        Assert.Equal(6L, ProgressData(complete)["visitedVertices"]);
        Assert.Equal(1L, ProgressData(admission)["visitedVertices"]);
        var broadWork = Assert.IsType<int>(ProgressData(complete)["sourceWork"]);
        Assert.Equal(broadWork, Assert.IsType<int>(ProgressData(admission)["sourceWork"]));

        var changed = ChangeWrittenTranslation(fixture.Written, .01f);
        Assert.True(complete.MeasureWindow(changed, fixture.Map, 1, .5f, .5f, token).MaximumPositionError > .009);
        Assert.Null(admission.MeasureWindowForAdmission(changed, fixture.Map, 1, .5f, .5f, 0, token));
        var completeData = ProgressData(complete);
        var admissionData = ProgressData(admission);
        Assert.Equal(12L, completeData["visitedVertices"]);
        Assert.Equal(2L, admissionData["visitedVertices"]);
        Assert.Equal(2, admission.Attempts);
        Assert.Equal(complete.Attempts, admission.Attempts);
        var completeWork = Assert.IsType<int>(completeData["sourceWork"]);
        var admissionWork = Assert.IsType<int>(admissionData["sourceWork"]);
        Assert.True(admissionWork > broadWork);
        // Full measurement reaches the skin's optional singleton witness; early decline stops at the rigid placement.
        Assert.True(completeWork > admissionWork);
        Assert.Equal(0, admissionData["acceptedWindows"]);
    }

    /// <summary>Admitted ranges and points retain exact complete bounds and validate even zero-weight joint slots.</summary>
    [Fact]
    public void AcceptedAdmissionMatchesCompleteEvidenceIncludingZeroSlots()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(ZeroSlotWeightBytes, 1, token);
        var complete = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var admission = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        ReadOnlySpan<float> stops = [.5f, .500001f];
        foreach (var stop in stops)
        {
            var expected = complete.MeasureWindow(fixture.Written, fixture.Map, 1, .5f, stop, token);
            var actual = admission.MeasureWindowForAdmission(fixture.Written, fixture.Map, 1, .5f, stop, 0, token);
            Assert.NotNull(actual);
            Assert.Equal(expected, actual);
        }
        Assert.Equal(12L, ProgressData(admission)["visitedVertices"]);
        var meshes = fixture.Written.Meshes.ToArray();
        var primitive = meshes[0].Primitives[0];
        var lanes = primitive.SkinInfluences!;
        var indices = lanes.JointIndices.ToArray();
        Assert.Equal(0f, lanes.Weights[3]);
        indices[3] = 2;
        meshes[0] = new SceneMesh("changed zero slot", [new ScenePrimitive(primitive.Name, primitive.Vertices, primitive.Indices,
            skinInfluences: new SceneSkinInfluences(4, indices, lanes.Weights))]);
        var changed = Copy(fixture.Written, meshes: meshes);
        var expectedFailure = Assert.Throws<NotSupportedException>(() => complete.MeasureWindow(changed, fixture.Map, 1, .5f, .5f, token));
        var actualFailure = Assert.Throws<NotSupportedException>(() => admission.MeasureWindowForAdmission(changed, fixture.Map, 1, .5f, .5f, 0, token));
        Assert.Equal(expectedFailure.Message, actualFailure.Message);
        Assert.Equal(ZeroSlotWeightBytes, fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>A declined singleton drives native resampling, followed by complete accepted replacement evidence.</summary>
    [Fact]
    public void SingletonDeclineRequestsNativeKeysBeforeCompletingTheClip()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(WeightBytes, 1f / 16384, token);
        Assert.Same(fixture.Source.Animations, fixture.Plan.GrannySrt.SourceAnimations);
        var original = fixture.Plan.GrannySrt.Tracks.Single(static track => track.AnimationIndex == 1);
        var originalTimes = original.Factors.Input.Times.ToArray();
        var changed = ChangeWrittenTranslation(fixture.Written, .01f, interiorOnly: true);
        var admission = new ModelGltfGranny2StaticEvidence(fixture.Plan, changed, token);
        Assert.Null(admission.MeasureWindowForAdmission(changed, fixture.Map, 1, .5f, .5f, 0, token));

        var result = ModelGltfGranny2AnimationConversion.Apply(fixture.Plan, changed, fixture.Map, token);
        var refined = result.Factors.Tracks.Single(static track => track.AnimationIndex == 1);
        Assert.Contains(refined.Factors.Input.Times, time => !originalTimes.Contains(time));
        Assert.Same(original.Source, refined.Source);
        Assert.Equal(originalTimes, original.Factors.Input.Times);
        var positions = result.Rows.Where(static row => row.FeatureId == "transform/granny2-animated-position").ToArray();
        Assert.Collection(positions, static row => Assert.Equal(1, row.Target.Index), static row => Assert.Equal(2, row.Target.Index));
        Assert.All(positions, static row => Assert.InRange(Assert.IsType<double>(row.Bounds!.ObservedError), 0, .0005));
        Assert.Same(fixture.Source, fixture.Plan.Document);
    }

    /// <summary>A missing time on an invariant candidate cannot request a repair that would retain the same factors.</summary>
    [Fact]
    public void InvariantNativeCandidatesCannotDriveIneffectiveSingletonRefinement()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(WeightBytes, 0, true, token);
        var original = fixture.Plan.GrannySrt.Tracks.Single(static track => track.AnimationIndex == 1);
        Assert.False(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(original, null, token));
        Assert.DoesNotContain(.25f, original.Factors.Input.Times);
        var changed = ChangeWrittenTranslation(fixture.Written, .01f, interiorOnly: true);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, changed, token);
        Assert.Null(evidence.MeasureWindowForAdmission(changed, fixture.Map, 1, .25f, .25f, 0, token));
        IReadOnlyList<ModelFidelityRow>? published = null;
        var failure = Assert.Throws<NotSupportedException>(() =>
            published = ModelGltfGranny2AnimationConversion.Apply(fixture.Plan, changed, fixture.Map, token).Rows);

        Assert.Contains("no absent native sample on a noninvariant candidate", failure.Message, StringComparison.Ordinal);
        var progress = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(0, progress["requestedKeys"]);
        Assert.Equal(0, progress["refinementPasses"]);
        Assert.Equal(1, progress["acceptedWindows"]);
        Assert.Null(published);
        Assert.Same(original, fixture.Plan.GrannySrt.Tracks.Single(static track => track.AnimationIndex == 1));
    }

    /// <summary>The internal diagnostic seam turns that same refusal into labelled unverified rows without a passing bound.</summary>
    [Fact]
    public void UnverifiedSeamLabelsTheRefusedClipWithoutAPassingBound()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(WeightBytes, 0, true, token, new ModelGlbWriter { UnverifiedGranny2Diagnostic = true });
        var changed = ChangeWrittenTranslation(fixture.Written, .01f, interiorOnly: true);

        var result = ModelGltfGranny2AnimationConversion.Apply(fixture.Plan, changed, fixture.Map, token);

        Assert.Same(changed, result.Document);
        Assert.Same(fixture.Plan.GrannySrt, result.Factors);
        var refused = result.Rows.Where(static row => row.Target == new SceneElementRef(SceneElementKind.Animation, 1)).ToArray();
        Assert.Equal(AnimatedFeatures, refused.Select(static row => row.FeatureId));
        Assert.Equal(UnverifiedReasons, refused.Select(static row => row.ReasonCode));
        Assert.All(refused, static row =>
        {
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.EndsWith("-unverified", row.ReasonCode, StringComparison.Ordinal);
            Assert.StartsWith("UNVERIFIED DIAGNOSTIC OUTPUT", row.Description, StringComparison.Ordinal);
            Assert.Contains("no absent native sample", row.Description, StringComparison.Ordinal);
            Assert.Contains("GLB proof refused at clip 1, t=0.25 s, bound ", row.Description, StringComparison.Ordinal);
            Assert.Contains("Channels are the unrefined admission candidate (0 requested native keys not applied).",
                row.Description, StringComparison.Ordinal);
            Assert.False(row.Bounds!.IsWithinLimit);
        });
        Assert.True(refused[0].Bounds!.ObservedError > refused[0].Bounds!.MaximumError);
        Assert.Null(refused[1].Bounds!.ObservedError);
        Assert.Null(refused[2].Bounds!.ObservedError);
        Assert.DoesNotContain(result.Rows, static row =>
            ModelGltfUnverifiedDiagnostic.IsUnverified(row) && row.Bounds!.IsWithinLimit);
        var later = result.Rows.Where(static row => row.Target == new SceneElementRef(SceneElementKind.Animation, 2)).ToArray();
        Assert.Equal(AnimatedFeatures, later.Select(static row => row.FeatureId));
        Assert.DoesNotContain(later, ModelGltfUnverifiedDiagnostic.IsUnverified);
        Assert.Equal(ModelFidelityOutcome.Approximated, later[0].Outcome);
        Assert.Same(fixture.Source, fixture.Plan.Document);
    }

    /// <summary>A bounded repair replaces obsolete failed windows before their entire pass, then certifies both complete original clips.</summary>
    [Fact]
    public void SixtyFourRequestedKeysRepairBeforeTheRemainingFailedWindows()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(WeightBytes, 1f / 16384, token);
        var original = fixture.Plan.GrannySrt.Tracks.Single(static track => track.AnimationIndex == 1);
        var originalTimes = original.Factors.Input.Times.ToArray();
        var changed = ChangeWrittenTranslation(fixture.Written, .01f, interiorOnly: true, interiorIntervals: 128);
        var admission = new ModelGltfGranny2StaticEvidence(fixture.Plan, changed, token);
        for (var index = 0; index < 65; index++)
        {
            var seconds = (index + .5f) / 128;
            Assert.DoesNotContain(seconds, original.Factors.Input.Times);
            Assert.Null(admission.MeasureWindowForAdmission(changed, fixture.Map, 1, seconds, seconds, 0, token));
        }

        var result = ModelGltfGranny2AnimationConversion.Apply(fixture.Plan, changed, fixture.Map, token);
        var refined = result.Factors.Tracks.Single(static track => track.AnimationIndex == 1);
        Assert.Equal(64, refined.Factors.Input.Times.Count(time => !original.Factors.Input.Times.Contains(time)));
        Assert.DoesNotContain(64.5f / 128, refined.Factors.Input.Times);
        Assert.All(original.Factors.Input.Times, time => Assert.Contains(time, refined.Factors.Input.Times));
        Assert.Equal(originalTimes, original.Factors.Input.Times);
        Assert.Same(original.Source, refined.Source);
        Assert.Same(fixture.Source.Animations, result.Factors.SourceAnimations);
        var positions = result.Rows.Where(static row => row.FeatureId == "transform/granny2-animated-position").ToArray();
        Assert.Collection(positions, static row => Assert.Equal(1, row.Target.Index), static row => Assert.Equal(2, row.Target.Index));
        Assert.All(positions, static row => Assert.InRange(Assert.IsType<double>(row.Bounds!.ObservedError), 0, .0005));
        var completed = new ModelGltfGranny2StaticEvidence(fixture.Plan, result.Document, token);
        Assert.NotNull(completed.MeasureWindowForAdmission(result.Document, fixture.Map, 1, .75f, 1, 0, token));
        Assert.NotNull(completed.MeasureWindowForAdmission(result.Document, fixture.Map, 2, 0, 1, 0, token));
    }

    /// <summary>Cancellation and reached normal checks retain their failures even when position already exceeds its limit.</summary>
    [Fact]
    public void AdmissionPreservesCancellationAndCompletesTheCurrentVertexChecks()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(token);
        var admission = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        var cancellation = Assert.Throws<OperationCanceledException>(() =>
            admission.MeasureWindowForAdmission(fixture.Written, fixture.Map, 1, .5f, .5f, 0, canceled.Token));
        Assert.Equal(canceled.Token, cancellation.CancellationToken);
        Assert.Equal(0, admission.Attempts);

        var moved = ChangeWrittenTranslation(fixture.Written, .01f);
        var meshes = moved.Meshes.ToArray();
        var primitive = meshes[1].Primitives[0];
        var vertices = primitive.Vertices.ToArray();
        var first = vertices[0];
        vertices[0] = new SceneVertex(first.Position, Vector3.UnitX, first.Color, first.TexCoord);
        meshes[1] = new SceneMesh("changed normal", [new ScenePrimitive(primitive.Name, vertices, primitive.Indices)]);
        var changed = Copy(moved, meshes: meshes);
        var complete = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var expected = Assert.Throws<NotSupportedException>(() => complete.MeasureWindow(changed, fixture.Map, 1, .5f, .5f, token));
        var actual = Assert.Throws<NotSupportedException>(() => admission.MeasureWindowForAdmission(changed, fixture.Map, 1, .5f, .5f, 0, token));
        Assert.Equal(expected.Message, actual.Message);
        Assert.Equal(1, admission.Attempts);
        Assert.NotNull(admission.MeasureWindowForAdmission(fixture.Written, fixture.Map, 1, .5f, .5f, 0, token));
        Assert.Equal(2, admission.Attempts);
        Assert.Equal(7L, ProgressData(admission)["visitedVertices"]);
    }

    /// <summary>Reads an owned diagnostic snapshot without changing the evidence owner's work or acceptance state.</summary>
    private static Dictionary<string, object?> ProgressData(ModelGltfGranny2StaticEvidence evidence)
    {
        var snapshot = new OperationCanceledException();
        evidence.Progress.Attach(snapshot);
        return Assert.IsType<Dictionary<string, object?>>(snapshot.Data[ModelGltfHierarchyProgress.DataKey]);
    }

    /// <summary>Builds the actual native-sample, factor, helper-channel and coordinate-root path with retained source maps.</summary>
    private static Fixture Prepare(CancellationToken token) => Prepare(WeightBytes, 1, token);

    /// <summary>Varies only original raw weights or motion magnitude while retaining the complete existing fixture pipeline.</summary>
    private static Fixture Prepare(byte[] weights, float distance, CancellationToken token) => Prepare(weights, distance, false, token);

    /// <summary>Prepares singleton or varying native controls through the same complete fixture pipeline.</summary>
    /// <remarks>An optional writer issues the plan environment, such as one with the internal diagnostic seam set.</remarks>
    private static Fixture Prepare(byte[] weights, float distance, bool invariantMotion, CancellationToken token,
        ModelGlbWriter? writer = null)
    {
        var source = CreateSource(weights, distance, invariantMotion, token);
        SceneValidation.ValidateStructure(source, token);
        var options = new ModelConvertOptions();
        var coordinates = ModelGltfCoordinates.Plan(source, options, token);
        var layers = ModelGltfLayers.Plan(source, options.Layers, token);
        var draw = ModelGltfDrawSelection.Plan(source, layers, token);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var recipes = new Dictionary<int, ModelGltfAffineNode> { [0] = new(source.Nodes.Count, identity, identity, 0, 0) };
        var tracks = new List<ModelGltfGrannySrtTrack>();
        foreach (var clipIndex in PreparedSources)
        {
            var clip = source.Animations[clipIndex];
            var track = clip.MatrixTracks[0];
            var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, token);
            tracks.Add(new ModelGltfGrannySrtTrack(clipIndex, 0, track, ModelGltfAnimatedAffineConversion.Lower(input, token)));
        }
        var factors = new ModelGltfGrannySrtPlan(recipes, tracks, [], [0], source);
        var nodes = source.Nodes.Select(node => new SceneNode(node.Name, node.LocalTransform,
            node.Children, node.MeshIndex, skinIndex: node.SkinIndex)).ToArray();
        var meshes = source.Meshes.Select(mesh => new SceneMesh(mesh.Name, mesh.Primitives.Select(primitive =>
            new ScenePrimitive(primitive.Name, primitive.Vertices.Select(vertex =>
                new SceneVertex(vertex.Position, ModelGltfDirectionStorage.Normal(vertex.Normal), vertex.Color, vertex.TexCoord)),
                primitive.Indices, skinInfluences: primitive.SkinInfluences is { } skin
                    ? new SceneSkinInfluences(skin.InfluencesPerVertex, skin.JointIndices, skin.Weights) : null)))).ToArray();
        var animations = PreparedSources.Select(index => new SceneAnimation("same name", [], transformTracks:
            ModelGltfGrannySrtAnimation.Channels(source, index, factors, [], token), durationSeconds: 1)).ToArray();
        var candidate = Copy(source, nodes, meshes, animations);
        var plan = new ModelGlbPlan(source, new ModelGlbEnvironment(writer ?? new ModelGlbWriter(), 1_048_576), options,
            coordinates, layers, draw, new Dictionary<int, ModelGltfMaterialPlan>(),
            new Dictionary<int, ModelGltfImagePlan>(), recipes, new ModelFidelityReport([], token), [], token)
            { Granny2StaticDestination = candidate, GrannySrt = factors };
        var written = ModelGltfCoordinates.Apply(ModelGltfAffineLowering.Apply(candidate, recipes, token), coordinates, token);
        SceneValidation.ValidateStructure(written, token);
        return new Fixture(source, plan, written, ModelGltfAnimationMap.Create(source.Animations.Count, PreparedSources, [], token));
    }

    /// <summary>Provides opposed native motion shared by a raw palette and an ordinary drawn descendant.</summary>
    private static ModelDocument CreateSource(byte[] weights, float distance, bool invariantMotion, CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation, SceneGranny2Precision.Pc53);
        var vertices = new SceneVertex[]
        {
            new(Vector3.Zero, Vector3.UnitZ * 2, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ * 2, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ * 2, Vector4.One, Vector2.UnitY)
        };
        var skinned = new ScenePrimitive("raw skin", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(Slots, weights));
        var unskinned = new ScenePrimitive("descendant", vertices.Select(static vertex =>
            new SceneVertex(vertex.Position, Vector3.UnitZ, vertex.Color, vertex.TexCoord)), [0, 1, 2]);
        return new ModelDocument("granny2", "animated geometry", [new SceneDefinition("scene", [0, 6])],
            [new SceneNode("animated root", frame, [1, 2, 3, 4, 5]),
                new SceneNode("joint", frame), new SceneNode("joint", frame),
                new SceneNode("joint", frame), new SceneNode("joint", frame),
                new SceneNode("descendant", Matrix4x4.Identity, meshIndex: 1),
                new SceneNode("skinned", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("skin", [skinned]), new SceneMesh("rigid", [unskinned])], animations:
            [new SceneAnimation("same name", [], durationSeconds: 1,
                events: [new SceneAnimationEvent(0, "metadata-only source")]),
                RawClip(distance, invariantMotion, token), RawClip(-distance, invariantMotion, token)],
            skins: [new SceneSkin("skin", JointNodes, Enumerable.Repeat(Matrix4x4.Identity, 4), 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Retains native translation controls rather than a preconverted ordinary animation.</summary>
    private static SceneAnimation RawClip(float distance, bool invariantMotion, CancellationToken token) => new("same name", [], matrixTracks:
        [new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            invariantMotion ? new SceneGrannyCurve(0, 3, PointTime, ZeroTranslation) :
                new SceneGrannyCurve(1, 3, Times, [0, 0, 0, distance, 0, 0]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token))], durationSeconds: 1);

    /// <summary>Edits the actual prepared helper translation while leaving the original source and its factor plan intact.</summary>
    private static ModelDocument ChangeWrittenTranslation(ModelDocument written, float offset, bool interiorOnly = false,
        int interiorIntervals = 2)
    {
        var animations = written.Animations.ToArray();
        var original = animations[0];
        var channels = original.TransformTracks.Select(track =>
        {
            if (track.Property != SceneTransformProperty.Translation) return track;
            IReadOnlyList<float> times = track.Times;
            var values = track.Values.ToArray();
            if (interiorOnly)
            {
                times = interiorIntervals == 2 ? InteriorTimes :
                    Enumerable.Range(0, interiorIntervals + 1).Select(index => index / (float)interiorIntervals).ToArray();
                values = new float[3 * times.Count];
                for (var key = 0; key < times.Count; key++)
                {
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var first = track.Values[axis];
                        var last = track.Values[track.Values.Count - 3 + axis];
                        values[key * 3 + axis] = first + (last - first) * times[key];
                    }
                    if (key > 0 && key < times.Count - 1) values[key * 3] += offset;
                }
            }
            else
                for (var key = 0; key < track.Times.Count; key++) values[key * 3] += offset;
            return new SceneTransformTrack(track.NodeIndex, track.Property, times, values, track.Interpolation);
        });
        animations[0] = new SceneAnimation(original.Name, [], transformTracks: channels, durationSeconds: original.DurationSeconds);
        return Copy(written, animations: animations);
    }

    /// <summary>Creates finite written channels whose singular normal map cannot yield completed direction evidence.</summary>
    private static ModelDocument ChangeWrittenScaleToZero(ModelDocument written)
    {
        var animations = written.Animations.ToArray();
        var original = animations[0];
        var channels = original.TransformTracks.Select(track => track.Property == SceneTransformProperty.Scale
            ? new SceneTransformTrack(track.NodeIndex, track.Property, track.Times,
                new float[track.Values.Count], track.Interpolation) : track);
        animations[0] = new SceneAnimation(original.Name, [], transformTracks: channels, durationSeconds: original.DurationSeconds);
        return Copy(written, animations: animations);
    }

    /// <summary>Reads actual GLB joint indices, weights, inverse binds and animated worlds independently of window evidence.</summary>
    private static Vector3 ReadSkinPosition(Skin skin, MeshPrimitive primitive, Animation animation, int vertex, float seconds)
    {
        var position = primitive.GetVertexAccessor("POSITION").AsVector3Array()[vertex];
        var joints = primitive.GetVertexAccessor("JOINTS_0").AsVector4Array()[vertex];
        var weights = primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[vertex];
        var result = Vector3.Zero;
        for (var lane = 0; lane < 4; lane++)
        {
            var joint = (int)joints[lane];
            var map = skin.InverseBindMatrices[joint] * skin.Joints[joint].GetWorldMatrix(animation, seconds);
            result += Vector3.Transform(position, map) * weights[lane];
        }
        return result;
    }

    /// <summary>Changes only explicitly provided immutable fixture domains and keeps coordinate declarations available.</summary>
    private static ModelDocument Copy(ModelDocument source, IEnumerable<SceneNode>? nodes = null,
        IEnumerable<SceneMesh>? meshes = null, IEnumerable<SceneAnimation>? animations = null) =>
        new(source.SourceFormat, source.Name, source.Scenes, nodes ?? source.Nodes, meshes ?? source.Meshes,
            animations: animations ?? source.Animations, skins: source.Skins, units: source.Units, sourceBasis: source.SourceBasis);

    /// <summary>Retains the original source owner beside its separate candidate and exact prepared clip map.</summary>
    private sealed record Fixture(ModelDocument Source, ModelGlbPlan Plan, ModelDocument Written, ModelGltfAnimationMap Map);
}
