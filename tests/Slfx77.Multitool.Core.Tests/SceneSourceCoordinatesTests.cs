using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact unit/basis metadata, explicit unknown states and rejection of unusable coordinate declarations.</summary>
public sealed class SceneSourceCoordinatesTests
{
    /// <summary>
    ///     The factor-one fallback never becomes verified meters merely because its numeric value matches authored
    ///     meters.
    /// </summary>
    [Fact]
    public void UnknownScaleRemainsDistinctFromAuthoredMeters()
    {
        var meters = new SceneUnits(1, SceneValueProvenance.Authored, " file unit declaration ");
        Assert.Equal(1, SceneUnits.Unknown.MetersPerUnit);
        Assert.Equal(SceneValueProvenance.Unknown, SceneUnits.Unknown.Provenance);
        Assert.Null(SceneUnits.Unknown.Evidence);
        Assert.Equal(SceneValueProvenance.Authored, meters.Provenance);
        Assert.Equal(" file unit declaration ", meters.Evidence);
        var factor = 1.0 / 123;
        Assert.Equal(BitConverter.DoubleToInt64Bits(factor), BitConverter.DoubleToInt64Bits(
            new SceneUnits(factor, SceneValueProvenance.Assumed).MetersPerUnit));
        Assert.Equal(double.Epsilon, new SceneUnits(double.Epsilon).MetersPerUnit);
        Assert.Equal(double.MaxValue, new SceneUnits(double.MaxValue).MetersPerUnit);
    }

    /// <summary>Invalid scale metadata fails without a substituted factor.</summary>
    /// <param name="factor">An undefined or nonpositive conversion factor.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidScaleIsRejected(double factor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneUnits(factor));
    }

    /// <summary>
    ///     Arbitrary nonorthogonal source directions and the authored third vector survive without normalization or
    ///     inference.
    /// </summary>
    [Fact]
    public void GeneralSourceBasisPreservesExactDirectionsAndEvidence()
    {
        var up = new Vector3(-0.0f, 0, 2);
        var forward = new Vector3(1, 3, 1);
        var right = new Vector3(1, 0, 1);
        var basis = new SceneSourceBasis(up, forward, SceneHandedness.LeftHanded, true,
            SceneValueProvenance.Authored, " ArtToolInfo basis ", right);
        Assert.Equal(up, basis.Up);
        Assert.Equal(BitConverter.SingleToInt32Bits(up.X), BitConverter.SingleToInt32Bits(basis.Up!.Value.X));
        Assert.Equal(forward, basis.Forward);
        Assert.Equal(right, basis.Right);
        Assert.Equal(SceneHandedness.LeftHanded, basis.Handedness);
        Assert.True(basis.NormalizedByReader);
        Assert.Equal(SceneValueProvenance.Authored, basis.Provenance);
        Assert.Equal(" ArtToolInfo basis ", basis.Evidence);
        up.Z = 99;
        right.X = -99;
        Assert.Equal(2, basis.Up!.Value.Z);
        Assert.Equal(1, basis.Right!.Value.X);
    }

    /// <summary>Unknown directions stay absent, while finite extreme magnitudes remain valid without float length overflow.</summary>
    [Fact]
    public void UnknownAndExtremeBasisValuesDoNotAcquireInventedAxes()
    {
        Assert.Null(SceneSourceBasis.Unknown.Up);
        Assert.Null(SceneSourceBasis.Unknown.Forward);
        Assert.Null(SceneSourceBasis.Unknown.Right);
        Assert.Equal(SceneHandedness.Unknown, SceneSourceBasis.Unknown.Handedness);
        Assert.Equal(SceneValueProvenance.Unknown, SceneSourceBasis.Unknown.Provenance);
        Assert.False(SceneSourceBasis.Unknown.NormalizedByReader);
        foreach (var magnitude in new[] { float.Epsilon, float.MaxValue })
        {
            var basis = new SceneSourceBasis(new Vector3(magnitude, 0, 0), new Vector3(0, magnitude, 0),
                right: new Vector3(0, 0, magnitude));
            Assert.Equal(magnitude, basis.Up!.Value.X);
            Assert.Equal(magnitude, basis.Forward!.Value.Y);
            Assert.Equal(magnitude, basis.Right!.Value.Z);
        }
    }

    /// <summary>Incomplete, zero, nonfinite and dependent directions cannot masquerade as a usable coordinate frame.</summary>
    [Fact]
    public void IncompleteAndDegenerateBasisDeclarationsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new SceneSourceBasis(Vector3.UnitY, null));
        Assert.Throws<ArgumentException>(() => new SceneSourceBasis(null, Vector3.UnitZ));
        Assert.Throws<ArgumentException>(() => new SceneSourceBasis(null, null, right: Vector3.UnitX));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneSourceBasis(Vector3.Zero, Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneSourceBasis(new Vector3(float.NaN, 1, 0), Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneSourceBasis(Vector3.UnitZ, new Vector3(float.PositiveInfinity, 0, 0)));
        Assert.Throws<ArgumentException>(() => new SceneSourceBasis(Vector3.UnitY, Vector3.UnitY * -2));
        Assert.Throws<ArgumentException>(() =>
            new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, right: Vector3.UnitY + Vector3.UnitZ));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneUnits(1, (SceneValueProvenance)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneSourceBasis(null, null, (SceneHandedness)99));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneSourceBasis(null, null, provenance: (SceneValueProvenance)99));
    }
}
