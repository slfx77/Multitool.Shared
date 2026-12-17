// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks combined defined native position ranges without changing the existing successful-output comparison.</summary>
public sealed class SceneGranny2DefinedSkinPositionTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly int[] ActiveOverflow = [1, 0, 0, 0];
    private static readonly int[] ZeroOverflow = [0, 1, 0, 0];
    private static readonly int[] ShortSlots = [0, 0, 0];
    private static readonly byte[] RawWeights = [3, 7, 0, 0];
    private static readonly byte[] OneWeight = [255, 0, 0, 0];
    private static readonly byte[] ShortBytes = [255, 0, 0];
    private static readonly float[] WrittenWeights = [.25f, .75f, 0, 0];
    private static readonly float[] OneWrittenWeight = [1, 0, 0, 0];
    private static readonly float[] ShortWeights = [1, 0, 0];
    private static readonly float[] InvalidZeroWeight = [1, 0, 0, float.NaN];

    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    /// <summary>Defined and successful-output comparisons retain exactly the same valid source and destination bounds.</summary>
    /// <param name="varying">Whether the prepared source is a real interval rather than a stored singleton.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefinedComparisonPreservesNativeRangesAndDestinationBounds(bool varying)
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = varying ? B.FromBounds(1, 2) : B.Exact(1);
        lanes[12] = varying ? B.FromBounds(-.25, .5) : B.Exact(-.25);
        SceneAffineMatrixEnvelope[] sources = [new(lanes)];
        var root = Matrix4x4.CreateScale(.25f, 2, .5f);
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var output = new SceneHierarchyOutputTransform(envelope, envelope, new double[16]);
        var palette = Prepare(sources, output, token);
        Assert.Same(sources[0], palette.Joint(0).SourceRuntime);

        var original = SceneSkinPositionCertificate.EncloseGranny2Ranges(palette, SameJoint, RawWeights,
            WrittenWeights, Vector3.UnitX, token);
        var completed = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette, SameJoint, RawWeights,
            WrittenWeights, Vector3.UnitX, token);

        AssertSameBounds(original, completed);
        var sourceRange = new B[3];
        SceneGranny2SkinBounds.TransformPositionDefined(Vector3.UnitX, SameJoint, RawWeights, sources, sourceRange,
            token);
        Assert.InRange(completed.ReferencePosition[0].Low, 0, .1); // Original byte sum ten is never normalized to one.
        for (var sample = 0; sample <= 16; sample++)
        {
            var fraction = varying ? sample / 16f : 0;
            var matrix = Matrix4x4.Identity with { M11 = 1 + fraction, M41 = -.25f + .75f * fraction };
            var source = SceneGranny2SkinMath.TransformPosition(Vector3.UnitX, SameJoint, RawWeights, [matrix], token);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(source[axis], sourceRange[axis].Low, sourceRange[axis].High);
            }

            var expectedSource = Vector3.Transform(source, root);
            var expectedDestination = Vector3.Transform(Vector3.UnitX, root);
            Assert.InRange(Vector3.Distance(expectedSource, expectedDestination), 0,
                completed.MaximumEuclideanDisplacement);
        }

        if (!varying)
        {
            AssertSameBounds(SceneSkinPositionCertificate.EncloseGranny2Stored(palette, SameJoint, RawWeights,
                WrittenWeights, Vector3.UnitX, token), completed);
        }
    }

    /// <summary>An unsafe native intermediate refuses before a completed result, including a slot whose byte is zero.</summary>
    /// <param name="zeroWeight">Whether the overflowing matrix occurs in an original zero-byte slot.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefinedComparisonPreservesEverySourceSlotFailure(bool zeroWeight)
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.FromBounds(1, 1e30f);
        SceneAffineMatrixEnvelope[] sources = [Identity, new(lanes)];
        var palette = Prepare(sources, null, token);
        var indices = zeroWeight ? ZeroOverflow : ActiveOverflow;
        var point = new Vector3(1e10f, 0, 0);
        var scratch = new B[3];
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            point, indices, OneWeight, sources, scratch, token));
        SceneHierarchyPositionError? published = null;
        Assert.Throws<ArithmeticException>(() => published = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(
            palette, indices, OneWeight, OneWrittenWeight, point, token));
        Assert.Null(published);
        Assert.Throws<ArithmeticException>(() => SceneSkinPositionCertificate.EncloseGranny2Ranges(
            palette, indices, OneWeight, OneWrittenWeight, point, token));
    }

    /// <summary>Cancellation prevents publication and leaves the original immutable palette usable.</summary>
    [Fact]
    public void CancellationDoesNotPublishOrChangePalette()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Prepare([Identity], null, token);
        var before = SceneSkinPositionCertificate.EncloseGranny2Ranges(palette, SameJoint, OneWeight,
            OneWrittenWeight, Vector3.One, token);
        SceneHierarchyPositionError? published = null;
        var canceled = new CancellationToken(true);
        var error = Assert.Throws<OperationCanceledException>(() => published =
            SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette, SameJoint, OneWeight,
                OneWrittenWeight, Vector3.One, canceled));
        Assert.Equal(canceled, error.CancellationToken);
        Assert.Null(published);
        AssertSameBounds(before, SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette, SameJoint,
            OneWeight, OneWrittenWeight, Vector3.One, token));
    }

    /// <summary>All slot shapes, zero-slot identities and finite point/weight requirements remain mandatory.</summary>
    [Fact]
    public void InvalidShapesAndUnusedSlotsStillRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Prepare([Identity], null, token);
        Assert.Throws<ArgumentNullException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(null!,
            SameJoint, OneWeight, OneWrittenWeight, Vector3.One, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            ShortSlots, OneWeight, OneWrittenWeight, Vector3.One, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            SameJoint, ShortBytes, OneWrittenWeight, Vector3.One, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            SameJoint, OneWeight, ShortWeights, Vector3.One, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            ZeroOverflow, OneWeight, OneWrittenWeight, Vector3.One, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            SameJoint, OneWeight, InvalidZeroWeight, Vector3.One, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            SameJoint, OneWeight, OneWrittenWeight, new Vector3(float.NaN, 0, 0), token));
    }

    /// <summary>Prepares exact source envelope identities against independent identity destination worlds and binds.</summary>
    /// <param name="sources">Original source palette boxes.</param>
    /// <param name="output">Optional ideal and executed output root.</param>
    /// <param name="token">Cancellation for production preparation.</param>
    /// <returns>The unchanged production palette owner.</returns>
    private static SceneSkinPositionPalette Prepare(SceneAffineMatrixEnvelope[] sources,
        SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        var nodes = sources.Select(static _ => new SceneHierarchyDestinationNode(null, [Identity])).ToArray();
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(sources, nodes, output, token);
        return SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy,
            Enumerable.Repeat(Matrix4x4.Identity, sources.Length).ToArray(), sources, output, token);
    }

    /// <summary>Checks every published source and destination allowance, not only the final norm.</summary>
    /// <param name="expected">The existing successful-output or stored-source comparison.</param>
    /// <param name="actual">The defined comparison.</param>
    private static void AssertSameBounds(SceneHierarchyPositionError expected, SceneHierarchyPositionError actual)
    {
        Assert.Equal(expected.ReferencePosition, actual.ReferencePosition);
        Assert.Equal(expected.SourceArithmeticErrors, actual.SourceArithmeticErrors);
        Assert.Equal(expected.DestinationErrors, actual.DestinationErrors);
        Assert.Equal(expected.MaximumAbsoluteAxisErrors, actual.MaximumAbsoluteAxisErrors);
        Assert.Equal(expected.MaximumEuclideanDisplacement, actual.MaximumEuclideanDisplacement);
    }
}
