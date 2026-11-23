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
    private static readonly int[] MovingSlots = [0, 0, 0, 0];
    private static readonly int[] IdentitySlots = [1, 1, 1, 1];
    private static readonly int[] InvalidSlots = [0, 0, 0, 2];
    private static readonly byte[] PointBytes = [255, 0, 0, 0];
    private static readonly float[] PointWeights = [1, 0, 0, 0];
    private static readonly Vector3 RetryPoint = Vector3.Zero;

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

    /// <summary>
    ///     An admitted motion-pass point retains its completed bound while full measurement still requests tighter
    ///     minima.
    /// </summary>
    [Fact]
    public void AdmissionKeepsCompliantRawBoundsAndStillMeasuresEveryNormal()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        const float first = .5f;
        const float last = .50005f;
        var range = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(fixture.Source, token),
            0, first, last, cancellationToken: token);
        var output = ModelGltfHierarchyLocals.Output(fixture.Plan.Coordinates, token);
        var writtenHierarchy = ModelGltfWrittenHierarchyBounds.Prepare(fixture.Written, Roots, 0, output, token);
        var nodes = writtenHierarchy.Enclose(first, last, token, true);
        var hierarchy = ModelGltfGranny2StaticEvidence.EncloseHierarchy(range.WorldMatrices, nodes,
            output, first, last, true, token, true);
        var indexed = new Dictionary<int, SceneHierarchyNodeError> { [0] = hierarchy[0], [1] = hierarchy[1] };
        Matrix4x4[] binds = [Matrix4x4.Identity];
        var charges = new List<int>();
        var owner = new ModelGltfGranny2RestPosition([hierarchy[0]], binds, range, 0, output, charges.Add, token);
        var comparison = SceneGranny2MotionComparison.TryCreate(range, Roots, nodes, output,
            SceneSourcePoseBounds.MaximumWorkItems, charges.Add, token);
        Assert.NotNull(comparison);
        var motion = comparison.TryPrepareSkin(0, Joint, binds, owner.Palette, token);
        Assert.NotNull(motion);
        var completedRaw = fixture.Source.Meshes[0].Primitives[0].Vertices.Max(vertex =>
            owner.Enclose(MovingSlots, PointBytes, PointWeights, vertex.Position, .0005, token));
        Assert.InRange(completedRaw, double.Epsilon, .0005);
        var originalBytes = fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes!.ToArray();
        var admissionProgress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(2, 1, 12, 3));
        var completeProgress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(2, 1, 12, 3));
        var admission = new ModelGltfGranny2StaticMeasurement(fixture.Plan, fixture.Written, range, indexed,
            output, admissionProgress, true) { PositionMotion = motion, RefineRejectedPositions = true };
        var complete = new ModelGltfGranny2StaticMeasurement(fixture.Plan, fixture.Written, range, indexed,
            output, completeProgress) { PositionMotion = motion, RefineRejectedPositions = true };
        charges.Clear();

        admission.VisitNodeRange(1, owner.Palette, range.SkinMatrices[0],
            new ModelGltfSkinInfluenceCache(owner.Palette), owner, token);
        complete.VisitNodeRange(1, owner.Palette, range.SkinMatrices[0],
            new ModelGltfSkinInfluenceCache(owner.Palette), owner, token);

        Assert.False(admission.Declined);
        Assert.False(complete.Declined);
        Assert.Equal(completedRaw, admission.MaximumPositionError);
        Assert.InRange(complete.MaximumPositionError, 0, .0005);
        Assert.True(complete.MaximumPositionError < admission.MaximumPositionError,
            "Full measurement must retain its optional tighter minimum; admission already has a complete compliant bound.");
        Assert.InRange(admission.MaximumNormalErrorDegrees, 0, .1);
        Assert.Equal(complete.MaximumNormalErrorDegrees, admission.MaximumNormalErrorDegrees);
        Assert.Equal(complete.MaximumRawNormalLengthChange, admission.MaximumRawNormalLengthChange);
        Assert.Empty(charges);
        var admitted = new OperationCanceledException();
        admissionProgress.Attach(admitted);
        var measured = new OperationCanceledException();
        completeProgress.Attach(measured);
        Assert.Equal(3L,
            Assert.IsType<Dictionary<string, object?>>(admitted.Data[ModelGltfHierarchyProgress.DataKey])[
                "visitedVertices"]);
        Assert.Equal(3L,
            Assert.IsType<Dictionary<string, object?>>(measured.Data[ModelGltfHierarchyProgress.DataKey])[
                "visitedVertices"]);
        Assert.Equal(originalBytes, fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>The writer compares the point once and charges all the same narrowed-palette work as a standalone retry.</summary>
    [Fact]
    public void MeasuredPointReusesOnlyItsCompletedOriginalComparison()
    {
        var token = TestContext.Current.CancellationToken;
        var standaloneCharges = new List<int>();
        var writerCharges = new List<int>();
        var baseline = PreparePaletteRetry(standaloneCharges.Add, token);
        var writer = PreparePaletteRetry(writerCharges.Add, token);
        var limit = (baseline.OriginalPosition + baseline.ExpectedPosition) / 2;

        var original = baseline.Owner.Enclose(MovingSlots, PointBytes, PointWeights, RetryPoint, limit, token);
        var originalCharges = standaloneCharges.ToArray();
        var expected = baseline.Owner.RefineRejected(MovingSlots, PointBytes, PointWeights, RetryPoint,
            original, limit, token);
        var measured = writer.Owner.MeasurePoint(MovingSlots, PointBytes, PointWeights, RetryPoint, limit,
            (null, false, true), null, token);

        Assert.Equal(original, measured.Original);
        Assert.Equal(expected, measured.Refined);
        Assert.True(measured.Refined < limit && limit < measured.Original);
        // The standalone retry charges nine for readmission and one cached destination comparison.
        // Both charge sequences otherwise match, including every subsequent native refinement.
        Assert.NotEmpty(originalCharges);
        Assert.Equal(9, standaloneCharges[originalCharges.Length]);
        Assert.True(standaloneCharges[originalCharges.Length + 1] > 0);
        var refinementCharges = standaloneCharges.Skip(originalCharges.Length + 2).ToArray();
        Assert.NotEmpty(refinementCharges);
        Assert.Equal(originalCharges.Concat(refinementCharges), writerCharges);
        Assert.Throws<ArgumentException>(() => writer.Owner.MeasurePoint(InvalidSlots, PointBytes, PointWeights,
            RetryPoint, limit, (null, false, true), null, token));
        Assert.Throws<OperationCanceledException>(() => writer.Owner.MeasurePoint(MovingSlots, PointBytes, PointWeights,
            RetryPoint, limit, (null, false, true), null, new CancellationToken(true)));
    }

    /// <summary>An accepted earlier vertex spends no palette work; a later failing vertex refines its own native joint.</summary>
    [Fact]
    public void PaletteRetryTargetsTheLaterStillRejectedVertex()
    {
        var token = TestContext.Current.CancellationToken;
        var charges = new List<int>();
        var fixture = PreparePaletteRetry(charges.Add, token);
        var originalPalette = fixture.Range.SkinMatrices[0];
        var unrelatedPalette = fixture.Range.SkinMatrices[1];
        var limit = (fixture.OriginalPosition + fixture.ExpectedPosition) / 2;
        Assert.True(fixture.ExpectedPosition < limit && limit < fixture.OriginalPosition);
        Assert.InRange(fixture.AcceptedPosition, 0, limit);

        var accepted = fixture.Owner.RefineRejected(IdentitySlots, PointBytes, PointWeights, Vector3.Zero,
            fixture.AcceptedPosition, limit, token);

        Assert.Equal(fixture.AcceptedPosition, accepted);
        Assert.Empty(charges);
        var result = fixture.Owner.RefineRejected(MovingSlots, PointBytes, PointWeights, RetryPoint,
            fixture.OriginalPosition, limit, token);

        Assert.Equal(fixture.ExpectedOwner.Enclose(MovingSlots, PointBytes, PointWeights, RetryPoint, limit, token),
            result);
        Assert.True(result < fixture.OriginalPosition);
        Assert.NotEmpty(charges);
        var firstWork = charges.Sum();
        Assert.Same(originalPalette, fixture.Range.SkinMatrices[0]);
        Assert.Same(unrelatedPalette, fixture.Range.SkinMatrices[1]);
        Assert.True(fixture.Owner.Matches(fixture.Owner.Palette, fixture.Range, 0));
        Assert.Equal(fixture.OriginalPosition,
            fixture.Owner.Enclose(MovingSlots, PointBytes, PointWeights, RetryPoint, 0, token));
        Assert.InRange(fixture.ActualDisplacement, 0, result);

        var beforeRepeat = charges.Sum();
        var repeated = fixture.Owner.RefineRejected(MovingSlots, PointBytes, PointWeights, RetryPoint,
            fixture.OriginalPosition, limit, token);
        var repeatedWork = charges.Sum() - beforeRepeat;
        Assert.Equal(result, repeated);
        Assert.True(repeatedWork < firstWork,
            "An already attempted joint must not pay native enumeration and complete palette preparation again.");
        var shifted = RetryPoint + Vector3.UnitX;
        var shiftedOriginal = fixture.Owner.Enclose(MovingSlots, PointBytes, PointWeights, shifted, 0, token);
        var shiftedExpected = fixture.ExpectedOwner.Enclose(MovingSlots, PointBytes, PointWeights, shifted, 0, token);
        var shiftedResult = fixture.Owner.RefineRejected(
            MovingSlots, PointBytes, PointWeights, shifted, shiftedOriginal, 0, token);
        Assert.InRange(shiftedResult, 0, Math.Min(shiftedOriginal, shiftedExpected));
        // A complete point image can improve on the earlier matrix-only minimum. Verify the
        // resulting bound against independently evaluated source positions, not only its size.
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(fixture.Range.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        var destinationWorld = pose.WorldMatrices.Span[2];
        var destinationPoint = Vector3.Transform(Vector3.Transform(shifted,
            fixture.Range.Document.Skins[0].InverseBindMatrices[0]), destinationWorld);
        foreach (var seconds in new[] { 0f, .5f, 1f })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            var sourcePoint = SceneGranny2SkinMath.TransformPosition(shifted, MovingSlots, PointBytes,
                pose.GetSkinMatrices(0).ToArray(), token);
            Assert.InRange(Vector3.Distance(sourcePoint, destinationPoint), 0, shiftedResult);
        }
    }

    /// <summary>
    ///     Optional native refinement cannot replace a tighter completed motion bound with its larger independent
    ///     witness.
    /// </summary>
    [Fact]
    public void PaletteRetryPreservesAnAlreadyTighterMotionBound()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = PreparePaletteRetry(_ => { }, token);
        var existing = fixture.ExpectedPosition / 2;
        Assert.True(existing > 0);

        Assert.Equal(existing, fixture.Owner.RefineRejected(MovingSlots, PointBytes, PointWeights,
            RetryPoint, existing, existing / 2, token));
        Assert.True(fixture.Owner.Matches(fixture.Owner.Palette, fixture.Range, 0));
    }

    /// <summary>Invalid zero slots, cancellation and persistent budget failures cannot become a successful palette retry.</summary>
    [Fact]
    public void PaletteRetryPreservesAdmissionCancellationAndBudgetFailures()
    {
        var token = TestContext.Current.CancellationToken;
        var charges = new List<int>();
        var fixture = PreparePaletteRetry(charges.Add, token);
        Assert.Throws<ArgumentException>(() => fixture.Owner.RefineRejected(InvalidSlots, PointBytes,
            PointWeights, RetryPoint, fixture.OriginalPosition, 0, token));
        Assert.Throws<OperationCanceledException>(() => fixture.Owner.RefineRejected(MovingSlots, PointBytes,
            PointWeights, RetryPoint, fixture.OriginalPosition, 0, new CancellationToken(true)));
        Assert.Equal(9, Assert.Single(charges));
        Assert.True(fixture.Owner.Matches(fixture.Owner.Palette, fixture.Range, 0));

        var failure = new NotSupportedException("persistent palette retry allowance");
        var refused = PreparePaletteRetry(_ => throw failure, token);
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => refused.Owner.RefineRejected(MovingSlots,
            PointBytes, PointWeights, RetryPoint, refused.OriginalPosition, 0, token)));
        using var cancellation = new CancellationTokenSource();
        var charged = 0;
        var canceled = PreparePaletteRetry(count =>
        {
            charged += count;
            cancellation.Cancel();
        }, token);
        Assert.Throws<OperationCanceledException>(() => canceled.Owner.RefineRejected(MovingSlots, PointBytes,
            PointWeights, RetryPoint, canceled.OriginalPosition, 0, cancellation.Token));
        Assert.True(charged > 0);
        Assert.True(canceled.Owner.Matches(canceled.Owner.Palette, canceled.Range, 0));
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
            if (admission)
            {
                _ = evidence.MeasureWindowForAdmission(singular, fixture.Map, 0, first, last, 0, token);
            }
            else
            {
                _ = evidence.MeasureWindow(singular, fixture.Map, 0, first, last, token);
            }
        });

        Assert.Equal(originalFailure.Message, failure.Message);
        Assert.Equal(broad ? 2 : 1, evidence.Attempts);
        var progress = Snapshot(evidence);
        Assert.Equal(broad ? 2L : 1L, progress["visitedVertices"]);
        Assert.Equal(0, progress["acceptedWindows"]);
        var originalWork = OriginalSourceWork(fixture.Source, first, last, token);
        var work = Assert.IsType<int>(progress["sourceWork"]);
        if (broad)
        {
            Assert.True(work > originalWork);
        }
        else
        {
            Assert.Equal(originalWork, work);
        }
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
        var hierarchy =
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices, nodes, output, token);
        var indexed = new Dictionary<int, SceneHierarchyNodeError> { [0] = hierarchy[0], [1] = hierarchy[1] };
        Matrix4x4[] binds = [Matrix4x4.Identity];
        var firstPalette = SceneSkinPositionCertificate.PrepareSourcePalettes([hierarchy[0]], binds,
            range.SkinMatrices[0], output, token);
        var first = new ModelGltfGranny2StaticMeasurement(fixture.Plan, fixture.Written, range, indexed, output,
            stopAfterExceededAllowance: true) { AllowDeferredNormalRetry = true };

        first.VisitNodeRange(1, firstPalette, range.SkinMatrices[0], new ModelGltfSkinInfluenceCache(firstPalette),
            null, token);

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

        retry.VisitNodeRange(1, retryPalette, range.SkinMatrices[0], new ModelGltfSkinInfluenceCache(retryPalette),
            null, token);

        Assert.False(retry.Declined);
        Assert.Null(retry.DeferredNormalFailure);
        Assert.InRange(retry.MaximumPositionError, 0, .0005);
        Assert.InRange(retry.MaximumNormalErrorDegrees, 0, .1);
    }

    /// <summary>Constructs complete public native source bounds with a nontrivial chain and a separate exact identity joint.</summary>
    /// <param name="chargeWork">Persistent accounting used only by the owner under test.</param>
    /// <param name="token">Cancels original admission and independent expected-witness preparation.</param>
    /// <returns>The original owner, independent complete refined witness and actual native displacement.</returns>
    private static (ModelGltfGranny2RestPosition Owner, ModelGltfGranny2RestPosition ExpectedOwner,
        SceneSourcePoseEnclosure Range, double OriginalPosition, double ExpectedPosition, double AcceptedPosition,
        double ActualDisplacement) PreparePaletteRetry(Action<int> chargeWork, CancellationToken token)
    {
        var components = SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation |
                         SceneGranny2TransformComponents.ScaleShear;
        var rotation = SceneGranny2PoseMath.NormalizeAccumulatedRotation(new Quaternion(.2f, .3f, .1f, .9f),
            SceneGranny2Precision.Pc53, token);
        var parent = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(1, -2, 3), rotation, Matrix4x4.Identity),
            components, SceneGranny2Precision.Pc53);
        var joint = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(-2, 1, .5f), rotation, Matrix4x4.Identity),
            components, SceneGranny2Precision.Pc53);
        var boundary = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(2, 3, 4), Quaternion.Identity,
            Matrix4x4.Identity), SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53);
        Matrix4x4[] binds =
            [Matrix4x4.CreateScale(.5f, 2, 1) * Matrix4x4.CreateTranslation(-1, 2, -3), Matrix4x4.Identity];
        var source = new ModelDocument("granny2", "late native palette retry", [new SceneDefinition("scene", [4])],
            [
                new SceneNode("boundary", boundary, [1]),
                new SceneNode("native parent", parent, [2]), new SceneNode("native joint", joint),
                new SceneNode("identity joint", Matrix4x4.Identity),
                new SceneNode("common root", Matrix4x4.Identity, [0, 3])
            ], [],
            animations:
            [
                new SceneAnimation("small native movement", [],
                    matrixTracks: [NativeTrack(1, parent, token), NativeTrack(2, joint, token)], durationSeconds: 1)
            ],
            skins:
            [
                new SceneSkin("target", [2, 3], binds),
                new SceneSkin("unrelated", [3], [Matrix4x4.Identity])
            ]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var actual = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(actual, 0, 0, token);
        var range = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, cancellationToken: token);
        var refined = SceneSourcePoseBounds.RefineNativePalette(range, 0, MovingSlots, cancellationToken: token);
        Assert.NotSame(range, refined);
        Assert.Same(range.SkinMatrices[0][1], refined.SkinMatrices[0][1]);
        Assert.Same(range.SkinMatrices[1], refined.SkinMatrices[1]);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var output = new SceneHierarchyOutputTransform(identity, identity, new double[16]);
        var destinationWorld = actual.WorldMatrices.Span[2];
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
            [range.WorldMatrices[2], range.WorldMatrices[3]],
            [
                new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(destinationWorld)]),
                new SceneHierarchyDestinationNode(null, [identity])
            ], output, token);
        var baseline = new ModelGltfGranny2RestPosition(hierarchy, binds, range, 0, output, _ => { }, token);
        var expected = new ModelGltfGranny2RestPosition(hierarchy, binds, refined, 0, output, _ => { }, token);
        var originalPosition = baseline.Enclose(MovingSlots, PointBytes, PointWeights, RetryPoint, 0, token);
        var expectedPosition = expected.Enclose(MovingSlots, PointBytes, PointWeights, RetryPoint, 0, token);
        Assert.True(expectedPosition < originalPosition,
            $"The complete native source image must tighten the actual point witness: {expectedPosition:R} versus {originalPosition:R}.");
        var acceptedPosition = baseline.Enclose(IdentitySlots, PointBytes, PointWeights, Vector3.Zero, 0, token);
        var sourcePoint = SceneGranny2SkinMath.TransformPosition(RetryPoint, MovingSlots, PointBytes,
            actual.GetSkinMatrices(0).ToArray(), token);
        var displacement = Vector3.Distance(sourcePoint,
            Vector3.Transform(Vector3.Transform(RetryPoint, binds[0]), destinationWorld));
        return (new ModelGltfGranny2RestPosition(hierarchy, binds, range, 0, output, chargeWork, token),
            expected, range, originalPosition, expectedPosition, acceptedPosition, displacement);
    }

    /// <summary>Retains small translation and rotation domains with authored scale on the actual PC53 matrix path.</summary>
    /// <param name="node">Original animated node index.</param>
    /// <param name="frame">Authored native bind frame.</param>
    /// <param name="token">Cancels original quaternion binding and curve admission.</param>
    /// <returns>A native track whose translation-x and rotation-x endpoints each differ by one stored Float32 value.</returns>
    private static SceneMatrixTrack NativeTrack(int node, SceneGranny2Frame frame, CancellationToken token)
    {
        var translation = frame.Transform.Translation;
        var quaternion = frame.Transform.Rotation;
        return new SceneMatrixTrack(node, new SceneGranny2SrtCurve(frame.Transform,
            new SceneGrannyCurve(1, 3, Times,
            [
                translation.X, translation.Y, translation.Z, MathF.BitIncrement(translation.X), translation.Y,
                translation.Z
            ]),
            new SceneGrannyCurve(1, 4, Times, [
                quaternion.X, quaternion.Y, quaternion.Z, quaternion.W,
                MathF.BitIncrement(quaternion.X), quaternion.Y, quaternion.Z, quaternion.W
            ]),
            [
                new SceneGrannyCurve(0, 3, [0], [1, 0, 0]), new SceneGrannyCurve(0, 3, [0], [0, 1, 0]),
                new SceneGrannyCurve(0, 3, [0], [0, 0, 1])
            ],
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, token));
    }

    /// <summary>Retains actual candidate channels and source identity while making every written scale singular.</summary>
    private static ModelDocument SingularWrittenScale(ModelDocument written)
    {
        var clip = written.Animations[0];
        var tracks = clip.TransformTracks.Select(track => track.Property == SceneTransformProperty.Scale
            ? new SceneTransformTrack(track.NodeIndex, track.Property, track.Times,
                new float[track.Values.Count], track.Interpolation)
            : track);
        return new ModelDocument(written.SourceFormat, written.Name, written.Scenes, written.Nodes, written.Meshes,
            animations:
            [
                new SceneAnimation(clip.Name, [], transformTracks: tracks, durationSeconds: clip.DurationSeconds)
            ],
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
        var slots = varyVertexJoints ? [0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1] : Slots;
        var primitive = new ScenePrimitive("raw skin", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(slots, Bytes));
        var clip = new SceneAnimation("linear", [], matrixTracks:
        [
            new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                new SceneGrannyCurve(1, 3, Times, [0, 0, 0, 1, 0, 0]), null, null,
                SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token))
        ], durationSeconds: 1);
        var roots = varyVertexJoints ? [3, 1] : Roots;
        SceneNode[] sourceNodes = varyVertexJoints
            ?
            [
                new SceneNode("joint", frame), new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 1),
                new SceneNode("constant joint", frame),
                new SceneNode("joint root", Matrix4x4.Identity, [0, 2])
            ]
            : [new SceneNode("joint", frame), new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)];
        SceneSkin[] skins = varyVertexJoints
            ?
            [
                new SceneSkin("unrelated", [2], [Matrix4x4.Identity], 2),
                new SceneSkin("skin", [0, 2], [Matrix4x4.Identity, Matrix4x4.Identity])
            ]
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
        var recipes = new Dictionary<int, ModelGltfAffineNode>
            { [0] = new(source.Nodes.Count, identity, identity, 0, 0) };
        var track = clip.MatrixTracks[0];
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, token);
        var factors = new ModelGltfGrannySrtPlan(recipes,
            [new ModelGltfGrannySrtTrack(0, 0, track, ModelGltfAnimatedAffineConversion.Lower(input, token))], [], [0],
            source);
        var nodes = source.Nodes.Select(node => new SceneNode(node.Name, node.LocalTransform,
            node.Children, node.MeshIndex, skinIndex: node.SkinIndex)).ToArray();
        var writtenPrimitive = new ScenePrimitive(primitive.Name, vertices.Select(vertex =>
                new SceneVertex(vertex.Position,
                    changeWrittenNormal ? Vector3.UnitX : vertex.Normal, vertex.Color, vertex.TexCoord)),
            primitive.Indices,
            skinInfluences: new SceneSkinInfluences(4, primitive.SkinInfluences!.JointIndices,
                primitive.SkinInfluences.Weights));
        var candidate = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes,
            [new SceneMesh("skin", [writtenPrimitive])], animations:
            [
                new SceneAnimation(clip.Name, [], transformTracks:
                    ModelGltfGrannySrtAnimation.Channels(source, 0, factors, [], token), durationSeconds: 1)
            ],
            skins: source.Skins, units: source.Units, sourceBasis: source.SourceBasis);
        var plan = new ModelGlbPlan(source, new ModelGlbEnvironment(new ModelGlbWriter(), 1_048_576), options,
                coordinates, layers, draw, new Dictionary<int, ModelGltfMaterialPlan>(),
                new Dictionary<int, ModelGltfImagePlan>(),
                recipes, new ModelFidelityReport([], token), [], token)
            { Granny2StaticDestination = candidate, GrannySrt = factors };
        var written = ModelGltfCoordinates.Apply(ModelGltfAffineLowering.Apply(candidate, recipes, token), coordinates,
            token);
        SceneValidation.ValidateStructure(written, token);
        return new Fixture(source, plan, written, ModelGltfAnimationMap.Create(1, Joint, [], token));
    }

    /// <summary>Retains exact original, candidate and animation identities throughout each behavioral check.</summary>
    private sealed record Fixture(
        ModelDocument Source,
        ModelGlbPlan Plan,
        ModelDocument Written,
        ModelGltfAnimationMap Map);
}
