// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks independently stored normal boxes and ideal comparison maps without assuming either deformation kernel.</summary>
public sealed class SceneStoredNormalPairCertificateTests
{
    private static readonly Bound[] Zero = [Bound.Exact(-0d), Bound.Exact(0), Bound.Exact(-0d)];
    private static readonly Bound[] UnitX = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
    private static readonly Bound[] NegativeX = [Bound.Exact(-1), Bound.Exact(0), Bound.Exact(0)];
    private static readonly Bound[] Crossing = [Bound.FromBounds(-1, 3), Bound.Exact(0), Bound.Exact(0)];

    private static readonly Bound[] SourceBox =
        [Bound.FromBounds(2, 2.25), Bound.FromBounds(1, 1.25), Bound.FromBounds(3, 3.25)];

    private static readonly Bound[] DestinationBox =
        [Bound.FromBounds(-1.5, -1.25), Bound.FromBounds(2, 2.25), Bound.FromBounds(2, 2.25)];

    private static readonly Bound[] Malformed =
    [
        Bound.Exact(double.NaN), Bound.Exact(double.PositiveInfinity), Bound.Around(0, -1),
        Bound.Exact(Math.BitIncrement(float.MaxValue)), Bound.Exact(Math.BitDecrement(-(double)float.MaxValue))
    ];

    private static readonly Matrix4x4 SourceMap = new(2, .25f, 0, 0, 0, 1, .125f, 0, .25f, 0, 1.5f, 0, 100, -50, 7, 1);

    private static readonly Matrix4x4 DestinationMap =
        new(-1.5f, .125f, 0, 0, .25f, 2, 0, 0, 0, .25f, 1, 0, -40, 20, 9, 1);

