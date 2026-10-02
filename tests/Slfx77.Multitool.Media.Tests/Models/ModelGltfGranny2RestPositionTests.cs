// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks optional rest-only destination refinement against independently evaluated authoritative raw source points.</summary>
public sealed class ModelGltfGranny2RestPositionTests
{
    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly int[] InvalidZeroSlot = [0, 0, 0, 1];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly float[] Weights = [1, 0, 0, 0];

    /// <summary>A short bind-space lever survives a deep hierarchy while an independently different raw palette remains authoritative.</summary>
    /// <param name="sourceShift">An exact raw palette translation absent from the ordinary bind/world product.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.25f)]
    public void BindCancellationTightensWithoutReplacingTheRawSource(float sourceShift)
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, stored, destination) = Fixture(sourceShift, count => charged += count, token);
        var original = SceneSkinPositionCertificate.EncloseGranny2Stored(owner.Palette, Slots, Bytes, Weights, point, token);
        Assert.True(original.MaximumEuclideanDisplacement > .0005,
            $"Original bound {original.MaximumEuclideanDisplacement:R} must exceed 0.0005 to exercise refinement.");
        Assert.Equal(original.MaximumEuclideanDisplacement,
            owner.Enclose(Slots, Bytes, Weights, point, original.MaximumEuclideanDisplacement, token));
        Assert.Equal(0, charged);

        var bound = owner.Enclose(Slots, Bytes, Weights, point, .0005, token);

        Assert.Equal(13, charged);
        Assert.True(bound >= 0 && bound < original.MaximumEuclideanDisplacement,
            $"Refined bound {bound:R} must be nonnegative and below original bound {original.MaximumEuclideanDisplacement:R}.");
        var sourcePoint = SceneGranny2SkinMath.TransformPosition(point, Slots, Bytes, stored, token);
        Assert.Equal(.5f + sourceShift, sourcePoint.X);
        var actual = Vector3.Transform(point, destination);
        Assert.InRange(Vector3.Distance(sourcePoint, actual), 0, bound);
        Assert.InRange((double)sourcePoint.X, original.ReferencePosition[0].Low, original.ReferencePosition[0].High);
    }

    /// <summary>The mandatory original proof rejects invalid zero slots and native overflow before optional work can run.</summary>
    [Fact]
    public void OriginalFiniteAndZeroSlotAdmissionRemainMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, _, _) = Fixture(0, count => charged += count, token);
        Assert.Throws<ArgumentException>(() => owner.Enclose(InvalidZeroSlot, Bytes, Weights, point, 0, token));
        Assert.Throws<OperationCanceledException>(() => owner.Enclose(Slots, Bytes, Weights, point, 0, new CancellationToken(true)));
        Assert.Equal(0, charged);

        var identity = Matrix4x4.Identity;
        var source = identity with { M11 = 2 };
        var output = Output();
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([identity, identity],
            [new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(identity)]),
             new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(identity)])], output, token);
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
        var (owner, _, _, _) = Fixture(0, count => { charged += count; canceled.Cancel(); }, token);
        Assert.Throws<OperationCanceledException>(() => owner.Enclose(Slots, Bytes, Weights, point, 0, canceled.Token));
        Assert.Equal(13, charged);
    }

    /// <summary>Reusing a palette saves only joint preparation; changed positions and weights still receive fresh proofs.</summary>
    [Fact]
    public void RepeatedSlotsReusePreparationWithoutReusingPointOrWeightEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (owner, point, _, _) = Fixture(.25f, count => charged += count, token);
        var first = owner.Enclose(Slots, Bytes, Weights, point, 0, token);
        Assert.Equal(13, charged);
        Assert.Equal(first, owner.Enclose(Slots, Bytes, Weights, point, 0, token));
        Assert.Equal(22, charged);

        var otherPoint = point + new Vector3(1, 0, 0);
        float[] otherWeights = [.5f, 0, 0, 0];
        var actual = owner.Enclose(Slots, Bytes, otherWeights, otherPoint, 0, token);
        var (fresh, _, _, _) = Fixture(.25f, _ => { }, token);
        Assert.Equal(fresh.Enclose(Slots, Bytes, otherWeights, otherPoint, 0, token), actual);
        Assert.Equal(31, charged);
        Assert.NotEqual(first, actual);
        Assert.Throws<ArgumentException>(() => owner.Enclose(InvalidZeroSlot, Bytes, Weights, point, 0, token));
        Assert.Equal(31, charged);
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
        Assert.Equal(129 * 13, charged);
        request[0] = 0;
        owner.Enclose(request, Bytes, Weights, point, 0, token);
        Assert.Equal(129 * 13 + 9, charged);
        request[0] = 128;
        owner.Enclose(request, Bytes, Weights, point, 0, token);
        Assert.Equal(130 * 13 + 9, charged);
        request[0] = 0;
        request[1] = 1;
        owner.Enclose(request, Bytes, Weights, point, 0, token);
        Assert.Equal(131 * 13 + 9, charged);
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

    /// <summary>Uses the same explicit identity output edge for both ordinary destination witnesses.</summary>
    private static SceneHierarchyOutputTransform Output()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        return new SceneHierarchyOutputTransform(identity, identity, new double[16]);
    }
}
