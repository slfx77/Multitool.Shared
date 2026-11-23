// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks input reciprocal correlation and the complete stored modifier independently of source skinning.</summary>
public sealed class BlendArmatureInputPointBoundsTests
{
    private const float Center = 262144;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private static readonly BlendNativeSkinGroup[] Active = [new(0, 1)];

    /// <summary>
    ///     The input reciprocal contracts before cancellation while both homogeneous resets and stored modifier losses
    ///     survive.
    /// </summary>
    /// <param name="w">Nonunit homogeneous input tests that the next transform explicitly resets its fourth coordinate.</param>
    /// <param name="refined">Uses the native x86 reciprocal seed and two-FMA refinement instead of division.</param>
    /// <param name="fused">Uses contracted point products in the independent stored oracle.</param>
    [Theory]
    [InlineData(1f, false, false)]
    [InlineData(2f, false, false)]
    [InlineData(2f, false, true)]
    [InlineData(2f, true, true)]
    public void CorrelatedInputNarrowsAndContainsStoredModifier(float w, bool refined, bool fused)
    {
        Assert.SkipWhen(refined && !Sse.IsSupported, "The reciprocal seed case requires x86 SSE.");
        var token = TestContext.Current.CancellationToken;
        var inputMatrix = new Matrix4x4(3, 0, 0, 0, 0, 5, 0, 0, 0, 0, 7, 0, Center, 0, 0, w);
        var inverse =
            BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromMatrix(inputMatrix), out var witness, token);
        Assert.NotNull(witness);
        // The channel's fourth column is deliberately nonaffine: transform_point must ignore it.
        var channelMatrix = new Matrix4x4(0, 1, 0, .125f, -1, 0, 0, .25f, 0, 0, 1, .5f, 17, 11, -9, 3);
        var channel = BlendMatrixEnvelope.FromMatrix(channelMatrix);
        var outputMatrix = Matrix4x4.CreateScale(.5f, 2, 1) * Matrix4x4.CreateTranslation(4, -2, 8);
        var output = BlendMatrixEnvelope.FromMatrix(outputMatrix);
        var channels = Channels([channel]);
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, inverse, output, token);
        var charged = 0;
        var palette = original.WithInputPointBounds(new BlendArmatureInputPointBounds(channels, witness, output),
            count => charged += count, token);
        var point = new Vector3(Center / w, 2, 3);
        var before = new B[3];
        var after = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, original, before, token);
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, palette, after, out var diagnostic, token);
        Assert.Equal(1, charged);
        Assert.True(Width(after) < Width(before));
        var detail =
            Assert.IsType<BlendArmatureInputPointDiagnostic>(Assert.IsType<BlendArmaturePointDiagnostic>(diagnostic)
                .InputContraction);
        Assert.True(detail.Completed);
        Assert.Equal(point, detail.Position);
        Assert.Equal(after[0], detail.AfterX);
        Assert.Equal(after[1], detail.AfterY);
        Assert.Equal(after[2], detail.AfterZ);
        Assert.Contains("Input-transform contraction", detail.Describe(), StringComparison.Ordinal);
        var expected = StoredModifier(point, NativeInverse(w, refined), channelMatrix, outputMatrix, fused);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis].Low, before[axis].Low, before[axis].High);
            Assert.InRange(after[axis].High, before[axis].Low, before[axis].High);
            Assert.InRange(expected[axis], after[axis].Low, after[axis].High);
        }

        Assert.Equal(3, channel.Components[15].Low);
        Assert.InRange(1d / w, inverse.Components[15].Low, inverse.Components[15].High);
    }

    /// <summary>Inactive stored totals retain exactly the original output, including threshold equality.</summary>
    /// <param name="first">First stored weight, including zero, below-threshold and equal-threshold cases.</param>
    /// <param name="second">Second stored weight participates in the original accumulation order.</param>
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(.00005f, 0f)]
    [InlineData(.0001f, 0f)]
    public void InactiveTotalsKeepOriginalEnclosure(float first, float second)
    {
        var token = TestContext.Current.CancellationToken;
        var inverse = BlendMatrixInverseBounds.Enclose(Identity, out var witness, token);
        Assert.NotNull(witness);
        var channels = Channels([Identity, Identity]);
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, inverse, Identity, token);
        var charged = 0;
        var palette = original.WithInputPointBounds(new BlendArmatureInputPointBounds(channels, witness, Identity),
            count => charged += count, token);
        BlendNativeSkinGroup[] groups = [new(0, first), new(1, second)];
        var before = new B[3];
        var after = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(new Vector3(2, 3, 4), groups, original, before, token);
        BlendArmatureDestinationBounds.EnclosePosition(new Vector3(2, 3, 4), groups, palette, after, out var diagnostic,
            token);
        Assert.Equal(before, after);
        Assert.Equal(first > 0 ? 1 : 0, charged);
        if (first > 0)
        {
            Assert.False(Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction).Completed);
        }
        else
        {
            Assert.Null(diagnostic?.InputContraction);
        }
    }

    /// <summary>Distinct channels retain every stored contribution and the actual reciprocal of a nonunit stored total.</summary>
    /// <param name="first">The original first destination weight.</param>
    /// <param name="second">The original second destination weight.</param>
    /// <param name="third">The original third destination weight.</param>
    /// <param name="fourth">The original fourth destination weight.</param>
    /// <param name="fused">Uses permitted multiply-add contraction in the independent modifier oracle.</param>
    [Theory]
    [InlineData(.9960784912109375f, .003921569f, 0f, 0f, false)]
    [InlineData(.75f, .5f, .125f, .0625f, false)]
    [InlineData(.15f, .2f, .3f, .1f, true)]
    [InlineData(0f, .25f, 0f, .125f, true)]
    [InlineData(.5f, 0f, 0f, 0f, false)]
    public void MixedWeightsNarrowAndContainTheStoredNormalizedModifier(float first, float second,
        float third, float fourth, bool fused)
    {
        var token = TestContext.Current.CancellationToken;
        var inputMatrix = new Matrix4x4(3, 0, 0, 0, 0, 5, 0, 0, 0, 0, 7, 0, Center, 0, 0, 2);
        var inverse =
            BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromMatrix(inputMatrix), out var witness, token);
        Assert.NotNull(witness);
        Matrix4x4[] matrices =
        [
            new(0, 1, 0, .125f, -1, 0, 0, .25f, 0, 0, 1, .5f, 17, 11, -9, 3),
            new(1, .5f, 0, .25f, 0, 1, -.125f, .5f, .25f, 0, 1, .75f, -23, 7, 4, 2),
            new(.5f, -.25f, 0, .5f, 0, 2, .125f, .75f, 1, 0, -.5f, .25f, 5, -13, 11, 4),
            new(1, 0, .5f, .75f, -.5f, 1, 0, .125f, 0, .25f, 1, .5f, -3, 19, -7, 5)
        ];
        var outputMatrix = Matrix4x4.CreateScale(.5f, 2, 1) * Matrix4x4.CreateTranslation(4, -2, 8);
        var output = BlendMatrixEnvelope.FromMatrix(outputMatrix);
        var channels = Channels(matrices.Select(BlendMatrixEnvelope.FromMatrix).ToArray());
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, inverse, output, token);
        var charged = 0;
        var palette = original.WithInputPointBounds(new BlendArmatureInputPointBounds(channels, witness, output),
            count => charged += count, token);
        BlendNativeSkinGroup[] groups = [new(0, first), new(1, second), new(2, third), new(3, fourth)];
        var point = new Vector3(Center / 2, 2, 3);
        var before = new B[3];
        var after = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, groups, original, before, token);
        BlendArmatureDestinationBounds.EnclosePosition(point, groups, palette, after, out var diagnostic, token);
        var detail = Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction);
        Assert.True(detail.Completed);
        Assert.Equal(groups.Count(static group => group.Weight > 0), charged);
        Assert.Equal(charged, detail.PositiveGroups);
        Assert.True(Width(after) < Width(before));
        var expected = StoredModifier(point, NativeInverse(2, false), matrices, groups, outputMatrix, fused,
            out var total);
        Assert.InRange(total, detail.TotalWeight.Low, detail.TotalWeight.High);
        Assert.InRange(1f / total, detail.NormalizationScale.Low, detail.NormalizationScale.High);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis].Low, before[axis].Low, before[axis].High);
            Assert.InRange(after[axis].High, before[axis].Low, before[axis].High);
            Assert.InRange(expected[axis], after[axis].Low, after[axis].High);
        }
    }

    /// <summary>Stored subnormal input and translation retain both unflushed and fully flushed outcomes.</summary>
    [Fact]
    public void SubnormalStoresRemainConditional()
    {
        var token = TestContext.Current.CancellationToken;
        var tiny = BitConverter.Int32BitsToSingle(1 << 21);
        var inverse = BlendMatrixInverseBounds.Enclose(Identity, out var witness, token);
        Assert.NotNull(witness);
        var channel = Matrix4x4.CreateTranslation(tiny, 0, 0);
        var channels = Channels([BlendMatrixEnvelope.FromMatrix(channel)]);
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, inverse, Identity, token);
        var palette = original.WithInputPointBounds(new BlendArmatureInputPointBounds(channels, witness, Identity),
            null, token);
        var after = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(new Vector3(tiny, 0, 0), Active, palette, after, token);
        Assert.InRange(0d, after[0].Low, after[0].High);
        Assert.InRange(2d * tiny, after[0].Low, after[0].High);
    }

    /// <summary>Foreign owners, exhausted work and cancellation cannot change the caller's destination or diagnostic.</summary>
    [Fact]
    public void OwnershipWorkAndCancellationPrecedePublication()
    {
        var token = TestContext.Current.CancellationToken;
        var inverse = BlendMatrixInverseBounds.Enclose(Identity, out var witness, token);
        Assert.NotNull(witness);
        var channels = Channels([Identity]);
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, inverse, Identity, token);
        var proof = new BlendArmatureInputPointBounds(channels, witness, Identity);
        var foreign = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices,
            new BlendMatrixEnvelope(inverse.Components), Identity, token);
        Assert.Throws<ArgumentException>(() => foreign.WithInputPointBounds(proof, null, token));
        var copiedChannel =
            BlendArmatureDestinationPalette.FromRuntimeMatrices([new BlendMatrixEnvelope(Identity.Components)], inverse,
                Identity, token);
        Assert.Throws<ArgumentException>(() => copiedChannel.WithInputPointBounds(proof, null, token));
        var copiedOutput = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, inverse,
            new BlendMatrixEnvelope(Identity.Components), token);
        Assert.Throws<ArgumentException>(() => copiedOutput.WithInputPointBounds(proof, null, token));
        B[] result = [B.Exact(19), B.Exact(19), B.Exact(19)];
        BlendArmaturePointDiagnostic? diagnostic = new BlendArmaturePointDiagnostic { Joint = 23 };
        var failure = SceneBoundResourceFailure.Create("Input contraction work exhausted.");
        var failing = original.WithInputPointBounds(proof, _ => throw failure, token);
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, Active, failing, result, out diagnostic,
                token)));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        var canceling = original.WithInputPointBounds(proof, count =>
        {
            charged += count;
            canceled.Cancel();
        }, token);
        Assert.Throws<OperationCanceledException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, Active, canceling, result, out diagnostic,
                canceled.Token));
        Assert.Equal(1, charged);
        Assert.Equal(23, diagnostic?.Joint);
        Assert.All(result, static value => Assert.Equal(19, value.Low));
    }

    /// <summary>
    ///     The complete reciprocal cover preserves the shared product/second-determinant dependence and actual stored
    ///     outcomes.
    /// </summary>
    /// <param name="x">Signed root diagonal also exercises ascending enumeration of negative reciprocals.</param>
    /// <param name="refined">Uses the independent native reciprocal seed and two-FMA path in both inverses.</param>
    [Theory]
    [InlineData(3f, false)]
    [InlineData(-3f, false)]
    [InlineData(3f, true)]
    public void CompleteObjectInverseCoverNarrowsAndContainsBothStoredInverses(float x, bool refined)
    {
        Assert.SkipWhen(refined && !Sse.IsSupported, "The reciprocal seed case requires x86 SSE.");
        var token = TestContext.Current.CancellationToken;
        var worldMatrix = Matrix4x4.CreateScale(x, 5, 7);
        var world = BlendMatrixEnvelope.FromMatrix(worldMatrix);
        var worldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(world, out var worldWitness, token);
        Assert.NotNull(worldWitness);
        var output = A.Product(world, worldInverse, token);
        var input = BlendMatrixInverseBounds.Enclose(output, out var inputWitness, token);
        Assert.NotNull(inputWitness);
        Matrix4x4[] matrices = [new(0, 1, 0, .125f, -1, 0, 0, .25f, 0, 0, 1, .5f, 17, 11, -9, 3)];
        var channels = Channels(matrices.Select(BlendMatrixEnvelope.FromMatrix).ToArray());
        var proof = new BlendArmatureInputPointBounds(channels, inputWitness, output);
        var preparationWork = 0;
        var cover = proof.WithObjectInverse(world, worldWitness, count => preparationWork += count, token);
        Assert.NotSame(proof, cover);
        var branchCount = cover.QueryWorkItems - 1;
        Assert.InRange(branchCount, 2, BlendArmatureInputPointBounds.MaximumBranches);
        Assert.Equal(1 + 3 * branchCount, preparationWork);
        Assert.InRange(cover.AdditionalRetainedBytes, 1, BlendArmatureInputPointBounds.MaximumBranchBytes);
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, input, output, token);
        var charged = 0;
        var covered = original.WithInputPointBounds(cover, count => charged += count, token);
        var point = new Vector3(15.913074f, -26.744009f, 256.94073f);
        var before = new B[3];
        var after = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, original.WithInputPointBounds(proof, null, token),
            before, token);
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, covered, after, out var diagnostic, token);
        var detail = Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction);
        Assert.Equal(branchCount, detail.ReciprocalBranches);
        Assert.Equal(cover.QueryWorkItems, charged);
        Assert.True(Width(after) < Width(before));
        var nativeInverse = StoredDiagonalInverse(worldMatrix, refined);
        var nativeOutput = StoredPairProduct(worldMatrix, nativeInverse);
        var nativeInput = StoredDiagonalInverse(nativeOutput, refined);
        var expected = StoredModifier(point, nativeInput, matrices, Active, nativeOutput, true, out _);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis].Low, before[axis].Low, before[axis].High);
            Assert.InRange(after[axis].High, before[axis].Low, before[axis].High);
            Assert.InRange(expected[axis], after[axis].Low, after[axis].High);
        }
    }

    /// <summary>A signed-zero world lane still reaches the complete reciprocal cover without changing the stored root.</summary>
    /// <param name="refined">Selects the independent division or native reciprocal-refinement inverse schedule.</param>
    /// <remarks>
    ///     Production child-world products of exact zeros now keep the single IEEE zero (+0 here). An outward
    ///     operation followed by a store can still enclose an exact zero as [-0,+0], so that hull is built explicitly.
    /// </remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignedZeroWorldLanesReachCoverWithoutChangingStoredRoot(bool refined)
    {
        Assert.SkipWhen(refined && !Sse.IsSupported, "The reciprocal seed case requires x86 SSE.");
        var token = TestContext.Current.CancellationToken;
        var rootMatrix = Matrix4x4.CreateScale(3, 5, 7);
        var root = BlendMatrixEnvelope.FromMatrix(rootMatrix);
        var exact = A.Product(Identity, A.Product(Identity, root, token), token);
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(exact.Components[3].Low));
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(exact.Components[3].High));
        var lanes = exact.Components.ToArray();
        lanes[3] = B.FromBounds(-0d, 0d);
        var world = new BlendMatrixEnvelope(lanes);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(world.Components[3].Low));
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(world.Components[3].High));
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(root.Components[3].Low));
        var worldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(world, out var worldWitness, token);
        Assert.NotNull(worldWitness);
        var output = A.Product(world, worldInverse, token);
        var input = BlendMatrixInverseBounds.Enclose(output, out var inputWitness, token);
        Assert.NotNull(inputWitness);
        var channel = Matrix4x4.CreateTranslation(17, 11, -9);
        var channels = Channels([BlendMatrixEnvelope.FromMatrix(channel)]);
        var proof = new BlendArmatureInputPointBounds(channels, inputWitness, output);
        var cover = proof.WithObjectInverse(world, worldWitness, null, token);
        Assert.NotSame(proof, cover);
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, input, output, token);
        var palette = original.WithInputPointBounds(cover, null, token);
        var point = new Vector3(15.913074f, -26.744009f, 256.94073f);
        var before = new B[3];
        var after = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, original.WithInputPointBounds(proof, null, token),
            before, token);
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, palette, after, out var diagnostic, token);
        var detail = Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction);
        Assert.Equal(cover.QueryWorkItems - 1, detail.ReciprocalBranches);
        Assert.True(detail.ReciprocalBranches > 0);
        Assert.True(Width(after) < Width(before));
        var nativeOutput = StoredPairProduct(rootMatrix, StoredDiagonalInverse(rootMatrix, refined));
        var expected = StoredModifier(point, StoredDiagonalInverse(nativeOutput, refined), channel, nativeOutput,
            false);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(expected[axis], after[axis].Low, after[axis].High);
        }

        Assert.Same(world, worldWitness.Source);
        Assert.Same(output, inputWitness.Source);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(world.Components[3].Low));
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(world.Components[3].High));
        Assert.Equal(0L, BitConverter.DoubleToInt64Bits(root.Components[3].Low));
    }

    /// <summary>
    ///     Whole-cover work admission, exact source identity, inactive branches and cancellation preserve original
    ///     publication.
    /// </summary>
    [Fact]
    public void ObjectInverseCoverOwnershipFallbackAndWorkRemainAtomic()
    {
        var token = TestContext.Current.CancellationToken;
        var worldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(Identity, out var worldWitness, token);
        Assert.NotNull(worldWitness);
        var output = A.Product(Identity, worldInverse, token);
        var input = BlendMatrixInverseBounds.Enclose(output, out var inputWitness, token);
        Assert.NotNull(inputWitness);
        var channels = Channels([Identity]);
        var proof = new BlendArmatureInputPointBounds(channels, inputWitness, output);
        Assert.Throws<ArgumentException>(() =>
            proof.WithObjectInverse(new BlendMatrixEnvelope(Identity.Components), worldWitness, null, token));
        var failure = SceneBoundResourceFailure.Create("Complete reciprocal cover work exhausted.");
        Assert.Same(failure,
            Assert.Throws<NotSupportedException>(() =>
                proof.WithObjectInverse(Identity, worldWitness, _ => throw failure, token)));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var retained = proof;
        Assert.Throws<OperationCanceledException>(() =>
            retained = proof.WithObjectInverse(Identity, worldWitness, _ => canceled.Cancel(), canceled.Token));
        Assert.Same(proof, retained);
        var cover = proof.WithObjectInverse(Identity, worldWitness, null, token);
        Assert.NotSame(proof, cover);
        var original = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels.Matrices, input, output, token);
        var covered = original.WithInputPointBounds(cover, null, token);
        BlendNativeSkinGroup[] inactive = [new(0, .0001f)];
        var before = new B[3];
        var after = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, inactive, original, before, token);
        BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, inactive, covered, after, out var diagnostic,
            token);
        Assert.Equal(before, after);
        Assert.False(Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction).Completed);
        using var queryCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        var canceling = original.WithInputPointBounds(cover, count =>
        {
            charged += count;
            queryCancellation.Cancel();
        }, token);
        B[] sentinel = [B.Exact(19), B.Exact(19), B.Exact(19)];
        Assert.Throws<OperationCanceledException>(() => BlendArmatureDestinationBounds.EnclosePosition(Vector3.One,
            Active, canceling, sentinel, queryCancellation.Token));
        Assert.Equal(cover.QueryWorkItems, charged);
        Assert.All(sentinel, static value => Assert.Equal(19, value.Low));
    }

    /// <summary>An uncertain root retains the existing proof without spending work on an incomplete reciprocal partition.</summary>
    [Fact]
    public void NonSingletonObjectWorldDeclinesTheOptionalCover()
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.FromBounds(.99, 1.01);
        var world = new BlendMatrixEnvelope(lanes);
        var worldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(world, out var worldWitness, token);
        Assert.NotNull(worldWitness);
        var output = A.Product(world, worldInverse, token);
        _ = BlendMatrixInverseBounds.Enclose(output, out var inputWitness, token);
        Assert.NotNull(inputWitness);
        var proof = new BlendArmatureInputPointBounds(Channels([Identity]), inputWitness, output);
        var charged = 0;
        Assert.Same(proof, proof.WithObjectInverse(world, worldWitness, count => charged += count, token));
        Assert.Equal(0, charged);
        Assert.Equal(1, proof.QueryWorkItems);
        Assert.Equal(0, proof.AdditionalRetainedBytes);
    }

    /// <summary>Builds exact original-order measured ownership without an export, process or mutable scene payload.</summary>
    private static BlendArmatureRestChannels Channels(BlendMatrixEnvelope[] matrices)
    {
        var token = TestContext.Current.CancellationToken;
        var indices = Enumerable.Range(0, matrices.Length).ToArray();
        var source = new ModelDocument("fixture", "input contraction", [new SceneDefinition("scene", indices)],
            indices.Select(static _ => new SceneNode("joint", Matrix4x4.Identity)), [],
            skins: [new SceneSkin("skin", indices, indices.Select(static _ => Matrix4x4.Identity))]);
        var layout = BlendNativeHierarchyLayout.Create(source, indices, token);
        return BlendArmatureRestChannels.Create(layout, 0, 1, matrices, token);
    }

    /// <summary>
    ///     Evaluates the pinned diagonal-block inverse packet numerators with either admitted reciprocal instruction
    ///     path.
    /// </summary>
    private static Matrix4x4 NativeInverse(float w, bool refined)
    {
        var second = 7 * w;
        var determinant = 15 * second;
        var reciprocal = 1f / determinant;
        if (refined)
        {
            var seed = Sse.Reciprocal(Vector128.Create(determinant)).GetElement(0);
            reciprocal = MathF.FusedMultiplyAdd(seed, MathF.FusedMultiplyAdd(-determinant, seed, 1), seed);
        }

        return new Matrix4x4(5 * second * reciprocal, 0, 0, 0, 0, 3 * second * reciprocal, 0, 0,
            0, 0, w * 15 * reciprocal, 0, -(Center * 5 * 7) * reciprocal, 0, 0, 105 * reciprocal);
    }

    /// <summary>
    ///     Evaluates the pinned diagonal packet numerator and either actual reciprocal instruction schedule
    ///     independently.
    /// </summary>
    private static Matrix4x4 StoredDiagonalInverse(Matrix4x4 matrix, bool refined)
    {
        var first = matrix.M11 * matrix.M22;
        var second = matrix.M33 * matrix.M44;
        var determinant = first * second;
        var reciprocal = 1f / determinant;
        if (refined)
        {
            var seed = Sse.Reciprocal(Vector128.Create(determinant)).GetElement(0);
            reciprocal = MathF.FusedMultiplyAdd(seed, MathF.FusedMultiplyAdd(-determinant, seed, 1), seed);
        }

        return new Matrix4x4(matrix.M22 * second * reciprocal, 0, 0, 0,
            0, matrix.M11 * second * reciprocal, 0, 0, 0, 0, matrix.M44 * first * reciprocal, 0,
            0, 0, 0, matrix.M33 * first * reciprocal);
    }

    /// <summary>Executes the measured SSE pair reduction rather than assuming the root/inverse product is identity.</summary>
    private static Matrix4x4 StoredPairProduct(Matrix4x4 left, Matrix4x4 right)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var first = left[row, 0] * right[0, column] + left[row, 1] * right[1, column];
            var second = left[row, 2] * right[2, column] + left[row, 3] * right[3, column];
            result[row, column] = first + second;
        }

        return result;
    }

    /// <summary>Executes both three-coordinate transforms and the stored weight-one subtraction/addition round trip.</summary>
    private static Vector3 StoredModifier(Vector3 point, Matrix4x4 input, Matrix4x4 channel, Matrix4x4 output,
        bool fused)
    {
        var q = StoredTransform(point, input, fused);
        var transformed = StoredTransform(q, channel, fused);
        var delta = transformed - q;
        var moved = q + delta;
        return StoredTransform(moved, output, fused);
    }

    /// <summary>
    ///     Executes distinct stored group contributions, ordered total and reciprocal normalization without rewriting
    ///     weights.
    /// </summary>
    private static Vector3 StoredModifier(Vector3 point, Matrix4x4 input, ReadOnlySpan<Matrix4x4> channels,
        ReadOnlySpan<BlendNativeSkinGroup> groups, Matrix4x4 output, bool fused, out float total)
    {
        var q = StoredTransform(point, input, fused);
        var delta = Vector3.Zero;
        total = 0;
        foreach (var group in groups)
        {
            if (group.Weight <= 0)
            {
                continue;
            }

            var transformed = StoredTransform(q, channels[group.Joint], fused);
            for (var axis = 0; axis < 3; axis++)
            {
                var difference = transformed[axis] - q[axis];
                delta[axis] = fused
                    ? MathF.FusedMultiplyAdd(group.Weight, difference, delta[axis])
                    : delta[axis] + group.Weight * difference;
            }

            total += group.Weight;
        }

        if (total > .0001f)
        {
            var scale = 1f / total;
            for (var axis = 0; axis < 3; axis++)
            {
                q[axis] = fused ? MathF.FusedMultiplyAdd(delta[axis], scale, q[axis]) : q[axis] + delta[axis] * scale;
            }
        }

        return StoredTransform(q, output, fused);
    }

    /// <summary>Retains ordered Float32 products or fused multiply-adds, followed by the mandatory translation store.</summary>
    private static Vector3 StoredTransform(Vector3 point, Matrix4x4 matrix, bool fused)
    {
        var result = Vector3.Zero;
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = 0f;
            for (var component = 0; component < 3; component++)
            {
                sum = fused
                    ? MathF.FusedMultiplyAdd(point[component], matrix[component, axis], sum)
                    : sum + point[component] * matrix[component, axis];
            }

            result[axis] = sum + matrix[3, axis];
        }

        return result;
    }

    /// <summary>Measures interval width without imposing a different fidelity tolerance.</summary>
    private static double Width(B[] values)
    {
        return values.Sum(static value => value.High - value.Low);
    }
}
