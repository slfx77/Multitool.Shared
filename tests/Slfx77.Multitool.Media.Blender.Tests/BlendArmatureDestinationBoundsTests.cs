// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the destination modifier graph against independent Float32 execution and discriminating branches.</summary>
public sealed class BlendArmatureDestinationBoundsTests
{
    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    /// <summary>The strict native contribution threshold controls deformation before any weight normalization.</summary>
    /// <param name="weight">The actual stored destination group weight.</param>
    /// <param name="moves">Whether Blender executes its displacement branch.</param>
    [Theory]
    [InlineData(0f, false)]
    [InlineData(.00005f, false)]
    [InlineData(.0001f, false)]
    [InlineData(.00010001f, true)]
    [InlineData(.25f, true)]
    [InlineData(1f, true)]
    public void StrictContributionThresholdUsesTheActualStoredTotal(float weight, bool moves)
    {
        var token = TestContext.Current.CancellationToken;
        var channel = Matrix4x4.CreateTranslation(8, -4, 2);
        var palette = Runtime(channel);
        BlendNativeSkinGroup[] groups = [new(0, weight)];
        var position = new Vector3(3, 5, 7);
        Span<B> result = stackalloc B[3];

        BlendArmatureDestinationBounds.EnclosePosition(position, groups, palette, result, token);

        var expected = Native(position, groups, [channel], Matrix4x4.Identity, Matrix4x4.Identity);
        Contains(result, expected);
        Assert.InRange(result[0].High - result[0].Low, 0, .0001);
        if (moves)
        {
            Assert.True(result[0].Low > 10.9);
        }
        else
        {
            Assert.Equal(position.X, expected.X);
        }
    }

    /// <summary>Weighted displacements divide by the destination sum and retain both object-space transformations.</summary>
    [Fact]
    public void VaryingPaletteContainsOrderedNativeExecutionWithoutAssumingUnitWeights()
    {
        var token = TestContext.Current.CancellationToken;
        var first = Matrix4x4.CreateScale(-1.5f, .75f, 2) * Matrix4x4.CreateTranslation(100, -20, 30);
        var second = Matrix4x4.CreateRotationZ(.4f) * Matrix4x4.CreateTranslation(-7, 14, 50);
        var toArmature = Matrix4x4.CreateScale(2, .5f, 1) * Matrix4x4.CreateTranslation(3, -4, 5);
        var toTarget = Matrix4x4.CreateScale(.5f, 2, 1) * Matrix4x4.CreateTranslation(-1.499f, 8, -5);
        var firstRange = WithTranslationRange(first, 99, 101);
        var secondRange = WithTranslationRange(second, -8, -6);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([firstRange, secondRange],
            SceneAffineMatrixEnvelope.FromMatrix(toArmature), SceneAffineMatrixEnvelope.FromMatrix(toTarget), token);
        BlendNativeSkinGroup[] groups = [new(0, .125f), new(1, .25f)];
        var point = new Vector3(17.25f, -33.5f, 4);
        Span<B> result = stackalloc B[3];

        BlendArmatureDestinationBounds.EnclosePosition(point, groups, palette, result, token);

        for (var sample = 0; sample <= 32; sample++)
        {
            first.M41 = 99 + sample / 16f;
            second.M41 = -8 + sample / 16f;
            Contains(result, Native(point, groups, [first, second], toArmature, toTarget));
        }

        Assert.True(result[0].High - result[0].Low < 3);
    }

    /// <summary>No groups still execute the modifier space round trip, while a zero group skips unsafe bone arithmetic.</summary>
    [Fact]
    public void EmptyAndZeroGroupsRetainTheObjectSpaceRoundTrip()
    {
        var token = TestContext.Current.CancellationToken;
        var huge = Matrix4x4.CreateScale(float.MaxValue);
        var toArmature = Matrix4x4.CreateTranslation(7, 11, 13);
        var toTarget = Matrix4x4.CreateTranslation(-6, -9, -10);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([SceneAffineMatrixEnvelope.FromMatrix(huge)],
            SceneAffineMatrixEnvelope.FromMatrix(toArmature), SceneAffineMatrixEnvelope.FromMatrix(toTarget), token);
        var point = new Vector3(2, 3, 4);
        Span<B> empty = stackalloc B[3];
        Span<B> zero = stackalloc B[3];
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[1];
        groups[0] = new BlendNativeSkinGroup(0, 0);

        BlendArmatureDestinationBounds.EnclosePosition(point, [], palette, empty, token);
        BlendArmatureDestinationBounds.EnclosePosition(point, groups, palette, zero, token);

        Contains(empty, new Vector3(3, 5, 7));
        Contains(zero, new Vector3(3, 5, 7));
        Assert.True(empty[0].Low > point.X);
    }

    /// <summary>The constraint and inverse-rest products preserve their noncommuting order and immutable palette ownership.</summary>
    [Fact]
    public void ConstraintTargetsUseStoredPoseThenStoredInverseRestProducts()
    {
        var token = TestContext.Current.CancellationToken;
        var helper = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateTranslation(10, 20, 30);
        var armatureInverse = Matrix4x4.CreateTranslation(-2, -4, -8);
        var restInverse = Matrix4x4.CreateTranslation(-7, -11, -13);
        SceneAffineMatrixEnvelope[] helpers = [SceneAffineMatrixEnvelope.FromMatrix(helper)];
        var palette = BlendArmatureDestinationPalette.FromConstraintTargets(helpers,
            [SceneAffineMatrixEnvelope.FromMatrix(restInverse)], SceneAffineMatrixEnvelope.FromMatrix(armatureInverse),
            Identity, Identity, token);
        var expected = MatrixProduct(restInverse, MatrixProduct(helper, armatureInverse));
        helpers[0] = Identity;
        Span<B> result = stackalloc B[3];
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[1];
        groups[0] = new BlendNativeSkinGroup(0, 1);

        BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, groups, palette, result, token);

