// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks acute stored-normal bounds against independent directions without normalizing retained amplitudes.</summary>
public sealed class SceneStoredNormalAcuteAngleTests
{
    private static readonly Bound[] UnitX = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
    private static readonly Bound[] NegativeX = [Bound.Exact(-1), Bound.Exact(0), Bound.Exact(0)];
    private static readonly Bound[] Zero = [Bound.Exact(0), Bound.Exact(-0d), Bound.Exact(0)];

    private static readonly Bound[] SourceBox =
        [Bound.FromBounds(1, 1.01), Bound.FromBounds(2, 2.01), Bound.FromBounds(-.5, -.49)];

    private static readonly Bound[] DestinationBox =
        [Bound.FromBounds(2, 2.03), Bound.FromBounds(4, 4.02), Bound.FromBounds(-1, -.97)];

    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly SceneAffineMatrixEnvelope Reflection =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-1, 1, 1));

    /// <summary>Independent positive axial amplitudes preserve direction and both original length ranges.</summary>
    /// <param name="sourceLow">Positive lower source amplitude.</param>
    /// <param name="sourceHigh">Upper source amplitude.</param>
    /// <param name="destinationLow">Positive lower destination amplitude.</param>
    /// <param name="destinationHigh">Upper destination amplitude.</param>
    [Theory]
    [InlineData(2d, 32d, 3d, 17d)]
    [InlineData(2e-30, 4e-30, 1e30, 3e30)]
    public void RadialAmplitudeDoesNotBecomeAngularError(double sourceLow, double sourceHigh,
        double destinationLow, double destinationHigh)
    {
        Bound[] source = [Bound.FromBounds(sourceLow, sourceHigh), Bound.Exact(-0d), Bound.Exact(0)];
        Bound[] destination = [Bound.FromBounds(destinationLow, destinationHigh), Bound.Exact(0), Bound.Exact(-0d)];
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(source, destination,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.InRange(proof.MaximumErrorDegrees, 0, 1e-10);
        Assert.InRange(sourceLow, proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(sourceHigh, proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(destinationLow, proof.DestinationObjectLength.Low, proof.DestinationObjectLength.High);
        Assert.InRange(destinationHigh, proof.DestinationObjectLength.Low, proof.DestinationObjectLength.High);
        Assert.Equal(source, proof.SourceDocumentNormal);
        Assert.Equal(destination, proof.DestinationObjectNormal);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(proof.SourceDocumentNormal[1].Low));
    }

    /// <summary>A small acute wedge stays enclosed while avoiding the old ninety-times-chord slack.</summary>
    /// <param name="slope">Positive maximum Y/X slope of the independently stored destination box.</param>
    [Theory]
    [InlineData(.0001)]
    [InlineData(.001)]
    public void AcuteWedgeEnclosesTrueAngleWithLinearWidth(double slope)
    {
        Bound[] destination = [Bound.Exact(1), Bound.FromBounds(0, slope), Bound.Exact(0)];
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, destination,
            cancellationToken: TestContext.Current.CancellationToken);
        var observed = Math.Atan(slope) * 180 / Math.PI;

        Assert.InRange(observed, 0, proof.MaximumErrorDegrees);
        Assert.True(proof.MaximumErrorDegrees < 67.5 * slope);
    }

    /// <summary>All independent oblique corner pairings remain enclosed, including reflected comparison coordinates.</summary>
    /// <param name="reflected">Whether both sides receive the same ideal reflected comparison map.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ObliqueBoxesRetainIndependentCornerCoverage(bool reflected)
    {
        var transform = reflected ? Reflection : null;
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(SourceBox, DestinationBox,
            transform, transform, TestContext.Current.CancellationToken);
        Assert.InRange(proof.MaximumErrorDegrees, 0, 5);
        var maximumObserved = 0d;
        for (var sourceCorner = 0; sourceCorner < 8; sourceCorner++)
        {
            for (var destinationCorner = 0; destinationCorner < 8; destinationCorner++)
            {
                var source = Corner(SourceBox, sourceCorner, reflected);
                var destination = Corner(DestinationBox, destinationCorner, reflected);
                var angle = Angle(source, destination);
                maximumObserved = Math.Max(maximumObserved, angle);
                Assert.InRange(angle, 0, proof.MaximumErrorDegrees);
            }
        }

        Assert.True(maximumObserved > .1);
    }

    /// <summary>The range path improves ideal comparison only, retaining identical destination execution charges.</summary>
    [Fact]
    public void RangeComparisonLeavesDestinationArithmeticUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        Bound[] source = [Bound.FromBounds(2, 32), Bound.Exact(0), Bound.Exact(0)];
        Bound[] destination = [Bound.FromBounds(3, 17), Bound.Exact(0), Bound.Exact(0)];
        var errors = new double[16];
        errors[1] = 1e-6;
        var wide = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, Identity, errors, destination,
            cancellationToken: token);
        var point = SceneDirectionTransportCertificate.EncloseStoredNormalRange(UnitX, Identity, errors, destination,
            cancellationToken: token);

        Assert.InRange(wide.IdealDirectionErrorDegrees, 0, 1e-10);
        Assert.Equal(point.DestinationArithmeticErrorDegrees, wide.DestinationArithmeticErrorDegrees);
        Assert.True(wide.DestinationArithmeticErrorDegrees > 0);
        Assert.Equal(point.MinimumDestinationReciprocalCondition, wide.MinimumDestinationReciprocalCondition);
        Assert.Equal(point.DestinationDeterminantSign, wide.DestinationDeterminantSign);
        Assert.InRange(2d, wide.SourceDocumentLength.Low, wide.SourceDocumentLength.High);
        Assert.InRange(32d, wide.SourceDocumentLength.Low, wide.SourceDocumentLength.High);
    }

    /// <summary>Zero, zero-inclusive, opposite and nonpositive-dot domains retain their existing conventions and refusals.</summary>
    [Fact]
    public void NonacuteAndUndefinedDirectionsKeepOriginalPolicy()
    {
        var token = TestContext.Current.CancellationToken;
        var opposite =
            SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, NegativeX, cancellationToken: token);
        Assert.Equal(180, opposite.MaximumErrorDegrees);
        Bound[] crossingDot = [Bound.FromBounds(-.1, .1), Bound.Exact(1), Bound.Exact(0)];
        var broad = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, crossingDot,
            cancellationToken: token);
        Assert.Equal(180, broad.MaximumErrorDegrees);
        var reflected = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, NegativeX, Reflection,
            cancellationToken: token);
        Assert.InRange(reflected.MaximumErrorDegrees, 0, 1e-10);
        var zero = SceneDirectionTransportCertificate.EncloseStoredNormalPair(Zero, Zero, cancellationToken: token);
        Assert.True(zero.BothZero);
        Assert.Equal(0, zero.MaximumErrorDegrees);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(Zero,
            UnitX,
            cancellationToken: token));
        Bound[] includesZero = [Bound.FromBounds(-1, 1), Bound.Exact(0), Bound.Exact(0)];
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
            includesZero, UnitX,
            cancellationToken: token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
                SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, UnitX, cancellationToken: canceled))
            .CancellationToken);
    }

    /// <summary>Selects one independent endpoint per component and applies an optional exact X reflection.</summary>
    /// <param name="box">The three retained component ranges.</param>
    /// <param name="bits">Endpoint selection bits.</param>
    /// <param name="reflected">Whether to negate X for the ideal reflection.</param>
    /// <returns>A concrete ideal direction.</returns>
    private static (double X, double Y, double Z) Corner(Bound[] box, int bits, bool reflected)
    {
        var x = (bits & 1) == 0 ? box[0].Low : box[0].High;
        var y = (bits & 2) == 0 ? box[1].Low : box[1].High;
        var z = (bits & 4) == 0 ? box[2].Low : box[2].High;
        return (reflected ? -x : x, y, z);
    }

    /// <summary>Measures one concrete ideal angle independently with cross/dot atan2 rather than an interval certificate.</summary>
    /// <param name="first">The concrete source direction.</param>
    /// <param name="last">The concrete destination direction.</param>
    /// <returns>The angle in degrees, without normalizing either input's amplitude.</returns>
    private static double Angle((double X, double Y, double Z) first, (double X, double Y, double Z) last)
    {
        var x = first.Y * last.Z - first.Z * last.Y;
        var y = first.Z * last.X - first.X * last.Z;
        var z = first.X * last.Y - first.Y * last.X;
        var dot = first.X * last.X + first.Y * last.Y + first.Z * last.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
    }
}
