// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks completed raw source normals against independent destination solves and qualified Float32 playback.</summary>
public sealed class SceneStoredNormalCertificateTests
{
    /// <summary>A singular source forward map can produce a valid stored vector whose amplitude must survive the certificate.</summary>
    [Fact]
    public void StoredForwardNormalDoesNotRequireAnInvertibleSourceMap()
    {
        var token = TestContext.Current.CancellationToken;
        var source = SceneGranny2SkinMath.TransformDirection(new Vector3(1, 1, 0), [0, 0, 0, 0], [255, 0, 0, 0],
            [Matrix4x4.CreateScale(2, 0, 3)], token);
        Assert.Equal(new Vector3(2, 0, 0), source);
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormal(source,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16], Vector3.UnitX,
            cancellationToken: token);
        Assert.Equal(source, proof.SourceDocumentNormal);
        Assert.InRange(2d, proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(proof.MaximumErrorDegrees, 0, .01);
        Assert.True(proof.MinimumDestinationReciprocalCondition > .9);
        Assert.Equal(1, proof.DestinationDeterminantSign);
    }

    /// <summary>The completed store keeps finite extreme amplitudes and signed zero without reexecuting Float32 normalization.</summary>
    /// <param name="amplitude">A nonzero source amplitude whose exact direction is a signed coordinate axis.</param>
    [Theory]
    [InlineData(float.Epsilon)]
    [InlineData(float.MaxValue)]
    [InlineData(-3f)]
    public void SourceAmplitudeAndSignedZeroRemainIndependentOfAngularLoss(float amplitude)
    {
        var source = new Vector3(amplitude, BitConverter.Int32BitsToSingle(int.MinValue), 0);
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormal(source,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16],
            new Vector3(MathF.Sign(amplitude), 0, 0), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(BitConverter.SingleToInt32Bits(amplitude),
            BitConverter.SingleToInt32Bits(proof.SourceDocumentNormal.X));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(proof.SourceDocumentNormal.Y));
        Assert.InRange(Math.Abs((double)amplitude), proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(proof.MaximumErrorDegrees, 0, .01);
    }

    /// <summary>
    ///     Actual raw forward source arithmetic and perturbed destination normal playback fit separate ideal and
    ///     arithmetic bounds.
    /// </summary>
    [Fact]
    public void NonuniformShearBoundsActualForwardVersusInverseTransposeNormals()
    {
        var token = TestContext.Current.CancellationToken;
        var map = Matrix4x4.Identity with { M11 = 2, M12 = .25f, M22 = -1, M23 = .125f, M33 = .75f };
        var original = new Vector3(1, 2, 3);
        var source = SceneGranny2SkinMath.TransformDirection(original, [0, 0, 0, 0], [173, 38, 0, 0], [map], token);
        var written = Vector3.Normalize(original);
        var errors = new double[16];
        errors[1] = 1e-5;
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormal(source,
            SceneAffineMatrixEnvelope.FromMatrix(map), errors, written, cancellationToken: token);
        Assert.Equal(-1, proof.DestinationDeterminantSign);
        Assert.InRange(Angle(source, SolveNormal(map, written)), 0, proof.IdealDirectionErrorDegrees);
        Assert.True(proof.IdealDirectionErrorDegrees > .1);
        Assert.InRange(proof.DestinationArithmeticErrorDegrees, 0, .01);
        Assert.True(proof.MaximumErrorDegrees < 180);
        for (var index = -4; index <= 4; index++)
        {
            var actual = map with { M12 = map.M12 + index * 2e-6f };
            Assert.InRange(Angle(source, TargetNormal(actual, written)), 0, proof.MaximumErrorDegrees);
        }
    }

