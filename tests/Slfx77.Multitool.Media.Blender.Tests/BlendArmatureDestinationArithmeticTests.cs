// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Distinguishes the two matrix-product reductions actually reached by Blender armature execution.</summary>
public sealed class BlendArmatureDestinationArithmeticTests
{
    /// <summary>Cancellation-sensitive terms produce different C pair and C++ ordered sums while full borders survive.</summary>
    [Fact]
    public void ModifierProductUsesOrderedCppReductionInsteadOfTheConstraintPairReduction()
    {
        var token = TestContext.Current.CancellationToken;
        var left = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(100_000_000, 1, -100_000_000, 1,
            0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        var right = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(1, 0, 0, 0,
            1, 1, 0, 0, 1, 0, 1, 0, 1, 0, 0, 1));

        var ordered = BlendArmatureDestinationArithmetic.ProductSequential(left, right, token);
        var paired = BlendArmatureDestinationArithmetic.Product(left, right, token);

        Assert.Equal(1, ordered.Components[0].Low);
        Assert.Equal(1, ordered.Components[0].High);
        Assert.Equal(0, paired.Components[0].Low);
        Assert.Equal(0, paired.Components[0].High);
        Assert.Equal(1, ordered.Components[3].Low);
        Assert.Equal(1, ordered.Components[3].High);
        Assert.Throws<OperationCanceledException>(() => BlendArmatureDestinationArithmetic.ProductSequential(left, right, new CancellationToken(true)));
    }
}
