// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks correlated weighted images against separately executed interpolation schedules.</summary>
public sealed class ModelGltfWeightedInterpolationImageTests
{
    /// <summary>Broad windows retain the small authored motion instead of independently varying both weighted keys.</summary>
    /// <param name="first">First retained lane.</param>
    /// <param name="last">Last retained lane.</param>
    [Theory]
    [InlineData(1024f, 1024f)]
    [InlineData(1024f, 1024.125f)]
    [InlineData(-.03125f, -.031251f)]
    public void BroadVectorWindowsRetainAuthoredMotionAndActualSamplers(float first, float last)
    {
        Assert.True(ModelGltfHierarchyVectorImages.TryImages((.125f, .875f), (.25f, .75f),
            (first, last), out var source, out var destination));
        var scale = Math.Max(Math.Abs(first), Math.Abs(last));
        var limit = Math.Abs((double)last - first) + scale / 100_000;
        Assert.InRange(source.High - source.Low, 0, limit);
        Assert.InRange(destination.High - destination.Low, 0, limit);
        for (var sample = 0; sample <= 128; sample++)
        {
            var seconds = .25f + sample / 256f;
            var sourceAmount = ((double)seconds - .125f) / (.875f - .125f);
            var targetAmount = (seconds - .125f) / (.875f - .125f);
            Contains(source, (float)((1 - sourceAmount) * first + sourceAmount * last));
            foreach (var value in FloatSchedules(first, last, targetAmount))
            {
                Contains(destination, value);
            }

            Contains(destination, first + (last - first) * targetAmount);
            Contains(destination, MathF.FusedMultiplyAdd(last - first, targetAmount, first));
        }
    }

    /// <summary>Complement rounding and fused products retain their real nonzero discrepancy for a constant weighted lane.</summary>
    [Fact]
    public void EqualKeysDoNotEraseIndependentFloat32Stores()
    {
        const float value = 12345.67f;
        var original = B.FromBounds(-32768, 32768);
        var image = ModelGltfWeightedInterpolationImages.Refine(original, B.FromBounds(0, 1), value, value, false);
        var observedDifference = false;
        for (var sample = 0; sample <= 512; sample++)
        {
            var amount = sample / 513f;
            foreach (var actual in FloatSchedules(value, value, amount))
            {
                Contains(image, actual);
                observedDifference |= BitConverter.SingleToInt32Bits(actual) != BitConverter.SingleToInt32Bits(value);
            }
        }

        Assert.True(observedDifference,
            "This fixture must include a rounded result distinct from its exact constant chord.");
        Assert.InRange(image.High - image.Low, 0, .02);
    }

    /// <summary>Gradual-underflow operands remain enclosed without replacing their small contributions by zero.</summary>
    [Fact]
    public void SubnormalWeightedSamplesRemainEnclosed()
    {
        var first = 19 * float.Epsilon;
        var last = -7 * float.Epsilon;
        var original = B.FromBounds(-64d * float.Epsilon, 64d * float.Epsilon);
        var amount = B.FromBounds(0, 1);
        var target = ModelGltfWeightedInterpolationImages.Refine(original, amount, first, last, false);
        var source = ModelGltfWeightedInterpolationImages.Refine(original, amount, first, last, true);
        for (var sample = 0; sample <= 128; sample++)
        {
            var fraction = sample / 128f;
            foreach (var actual in FloatSchedules(first, last, fraction))
            {
                Contains(target, actual);
            }

            Contains(source, (float)((1 - (double)fraction) * first + (double)fraction * last));
        }
    }

    /// <summary>Optional correlation cannot bypass the original overflowing vector path or publish an invalid fraction domain.</summary>
    [Fact]
    public void UnsupportedInputsRetainOriginalAdmission()
    {
        Assert.False(ModelGltfHierarchyVectorImages.TryImages((0, 1), (.25f, .75f),
            (-float.MaxValue, float.MaxValue), out _, out _));
        var original = B.FromBounds(-2, 2);
        Assert.Equal(original,
            ModelGltfWeightedInterpolationImages.Refine(original, B.FromBounds(-.1, 1), 1, 1, false));
        Assert.Equal(original,
            ModelGltfWeightedInterpolationImages.Refine(original, B.FromBounds(0, 1), float.NaN, 1, true));
    }

    /// <summary>Executes independent weighted Float32 reductions with mandatory or fused intermediate stores.</summary>
    /// <param name="first">First key.</param>
    /// <param name="last">Last key.</param>
    /// <param name="amount">Actual stored fraction.</param>
    /// <returns>Separate, left-fused, right-fused and complement-fused alternatives.</returns>
    private static float[] FloatSchedules(float first, float last, float amount)
    {
        var complement = 1 - amount;
        var left = complement * first;
        var right = amount * last;
        return
        [
            left + right, MathF.FusedMultiplyAdd(complement, first, right),
            MathF.FusedMultiplyAdd(amount, last, left), MathF.FusedMultiplyAdd(-amount, first, first) + right
        ];
    }

    /// <summary>Checks an independently stored sample against the production interval.</summary>
    /// <param name="image">Complete admitted interval.</param>
    /// <param name="actual">One real execution result.</param>
    private static void Contains(B image, float actual)
    {
        Assert.InRange(actual, image.Low, image.High);
    }
}
