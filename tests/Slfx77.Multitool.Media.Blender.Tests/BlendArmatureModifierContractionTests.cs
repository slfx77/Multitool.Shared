// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Counts the modifier input once through the shared stored weight coefficient, without measured channels.</summary>
public sealed class BlendArmatureModifierContractionTests
{
    private static readonly Vector3 Point = new(261.25f, -26.75f, 40.5f);

    private static readonly Matrix4x4 Channel =
        Matrix4x4.CreateRotationZ(.375f) * Matrix4x4.CreateTranslation(17, -11, 9);

    private static readonly Matrix4x4 SecondChannel =
        Matrix4x4.CreateRotationX(-.25f) * Matrix4x4.CreateTranslation(-5, 3, 2);

    /// <summary>A wide modifier input narrows toward the channel images' own width and keeps every stored execution.</summary>
    /// <param name="fused">Whether the stored oracle contracts each multiply-add.</param>
    /// <param name="first">The stored weight of the first group.</param>
    /// <param name="second">The stored weight of the second group, or zero for a single group.</param>
    /// <remarks>
    ///     Fractional and two-group weights give a nonunit stored scale and a nonzero rounding coefficient,
    ///     so the weight, the scale and the exact weight sum in the shared reference all take part.
    /// </remarks>
    [Theory]
    [InlineData(false, 1f, 0f)]
    [InlineData(true, 1f, 0f)]
    [InlineData(false, .7f, 0f)]
    [InlineData(true, .7f, 0f)]
    [InlineData(false, .9999990463256836f, 0f)]
    [InlineData(false, .3f, .7f)]
    [InlineData(true, .3f, .7f)]
    [InlineData(true, .2f, .5f)]
    public void SharedCoefficientCountsTheInputOnceAndContainsStoredExecutions(bool fused, float first, float second)
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Palette();
        var charged = 0;
        var contracted = palette.WithModifierContraction(count => charged += count, token);
        Span<B> before = stackalloc B[3];
        Span<B> after = stackalloc B[3];
        BlendNativeSkinGroup[] groups = second > 0
            ? [new BlendNativeSkinGroup(0, first), new BlendNativeSkinGroup(1, second)]
            : [new BlendNativeSkinGroup(0, first)];

        BlendArmatureDestinationBounds.EnclosePosition(Point, groups, palette, before, token);
        BlendArmatureDestinationBounds.EnclosePosition(Point, groups, contracted, after, out var diagnostic, token);

