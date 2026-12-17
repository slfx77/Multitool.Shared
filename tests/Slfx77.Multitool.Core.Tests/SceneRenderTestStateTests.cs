using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source comparison semantics and retention of independent alpha, depth and stencil fields.</summary>
public sealed class SceneRenderTestStateTests
{
    /// <summary>Every alpha operator preserves its strict and inclusive boundary behavior without a cutoff approximation.</summary>
    /// <param name="compare">The retained comparison to exercise.</param>
    /// <param name="below">Whether a value immediately below the reference passes.</param>
    /// <param name="equal">Whether the reference itself passes.</param>
    /// <param name="above">Whether a value immediately above the reference passes.</param>
    [Theory]
    [InlineData(SceneCompareFunction.Never, false, false, false)]
    [InlineData(SceneCompareFunction.Less, true, false, false)]
    [InlineData(SceneCompareFunction.Equal, false, true, false)]
    [InlineData(SceneCompareFunction.LessEqual, true, true, false)]
    [InlineData(SceneCompareFunction.Greater, false, false, true)]
    [InlineData(SceneCompareFunction.NotEqual, true, false, true)]
    [InlineData(SceneCompareFunction.GreaterEqual, false, true, true)]
    [InlineData(SceneCompareFunction.Always, true, true, true)]
    public void AlphaComparisonsRetainExactBoundaries(SceneCompareFunction compare, bool below, bool equal, bool above)
    {
        var test = new SceneAlphaTest(compare, 128.0 / 255, 128);
        Assert.True(test.Enabled);
        Assert.Equal(below, test.Evaluate(double.BitDecrement(test.Reference)));
        Assert.Equal(equal, test.Evaluate(test.Reference));
        Assert.Equal(above, test.Evaluate(double.BitIncrement(test.Reference)));
    }

    /// <summary>Unnormalized, out-of-unit-range and raw integer source thresholds survive without rounding.</summary>
    [Fact]
    public void AlphaReferenceRetainsItsDeclaredDomainAndOriginalInteger()
    {
        var bytes = new SceneAlphaTest(SceneCompareFunction.Greater, 128, 128);
        Assert.False(bytes.Evaluate(128));
        Assert.True(bytes.Evaluate(129));
        Assert.Equal(128d, bytes.Reference);
        Assert.Equal(128UL, bytes.RawReference);
        var negative = new SceneAlphaTest(SceneCompareFunction.Less, -2.125, ulong.MaxValue);
        Assert.True(negative.Evaluate(-3));
        Assert.False(negative.Evaluate(-2.125));
        Assert.Equal(-2.125, negative.Reference);
        Assert.Equal(ulong.MaxValue, negative.RawReference);
        Assert.Null(new SceneAlphaTest(SceneCompareFunction.Always, 0).RawReference);
    }

    /// <summary>Disabling alpha testing retains its comparison and both threshold forms while admitting finite inputs.</summary>
    [Fact]
    public void DisabledAlphaTestRetainsValuesAndSkipsComparison()
    {
        var test = new SceneAlphaTest(SceneCompareFunction.Never, -0.125, ulong.MaxValue, false);
        Assert.False(test.Enabled);
        Assert.Equal(SceneCompareFunction.Never, test.Compare);
        Assert.Equal(-0.125, test.Reference);
        Assert.Equal(ulong.MaxValue, test.RawReference);
        Assert.True(test.Evaluate(double.MaxValue));
        Assert.True(test.Evaluate(-double.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => test.Evaluate(double.NaN));
    }

    /// <summary>
    ///     Even unconditional and disabled tests reject nonfinite source values instead of silently creating a passing
    ///     threshold.
    /// </summary>
    /// <param name="value">The invalid value used as a reference and as incoming alpha.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void AlphaRejectsNonfiniteReferencesAndInputs(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAlphaTest(SceneCompareFunction.Always, value));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAlphaTest(SceneCompareFunction.Never, value, enabled: false));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAlphaTest(SceneCompareFunction.Always, 0).Evaluate(value));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAlphaTest(SceneCompareFunction.Never, 0).Evaluate(value));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false).Evaluate(value));
    }