    private static readonly SceneAffineMatrixEnvelope Reflection =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-1, 1, 1));

    private static readonly SceneAffineMatrixEnvelope Singular =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 0, 1));

    /// <summary>
    ///     Every independent corner pairing stays inside the reported angle after distinct nonsymmetric ideal maps,
    ///     including reflection.
    /// </summary>
    [Fact]
    public void VaryingBoxesEncloseIndependentInverseTransposeSamples()
    {
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(SourceBox, DestinationBox,
            SceneAffineMatrixEnvelope.FromMatrix(SourceMap), SceneAffineMatrixEnvelope.FromMatrix(DestinationMap),
            TestContext.Current.CancellationToken);

        Assert.False(proof.BothZero);
        Assert.True(proof.SourceDocumentLength.Low > 3);
        Assert.True(proof.DestinationObjectLength.Low > 2);
        Assert.InRange(proof.MaximumErrorDegrees, .1, 90);
        for (var sourceCorner = 0; sourceCorner < 8; sourceCorner++)
        {
            var source = Corner(SourceBox, sourceCorner);
            Assert.InRange(Length(source), proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
            for (var destinationCorner = 0; destinationCorner < 8; destinationCorner++)
            {
                var destination = Corner(DestinationBox, destinationCorner);
                Assert.InRange(Length(destination), proof.DestinationObjectLength.Low,
                    proof.DestinationObjectLength.High);
                var angle = Angle(SolveDirection(SourceMap, source), SolveDirection(DestinationMap, destination));
                Assert.InRange(angle, 0, proof.MaximumErrorDegrees);
            }
        }

        var independent = SceneDirectionTransportCertificate.EncloseStoredNormalPair(SourceBox, SourceBox,
            cancellationToken: TestContext.Current.CancellationToken);
        var differentCorners = Angle(SolveDirection(Matrix4x4.Identity, Corner(SourceBox, 1)),
            SolveDirection(Matrix4x4.Identity, Corner(SourceBox, 6)));
        Assert.True(differentCorners > 0);
        Assert.InRange(differentCorners, 0, independent.MaximumErrorDegrees);
        Assert.InRange(independent.MaximumErrorDegrees, differentCorners, 90);
    }

    /// <summary>
    ///     Extreme nonzero amplitudes and signed-zero components retain both original lengths without changing their
    ///     matching direction.
    /// </summary>
    /// <param name="sourceAmplitude">The finite stored source amplitude.</param>
    /// <param name="destinationAmplitude">The independently stored destination amplitude with the same sign.</param>
    [Theory]
    [InlineData(float.Epsilon, float.MaxValue)]
    [InlineData(float.MaxValue, float.Epsilon)]
    [InlineData(-3f, -7f)]
    public void StoredAmplitudesSurviveSubnormalAndExtremeDirectionComparison(float sourceAmplitude,
        float destinationAmplitude)
    {
        Bound[] source = [Bound.Exact(sourceAmplitude), Bound.Exact(-0d), Bound.Exact(0)];
        Bound[] destination = [Bound.Exact(destinationAmplitude), Bound.Exact(0), Bound.Exact(-0d)];
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(source, destination,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(proof.BothZero);
        Assert.InRange(Math.Abs((double)sourceAmplitude), proof.SourceDocumentLength.Low,
            proof.SourceDocumentLength.High);
        Assert.InRange(Math.Abs((double)destinationAmplitude), proof.DestinationObjectLength.Low,
            proof.DestinationObjectLength.High);
        Assert.True(proof.SourceDocumentLength.Low > 0);
        Assert.True(proof.DestinationObjectLength.Low > 0);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(proof.SourceDocumentNormal[1].Low));
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(proof.DestinationObjectNormal[2].High));
        Assert.InRange(proof.MaximumErrorDegrees, 0, .01);
    }

    /// <summary>
    ///     Each optional map acts only on its own completed store, with reflection preserving inverse-transpose
    ///     orientation.
    /// </summary>
    /// <param name="mapSource">Whether source or destination receives the ideal reflection.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OptionalComparisonMapsRemainIndependent(bool mapSource)
    {
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, NegativeX,
            mapSource ? Reflection : null, mapSource ? null : Reflection, TestContext.Current.CancellationToken);
        Assert.False(proof.BothZero);
        Assert.InRange(proof.MaximumErrorDegrees, 0, .01);
        Assert.InRange(1d, proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(1d, proof.DestinationObjectLength.Low, proof.DestinationObjectLength.High);
        var opposite = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, NegativeX,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(180, opposite.MaximumErrorDegrees);
    }

    /// <summary>
    ///     Only two exactly zero boxes have the zero convention; one zero or an unresolved norm floor cannot publish an
    ///     angle.
    /// </summary>
    [Fact]
    public void ExactBothZeroIsDistinctFromAnyZeroInclusiveDirectionBox()
    {
        var token = TestContext.Current.CancellationToken;
        var zero = SceneDirectionTransportCertificate.EncloseStoredNormalPair(Zero, Zero,
            SceneAffineMatrixEnvelope.FromMatrix(SourceMap), SceneAffineMatrixEnvelope.FromMatrix(DestinationMap),
            token);
        Assert.True(zero.BothZero);
        Assert.Equal(0, zero.MaximumErrorDegrees);
        Assert.Equal(0, zero.SourceDocumentLength.Low);
        Assert.Equal(0, zero.SourceDocumentLength.High);
        Assert.Equal(0, zero.DestinationObjectLength.Low);
        Assert.Equal(0, zero.DestinationObjectLength.High);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(zero.SourceDocumentNormal[0].Low));

        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(Zero,
            UnitX,
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX,
            Zero,
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(Crossing,
            UnitX,
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX,
            Crossing,
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(Crossing,
            Crossing,
            cancellationToken: token));
    }

    /// <summary>Supplied comparison maps require invertibility even when both completed normal boxes are exactly zero.</summary>
    /// <param name="mapSource">Whether the singular map is supplied on the source or destination side.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingularIdealMapsRefuseBeforeTheBothZeroConvention(bool mapSource)
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(Zero,
            Zero,
            mapSource ? Singular : null, mapSource ? null : Singular, token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX,
            UnitX,
            mapSource ? Singular : null, mapSource ? null : Singular, token));
    }

    /// <summary>Both inputs enforce exact shape and finite ordered Float32-bounded endpoints before comparison.</summary>
    [Fact]
    public void InvalidStoredDomainsFailOnEitherSide()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(null!,
            UnitX,
            cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX,
            null!,
            cancellationToken: token));
        for (var count = 2; count <= 4; count += 2)
        {
            var wrongShape = new Bound[count];
            Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                wrongShape, UnitX,
                cancellationToken: token));
            Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX,
                wrongShape,
                cancellationToken: token));
        }

        foreach (var invalid in Malformed)
        {
            Bound[] malformed = [invalid, Bound.Exact(0), Bound.Exact(1)];
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                malformed, UnitX,
                cancellationToken: token));
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                UnitX, malformed,
                cancellationToken: token));
        }
    }

    /// <summary>
    ///     Caller arrays are copied independently, exposed collections reject mutation, and cancellation publishes no
    ///     result.
    /// </summary>
    [Fact]
    public void PublishedPairOwnsBothBoxesAndCancellationPublishesNothing()
    {
        var source = SourceBox.ToArray();
        var destination = DestinationBox.ToArray();
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(source, destination,
            cancellationToken: TestContext.Current.CancellationToken);
        source[0] = Bound.Exact(99);
        destination[1] = Bound.Exact(-99);
        Assert.Equal(SourceBox, proof.SourceDocumentNormal);
        Assert.Equal(DestinationBox, proof.DestinationObjectNormal);
        AssertReadOnly(proof.SourceDocumentNormal);
        AssertReadOnly(proof.DestinationObjectNormal);
        var canceled = new CancellationToken(true);
        object? published = null;
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => published =
                SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, UnitX, cancellationToken: canceled))
            .CancellationToken);
        Assert.Null(published);
        Assert.Equal(SourceBox, proof.SourceDocumentNormal);
        Assert.Equal(DestinationBox, proof.DestinationObjectNormal);
    }

    /// <summary>Reads one independent endpoint combination without correlating the source and destination boxes.</summary>
    private static Vector3 Corner(Bound[] box, int bits)
    {
        return new Vector3(
            (float)((bits & 1) == 0 ? box[0].Low : box[0].High),
            (float)((bits & 2) == 0 ? box[1].Low : box[1].High),
            (float)((bits & 4) == 0 ? box[2].Low : box[2].High));
    }

    /// <summary>Measures original stored amplitude in binary64 to avoid Float32 length overflow or underflow.</summary>
    private static double Length(Vector3 value)
    {
        return Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y + (double)value.Z * value.Z);
    }

    /// <summary>
    ///     Solves M times the output column equals the input column, independently of the certificate's cofactor
    ///     transport.
    /// </summary>
    private static (double X, double Y, double Z) SolveDirection(Matrix4x4 matrix, Vector3 input)
    {
        var augmented = new double[3, 4];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                augmented[row, column] = matrix[row, column];
            }

            augmented[row, 3] = input[row];
        }

        for (var pivot = 0; pivot < 3; pivot++)
        {
            var selected = pivot;
            for (var row = pivot + 1; row < 3; row++)
            {
                if (Math.Abs(augmented[row, pivot]) > Math.Abs(augmented[selected, pivot]))
                {
                    selected = row;
                }
            }

            for (var column = 0; column < 4; column++)
            {
                (augmented[pivot, column], augmented[selected, column]) =
                    (augmented[selected, column], augmented[pivot, column]);
            }

            var divisor = augmented[pivot, pivot];
            Assert.NotEqual(0d, divisor);
            for (var column = pivot; column < 4; column++)
            {
                augmented[pivot, column] /= divisor;
            }

            for (var row = 0; row < 3; row++)
            {
                if (row == pivot)
                {
                    continue;
                }

                var factor = augmented[row, pivot];
                for (var column = pivot; column < 4; column++)
                {
                    augmented[row, column] -= factor * augmented[pivot, column];
                }
            }
        }

        return (augmented[0, 3], augmented[1, 3], augmented[2, 3]);
    }

    /// <summary>Measures the independent ideal sample angle with cross/dot atan2, without assuming unit vector amplitudes.</summary>
    private static double Angle((double X, double Y, double Z) first, (double X, double Y, double Z) last)
    {
        var x = first.Y * last.Z - first.Z * last.Y;
        var y = first.Z * last.X - first.X * last.Z;
        var z = first.X * last.Y - first.Y * last.X;
        var dot = first.X * last.X + first.Y * last.Y + first.Z * last.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
    }

    /// <summary>Requires any exposed mutable collection interface to reject replacing a retained normal lane.</summary>
    private static void AssertReadOnly(IReadOnlyList<Bound> values)
    {
        Assert.False(values is Bound[]);
        if (values is IList<Bound> mutable)
        {
            Assert.Throws<NotSupportedException>(() => mutable[0] = Bound.Exact(99));
        }
    }
}
