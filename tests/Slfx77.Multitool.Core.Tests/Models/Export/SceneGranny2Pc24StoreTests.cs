// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks exact PC24 stores against actual native rounding while retaining unsupported storage domains.</summary>
public sealed class SceneGranny2Pc24StoreTests
{
    /// <summary>A normal rounded register needs no second error allowance, without changing its smooth reference.</summary>
    /// <param name="sign">The positive or negative normal Float32 half-line.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void NormalRegisterEnclosesSampledNativeStoresWithoutAdditionalLoss(int sign)
    {
        var low = sign > 0 ? .75 : -.7501;
        var high = sign > 0 ? .7501 : -.75;
        var reference = new Node(Bound.FromBounds(low, high), Bound.Exact(2), Bound.Exact(-3), 0);
        var rounded = SceneGranny2ImageRefinement.Round(reference, SceneGranny2Precision.Pc24);
        var original = rounded.StoreFloat32();
        var stored = SceneGranny2ImageRefinement.StoreRoundedRegister(rounded, SceneGranny2Precision.Pc24);

        Assert.True(stored.Error < original.Error);
        Assert.True(stored.Error <= rounded.Error);
        Assert.Equal(rounded.Value, stored.Value);
        Assert.Equal(rounded.First, stored.First);
        Assert.Equal(rounded.Second, stored.Second);
        var arithmetic = new SceneGrannyCurveArithmetic(true);
        for (var index = 0; index <= 64; index++)
        {
            var actual = arithmetic.Round(low + (high - low) * index / 64);
            var output = SceneGrannyCurveArithmetic.Store(actual);
            Assert.Equal(BitConverter.DoubleToInt64Bits(actual), BitConverter.DoubleToInt64Bits(output));
            Assert.InRange(output, stored.LowInclusive, stored.HighInclusive);
        }
    }

    /// <summary>PC24's larger exponent domain and incoming uncertainty cannot be mistaken for Float32 representability.</summary>
    /// <param name="domain">The unsupported precision, exponent or uncertainty boundary.</param>
    [Theory]
    [InlineData("pc53")]
    [InlineData("subnormal")]
    [InlineData("negative-subnormal")]
    [InlineData("cross-zero")]
    [InlineData("uncertain-underflow")]
    [InlineData("uncertain-zero")]
    [InlineData("uncertain-overflow")]
    [InlineData("overflow")]
    public void UnqualifiedRegisterRetainsOriginalStore(string domain)
    {
        var minimumNormal = Math.ScaleB(1d, -126);
        var precision = domain == "pc53" ? SceneGranny2Precision.Pc53 : SceneGranny2Precision.Pc24;
        var reference = domain switch
        {
            "subnormal" => Node.Constant(minimumNormal / 2),
            "negative-subnormal" => Node.Constant(-minimumNormal / 2),
            "cross-zero" => Node.Parameter(Bound.FromBounds(-minimumNormal, minimumNormal), 0),
            "uncertain-underflow" => new Node(Bound.Exact(2 * minimumNormal), Bound.Exact(0), Bound.Exact(0),
                1.5 * minimumNormal),
            "uncertain-zero" => new Node(Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), 2),
            "uncertain-overflow" => new Node(Bound.Exact(float.MaxValue), Bound.Exact(0), Bound.Exact(0),
                Math.ScaleB(1d, 104)),
            "overflow" => Node.Constant(2d * float.MaxValue),
            _ => Node.Parameter(Bound.FromBounds(.75, .7501), 0)
        };
        var rounded = SceneGranny2ImageRefinement.Round(reference, precision);
        var original = rounded.StoreFloat32();
        var stored = SceneGranny2ImageRefinement.StoreRoundedRegister(rounded, precision);

        Assert.Equal(original, stored);
        if (domain is "overflow" or "uncertain-overflow")
        {
            Assert.False(stored.IsFinite);
        }
    }

    /// <summary>A proved zero-only register retains its exact reference and sign instead of acquiring a storage allowance.</summary>
    /// <param name="negative">Whether the source register carries negative zero.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactZeroRegisterPreservesItsReferenceBits(bool negative)
    {
        var value = negative ? BitConverter.Int64BitsToDouble(long.MinValue) : 0d;
        var actual = new SceneGrannyCurveArithmetic(true).Round(value);
        var rounded = Node.Constant(actual);
        var stored = SceneGranny2ImageRefinement.StoreRoundedRegister(rounded, SceneGranny2Precision.Pc24);

        Assert.Equal(0d, stored.Error);
        Assert.Equal(BitConverter.DoubleToInt64Bits(actual), BitConverter.DoubleToInt64Bits(stored.Value.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(actual), BitConverter.DoubleToInt64Bits(stored.Value.High));
        Assert.Equal(BitConverter.DoubleToInt64Bits(actual),
            BitConverter.DoubleToInt64Bits(SceneGrannyCurveArithmetic.Store(actual)));
    }
}
