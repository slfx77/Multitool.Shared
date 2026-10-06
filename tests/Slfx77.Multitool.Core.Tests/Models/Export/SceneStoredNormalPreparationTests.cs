// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks reusable normal-map preparation against the independent complete stored-range certificate.</summary>
public sealed class SceneStoredNormalPreparationTests
{
    /// <summary>One prepared map preserves every result field while source and written boxes vary independently.</summary>
    /// <param name="mapCase">Identity, shear, reflected scale or a varying shear envelope.</param>
    /// <param name="convertOutput">Whether an ideal reflected output conversion follows the source store.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(0, true)]
    [InlineData(2, true)]
    public void RepeatedUsesPreserveCompleteEvidenceBits(int mapCase, bool convertOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var reference = Map(mapCase);
        var errors = new double[16];
        errors[1] = 1e-6;
        errors[5] = 2e-6;
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 4));
        var output = convertOutput ? new SceneHierarchyOutputTransform(root, root, new double[16]) : null;
        var preparation = SceneDirectionTransportCertificate.PrepareStoredNormalRange(reference, errors, output,
            cancellationToken: token);
        var negativeZero = BitConverter.Int64BitsToDouble(long.MinValue);
        Bound[][] sources =
        [
            [Bound.Exact(2), Bound.Exact(negativeZero), Bound.Exact(3)],
            [Bound.FromBounds(1, 1.01), Bound.FromBounds(-.2, -.19), Bound.FromBounds(2, 2.005)],
            [Bound.FromBounds(-3, -2.9), Bound.Exact(.1), Bound.Exact(.5)]
        ];
        Bound[][] written =
        [
            [Bound.Exact(0), Bound.Exact(1), Bound.Exact(0)],
            [Bound.FromBounds(-1e-5, 1e-5), Bound.FromBounds(1, 1.00001), Bound.Exact(0)],
            [Bound.FromBounds(1, 1.00001), Bound.FromBounds(-2, -1.99999), Bound.Exact(3)]
        ];
        for (var index = 0; index < sources.Length; index++)
        {
            var expected = SceneDirectionTransportCertificate.EncloseStoredNormalRange(sources[index], reference,
                errors, written[index], output, cancellationToken: token);
            var actual = SceneDirectionTransportCertificate.EncloseStoredNormalRange(sources[index], preparation,
                written[index], token);
            EqualEvidence(expected, actual);
            Assert.Equal(mapCase == 2 ? -1 : 1, actual.DestinationDeterminantSign);
        }
    }

    /// <summary>Preparation owns its map-error evidence, and completed results own their source component boxes.</summary>
    [Fact]
    public void CallerMutationCannotRewritePreparedOrPublishedEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var reference = Map(1);
        var errors = new double[16];
        errors[1] = 2e-6;
        errors[8] = 1e-6;
        Bound[] source = [Bound.FromBounds(2, 2.01), Bound.Exact(1), Bound.Exact(3)];
        Bound[] written = [Bound.Exact(1), Bound.FromBounds(2, 2.00001), Bound.Exact(3)];
        var expected = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, errors,
            written, cancellationToken: token);
        var preparation = SceneDirectionTransportCertificate.PrepareStoredNormalRange(reference, errors,
            cancellationToken: token);
        Array.Fill(errors, double.NaN);

        var actual = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, preparation, written, token);

        EqualEvidence(expected, actual);
        source[0] = Bound.Exact(-99);
        written[0] = Bound.Exact(0);
        EqualEvidence(expected, actual);
        if (actual.SourceDocumentNormal is IList<Bound> mutable)
            Assert.Throws<NotSupportedException>(() => mutable[0] = Bound.Exact(-99));
        EqualEvidence(expected, SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            expected.SourceDocumentNormal, preparation,
            [Bound.Exact(1), Bound.FromBounds(2, 2.00001), Bound.Exact(3)], token));
    }

    /// <summary>Prepared reuse preserves vector validation, nonzero-length proof and binary32 overflow refusals.</summary>
    /// <param name="invalidCase">The independently invalid source or written component domain.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void VectorRefusalsMatchTheUnpreparedCertificate(int invalidCase)
    {
        var token = TestContext.Current.CancellationToken;
        var reference = Map(0);
        var errors = new double[16];
        Bound[] source = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        Bound[] written = [Bound.Exact(0), Bound.Exact(1), Bound.Exact(0)];
        switch (invalidCase)
        {
            case 0: source = new Bound[3]; break;
            case 1: source[0] = Bound.FromBounds(-1, 1); break;
            case 2: written = new Bound[3]; break;
            case 3: written[1] = Bound.FromBounds(-1, 1); break;
            case 4: source[0] = Bound.Exact(double.NaN); break;
            case 5: written[1] = Bound.Exact(double.PositiveInfinity); break;
            case 6: source = new Bound[2]; break;
            case 7: written = new Bound[4]; break;
            case 8: written[1] = Bound.Exact(float.MaxValue); break;
            case 9: source[0] = Bound.Exact(Math.BitIncrement((double)float.MaxValue)); break;
        }
        var preparation = SceneDirectionTransportCertificate.PrepareStoredNormalRange(reference, errors,
            cancellationToken: token);
        SceneStoredNormalRangeError? published = null;
        var expected = Record.Exception(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            source, reference, errors, written, cancellationToken: token));
        var actual = Record.Exception(() => published = SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            source, preparation, written, token));

        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Equal(expected.GetType(), actual.GetType());
        Assert.Null(published);
    }

    /// <summary>Singularity, conditioning and invalid map declarations refuse preparation without publishing an owner.</summary>
    /// <param name="invalidCase">Singular map, failed condition floor, invalid threshold or invalid component errors.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void MapAndConditionRefusalsMatchTheUnpreparedCertificate(int invalidCase)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = invalidCase switch
        {
            0 => Matrix4x4.CreateScale(1, 0, 1),
            1 => Matrix4x4.CreateScale(1, .001f, 1),
            _ => Matrix4x4.Identity
        };
        var reference = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        var errors = new double[invalidCase == 5 ? 15 : 16];
        if (invalidCase == 3) errors[1] = double.NaN;
        if (invalidCase == 4) errors[3] = 1e-6;
        var minimum = invalidCase switch
        {
            1 => .01,
            2 => double.NaN,
            _ => SceneDirectionTransportCertificate.DefaultMinimumReciprocalCondition
        };
        Bound[] normal = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        SceneStoredNormalPreparation? published = null;
        var expected = Record.Exception(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(normal,
            reference, errors, normal, minimumReciprocalCondition: minimum, cancellationToken: token));
        var actual = Record.Exception(() => published = SceneDirectionTransportCertificate.PrepareStoredNormalRange(
            reference, errors, minimumReciprocalCondition: minimum, cancellationToken: token));

        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Equal(expected.GetType(), actual.GetType());
        Assert.Null(published);
    }

    /// <summary>Cancellation during either public entry cannot publish preparation or completed vector evidence.</summary>
    [Fact]
    public async Task CancellationPreventsCreationAndUsePublication()
    {
        var token = TestContext.Current.CancellationToken;
        var reference = Map(1);
        var errors = new double[16];
        Bound[] normal = [Bound.Exact(1), Bound.Exact(2), Bound.Exact(3)];
        var preparation = SceneDirectionTransportCertificate.PrepareStoredNormalRange(reference, errors,
            cancellationToken: token);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        await canceled.CancelAsync();
        SceneStoredNormalPreparation? publishedPreparation = null;
        SceneStoredNormalRangeError? publishedResult = null;

        var creation = Assert.Throws<OperationCanceledException>(() => publishedPreparation =
            SceneDirectionTransportCertificate.PrepareStoredNormalRange(reference, errors,
                cancellationToken: canceled.Token));
        var use = Assert.Throws<OperationCanceledException>(() => publishedResult =
            SceneDirectionTransportCertificate.EncloseStoredNormalRange(normal, preparation, normal, canceled.Token));

        Assert.Equal(canceled.Token, creation.CancellationToken);
        Assert.Equal(canceled.Token, use.CancellationToken);
        Assert.Null(publishedPreparation);
        Assert.Null(publishedResult);
        EqualEvidence(SceneDirectionTransportCertificate.EncloseStoredNormalRange(normal, reference, errors, normal,
                cancellationToken: token),
            SceneDirectionTransportCertificate.EncloseStoredNormalRange(normal, preparation, normal, token));
    }

    /// <summary>Builds small nonsingular comparison-space maps with distinct signs and interval uncertainty.</summary>
    private static SceneAffineMatrixEnvelope Map(int mapCase)
    {
        var matrix = mapCase switch
        {
            0 => Matrix4x4.Identity,
            2 => Matrix4x4.CreateScale(-2, 3, 4),
            _ => Matrix4x4.Identity with { M12 = .25f, M23 = -.125f }
        };
        var reference = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        if (mapCase != 3) return reference;
        var components = reference.Components.ToArray();
        components[1] = Bound.FromBounds(.249999, .250001);
        return new SceneAffineMatrixEnvelope(components);
    }

    /// <summary>Compares all public fields exactly, including the original box and signed-zero endpoint bits.</summary>
    private static void EqualEvidence(SceneStoredNormalRangeError expected, SceneStoredNormalRangeError actual)
    {
        EqualBits(expected.SourceDocumentLength.Low, actual.SourceDocumentLength.Low);
        EqualBits(expected.SourceDocumentLength.High, actual.SourceDocumentLength.High);
        EqualBits(expected.IdealDirectionErrorDegrees, actual.IdealDirectionErrorDegrees);
        EqualBits(expected.DestinationArithmeticErrorDegrees, actual.DestinationArithmeticErrorDegrees);
        EqualBits(expected.MaximumErrorDegrees, actual.MaximumErrorDegrees);
        EqualBits(expected.MinimumDestinationReciprocalCondition, actual.MinimumDestinationReciprocalCondition);
        Assert.Equal(expected.DestinationDeterminantSign, actual.DestinationDeterminantSign);
        Assert.Equal(expected.SourceDocumentNormal.Count, actual.SourceDocumentNormal.Count);
        for (var lane = 0; lane < expected.SourceDocumentNormal.Count; lane++)
        {
            EqualBits(expected.SourceDocumentNormal[lane].Low, actual.SourceDocumentNormal[lane].Low);
            EqualBits(expected.SourceDocumentNormal[lane].High, actual.SourceDocumentNormal[lane].High);
        }
    }

    /// <summary>Rejects any change to the numerical certificate rather than allowing approximate parity.</summary>
    private static void EqualBits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