    /// <summary>Negative determinant cofactors must be sign-corrected rather than reversing an otherwise matching direction.</summary>
    [Fact]
    public void ReflectedDestinationPreservesTheActualNormalOrientation()
    {
        var map = Matrix4x4.CreateScale(-2, 3, 4);
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormal(new Vector3(-2, 0, 0),
            SceneAffineMatrixEnvelope.FromMatrix(map), new double[16], Vector3.UnitX,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(-1, proof.DestinationDeterminantSign);
        Assert.InRange(proof.IdealDirectionErrorDegrees, 0, .000001);
        Assert.InRange(proof.MaximumErrorDegrees, 0, .01);
    }

    /// <summary>Ideal output conversion follows the completed store and never replaces its original document-space length.</summary>
    [Fact]
    public void OutputConversionRetainsOriginalLengthAndReflectionSign()
    {
        var source = new Vector3(2, 3, 4);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 4));
        var output = new SceneHierarchyOutputTransform(root, root, new double[16]);
        // The complete destination map includes an inverse local map followed by this output root, giving identity.
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormal(source,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16],
            Vector3.Normalize(new Vector3(-1, 1, 1)), output, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(source, proof.SourceDocumentNormal);
        Assert.InRange(Math.Sqrt(29), proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.True(proof.SourceDocumentLength.Low > 5);
        Assert.InRange(proof.MaximumErrorDegrees, 0, .01);
    }

