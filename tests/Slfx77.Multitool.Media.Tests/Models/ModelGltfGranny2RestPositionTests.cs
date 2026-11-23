// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks optional rest and complete-window destination refinement against independently evaluated authoritative
///     raw source points.
/// </summary>
public sealed class ModelGltfGranny2RestPositionTests
{
    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly int[] InvalidZeroSlot = [0, 0, 0, 1];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly float[] Weights = [1, 0, 0, 0];
    private static readonly byte[] SplitBytes = [128, 127, 0, 0];

    private static readonly float[] SplitWeights = SplitBytes.Select(static value =>
        (float)(value * (double)BitConverter.Int32BitsToSingle(0x3b808081))).ToArray();

    private static readonly double[] SplitWrittenWeights = SplitWeights.Select(static value => (double)value).ToArray();
    private static readonly float[] PointTime = [0];
    private static readonly float[] ZeroTranslation = [0, 0, 0];
    private static readonly int[] RootNode = [0];
    private static readonly int[] ChildNode = [1];
    private static readonly int[] PairNodes = [0, 1];
    private static readonly int[] FinalJoint = [7];

    /// <summary>
    ///     The tighter primary single-unit proof remains selected while an independently shifted raw palette stays
    ///     authoritative.
    /// </summary>
    /// <param name="sourceShift">An exact raw palette translation absent from the ordinary bind/world product.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.25f)]
    public void SingleUnitRetainsPrimaryWithoutReplacingTheRawSource(float sourceShift)
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, stored, destination) = Fixture(sourceShift, count => charged += count, token);
        var original =
            SceneSkinPositionCertificate.EncloseGranny2Stored(owner.Palette, Slots, Bytes, Weights, point, token);
        Assert.True(original.MaximumEuclideanDisplacement > .0005,
            $"Original bound {original.MaximumEuclideanDisplacement:R} must exceed 0.0005 to exercise refinement.");
        Assert.Equal(original.MaximumEuclideanDisplacement,
            owner.Enclose(Slots, Bytes, Weights, point, original.MaximumEuclideanDisplacement, token));
        Assert.Equal(0, charged);

        var bound = owner.Enclose(Slots, Bytes, Weights, point, .0005, token);

        Assert.Equal(21, charged);
        Assert.Equal(original.MaximumEuclideanDisplacement, bound);
        var sourcePoint = SceneGranny2SkinMath.TransformPosition(point, Slots, Bytes, stored, token);
        Assert.Equal(.5f + sourceShift, sourcePoint.X);
        var actual = Vector3.Transform(point, destination);
        Assert.InRange(Vector3.Distance(sourcePoint, actual), 0, bound);
        Assert.InRange(sourcePoint.X, original.ReferencePosition[0].Low, original.ReferencePosition[0].High);
    }

    /// <summary>
    ///     Two active byte slots retain a strict optional gain even when the corresponding unit-weight primary is already
    ///     tighter.
    /// </summary>
    [Fact]
    public void TwoActiveSlotsStrictlyImproveTheStoredSourceComparison()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, stored, destination) = Fixture(0, count => charged += count, token);
        var original =
            SceneSkinPositionCertificate.EncloseGranny2Stored(owner.Palette, Slots, SplitBytes, SplitWeights, point,
                token);

        var bound = owner.Enclose(Slots, SplitBytes, SplitWeights, point, .0005, token);

        Assert.True(bound >= 0 && bound < original.MaximumEuclideanDisplacement,
            $"Two-slot bound {bound:R} must strictly improve original {original.MaximumEuclideanDisplacement:R}.");
        Assert.Equal(29, charged);
        var sourcePoint = SceneGranny2SkinMath.TransformPosition(point, Slots, SplitBytes, stored, token);
        var actual = Vector3.Zero;
        foreach (var weight in SplitWeights)
        {
            actual += Vector3.Transform(point, destination) * weight;
        }

        Assert.InRange(Vector3.Distance(sourcePoint, actual), 0, bound);
        Assert.InRange(sourcePoint.X, original.ReferencePosition[0].Low, original.ReferencePosition[0].High);
    }

    /// <summary>
    ///     A synchronized singleton tightens a matching bind while a shifted native bind retains its authoritative
    ///     primary bound.
    /// </summary>
    /// <param name="sourceShift">Original native palette translation absent from the destination witness reference.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.25f)]
    public void SingletonBindCancellationPreservesTheAuthoritativeNativeReference(float sourceShift)
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, range, stored, destination) = SingletonFixture(sourceShift, count => charged += count, token);
        var point = new Vector3(262144.5f, 0, 0);
        var original =
            SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(owner.Palette, Slots, Bytes, Weights, point,
                token);
        Assert.True(original.MaximumEuclideanDisplacement > .0005,
            $"Original singleton bound {original.MaximumEuclideanDisplacement:R} must exceed 0.0005 to exercise refinement.");
        Assert.Equal(original.MaximumEuclideanDisplacement,
            owner.Enclose(Slots, Bytes, Weights, point, original.MaximumEuclideanDisplacement, token));
        Assert.Equal(0, charged);

        var bound = owner.Enclose(Slots, Bytes, Weights, point, .0005, token);

        Assert.Equal(54, charged);
        if (sourceShift.Equals(0f))
        {
            Assert.True(bound >= 0 && bound < original.MaximumEuclideanDisplacement,
                $"Refined singleton bound {bound:R} must be nonnegative and below original bound {original.MaximumEuclideanDisplacement:R}.");
        }
        else
        {
            Assert.Equal(original.MaximumEuclideanDisplacement, bound);
            Assert.True(bound >= sourceShift);
        }

        Assert.True(owner.Matches(owner.Palette, range, 0));
        var sourcePoint = SceneGranny2SkinMath.TransformPosition(point, Slots, Bytes, stored, token);
        Assert.Equal(.5f + sourceShift, sourcePoint.X);
        Assert.InRange(sourcePoint.X, original.ReferencePosition[0].Low, original.ReferencePosition[0].High);
        Assert.InRange(Vector3.Distance(sourcePoint, Vector3.Transform(point, destination)), 0, bound);
        var repeated =
            SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(owner.Palette, Slots, Bytes, Weights, point,
                token);
        Assert.Equal(original.ReferencePosition, repeated.ReferencePosition);
    }

    /// <summary>Singleton and range reuse reject mismatched phases and preserve original source admission.</summary>
    [Fact]
    public void SingletonRefinementRetainsItsPhaseAndOriginalSourceAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, range, _, _) = SingletonFixture(0, count => charged += count, token);
        var point = new Vector3(262144.5f, 0, 0);
        Assert.Throws<ArgumentException>(() => owner.Enclose(InvalidZeroSlot, Bytes, Weights, point, 0, token));
        Assert.Throws<OperationCanceledException>(() =>
            owner.Enclose(Slots, Bytes, Weights, point, 0, new CancellationToken(true)));
        Assert.Equal(0, charged);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(range.Document, token);
        var samePoint = SceneSourcePoseBounds.Enclose(evaluator, 0, .5f, .5f, cancellationToken: token);
        Assert.False(owner.Matches(owner.Palette, samePoint, 0));
        Assert.False(owner.Matches(owner.Palette, range, 1));
        Assert.False(owner.Matches(owner.Palette, null, null));
        var broad = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, cancellationToken: token);
        var (rangeOwner, _) = RangeOwner(broad, count => charged += count, token);
        var duplicate = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, cancellationToken: token);
        Assert.True(rangeOwner.Matches(rangeOwner.Palette, broad, 0));
        Assert.False(owner.Matches(owner.Palette, broad, 0));
        Assert.False(rangeOwner.Matches(owner.Palette, broad, 0));
        Assert.False(rangeOwner.Matches(rangeOwner.Palette, duplicate, 0));
        Assert.False(rangeOwner.Matches(rangeOwner.Palette, samePoint, 0));
        Assert.False(rangeOwner.Matches(rangeOwner.Palette, broad, 1));
        Assert.Throws<ArgumentException>(() => rangeOwner.Enclose(InvalidZeroSlot, Bytes, Weights, point, 0, token));
        Assert.Throws<OperationCanceledException>(() =>
            rangeOwner.Enclose(Slots, Bytes, Weights, point, 0, new CancellationToken(true)));
        Assert.Equal(0, charged);

        var identity = Matrix4x4.Identity;
        var scale = Matrix4x4.CreateScale(2, 1, 1);
        var source = new ModelDocument("fixture", "zero-slot source overflow", [new SceneDefinition("scene", RootNode)],
            [new SceneNode("identity", identity, ChildNode), new SceneNode("overflow", scale)], [],
            skins: [new SceneSkin("two slots", PairNodes, [identity, identity], 0)]);
        var sourceRange = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(source, token), null, 0, 1,
            cancellationToken: token);
        var output = Output();
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(sourceRange.WorldMatrices,
        [
            new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(identity)]),
            new SceneHierarchyDestinationNode(0, [SceneAffineMatrixEnvelope.FromMatrix(scale)])
        ], output, token);
        var overflow = new ModelGltfGranny2RestPosition(hierarchy, [identity, identity], sourceRange, 0, output,
            count => charged += count, token);
        Assert.Throws<ArithmeticException>(() => overflow.Enclose(InvalidZeroSlot, Bytes, Weights,
            new Vector3(float.MaxValue, 0, 0), 0, token));
        Assert.Equal(0, charged);
    }

    /// <summary>A complete source range retains interior movement even when both endpoint poses agree.</summary>
    [Fact]
    public void RangeRefinementEnclosesInteriorMotionBeyondBothEndpoints()
    {
        var token = TestContext.Current.CancellationToken;
        var range = MovingRange(token);
        var charged = 0;
        var (owner, destination) = RangeOwner(range, count => charged += count, token);
        var point = new Vector3(262144.5f, 0, 0);
        var original =
            SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(owner.Palette, Slots, Bytes, Weights, point,
                token);
        var bound = owner.Enclose(Slots, Bytes, Weights, point, 0, token);
        Assert.InRange(bound, 0, original.MaximumEuclideanDisplacement);
        Assert.True(charged > 0);

        var evaluator = ScenePoseEvaluator.CreateSourceSpace(range.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = new Vector3[3];
        float[] times = [0, .5f, 1];
        double endpointMaximum = 0;
        for (var sample = 0; sample < times.Length; sample++)
        {
            evaluator.EvaluateClip(pose, 0, times[sample], token);
            samples[sample] = SceneGranny2SkinMath.TransformPosition(point, Slots, Bytes,
                pose.GetSkinMatrices(0).ToArray(), token);
            Assert.InRange(Vector3.Distance(samples[sample], Vector3.Transform(point, destination)), 0, bound);
            Assert.InRange(samples[sample].X, original.ReferencePosition[0].Low, original.ReferencePosition[0].High);
            if (sample == 1)
            {
                continue;
            }

            var endpoint =
                SceneSourcePoseBounds.Enclose(evaluator, 0, times[sample], times[sample], cancellationToken: token);
            var (endpointOwner, _) = RangeOwner(endpoint, _ => { }, token);
            endpointMaximum = Math.Max(endpointMaximum, endpointOwner.Enclose(Slots, Bytes, Weights, point, 0, token));
        }

        Assert.Equal(samples[0], samples[2]);
        Assert.NotEqual(samples[0], samples[1]);
        Assert.True(Vector3.Distance(samples[1], Vector3.Transform(point, destination)) > endpointMaximum);
        Assert.True(bound > endpointMaximum);
        Assert.Equal(original.ReferencePosition,
            SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(owner.Palette, Slots, Bytes, Weights, point, token)
                .ReferencePosition);
    }

    /// <summary>The mandatory original proof rejects invalid zero slots and native overflow before optional work can run.</summary>
    [Fact]
    public void OriginalFiniteAndZeroSlotAdmissionRemainMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, _, _) = Fixture(0, count => charged += count, token);
        Assert.Throws<ArgumentException>(() => owner.Enclose(InvalidZeroSlot, Bytes, Weights, point, 0, token));
        Assert.Throws<OperationCanceledException>(() =>
            owner.Enclose(Slots, Bytes, Weights, point, 0, new CancellationToken(true)));
        Assert.Equal(0, charged);

        var identity = Matrix4x4.Identity;
        var source = identity with { M11 = 2 };
        var output = Output();
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([identity, identity],
        [
            new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(identity)]),
            new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(identity)])
        ], output, token);
        var overflow = new ModelGltfGranny2RestPosition(hierarchy, [identity, identity], [identity, source], output,
            count => charged += count, token);
        Assert.Throws<ArithmeticException>(() => overflow.Enclose(InvalidZeroSlot, Bytes, Weights,
            new Vector3(float.MaxValue, 0, 0), 0, token));
        Assert.Equal(0, charged);
    }

    /// <summary>Budget callback failures and cancellation after charging cannot become an optional numerical fallback.</summary>
    [Fact]
    public void PersistentChargeAndCancellationFailuresPropagate()
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new NotSupportedException("persistent test work allowance");
        var (budget, point, _, _) = Fixture(0, _ => throw failure, token);
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            budget.Enclose(Slots, Bytes, Weights, point, 0, token)));
        using var canceled = new CancellationTokenSource();
        var charged = 0;
        var (owner, _, _, _) = Fixture(0, count =>
        {
            charged += count;
            canceled.Cancel();
        }, token);
        Assert.Throws<OperationCanceledException>(() => owner.Enclose(Slots, Bytes, Weights, point, 0, canceled.Token));
        Assert.Equal(21, charged);
    }

    /// <summary>Reusing a palette saves only joint preparation; changed positions and weights still receive fresh proofs.</summary>
    [Fact]
    public void RepeatedSlotsReusePreparationWithoutReusingPointOrWeightEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, _, _) = Fixture(.25f, count => charged += count, token);
        var first = owner.Enclose(Slots, Bytes, Weights, point, 0, token);
        // A miss prepays thirteen original visits plus the active joint's eight-node contraction;
        // every hit still prepays nine original visits plus the same complete ancestor traversal.
        Assert.Equal(21, charged);
        Assert.Equal(first, owner.Enclose(Slots, Bytes, Weights, point, 0, token));
        Assert.Equal(38, charged);

        var otherPoint = point + new Vector3(1, 0, 0);
        float[] otherWeights = [.5f, 0, 0, 0];
        var actual = owner.Enclose(Slots, Bytes, otherWeights, otherPoint, 0, token);
        var (fresh, _, _, _) = Fixture(.25f, _ => { }, token);
        Assert.Equal(fresh.Enclose(Slots, Bytes, otherWeights, otherPoint, 0, token), actual);
        Assert.Equal(55, charged);
        Assert.NotEqual(first, actual);
        Assert.Throws<ArgumentException>(() => owner.Enclose(InvalidZeroSlot, Bytes, Weights, point, 0, token));
        Assert.Equal(55, charged);
    }

    /// <summary>Diagnostics identify fresh point references on a cache hit without changing bounds or persistent work charges.</summary>
    [Fact]
    public void PositionDiagnosticsFollowTheCurrentPointWhenItsPaletteIsReused()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, stored, _) = Fixture(0, count => charged += count, token);
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(1, 1, 4, 1));
        progress.Begin(-1, null, 0);
        progress.SetStage("geometry");
        progress.LocateNode(0);
        progress.LocatePrimitive(0);
        progress.VisitVertex(0);
        var first = owner.Enclose(Slots, SplitBytes, SplitWeights, point, 0, progress, token);
        Assert.Equal(29, charged);
        var withoutDiagnosticWork = 0;
        var (withoutDiagnostics, _, _, _) = Fixture(0, count => withoutDiagnosticWork += count, token);
        var plainFirst = withoutDiagnostics.Enclose(Slots, SplitBytes, SplitWeights, point, 0, token);
        Assert.Equal(plainFirst, first);
        Assert.Equal(plainFirst <= .0005, first <= .0005);
        Assert.Equal(charged, withoutDiagnosticWork);
        var firstData = PositionData(progress);
        Assert.Equal(first, firstData["refinedBound"]);
        Assert.True(Assert.IsType<double>(firstData["originalBound"]) > first);
        Assert.True(Assert.IsType<bool>(firstData["optionalProofUsed"]));
        Assert.True(Assert.IsType<bool>(firstData["optionalProofCompleted"]));
        var source = Assert.IsType<double[][]>(firstData["sourceReference"]);
        var witness = Assert.IsType<double[][]>(firstData["witnessReference"]);
        Assert.Equal(3, source.Length);
        Assert.Equal(3, witness.Length);
        var sourcePoint = SceneGranny2SkinMath.TransformPosition(point, Slots, SplitBytes, stored, token);
        var witnessPoint = .5 * SplitWrittenWeights.Sum();
        Assert.InRange(sourcePoint.X, source[0][0], source[0][1]);
        Assert.InRange(witnessPoint, witness[0][0], witness[0][1]);
        var differences = Assert.IsType<double[]>(firstData["referenceDifference"]);
        var residuals = Assert.IsType<double[]>(firstData["destinationResidual"]);
        Assert.Equal(3, differences.Length);
        Assert.Equal(3, residuals.Length);
        Assert.True(differences[0] >= Math.Abs(sourcePoint.X - witnessPoint));
        Assert.All(residuals, static value => Assert.True(double.IsFinite(value) && value >= 0));
        var attribution = Assert.IsType<Dictionary<string, object?>>(firstData["destinationAttribution"]);
        var refinementRan = Assert.IsType<bool>(attribution["refinementRan"]);
        Assert.True(refinementRan);
        var witnessOriginal = Assert.IsType<double[]>(attribution["witnessOriginal"]);
        var witnessRefined = Assert.IsType<double[]>(attribution["witnessRefined"]);
        var refinedWins = Assert.IsType<bool[]>(attribution["witnessRefinedWins"]);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(refinementRan && refinedWins[axis] ? witnessRefined[axis] : witnessOriginal[axis],
                residuals[axis]);
        }

        Assert.All(Assert.IsType<double[]>(attribution["weightConversion"]), static value => Assert.Equal(0d, value));
        Assert.Equal(Slots, Assert.IsType<int[]>(attribution["slotJoints"]));
        Assert.Equal(SplitWrittenWeights, Assert.IsType<double[]>(attribution["writtenWeights"]));
        Assert.Equal(2, attribution["activeCount"]);
        Assert.False(Assert.IsType<bool>(attribution["hasSingleUnitInfluence"]));

        progress.VisitVertex(1);
        var otherPoint = point + Vector3.UnitX;
        var next = owner.Enclose(Slots, SplitBytes, SplitWeights, otherPoint, 0, progress, token);
        Assert.Equal(54, charged);
        var plainNext = withoutDiagnostics.Enclose(Slots, SplitBytes, SplitWeights, otherPoint, 0, token);
        Assert.Equal(plainNext, next);
        Assert.Equal(plainNext <= .0005, next <= .0005);
        Assert.Equal(charged, withoutDiagnosticWork);
        var nextData = PositionData(progress);
        var nextSource = Assert.IsType<double[][]>(nextData["sourceReference"]);
        var nextPoint = SceneGranny2SkinMath.TransformPosition(otherPoint, Slots, SplitBytes, stored, token);
        Assert.InRange(nextPoint.X, nextSource[0][0], nextSource[0][1]);
        Assert.InRange(sourcePoint.X, source[0][0], source[0][1]);
        Assert.NotSame(source, nextSource);
    }

    /// <summary>Reads an owned terminal point snapshot from the existing exception-data diagnostics.</summary>
    private static Dictionary<string, object?> PositionData(ModelGltfHierarchyProgress progress)
    {
        var failure = new NotSupportedException("fixture point snapshot");
        progress.Attach(failure);
        var snapshot = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        return Assert.IsType<Dictionary<string, object?>>(snapshot["nativePosition"]);
    }

    /// <summary>A full cache retains its existing entries while later distinct and reordered requests remain uncached.</summary>
    [Fact]
    public void CacheCapacityAndOrderedZeroSlotsRemainBounded()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, _, _) = Fixture(0, count => charged += count, token, 129);
        int[] request = [0, 0, 0, 0];
        for (var joint = 0; joint < 129; joint++)
        {
            request[0] = joint;
            owner.Enclose(request, Bytes, Weights, point, 0, token);
        }

        Assert.Equal(129 * 21, charged);
        request[0] = 0;
        owner.Enclose(request, Bytes, Weights, point, 0, token);
        Assert.Equal(129 * 21 + 17, charged);
        request[0] = 128;
        owner.Enclose(request, Bytes, Weights, point, 0, token);
        Assert.Equal(130 * 21 + 17, charged);
        request[0] = 0;
        request[1] = 1;
        owner.Enclose(request, Bytes, Weights, point, 0, token);
        Assert.Equal(131 * 21 + 17, charged);
    }

    /// <summary>Builds stored-world evidence using eight actual destination scale edges and a large unchanged inverse bind.</summary>
    private static (ModelGltfGranny2RestPosition Owner, Vector3 Point, Matrix4x4[] Stored, Matrix4x4 Destination)
        Fixture(float sourceShift, Action<int> chargeWork, CancellationToken token, int jointCount = 1)
    {
        const float center = 262144;
        var worlds = Enumerable.Repeat(Matrix4x4.Identity, 8).ToArray();
        var nodes = new SceneHierarchyDestinationNode[worlds.Length];
        var local = Matrix4x4.CreateScale(1.000125f, 1, 1);
        var world = Matrix4x4.Identity;
        for (var index = 0; index < nodes.Length; index++)
        {
            nodes[index] = new SceneHierarchyDestinationNode(index == 0 ? null : index - 1,
                [SceneAffineMatrixEnvelope.FromMatrix(local)]);
            world = local * world;
        }

        var output = Output();
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(worlds, nodes, output, token);
        var bind = Matrix4x4.CreateTranslation(-center, 0, 0);
        var stored = Enumerable.Repeat(bind with { M41 = -center + sourceShift }, jointCount).ToArray();
        var owner = new ModelGltfGranny2RestPosition(Enumerable.Repeat(hierarchy[^1], jointCount).ToArray(),
            Enumerable.Repeat(bind, jointCount).ToArray(), stored, output, chargeWork, token);
        return (owner, new Vector3(center + .5f, 0, 0), stored, bind * world);
    }

    /// <summary>Evaluates an original native clip and palette independently from the destination-only bind witness.</summary>
    private static (ModelGltfGranny2RestPosition Owner, SceneSourcePoseEnclosure Range, Matrix4x4[] Stored, Matrix4x4
        Destination)
        SingletonFixture(float sourceShift, Action<int> chargeWork, CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var nodes = Enumerable.Range(0, 8).Select(index => new SceneNode("native joint", frame,
            index < 7 ? new[] { index + 1 } : [])).ToArray();
        var track = new SceneMatrixTrack(7, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, PointTime, ZeroTranslation), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token));
        // The original palette deliberately differs from the destination witness's ordinary reference.
        // Only the independently evaluated native source may supply the comparison reference.
        var source = new ModelDocument("granny2", "native singleton source", [new SceneDefinition("scene", RootNode)],
            nodes, [],
            animations: [new SceneAnimation("original", [], matrixTracks: [track], durationSeconds: 1)],
            skins:
            [
                new SceneSkin("source skin", FinalJoint, [Matrix4x4.CreateTranslation(-262144 + sourceShift, 0, 0)], 0)
            ]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        var range = SceneSourcePoseBounds.Enclose(evaluator, 0, .5f, .5f, cancellationToken: token);
        var (owner, destination) = RangeOwner(range, chargeWork, token);
        return (owner, range, pose.GetSkinMatrices(0).ToArray(), destination);
    }

    /// <summary>Retains a native translation curve that leaves and returns to its first pose over the complete window.</summary>
    /// <param name="token">Cancels source validation and complete native range construction.</param>
    /// <returns>A source range whose endpoints are identical and whose midpoint has a distinct palette.</returns>
    private static SceneSourcePoseEnclosure MovingRange(CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var nodes = Enumerable.Range(0, 8).Select(index => new SceneNode("native joint", frame,
            index < 7 ? new[] { index + 1 } : [])).ToArray();
        var track = new SceneMatrixTrack(7, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, .5f, 1], [0, 0, 0, .25f, 0, 0, 0, 0, 0]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token));
        var source = new ModelDocument("granny2", "native interior motion", [new SceneDefinition("scene", RootNode)],
            nodes, [],
            animations: [new SceneAnimation("original", [], matrixTracks: [track], durationSeconds: 1)],
            skins: [new SceneSkin("source skin", FinalJoint, [Matrix4x4.CreateTranslation(-262144, 0, 0)], 0)]);
        return SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(source, token), 0, 0, 1,
            cancellationToken: token);
    }

    /// <summary>Uses the same deep destination hierarchy and large bind cancellation for one supplied source phase.</summary>
    private static (ModelGltfGranny2RestPosition Owner, Matrix4x4 Destination) RangeOwner(
        SceneSourcePoseEnclosure range, Action<int> chargeWork, CancellationToken token)
    {
        var nodes = new SceneHierarchyDestinationNode[range.WorldMatrices.Count];
        var local = Matrix4x4.CreateScale(1.000125f, 1, 1);
        var world = Matrix4x4.Identity;
        for (var index = 0; index < nodes.Length; index++)
        {
            nodes[index] = new SceneHierarchyDestinationNode(index == 0 ? null : index - 1,
                [SceneAffineMatrixEnvelope.FromMatrix(local)]);
            world = local * world;
        }

        var output = Output();
        var hierarchy =
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices, nodes, output, token);
        var bind = Matrix4x4.CreateTranslation(-262144, 0, 0);
        return (new ModelGltfGranny2RestPosition([hierarchy[^1]], [bind], range, 0, output, chargeWork, token),
            bind * world);
    }

    /// <summary>Uses the same explicit identity output edge for both ordinary destination witnesses.</summary>
    private static SceneHierarchyOutputTransform Output()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        return new SceneHierarchyOutputTransform(identity, identity, new double[16]);
    }
}
