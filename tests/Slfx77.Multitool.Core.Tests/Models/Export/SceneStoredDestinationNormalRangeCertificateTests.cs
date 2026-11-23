// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks destination local normal boxes against unchanged point evidence and literal transported directions.</summary>
public sealed class SceneStoredDestinationNormalRangeCertificateTests
{
    /// <summary>Singleton destination boxes preserve every numerical field of the existing point overload.</summary>
    /// <param name="mapCase">Identity, shear or reflected nonuniform scale.</param>
    /// <param name="convertOutput">Whether the stored source also has an ideal reflected output conversion.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void PointBoxesPreserveExistingEvidence(int mapCase, bool convertOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = mapCase switch
        {
            0 => Matrix4x4.Identity,
            1 => Matrix4x4.Identity with { M12 = .25f, M23 = -.125f },
            _ => Matrix4x4.CreateScale(-2, 3, 4)
        };
        var reference = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        var errors = new double[16];
        errors[1] = 1e-6;
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 4));
        var output = convertOutput ? new SceneHierarchyOutputTransform(root, root, new double[16]) : null;
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        Vector3[] inputs = [new(2, negativeZero, 3), new(-1, 4, 0), Vector3.UnitY];
        Bound[] source = [Bound.FromBounds(1, 1.01), Bound.Exact(negativeZero), Bound.FromBounds(2, 2.01)];
        foreach (var written in inputs)
        {
            var point = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, errors, written,
                output, cancellationToken: token);
            var range = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, errors,
                [Bound.Exact(written.X), Bound.Exact(written.Y), Bound.Exact(written.Z)], output,
                cancellationToken: token);
            EqualBits(point.SourceDocumentLength.Low, range.SourceDocumentLength.Low);
            EqualBits(point.SourceDocumentLength.High, range.SourceDocumentLength.High);
            EqualBits(point.IdealDirectionErrorDegrees, range.IdealDirectionErrorDegrees);
            EqualBits(point.DestinationArithmeticErrorDegrees, range.DestinationArithmeticErrorDegrees);
            EqualBits(point.MaximumErrorDegrees, range.MaximumErrorDegrees);
            EqualBits(point.MinimumDestinationReciprocalCondition, range.MinimumDestinationReciprocalCondition);
            Assert.Equal(point.DestinationDeterminantSign, range.DestinationDeterminantSign);
            for (var lane = 0; lane < 3; lane++)
            {
                EqualBits(point.SourceDocumentNormal[lane].Low, range.SourceDocumentNormal[lane].Low);
                EqualBits(point.SourceDocumentNormal[lane].High, range.SourceDocumentNormal[lane].High);
            }
        }
    }

    /// <summary>Varying local stores enclose literal identity-map corner angles without hiding them inside rounding error.</summary>
    [Fact]
    public void VaryingDestinationBoxesEncloseLiteralAngles()
    {
        Bound[] source = [Bound.Exact(0), Bound.Exact(3), Bound.Exact(0)];
        const float width = 1e-5f;
        Bound[] written =
            [Bound.FromBounds(-width, width), Bound.FromBounds(1, 1 + width), Bound.FromBounds(-width, width)];
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16], written,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.InRange(3d, proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(proof.IdealDirectionErrorDegrees, 0, .1);
        Assert.InRange(proof.MaximumErrorDegrees, 0, .1);
        Assert.True(proof.DestinationArithmeticErrorDegrees > 0);
        for (var corner = 0; corner < 8; corner++)
        {
            var x = (corner & 1) == 0 ? written[0].Low : written[0].High;
            var y = (corner & 2) == 0 ? written[1].Low : written[1].High;
            var z = (corner & 4) == 0 ? written[2].Low : written[2].High;
            var angle = Math.Atan2(Math.Sqrt(x * x + z * z), y) * 180 / Math.PI;
            Assert.InRange(angle, 0, proof.IdealDirectionErrorDegrees);
        }
    }

    /// <summary>A raw forward source store stays authoritative when destination normal correction compensates a shear.</summary>
    [Fact]
    public void RawForwardSourceIsNotReplacedWithInverseTransposeEvaluation()
    {
        var token = TestContext.Current.CancellationToken;
        // Row-vector forward transport of UnitY through this map is (1,1,0).
        // Destination inverse transpose maps local (x,y,0) to (x,y-x,0), so (1,2,0) corrects it.
        var reference = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M21 = 1 });
        Bound[] source = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(0)];
        Bound[] corrected =
            [Bound.FromBounds(1 - 1e-6, 1 + 1e-6), Bound.FromBounds(2 - 1e-6, 2 + 1e-6), Bound.Exact(0)];
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, new double[16],
            corrected,
            cancellationToken: token);
        var uncorrected = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, new double[16],
            Vector3.UnitY, cancellationToken: token);

        Assert.InRange(Math.Sqrt(2), proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(proof.MaximumErrorDegrees, 0, .1);
        Assert.True(uncorrected.MaximumErrorDegrees > .1);
        for (var corner = 0; corner < 4; corner++)
        {
            var x = (corner & 1) == 0 ? corrected[0].Low : corrected[0].High;
            var y = (corner & 2) == 0 ? corrected[1].Low : corrected[1].High;
            var angle = Math.Atan2(Math.Abs(y - 2 * x), y) * 180 / Math.PI;
            Assert.InRange(angle, 0, proof.IdealDirectionErrorDegrees);
        }
    }

    /// <summary>Invalid local-store boxes are rejected independently of source ranges and map declarations.</summary>
    [Fact]
    public void InvalidDestinationBoxesCannotPublishEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Bound[] valid = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[16], null!, cancellationToken: token));
        foreach (var count in new[] { 0, 2, 4 })
        {
            Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
                valid, identity, new double[16], new Bound[count], cancellationToken: token));
        }

        Bound[] malformed =
        [
            Bound.Exact(double.NaN), Bound.Exact(double.PositiveInfinity), Bound.Exact(double.NegativeInfinity),
            Bound.Exact(Math.BitIncrement(float.MaxValue)),
            Bound.Exact(Math.BitDecrement(-(double)float.MaxValue)), Bound.Around(0, -1)
        ];
        foreach (var invalid in malformed)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneDirectionTransportCertificate.EncloseStoredNormalRange(
                    valid, identity, new double[16], [invalid, Bound.Exact(0), Bound.Exact(1)],
                    cancellationToken: token));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[16], valid, minimumReciprocalCondition: double.NaN, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[15], valid, cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            null!, identity, new double[16], valid, cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, null!, new double[16], valid, cancellationToken: token));
    }

    /// <summary>Zero-inclusive destination normals and singular destination maps remain explicit unsupported cases.</summary>
    [Fact]
    public void UndefinedDestinationDirectionsRemainUnsupported()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Bound[] valid = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[16], [Bound.FromBounds(-1, 1), Bound.Exact(0), Bound.Exact(0)],
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[16], [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0)],
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 0, 1)), new double[16], valid,
            cancellationToken: token));
    }

    /// <summary>Cancellation prevents a certificate even when both stored boxes and the destination map are otherwise valid.</summary>
    [Fact]
    public async Task CancellationPreventsPublication()
    {
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await canceled.CancelAsync();
        Bound[] normal = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        var failure = Assert.Throws<OperationCanceledException>(() =>
            SceneDirectionTransportCertificate.EncloseStoredNormalRange(
                normal, SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16], normal,
                cancellationToken: canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>Requires identical floating-point evidence, including signed zero, rather than a relaxed numeric comparison.</summary>
    /// <param name="expected">Existing point-overload field.</param>
    /// <param name="actual">New singleton-box field.</param>
    private static void EqualBits(double expected, double actual)
    {
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
    }
}