    /// <summary>Written local-normal changes remain visible even when the source vector and destination map are unchanged.</summary>
    [Fact]
    public void WrittenNormalChangesAreChargedWithoutAnAdmissionClamp()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var written = Vector3.Normalize(new Vector3(.01f, 0, 1));
        var changed = SceneDirectionTransportCertificate.EncloseStoredNormal(new Vector3(0, 0, 7), identity,
            new double[16], written, cancellationToken: token);
        Assert.True(changed.IdealDirectionErrorDegrees > .1);
        Assert.InRange(Angle(Vector3.UnitZ, written), 0, changed.MaximumErrorDegrees);
        var reversed = SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitZ, identity,
            new double[16], -Vector3.UnitZ, cancellationToken: token);
        Assert.Equal(180, reversed.MaximumErrorDegrees);
    }

    /// <summary>
    ///     Destination determinant, conditioning and finite-arithmetic refusals remain independent of valid stored source
    ///     data.
    /// </summary>
    [Fact]
    public void DestinationAndOutputProofFailuresRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var singular = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 0, 1));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitY,
            singular, new double[16], Vector3.UnitY, cancellationToken: token));
        var uncertain = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        uncertain[0] = Bound.Around(0, 1);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitY,
            new SceneAffineMatrixEnvelope(uncertain), new double[16], Vector3.UnitY, cancellationToken: token));
        var conditioned = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, .001f, 1));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitY,
            conditioned, new double[16], Vector3.UnitY, minimumReciprocalCondition: .01, cancellationToken: token));
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitX,
            identity, new double[16], new Vector3(float.MaxValue, 0, 0), cancellationToken: token));
        var output = new SceneHierarchyOutputTransform(singular, singular, new double[16]);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitY,
            identity, new double[16], Vector3.UnitY, output, cancellationToken: token));
    }

    /// <summary>Malformed vectors, error arrays and condition thresholds cannot produce stored-normal evidence.</summary>
    [Fact]
    public void MalformedInputsRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitZ,
            null!, new double[16], Vector3.UnitZ, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(Vector3.UnitZ,
            identity, new double[15], Vector3.UnitZ, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(
            Vector3.Zero,
            identity, new double[16], Vector3.UnitZ, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(
            new Vector3(float.NaN, 0, 1),
            identity, new double[16], Vector3.UnitZ, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(
            Vector3.UnitZ,
            identity, new double[16], new Vector3(0, float.PositiveInfinity, 1), cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(
            Vector3.UnitZ,
            identity, new double[16], Vector3.Zero, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(
            Vector3.UnitZ,
            identity, new double[16], Vector3.UnitZ, minimumReciprocalCondition: double.NaN, cancellationToken: token));
        var errors = new double[16];
        errors[0] = double.PositiveInfinity;
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(
            Vector3.UnitZ,
            identity, errors, Vector3.UnitZ, cancellationToken: token));
    }

    /// <summary>Cancellation before computation never publishes partial amplitude or angular evidence.</summary>
    [Fact]
    public void CancellationPreventsPublication()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneDirectionTransportCertificate.EncloseStoredNormal(
            Vector3.UnitZ,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16], Vector3.UnitZ,
            cancellationToken: canceled.Token));
    }

    /// <summary>Independently solves the normal's inverse-transpose relation by pivoted binary64 elimination.</summary>
    /// <param name="map">Invertible row-vector destination matrix.</param>
    /// <param name="normal">Actual local normal.</param>
    /// <returns>A normalized direction obtained without reproducing the certificate's cofactor polynomial.</returns>
    private static Vector3 SolveNormal(Matrix4x4 map, Vector3 normal)
    {
        var values = new double[3, 4];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                values[row, column] = map[row, column];
            }

            values[row, 3] = normal[row];
        }

        for (var column = 0; column < 3; column++)
        {
            var pivot = column;
            for (var row = column + 1; row < 3; row++)
            {
                if (Math.Abs(values[row, column]) > Math.Abs(values[pivot, column]))
                {
                    pivot = row;
                }
            }

            for (var entry = column; entry < 4; entry++)
            {
                (values[column, entry], values[pivot, entry]) = (values[pivot, entry], values[column, entry]);
            }

            var divisor = values[column, column];
            for (var entry = column; entry < 4; entry++)
            {
                values[column, entry] /= divisor;
            }

            for (var row = 0; row < 3; row++)
            {
                if (row == column)
                {
                    continue;
                }

                var factor = values[row, column];
                for (var entry = column; entry < 4; entry++)
                {
                    values[row, entry] -= factor * values[column, entry];
                }
            }
        }

        return Vector3.Normalize(new Vector3((float)values[0, 3], (float)values[1, 3], (float)values[2, 3]));
    }

    /// <summary>Observes the declared destination Float32 cofactor/sign/normalization profile using vector cross products.</summary>
    /// <param name="map">Actual finite invertible destination map.</param>
    /// <param name="normal">Actually written local normal.</param>
    /// <returns>The executed normalized destination direction.</returns>
    private static Vector3 TargetNormal(Matrix4x4 map, Vector3 normal)
    {
        float maximum = 0;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                maximum = Math.Max(maximum, Math.Abs(map[row, column]));
            }
        }

        var a = new Vector3(map.M11, map.M12, map.M13) / maximum;
        var b = new Vector3(map.M21, map.M22, map.M23) / maximum;
        var c = new Vector3(map.M31, map.M32, map.M33) / maximum;
        var x = Vector3.Cross(b, c);
        var y = Vector3.Cross(c, a);
        var z = Vector3.Cross(a, b);
        var value = (normal.X * x + normal.Y * y + normal.Z * z) * MathF.Sign(Vector3.Dot(a, x));
        value /= Math.Max(Math.Abs(value.X), Math.Max(Math.Abs(value.Y), Math.Abs(value.Z)));
        return Vector3.Normalize(value);
    }

    /// <summary>Measures angular separation with a double atan2 so rounded unit lengths do not bias small angles.</summary>
    /// <param name="first">First finite nonzero vector.</param>
    /// <param name="last">Second finite nonzero vector.</param>
    /// <returns>The observed angle in degrees.</returns>
    private static double Angle(Vector3 first, Vector3 last)
    {
        var x = (double)first.Y * last.Z - (double)first.Z * last.Y;
        var y = (double)first.Z * last.X - (double)first.X * last.Z;
        var z = (double)first.X * last.Y - (double)first.Y * last.X;
        var dot = (double)first.X * last.X + (double)first.Y * last.Y + (double)first.Z * last.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
    }
}