        Contains(result, Transform(expected, Vector3.One));
        Assert.Equal(expected.M41, palette.Channels[0].Components[12].Low);
        Assert.Equal(expected.M41, palette.Channels[0].Components[12].High);
    }

    /// <summary>Bad group order, invalid zero slots, overflow and cancellation never partially publish output.</summary>
    [Fact]
    public void ValidationAndArithmeticFailuresKeepAllOutputLanesUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Runtime(Matrix4x4.Identity);
        B[] output = [B.Exact(23), B.Exact(23), B.Exact(23), B.Exact(29)];
        BlendNativeSkinGroup[] duplicate = [new(0, .5f), new(0, .5f)];
        BlendNativeSkinGroup[] invalidZero = [new(1, 0)];
        BlendNativeSkinGroup[] active = [new(0, 1)];
        var huge = Runtime(Matrix4x4.CreateScale(float.MaxValue));

        Assert.Throws<ArgumentException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, duplicate, palette, output, token));
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, invalidZero, palette, output, token));
        Assert.Throws<NotSupportedException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(new Vector3(2), active, huge, output, token));
        Assert.Throws<OperationCanceledException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, active, palette, output,
                new CancellationToken(true)));
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(23, output[axis].Low);
        }

        Assert.Equal(29, output[3].Low);
        BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, active, palette, output, token);
        Assert.Equal(29, output[3].Low);
    }

    /// <summary>Malformed runtime palettes cannot become conditional owners and cancellation precedes publication.</summary>
    [Fact]
    public void PaletteRequiresBoundedFiniteRuntimeMatricesAndMatchingIdentities()
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.Exact((double)float.MaxValue * 2);
        var huge = new SceneAffineMatrixEnvelope(lanes);

        Assert.Throws<NotSupportedException>(() =>
            BlendArmatureDestinationPalette.FromRuntimeMatrices([], Identity, Identity, token));
        Assert.Throws<NotSupportedException>(() =>
            BlendArmatureDestinationPalette.FromRuntimeMatrices([huge], Identity, Identity, token));
        Assert.Throws<NotSupportedException>(() =>
            BlendArmatureDestinationPalette.FromConstraintTargets([Identity], [], Identity, Identity, Identity, token));
        Assert.Throws<OperationCanceledException>(() =>
            BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity,
                new CancellationToken(true)));
    }

    /// <summary>Creates an already established singleton runtime palette with identity modifier spaces.</summary>
    private static BlendArmatureDestinationPalette Runtime(Matrix4x4 matrix)
    {
        return BlendArmatureDestinationPalette.FromRuntimeMatrices([SceneAffineMatrixEnvelope.FromMatrix(matrix)],
            Identity, Identity,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Retains every exact matrix lane except a genuinely varying first translation component.</summary>
    private static SceneAffineMatrixEnvelope WithTranslationRange(Matrix4x4 matrix, double first, double last)
    {
        var lanes = SceneAffineMatrixEnvelope.FromMatrix(matrix).Components.ToArray();
        lanes[12] = B.FromBounds(first, last);
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Independently executes the pinned stored linear displacement and normalization schedule.</summary>
    private static Vector3 Native(Vector3 point, ReadOnlySpan<BlendNativeSkinGroup> groups,
        IReadOnlyList<Matrix4x4> channels, Matrix4x4 toArmature, Matrix4x4 toTarget)
    {
        var co = Transform(toArmature, point);
        var delta = Vector3.Zero;
        var total = 0f;
        foreach (var group in groups)
        {
            if (group.Weight <= 0)
            {
                continue;
            }

            var transformed = Transform(channels[group.Joint], co);
            var difference = transformed - co;
            delta += difference * group.Weight;
            total += group.Weight;
        }

        if (total > .0001f)
        {
            co += delta * (1f / total);
        }

        return Transform(toTarget, co);
    }

    /// <summary>Executes Blender's ordered three-column vector reduction and separate location addition.</summary>
    private static Vector3 Transform(Matrix4x4 matrix, Vector3 point)
    {
        var result = Vector3.Zero;
        result += point.X * new Vector3(matrix.M11, matrix.M12, matrix.M13);
        result += point.Y * new Vector3(matrix.M21, matrix.M22, matrix.M23);
        result += point.Z * new Vector3(matrix.M31, matrix.M32, matrix.M33);
        return result + new Vector3(matrix.M41, matrix.M42, matrix.M43);
    }

    /// <summary>Executes the pinned C pairwise four-term matrix product independently of interval arithmetic.</summary>
    private static Matrix4x4 MatrixProduct(Matrix4x4 left, Matrix4x4 right)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            result[row, column] = left[row, 0] * right[0, column] + left[row, 1] * right[1, column] +
                                  left[row, 2] * right[2, column] + left[row, 3] * right[3, column];
        }

        return result;
    }

    /// <summary>Checks every independent runtime coordinate against its complete emitted interval.</summary>
    private static void Contains(ReadOnlySpan<B> actual, Vector3 expected)
    {
        Assert.InRange(expected.X, actual[0].Low, actual[0].High);
        Assert.InRange(expected.Y, actual[1].Low, actual[1].High);
        Assert.InRange(expected.Z, actual[2].Low, actual[2].High);
    }
}
