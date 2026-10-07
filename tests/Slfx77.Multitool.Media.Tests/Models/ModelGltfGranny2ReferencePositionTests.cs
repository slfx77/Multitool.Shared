// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks shared native reference comparison through the optional destination witness and its bounded cache.</summary>
public sealed class ModelGltfGranny2ReferencePositionTests
{
    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly float[] Weights = [1, 0, 0, 0];
    private static readonly float[] HalfWeights = [.5f, 0, 0, 0];
    private static readonly Matrix4x4 Bind = Matrix4x4.CreateTranslation(-262144, 0, 0);
    private static readonly Vector3 Point = new(262144.5f, .25f, -.5f);

    /// <summary>A moving native rotation preserves bind cancellation without replacing the actual moving source by its fixed destination.</summary>
    /// <param name="precision">The original source evaluation precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SharedReferenceTightensAndEnclosesNativeMovement(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, range) = Create(precision, count => charged += count, token);
        var original = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(owner.Palette, Slots, Bytes, Weights, Point, token);
        Assert.Equal(original.MaximumEuclideanDisplacement,
            owner.Enclose(Slots, Bytes, Weights, Point, original.MaximumEuclideanDisplacement, token));
        Assert.Equal(0, charged);

        var progress = Progress();
        var bound = owner.Enclose(Slots, Bytes, Weights, Point, 0, progress, token);
        Assert.True(bound < original.MaximumEuclideanDisplacement * .25,
            $"Shared bound {bound:R} must remove interval dependence from original {original.MaximumEuclideanDisplacement:R}.");
        Assert.Equal(23, charged);
        var data = PositionData(progress);
        Assert.Equal("common-source-world", data["comparisonKind"]);
        Assert.Equal(3, Assert.IsType<double[]>(data["nativeReferenceErrors"]).Length);

        var evaluator = ScenePoseEvaluator.CreateSourceSpace(range.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var destination = Vector3.Transform(Point, Bind);
        var largestObserved = 0d;
        foreach (var time in new[] { 0f, .5f, 1f })
        {
            evaluator.EvaluateClip(pose, 0, time, token);
            var source = SceneGranny2SkinMath.TransformPosition(Point, Slots, Bytes, pose.GetSkinMatrices(0).ToArray(), token);
            var distance = Vector3.Distance(source, destination);
            largestObserved = Math.Max(largestObserved, distance);
            Assert.InRange((double)distance, 0, bound);
        }
        Assert.True(largestObserved > .000001);
        Assert.Equal(bound, owner.Enclose(Slots, Bytes, Weights, Point, 0, token));
        // Both requests pay the nine native reference visits; only four palette preparations are cached.
        Assert.Equal(42, charged);
    }

    /// <summary>Changed written weights on a cache hit retain the independent comparison and clear prior shared-reference attribution.</summary>
    [Fact]
    public void ChangedWeightsCannotReuseTheSharedReferenceProof()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, range) = Create(SceneGranny2Precision.Pc24, count => charged += count, token);
        var progress = Progress();
        var shared = owner.Enclose(Slots, Bytes, Weights, Point, 0, progress, token);
        Assert.Equal("common-source-world", PositionData(progress)["comparisonKind"]);

        var fallback = owner.Enclose(Slots, Bytes, HalfWeights, Point, 0, progress, token);
        var data = PositionData(progress);
        Assert.Equal("independent-reference-intervals", data["comparisonKind"]);
        Assert.Null(data["nativeReferenceErrors"]);
        Assert.True(fallback > shared);
        Assert.Equal(42, charged);
        var (fresh, _) = Create(SceneGranny2Precision.Pc24, _ => { }, token);
        Assert.Equal(fresh.Enclose(Slots, Bytes, HalfWeights, Point, 0, token), fallback);

        var evaluator = ScenePoseEvaluator.CreateSourceSpace(range.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        var source = SceneGranny2SkinMath.TransformPosition(Point, Slots, Bytes, pose.GetSkinMatrices(0).ToArray(), token);
        Assert.InRange((double)Vector3.Distance(source, Vector3.Transform(Point, Bind) * .5f), 0, fallback);
    }

    /// <summary>The additional source-reference charge is persistent on misses and cancellation remains outside numerical fallback.</summary>
    [Fact]
    public void AddedNativeWorkCannotBypassBudgetFailureOrCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new NotSupportedException("native reference allowance exhausted");
        var charged = 0;
        var (budget, _) = Create(SceneGranny2Precision.Pc24, count =>
        {
            charged += count;
            if (charged > 14) throw failure;
        }, token);
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => budget.Enclose(Slots, Bytes, Weights, Point, 0, token)));
        Assert.Equal(23, charged);

        using var canceled = new CancellationTokenSource();
        charged = 0;
        var (owner, _) = Create(SceneGranny2Precision.Pc24, count =>
        {
            charged += count;
            if (charged > 14) canceled.Cancel();
        }, token);
        var cancellation = Assert.Throws<OperationCanceledException>(() =>
            owner.Enclose(Slots, Bytes, Weights, Point, 0, canceled.Token));
        Assert.Equal(canceled.Token, cancellation.CancellationToken);
        Assert.Equal(23, charged);
    }

    /// <summary>Prepares a retained native rotation range whose large bind translation cancels in the shared exact-real expression.</summary>
    /// <param name="precision">Original source sampling arithmetic.</param><param name="charge">Persistent optional work callback.</param>
    /// <param name="token">Cancels complete source and destination preparation.</param>
    /// <returns>The immutable source window and its destination comparison owner.</returns>
    private static (ModelGltfGranny2RestPosition Owner, SceneSourcePoseEnclosure Range) Create(
        SceneGranny2Precision precision, Action<int> charge, CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, precision);
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, .00001f, 1]), null, precision, precision, token);
        var document = new ModelDocument("granny2", "moving shared reference", [new SceneDefinition("scene", [0])],
            [new SceneNode("native", frame)], [],
            animations: [new SceneAnimation("rotation", [], matrixTracks: [new SceneMatrixTrack(0, curve)], durationSeconds: 1)],
            skins: [new SceneSkin("skin", [0], [Bind], 0)]);
        var range = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(document, token), 0, 0, 1,
            cancellationToken: token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var output = new SceneHierarchyOutputTransform(identity, identity, new double[16]);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices,
            [new SceneHierarchyDestinationNode(null, [identity])], output, token);
        return (new ModelGltfGranny2RestPosition(hierarchy, [Bind], range, 0, output, charge, token), range);
    }

    /// <summary>Starts a current geometry vertex so comparison provenance can be observed through existing diagnostics.</summary>
    /// <returns>An active point diagnostic owner.</returns>
    private static ModelGltfHierarchyProgress Progress()
    {
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(1, 1, 4, 1));
        progress.Begin(-1, null, 0);
        progress.SetStage("geometry");
        progress.LocateNode(0);
        progress.LocatePrimitive(0);
        progress.VisitVertex(0);
        return progress;
    }

    /// <summary>Reads a completed owned snapshot without changing production comparison or work accounting.</summary>
    /// <param name="progress">The current vertex diagnostics.</param><returns>Its native position snapshot.</returns>
    private static Dictionary<string, object?> PositionData(ModelGltfHierarchyProgress progress)
    {
        var failure = new NotSupportedException("fixture reference comparison");
        progress.Attach(failure);
        var snapshot = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        return Assert.IsType<Dictionary<string, object?>>(snapshot["nativePosition"]);
    }
}
