using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins every bound of the mouse camera policy, including the ones that are exclusive.</summary>
/// <remarks>
///     <para>
///         Each of these intervals fails quietly rather than loudly when it is wrong. A polar angle
///         allowed to reach zero or pi puts the camera exactly on the world-up axis, where the orbit
///         basis is degenerate. A wheel factor allowed to reach one makes a detent do nothing, and
///         one above it inverts the zoom. A drag threshold of zero turns every click into a drag. So
///         the exclusivity of each endpoint is the contract, not an implementation detail, and every
///         case below sits exactly on a boundary rather than safely inside it.
///     </para>
///     <para>
///         The world-up axis is normalised by the same scale-then-divide technique
///         <c>SceneRenderParameters</c> uses, so it is exercised at the same extremes here: this type
///         carries its own private copy of that code, and a copy is exactly the kind of thing that
///         gets simplified back to <c>Vector3.Normalize</c> by someone tidying up.
///     </para>
/// </remarks>
public sealed class NativeSceneCameraInputOptionsTests
{
    /// <summary>Builds a valid policy with one field overridden.</summary>
    private static NativeSceneCameraInputOptions Options(
        Vector3? worldUp = null, double minimumPolar = 0.05, double maximumPolar = 3.0,
        double orbitRadiansPerHeight = 3.0, double wheelFactorPerDetent = 0.9,
        double dragThresholdDip = 4.0, bool swap = false)
    {
        return new NativeSceneCameraInputOptions(worldUp ?? Vector3.UnitY, minimumPolar, maximumPolar,
            orbitRadiansPerHeight, wheelFactorPerDetent, dragThresholdDip, swap);
    }

    [Fact]
    public void AValidPolicyKeepsEveryValueItWasGiven()
    {
        var options = Options(minimumPolar: 0.1, maximumPolar: 3.0, orbitRadiansPerHeight: 2.5,
            wheelFactorPerDetent: 0.8, dragThresholdDip: 6.0, swap: true);

        Assert.Equal(0.1, options.MinimumPolarAngle);
        Assert.Equal(3.0, options.MaximumPolarAngle);
        Assert.Equal(2.5, options.OrbitRadiansPerHeight);
        Assert.Equal(0.8, options.WheelFactorPerDetent);
        Assert.Equal(6.0, options.DragThresholdDip);
        Assert.True(options.SwapPanWithControlOrShift);
    }

    [Fact]
    public void TheWorldUpAxisIsNormalised()
    {
        Assert.Equal(new Vector3(0f, 1f, 0f), Options(worldUp: new Vector3(0f, 12f, 0f)).WorldUp);
    }

    [Theory]
    [InlineData(1e38f)]
    [InlineData(3e38f)]
    [InlineData(1e-38f)]
    public void TheWorldUpAxisNormalisesAtAnyFiniteMagnitude(float magnitude)
    {
        // The private copy of the scaled normalisation is what makes these work; Vector3.Normalize
        // returns NaN at the top of the range and divides by zero at the bottom.
        Assert.Equal(1f, Options(worldUp: new Vector3(magnitude, magnitude, 0f)).WorldUp.Length(), 5);
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(float.NaN, 1f, 0f)]
    [InlineData(float.PositiveInfinity, 0f, 0f)]
    public void AZeroOrNonfiniteWorldUpIsRefused(float x, float y, float z)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(worldUp: new Vector3(x, y, z)));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AMinimumPolarAngleAtOrBelowZeroIsRefused(double minimum)
    {
        // Zero puts the eye exactly on the up axis, where the orbit frame has no defined right
        // vector. It is excluded rather than clamped.
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(minimumPolar: minimum));
    }

    [Theory]
    [InlineData(Math.PI)]
    [InlineData(3.2)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void AMaximumPolarAngleAtOrAbovePiIsRefused(double maximum)
    {
        // Pi is the opposite pole and degenerate for the same reason zero is.
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(maximumPolar: maximum));
    }

    [Fact]
    public void ThePolarIntervalMustBeNonEmptyAndCorrectlyOrdered()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(minimumPolar: 1.0, maximumPolar: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(minimumPolar: 2.0, maximumPolar: 1.0));

        // Just inside both endpoints is accepted, which is what makes the rejections above bounds
        // rather than a blanket refusal.
        Assert.Equal(3.14, Options(minimumPolar: 0.001, maximumPolar: 3.14).MaximumPolarAngle);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    public void AWheelFactorOutsideTheOpenUnitIntervalIsRefused(double factor)
    {
        // One is a detent that changes nothing; above one inverts the zoom direction; zero or below
        // collapses the distance. All three are excluded, both endpoints included.
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(wheelFactorPerDetent: factor));
    }

    [Fact]
    public void AWheelFactorJustInsideEitherEndIsAccepted()
    {
        Assert.Equal(0.001, Options(wheelFactorPerDetent: 0.001).WheelFactorPerDetent);
        Assert.Equal(0.999, Options(wheelFactorPerDetent: 0.999).WheelFactorPerDetent);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ANonPositiveOrbitGainIsRefused(double gain)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(orbitRadiansPerHeight: gain));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-2.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ANonPositiveDragThresholdIsRefused(double threshold)
    {
        // Zero would classify every click as a drag, which removes click-to-select entirely.
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(dragThresholdDip: threshold));
    }

    [Fact]
    public void EachRejectionNamesTheParameterItRejected()
    {
        // A caller configuring six numbers needs to know which one was wrong.
        Assert.Equal("minimumPolarAngle",
            Assert.Throws<ArgumentOutOfRangeException>(() => Options(minimumPolar: 0)).ParamName);
        Assert.Equal("maximumPolarAngle",
            Assert.Throws<ArgumentOutOfRangeException>(() => Options(maximumPolar: 4)).ParamName);
        Assert.Equal("orbitRadiansPerHeight",
            Assert.Throws<ArgumentOutOfRangeException>(() => Options(orbitRadiansPerHeight: 0)).ParamName);
        Assert.Equal("wheelFactorPerDetent",
            Assert.Throws<ArgumentOutOfRangeException>(() => Options(wheelFactorPerDetent: 1)).ParamName);
        Assert.Equal("dragThresholdDip",
            Assert.Throws<ArgumentOutOfRangeException>(() => Options(dragThresholdDip: 0)).ParamName);
    }
}
