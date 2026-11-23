// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that omitted unused contraction preserves complete stored-world matrix evidence.</summary>
public sealed class SceneHierarchyOptionalPointComparisonTests
{
    /// <summary>Moving source boxes, forward parents, helpers and output conversion retain every original matrix bit.</summary>
    /// <param name="converted">Whether a separate signed and scaled output root executes.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OmissionPreservesAllMatrixEvidence(bool converted)
    {
        var token = TestContext.Current.CancellationToken;
        var root = Moving(Matrix4x4.CreateScale(2, 3, .5f), 1, 2);
        var child = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(.25f, -2, 4));
        var helper = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f, 2, -1));
        SceneAffineMatrixEnvelope[] worlds = [Moving(Matrix4x4.Identity, -4, 8), root];
        SceneHierarchyDestinationNode[] nodes = [new(1, [child, helper]), new(null, [root])];
        var outputMatrix = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, .5f, 3));
        var output = converted ? new SceneHierarchyOutputTransform(outputMatrix, outputMatrix, new double[16]) : null;
        var original = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, output, token);
        var omitted = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, false, output, token);
        Assert.Equal(original.Count, omitted.Count);
        for (var index = 0; index < original.Count; index++)
        {
            var expected = original[index];
            var actual = omitted[index];
            Assert.True(expected.DestinationPointComparisonWork > 0);
            Assert.Equal(0, actual.DestinationPointComparisonWork);
            AssertEnvelope(expected.ReferenceWorld, actual.ReferenceWorld);
            AssertEnvelope(expected.SourceDocumentWorld, actual.SourceDocumentWorld);
            AssertEnvelope(expected.SourceDocumentRuntimeWorld, actual.SourceDocumentRuntimeWorld);
            AssertEnvelope(expected.DestinationRuntimeWorld, actual.DestinationRuntimeWorld);
            AssertBits(expected.SourceArithmeticErrors, actual.SourceArithmeticErrors);
            AssertBits(expected.SourceDocumentArithmeticErrors, actual.SourceDocumentArithmeticErrors);
            AssertBits(expected.DestinationErrors, actual.DestinationErrors);
            AssertBits(expected.RuntimeComparisonErrors, actual.RuntimeComparisonErrors);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.MaximumAbsoluteComponentError),
                BitConverter.DoubleToInt64Bits(actual.MaximumAbsoluteComponentError));
        }

        Bound[] point = [Bound.Exact(1), Bound.Exact(2), Bound.Exact(3), Bound.Exact(1)];
        var untouched = Enumerable.Repeat(42d, 3).ToArray();
        Assert.False(omitted[0].TryContractDestinationPoint(point, output, untouched, token));
        Assert.All(untouched, static value => Assert.Equal(42d, value));

        // Exercise the same broad native skin path that discards the optional witness in production.
        Matrix4x4[] binds = [Matrix4x4.Identity, Matrix4x4.Identity];
        var originalPalette =
            SceneSkinPositionCertificate.PrepareSourcePalettes(original, binds, worlds, output, token);
        var omittedPalette = SceneSkinPositionCertificate.PrepareSourcePalettes(omitted, binds, worlds, output, token);
        int[] slots = [0, 1, 0, 1];
        byte[] raw = [255, 0, 0, 0];
        float[] weights = [1, 0, 0, 0];
        var expectedPoint = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(originalPalette,
            slots, raw, weights, new Vector3(1, 2, 3), token);
        var actualPoint = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(omittedPalette,
            slots, raw, weights, new Vector3(1, 2, 3), token);
        Assert.Equal(expectedPoint.ReferencePosition, actualPoint.ReferencePosition);
        AssertBits(expectedPoint.SourceArithmeticErrors, actualPoint.SourceArithmeticErrors);
        AssertBits(expectedPoint.DestinationErrors, actualPoint.DestinationErrors);
        AssertBits(expectedPoint.MaximumAbsoluteAxisErrors, actualPoint.MaximumAbsoluteAxisErrors);
        Assert.Equal(BitConverter.DoubleToInt64Bits(expectedPoint.MaximumEuclideanDisplacement),
            BitConverter.DoubleToInt64Bits(actualPoint.MaximumEuclideanDisplacement));
    }

    /// <summary>Legacy stored snapshots continue to prepare a usable destination recurrence.</summary>
    [Fact]
    public void StoredSnapshotOverloadRetainsContraction()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var node = new SceneHierarchyDestinationNode(null, [identity]);
        var proof = Assert.Single(SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(
            [Matrix4x4.Identity], [node], cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, proof.DestinationPointComparisonWork);
    }

    /// <summary>Disabling optional preparation never bypasses cancellation, source domains or graph validation.</summary>
    [Fact]
    public void OmissionRetainsAdmissionAndCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var node = new SceneHierarchyDestinationNode(null, [identity]);
        Assert.Throws<ArgumentNullException>(() => SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
            null!, [node], false, null, token));
        Assert.Throws<ArgumentException>(() => SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
            [identity], [], false, null, token));
        var cycle = new SceneHierarchyDestinationNode(0, [identity]);
        Assert.Throws<ArgumentException>(() => SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
            [identity], [cycle], false, null, token));
        var overflow = identity.Components.ToArray();
        overflow[0] = Bound.Exact((double)float.MaxValue * 2);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
            [new SceneAffineMatrixEnvelope(overflow)], [node], false, null, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
                [identity], [node], false, null, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
    }

    /// <summary>Builds one finite stored source range without inferring temporal correlation.</summary>
    /// <param name="matrix">Fixed affine components.</param>
    /// <param name="first">Minimum X translation.</param>
    /// <param name="last">Maximum X translation.</param>
    /// <returns>The immutable moving box.</returns>
    private static SceneAffineMatrixEnvelope Moving(Matrix4x4 matrix, float first, float last)
    {
        var values = SceneAffineMatrixEnvelope.FromMatrix(matrix).Components.ToArray();
        values[12] = Bound.FromBounds(first, last);
        return new SceneAffineMatrixEnvelope(values);
    }

    /// <summary>Compares every component endpoint as binary64 storage, including signed zero.</summary>
    /// <param name="expected">Original complete evidence.</param>
    /// <param name="actual">Evidence without optional recurrence.</param>
    private static void AssertEnvelope(SceneAffineMatrixEnvelope expected, SceneAffineMatrixEnvelope actual)
    {
        Assert.Equal(expected.Components.Count, actual.Components.Count);
        for (var lane = 0; lane < expected.Components.Count; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Components[lane].Low),
                BitConverter.DoubleToInt64Bits(actual.Components[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Components[lane].High),
                BitConverter.DoubleToInt64Bits(actual.Components[lane].High));
        }
    }

    /// <summary>Compares complete error vectors without introducing a numeric tolerance.</summary>
    /// <param name="expected">Original errors.</param>
    /// <param name="actual">Errors with the witness omitted.</param>
    private static void AssertBits(IReadOnlyList<double> expected, IReadOnlyList<double> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var lane = 0; lane < expected.Count; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane]), BitConverter.DoubleToInt64Bits(actual[lane]));
        }
    }
}
