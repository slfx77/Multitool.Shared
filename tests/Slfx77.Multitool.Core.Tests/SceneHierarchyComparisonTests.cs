// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks direct hierarchy comparisons against independently executed correlated moving transforms.</summary>
public sealed class SceneHierarchyComparisonTests
{
    /// <summary>
    ///     Common motion does not become conversion error when local changes, extra factors and output ordering remain
    ///     bounded.
    /// </summary>
    /// <param name="native">Uses the qualified native source parent schedule instead of standard Float32 products.</param>
    /// <param name="convertOutput">Includes an executed destination root and ideal source rotation, scale and translation.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MovingHierarchyComparisonContainsIndependentSchedules(bool native, bool convertOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var basis = convertOutput
            ? new Matrix4x4(0, 2, 0, 0, -.5f, 0, 0, 0, 0, 0, 1.25f, 0, 3, -5, 7, 1)
            : Matrix4x4.Identity;
        var basisEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = convertOutput
            ? new SceneHierarchyOutputTransform(basisEnvelope, basisEnvelope, new double[16])
            : null;
        var parent = Hull(Parent(0), Parent(1));
        var child = Hull(Child(0), Child(1));
        var factor = Hull(HalfChangedChild(0), HalfChangedChild(1));
        var localErrors = new double[16];
        localErrors[12] = Math.ScaleB(1, -13);
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, parent, 0, [parent]),
            new(0, child, localErrors, [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2)), factor],
                native ? SceneWorldComposition.Granny1Pc53 : SceneWorldComposition.Standard)
        ];
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token)[1];
        var reference = proof.ReferenceWorld.Components.ToArray();
        var sourceErrors = proof.SourceArithmeticErrors.ToArray();
        var destinationErrors = proof.DestinationErrors.ToArray();
        var fallback = new SceneHierarchyNodeError(proof.ReferenceWorld, sourceErrors.ToArray(),
            destinationErrors.ToArray(),
            proof.SourceDocumentWorld, proof.SourceDocumentArithmeticErrors.ToArray(),
            proof.SourceDocumentRuntimeWorld, proof.DestinationRuntimeWorld);
        Assert.Equal(fallback.ReferenceWorld.Components, proof.ReferenceWorld.Components);
        Assert.Equal(fallback.SourceArithmeticErrors, proof.SourceArithmeticErrors);
        Assert.Equal(fallback.DestinationErrors, proof.DestinationErrors);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(proof.RuntimeComparisonErrors[lane], 0, fallback.RuntimeComparisonErrors[lane]);
        }

        var sourceImage = output is null
            ? proof.SourceDocumentRuntimeWorld
            : SceneHierarchyArithmetic.Envelope(
                SceneHierarchyArithmetic.ExactProduct(SceneHierarchyArithmetic.Nodes(proof.SourceDocumentRuntimeWorld),
                    SceneHierarchyArithmetic.Nodes(basisEnvelope)));
        var axis = convertOutput ? 13 : 12;
        var unrelatedMotion =
            (proof.DestinationRuntimeWorld.Components[axis] - sourceImage.Components[axis]).Magnitude();
        Assert.True(proof.RuntimeComparisonErrors[axis] < unrelatedMotion / 100);
        for (var sample = 0; sample <= 8; sample++)
        {
            var time = sample / 8f;
            for (var sourceSchedule = 0; sourceSchedule < (native ? 1 : 3); sourceSchedule++)
            {
                var source = native
                    ? SceneGrannySrtMath.ComposeWorld(Child(time), Parent(time))
                    : Product(Child(time), Parent(time), sourceSchedule);
                for (var targetSchedule = 0; targetSchedule < 3; targetSchedule++)
                {
                    var targetParent = convertOutput ? Product(Parent(time), basis, targetSchedule) : Parent(time);
                    var destination = Product(Matrix4x4.CreateScale(2),
                        Product(HalfChangedChild(time), targetParent, targetSchedule), targetSchedule);
                    Check(source, destination, basis, proof);
                }
            }
        }

        Assert.Equal(reference, proof.ReferenceWorld.Components);
        Assert.Equal(sourceErrors, proof.SourceArithmeticErrors);
        Assert.Equal(destinationErrors, proof.DestinationErrors);
        Assert.Throws<NotSupportedException>(() => ((IList<double>)proof.RuntimeComparisonErrors)[0] = 0);
    }

    /// <summary>
    ///     Legacy evidence retains its source-plus-target fallback and direct comparison cannot bypass original
    ///     admission.
    /// </summary>
    [Fact]
    public void LegacyFallbackFiniteAdmissionAndCancellationRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var sourceErrors = new double[16];
        var destinationErrors = new double[16];
        sourceErrors[12] = .125;
        destinationErrors[12] = .25;
        var fallback = new SceneHierarchyNodeError(identity, sourceErrors, destinationErrors, identity,
            sourceErrors, identity, identity);
        Assert.InRange(fallback.RuntimeComparisonErrors[12], .375, .375000000000001);
        var huge = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue));
        var doubled = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        SceneHierarchyConversionNode[] nodes = [new(null, huge, 0, [huge]), new(0, doubled, 0, [doubled])];
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmeticCertificate.Enclose(nodes, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyArithmeticCertificate.Enclose(nodes, canceled.Token)).CancellationToken);
    }

    /// <summary>
    ///     Independent direct node evidence reaches rigid and skin results instead of being replaced by broad image
    ///     subtraction.
    /// </summary>
    [Fact]
    public void DirectComparisonSurvivesRigidAndPalettePointEvaluation()
    {
        var token = TestContext.Current.CancellationToken;
        var sourceLanes = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        var destinationLanes = sourceLanes.ToArray();
        sourceLanes[12] = B.FromBounds(0, 1);
        destinationLanes[12] = B.FromBounds(.0625, 1.0625);
        var source = new SceneAffineMatrixEnvelope(sourceLanes);
        var destination = new SceneAffineMatrixEnvelope(destinationLanes);
        var destinationErrors = new double[16];
        destinationErrors[12] = .5;
        var comparison = new double[16];
        comparison[12] = .0625;
        // The actual controller selects one of seventeen dyadic translations. Each corresponding
        // destination adds exactly 1/16, so the direct bound is truthful despite these broad convex hulls.
        var direct = new SceneHierarchyNodeError(source, new double[16], destinationErrors, source,
            new double[16], source, destination, comparison);
        var fallback = new SceneHierarchyNodeError(source, new double[16], destinationErrors.ToArray(), source,
            new double[16], source, destination);
        Assert.True(direct.RuntimeComparisonErrors[12] < fallback.RuntimeComparisonErrors[12] / 4);
        Assert.Equal(fallback.ReferenceWorld.Components, direct.ReferenceWorld.Components);
        Assert.Equal(fallback.SourceArithmeticErrors, direct.SourceArithmeticErrors);
        Assert.Equal(fallback.DestinationErrors, direct.DestinationErrors);
        var point = new Vector3(2, -3, .5f);
        var rigid = SceneHierarchyPositionCertificate.Enclose(direct, point, cancellationToken: token);
        var oldRigid = SceneHierarchyPositionCertificate.Enclose(fallback, point, cancellationToken: token);
        Assert.True(rigid.MaximumAbsoluteAxisErrors[0] < oldRigid.MaximumAbsoluteAxisErrors[0] / 4);
        Assert.Equal(oldRigid.ReferencePosition, rigid.ReferencePosition);
        Assert.Equal(oldRigid.SourceArithmeticErrors, rigid.SourceArithmeticErrors);
        Assert.Equal(oldRigid.DestinationErrors, rigid.DestinationErrors);
        var palette = SceneSkinPositionCertificate.Prepare([direct], [Matrix4x4.Identity], cancellationToken: token);
        var oldPalette =
            SceneSkinPositionCertificate.Prepare([fallback], [Matrix4x4.Identity], cancellationToken: token);
        Assert.NotNull(palette.Joint(0).RuntimeComparisonErrors);
        Assert.NotNull(oldPalette.Joint(0).RuntimeComparisonErrors);
        Assert.True(
            palette.Joint(0).RuntimeComparisonErrors![12] < oldPalette.Joint(0).RuntimeComparisonErrors![12] / 4);
        var skin = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], point, token);
        var oldSkin = SceneSkinPositionCertificate.Enclose(oldPalette, [0], [1], [1], point, token);
        Assert.True(skin.Position.MaximumAbsoluteAxisErrors[0] < oldSkin.Position.MaximumAbsoluteAxisErrors[0] / 4);
        Assert.Equal(oldSkin.Position.ReferencePosition, skin.Position.ReferencePosition);
        Assert.Equal(oldSkin.Position.SourceArithmeticErrors, skin.Position.SourceArithmeticErrors);
        Assert.Equal(oldSkin.Position.DestinationErrors, skin.Position.DestinationErrors);
        Assert.Equal(oldSkin.WeightConversionAxisErrors, skin.WeightConversionAxisErrors);
        var influences = new SceneSkinInfluences(1, [0], [1]);
        for (var sample = 0; sample <= 16; sample++)
        {
            var original = Matrix4x4.CreateTranslation(sample / 16f, 0, 0);
            var written = Matrix4x4.CreateTranslation(sample / 16f + .0625f, 0, 0);
            var sourcePoint = Vector3.Transform(point, original);
            var targetPoint = Vector3.Transform(point, written);
            Assert.Equal(.0625f, targetPoint.X - sourcePoint.X);
            Assert.InRange(Vector3.Distance(sourcePoint, targetPoint), 0, rigid.MaximumEuclideanDisplacement);
            var sourceSkin = ScenePositionDeformation.Skin(point, influences, 0, [original], token);
            Assert.InRange(Vector3.Distance(sourceSkin, targetPoint), 0, skin.MaximumEuclideanDisplacement);
        }
    }

    /// <summary>Evaluates the common moving parent at a stored fixture time.</summary>
    /// <param name="time">A value in zero through one.</param>
    /// <returns>The actual stored source and destination parent.</returns>
    private static Matrix4x4 Parent(float time)
    {
        return Matrix4x4.CreateScale(.75f + .5f * time, 1 + .5f * time, .5f + .75f * time) *
               Matrix4x4.CreateTranslation(-8 + 16 * time, -4 + 8 * time, -2 + 4 * time);
    }

    /// <summary>Evaluates a moving source local with a fixed non-cardinal rotation.</summary>
    /// <param name="time">A value in zero through one.</param>
    /// <returns>The unchanged source local matrix.</returns>
    private static Matrix4x4 Child(float time)
    {
        return Matrix4x4.CreateRotationZ(.2f) *
               Matrix4x4.CreateTranslation(-2 + 4 * time, .25f - .5f * time, .125f);
    }

    /// <summary>Builds the second stored destination factor after a known local translation change and exact row halving.</summary>
    /// <param name="time">The common stored fixture time.</param>
    /// <returns>The factor following the scale-two helper.</returns>
    private static Matrix4x4 HalfChangedChild(float time)
    {
        var child = Child(time);
        child.M41 += MathF.ScaleB(1, -13);
        return Matrix4x4.CreateScale(.5f) * child;
    }

    /// <summary>Encloses the fixture's componentwise affine motion without assigning independent source and target times.</summary>
    /// <param name="first">First stored matrix.</param>
    /// <param name="last">Last stored matrix.</param>
    /// <returns>The complete endpoint hull for this affine-in-time fixture.</returns>
    private static SceneAffineMatrixEnvelope Hull(Matrix4x4 first, Matrix4x4 last)
    {
        var lanes = new B[16];
        for (var lane = 0; lane < 16; lane++)
        {
            lanes[lane] = B.FromBounds(Math.Min(first[lane / 4, lane % 4], last[lane / 4, lane % 4]),
                Math.Max(first[lane / 4, lane % 4], last[lane / 4, lane % 4]));
        }

        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Executes native-library, scalar or explicitly fused stored matrix products independently of proof code.</summary>
    /// <param name="left">Actual left matrix.</param>
    /// <param name="right">Actual right matrix.</param>
    /// <param name="schedule">Zero selects the library, one scalar and two fused products.</param>
    /// <returns>The stored product.</returns>
    private static Matrix4x4 Product(Matrix4x4 left, Matrix4x4 right, int schedule)
    {
        if (schedule == 0)
        {
            return left * right;
        }

        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            result[row, column] = schedule == 1
                ? left[row, 0] * right[0, column] + left[row, 1] * right[1, column] +
                  left[row, 2] * right[2, column] + left[row, 3] * right[3, column]
                : MathF.FusedMultiplyAdd(left[row, 0], right[0, column], MathF.FusedMultiplyAdd(left[row, 1],
                    right[1, column],
                    MathF.FusedMultiplyAdd(left[row, 2], right[2, column], left[row, 3] * right[3, column])));
        }

        return result;
    }

    /// <summary>Compares every actual destination component with ideal output applied after the completed source world matrix.</summary>
    /// <param name="source">Actual stored source world.</param>
    /// <param name="destination">Actual stored destination world.</param>
    /// <param name="output">Ideal output transform.</param>
    /// <param name="proof">Complete direct comparison evidence.</param>
    private static void Check(Matrix4x4 source, Matrix4x4 destination, Matrix4x4 output, SceneHierarchyNodeError proof)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var converted = (double)source[row, 0] * output[0, column] + (double)source[row, 1] * output[1, column] +
                            (double)source[row, 2] * output[2, column] + (double)source[row, 3] * output[3, column];
            Assert.InRange(Math.Abs(destination[row, column] - converted), 0,
                proof.RuntimeComparisonErrors[row * 4 + column]);
        }
    }
}