    /// <summary>Depth test enablement does not alter source writes, reversed comparisons or finite signed biases.</summary>
    [Fact]
    public void DisabledDepthTestingRetainsWritesComparisonAndBiases()
    {
        var state = new SceneDepthState(false, true, SceneCompareFunction.GreaterEqual, -2.75, 0.125);
        Assert.False(state.Test);
        Assert.True(state.Write);
        Assert.Equal(SceneCompareFunction.GreaterEqual, state.Compare);
        Assert.Equal(-2.75, state.ConstantBias);
        Assert.Equal(0.125, state.SlopeBias);
        var writingOff = new SceneDepthState(true, false, SceneCompareFunction.LessEqual);
        Assert.True(writingOff.Test);
        Assert.False(writingOff.Write);
        Assert.Equal(0d, writingOff.ConstantBias);
        Assert.Equal(0d, writingOff.SlopeBias);
    }

    /// <summary>Neither bias can retain nonfinite numeric state even when testing and writing are disabled.</summary>
    /// <param name="value">The invalid constant or slope bias.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void DepthRejectsNonfiniteBiases(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneDepthState(false, false, SceneCompareFunction.Always, value));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneDepthState(false, false, SceneCompareFunction.Always, 0, value));
    }

    /// <summary>Stencil declarations retain high-bit references and masks independently of current backend surface width.</summary>
    [Fact]
    public void StencilRetainsFullWidthValuesAndIndependentOutcomes()
    {
        var test = new SceneStencilTest(SceneCompareFunction.NotEqual, 0xFEDCBA98, 0xF0F0F0F0, 0x80000001,
            SceneStencilOperation.Replace, SceneStencilOperation.IncrementWrap,
            SceneStencilOperation.DecrementSaturate);
        var state = new SceneStencilState(SceneStencilDrawMode.Clockwise, test);
        Assert.Equal(SceneStencilDrawMode.Clockwise, state.DrawMode);
        Assert.Same(test, state.Test);
        Assert.True(test.Enabled);
        Assert.Equal(SceneCompareFunction.NotEqual, test.Compare);
        Assert.Equal(0xFEDCBA98U, test.Reference);
        Assert.Equal(0xF0F0F0F0U, test.ReadMask);
        Assert.Equal(0x80000001U, test.WriteMask);
        Assert.Equal(SceneStencilOperation.Replace, test.FailOperation);
        Assert.Equal(SceneStencilOperation.IncrementWrap, test.DepthFailOperation);
        Assert.Equal(SceneStencilOperation.DecrementSaturate, test.PassOperation);
    }

    /// <summary>Disabled test parameters survive and remain distinct from an unspecified stencil test.</summary>
    [Fact]
    public void DisabledStencilTestRetainsParametersAndDrawMode()
    {
        var test = new SceneStencilTest(SceneCompareFunction.Never, uint.MaxValue, 0, uint.MaxValue,
            SceneStencilOperation.Zero, SceneStencilOperation.Invert, SceneStencilOperation.IncrementSaturate,
            false);
        var state = new SceneStencilState(SceneStencilDrawMode.Both, test);
        Assert.Same(test, state.Test);
        Assert.False(test.Enabled);
        Assert.Equal(SceneStencilDrawMode.Both, state.DrawMode);
        Assert.Equal(SceneCompareFunction.Never, test.Compare);
        Assert.Equal(uint.MaxValue, test.Reference);
        Assert.Equal(0U, test.ReadMask);
        Assert.Equal(uint.MaxValue, test.WriteMask);
        Assert.Equal(SceneStencilOperation.Zero, test.FailOperation);
        Assert.Equal(SceneStencilOperation.Invert, test.DepthFailOperation);
        Assert.Equal(SceneStencilOperation.IncrementSaturate, test.PassOperation);
        var unspecified = new SceneStencilState(SceneStencilDrawMode.CounterClockwise);
        Assert.Null(unspecified.Test);
        Assert.Equal(SceneStencilDrawMode.CounterClockwise, unspecified.DrawMode);
    }

    /// <summary>Every contract rejects undefined enums without interpreting source format integers as portable state.</summary>
    [Fact]
    public void UndefinedComparisonsDrawModesAndOperationsAreRejected()
    {
        var compare = (SceneCompareFunction)255;
        var operation = (SceneStencilOperation)(-1);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAlphaTest(compare, 0, enabled: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneDepthState(false, false, compare));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneStencilState((SceneStencilDrawMode)255));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneStencilTest(compare, 0, 0, 0, enabled: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneStencilTest(SceneCompareFunction.Always, 0, 0, 0,
            operation, enabled: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneStencilTest(SceneCompareFunction.Always, 0, 0, 0,
            depthFailOperation: operation, enabled: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneStencilTest(SceneCompareFunction.Always, 0, 0, 0,
            passOperation: operation, enabled: false));
    }
}
