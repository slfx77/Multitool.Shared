// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Pins the matrix-product reduction that Blender armature execution actually reaches.</summary>
public sealed class BlendArmatureDestinationArithmeticTests
{
    /// <summary>Cancellation-sensitive terms keep the measured SSE pair reduction, not an ordered accumulation.</summary>
    /// <remarks>An ordered sum from zero would return 1 in the first lane; Blender's float4x4 operator* and
    /// mul_m4_m4m4 both pair the first two and last two products, so that lane cancels to 0.</remarks>
    [Fact]
    public void ModifierProductUsesTheMeasuredPairReduction()
    {
        var token = TestContext.Current.CancellationToken;
        var left = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(100_000_000, 1, -100_000_000, 1,
            0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        var right = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(1, 0, 0, 0,
            1, 1, 0, 0, 1, 0, 1, 0, 1, 0, 0, 1));

        var paired = BlendArmatureDestinationArithmetic.Product(left, right, token);

        Assert.Equal(0, paired.Components[0].Low);
        Assert.Equal(0, paired.Components[0].High);
        Assert.Equal(1, paired.Components[3].Low);
        Assert.Equal(1, paired.Components[3].High);
        Assert.Throws<OperationCanceledException>(() => BlendArmatureDestinationArithmetic.Product(left, right, new CancellationToken(true)));
    }
}