        Assert.Equal(1, charged);
        var detail = Assert.IsType<BlendArmatureInputPointDiagnostic>(
            Assert.IsType<BlendArmaturePointDiagnostic>(diagnostic).InputContraction);
        Assert.True(detail.Completed);
        Assert.False(detail.InputWitness);
        Assert.Equal(groups.Length, detail.PositiveGroups);
        Assert.Contains("input witness False", detail.Describe(), StringComparison.Ordinal);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis].Low, before[axis].Low, before[axis].High);
            Assert.InRange(after[axis].High, before[axis].Low, before[axis].High);
            Assert.True(after[axis].High - after[axis].Low < .75 * (before[axis].High - before[axis].Low));
        }

        foreach (var input in Samples())
        {
            var stored = StoredModifier(Point, input, groups, fused);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(stored[axis], after[axis].Low, after[axis].High);
            }
        }
    }

    /// <summary>Inactive totals keep the original enclosure, empty groups charge nothing, and the contraction attaches once.</summary>
    [Fact]
    public void InactiveTotalsAndRepeatedAttachmentKeepTheOriginalEnclosure()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Palette();
        var charged = 0;
        var contracted = palette.WithModifierContraction(count => charged += count, token);
        Span<B> original = stackalloc B[3];
        Span<B> actual = stackalloc B[3];
        BlendNativeSkinGroup[] tiny = [new(0, .00005f)];

        BlendArmatureDestinationBounds.EnclosePosition(Point, tiny, palette, original, token);
        BlendArmatureDestinationBounds.EnclosePosition(Point, tiny, contracted, actual, out var diagnostic, token);

        Assert.Equal(1, charged);
        Assert.False(Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction).Completed);
        Assert.Equal(original.ToArray(), actual.ToArray());
        BlendArmatureDestinationBounds.EnclosePosition(Point, [], contracted, actual, out diagnostic, token);
        Assert.Equal(1, charged);
        Assert.Null(diagnostic);
        Assert.Throws<InvalidOperationException>(() => contracted.WithModifierContraction(null, token));
        var dropped = contracted.WithPointBounds([null, null], null, token);
        BlendArmatureDestinationBounds.EnclosePosition(Point, [new BlendNativeSkinGroup(0, 1)], dropped, actual,
            out diagnostic, token);
        Assert.Null(diagnostic?.InputContraction);
    }

    /// <summary>A charge that cancels stops before publication and leaves the destination untouched.</summary>
    [Fact]
    public void CancellationAfterTheChargeLeavesTheDestinationUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var contracted = Palette().WithModifierContraction(_ => cancellation.Cancel(), token);
        B[] destination = [B.Exact(19), B.Exact(19), B.Exact(19)];

        Assert.Throws<OperationCanceledException>(() => BlendArmatureDestinationBounds.EnclosePosition(Point,
            [new BlendNativeSkinGroup(0, 1)], contracted, destination, cancellation.Token));

        Assert.All(destination, static lane => Assert.Equal(19, lane.Low));
    }

    /// <summary>A palette whose modifier input is as wide as an unqualified inverse would make it.</summary>
    private static BlendArmatureDestinationPalette Palette()
    {
        return BlendArmatureDestinationPalette.FromRuntimeMatrices(
            [BlendMatrixEnvelope.FromMatrix(Channel), BlendMatrixEnvelope.FromMatrix(SecondChannel)], Widen(1e-6, 1e-4),
            BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity), TestContext.Current.CancellationToken);
    }

    /// <summary>Widens the identity's linear lanes by an absolute amount and its translation lanes by another.</summary>
    private static BlendMatrixEnvelope Widen(double linear, double translation)
    {
        var lanes = new B[16];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                lanes[row * 4 + column] =
                    row == column ? B.FromBounds(1 - linear, 1 + linear) : B.FromBounds(-linear, linear);
            }

            lanes[row * 4 + 3] = B.Exact(0);
            lanes[12 + row] = B.FromBounds(-translation, translation);
        }

        lanes[15] = B.Exact(1);
        return new BlendMatrixEnvelope(lanes);
    }

    /// <summary>Stored Float32 inputs inside the widened domain, including opposite corners.</summary>
    private static IEnumerable<Matrix4x4> Samples()
    {
        var high = (float)(1 + 1e-6);
        var low = MathF.BitIncrement((float)(1 - 1e-6));
        var off = (float)1e-6;
        var shift = (float)1e-4;
        yield return Matrix4x4.Identity;
        yield return new Matrix4x4(high, off, -off, 0, -off, low, off, 0, off, -off, high, 0, shift, -shift, shift, 1);
        yield return new Matrix4x4(low, -off, off, 0, off, high, -off, 0, -off, off, low, 0, -shift, shift, -shift, 1);
    }

    /// <summary>Executes the stored group accumulation, ordered total, reciprocal scale and movement in Float32.</summary>
    private static Vector3 StoredModifier(Vector3 point, Matrix4x4 input, ReadOnlySpan<BlendNativeSkinGroup> groups,
        bool fused)
    {
        var q = StoredTransform(point, input, fused);
        var delta = Vector3.Zero;
        var total = 0f;
        foreach (var group in groups)
        {
            if (group.Weight <= 0)
            {
                continue;
            }

            var transformed = StoredTransform(q, group.Joint == 0 ? Channel : SecondChannel, fused);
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

        return StoredTransform(q, Matrix4x4.Identity, fused);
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
}
