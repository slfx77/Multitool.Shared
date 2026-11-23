// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks written quaternion correlation, actual stored matrix arithmetic and optional evidence ownership.</summary>
public sealed class SceneTrsPointEvidenceTests
{
    private const float Mismatch = 1f / 1048576;
    private static readonly Matrix4x4 Projection = Matrix4x4.Identity with { M32 = 1 };
    private static readonly Vector3 Translation = new(1, -2, .25f);
    private static readonly int[] RootParent = [-1];
    private static readonly int[] PairParents = [-1, 0];
    private static readonly Vector3 HelperTranslation = new(.25f, -.5f, .75f);

    /// <summary>Opposite W responses cancel before boxing while actual ordinary matrix and scale stores remain enclosed.</summary>
    /// <param name="scaleX">An unchanged positive unit or negative nonunit scale.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-2f)]
    public void ProjectedWrittenImageRetainsQuaternionCancellation(float scaleX)
    {
        var token = TestContext.Current.CancellationToken;
        var q = QuaternionBox(32);
        Bound[] t = [Bound.Exact(Translation.X), Bound.Exact(Translation.Y), Bound.Exact(Translation.Z)];
        Bound[] s = [Bound.Exact(scaleX), Bound.Exact(.75f), Bound.Exact(1.25f)];
        var original = Local(q, t, s);
        var enriched = SceneTrsLocalImages.WithPointEvidence(original, q, t, s);
        Assert.Same(original.Components, enriched.Components);
        var evidence = Assert.IsType<SceneTrsPointEvidence>(enriched.TrsPointEvidence);
        Bound[] point = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        var projection = LinearProjection(Projection);
        var before = Project(original, point, Projection);
        var after = before.ToArray();

        Assert.True(evidence.TryContractProjected(point, projection, after, token));

        Assert.True(after[1].High - after[1].Low < .75 * (before[1].High - before[1].Low),
            $"Projected Y width {after[1].High - after[1].Low:R}; coefficient-box width {before[1].High - before[1].Low:R}.");
        for (var w = (float)q[3].Low; w <= q[3].High; w = MathF.BitIncrement(w))
        {
            var matrix = Matrix4x4.CreateScale(scaleX, .75f, 1.25f) *
                         Matrix4x4.CreateFromQuaternion(new Quaternion(.5f, .5f, .5f, w)) *
                         Matrix4x4.CreateTranslation(Translation);
            var actual = Map(Apply(Vector3.UnitX, matrix), Projection);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(actual[axis], after[axis].Low, after[axis].High);
            }
        }
    }

    /// <summary>The attachment owns copied operands and never changes the original matrix or caller buffers.</summary>
    [Fact]
    public void EvidenceRetainsOriginalOperandsAfterCallerMutation()
    {
        var token = TestContext.Current.CancellationToken;
        var q = QuaternionBox(32);
        Bound[] t = [Bound.Exact(1), Bound.Exact(-2), Bound.Exact(.25)];
        Bound[] s = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        var original = Local(q, t, s);
        var originalComponents = original.Components.ToArray();
        var enriched = SceneTrsLocalImages.WithPointEvidence(original, q, t, s);
        var evidence = Assert.IsType<SceneTrsPointEvidence>(enriched.TrsPointEvidence);
        Bound[] point = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        var projection = LinearProjection(Projection);
        var expected = Project(original, point, Projection);
        Assert.True(evidence.TryContractProjected(point, projection, expected, token));
        q[0] = Bound.Exact(double.NaN);
        t[1] = Bound.Exact(100);
        s[0] = Bound.Exact(-100);
        var actual = Project(original, point, Projection);

        Assert.True(evidence.TryContractProjected(point, projection, actual, token));

        Assert.Equal(expected, actual);
        Assert.Equal(originalComponents, original.Components);
        Assert.Null(original.TrsPointEvidence);
    }

    /// <summary>Optional unsupported domains retain the exact existing owner rather than broadening or replacing it.</summary>
    [Fact]
    public void UnsupportedAttachmentKeepsOriginalEnvelope()
    {
        var original = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Bound[] t = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0)];
        Bound[] s = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        Assert.Same(original, SceneTrsLocalImages.WithPointEvidence(original, [], t, s));
        var q = QuaternionBox(0);
        q[0] = Bound.Exact(double.NaN);
        Assert.Same(original, SceneTrsLocalImages.WithPointEvidence(original, q, t, s));
        q[0] = Bound.Exact(float.MaxValue);
        Assert.Same(original, SceneTrsLocalImages.WithPointEvidence(original, q, t, s));
        q[0] = Bound.Exact(.5 + Math.ScaleB(1d, -26));
        Assert.Same(original, SceneTrsLocalImages.WithPointEvidence(original, q, t, s));
        Assert.Null(original.TrsPointEvidence);
    }

    /// <summary>Disjoint later lanes, nonfinite coefficients and cancellation cannot publish partial images.</summary>
    [Fact]
    public void FailedAndCanceledQueriesRetainAllOriginalLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var q = QuaternionBox(0);
        Bound[] t = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0)];
        Bound[] s = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        var evidence =
            Assert.IsType<SceneTrsPointEvidence>(SceneTrsLocalImages.WithPointEvidence(Local(q, t, s), q, t, s)
                .TrsPointEvidence);
        Bound[] point = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        var projection = LinearProjection(Projection);
        Bound[] result = [Bound.FromBounds(-100, 100), Bound.FromBounds(-100, 100), Bound.Exact(1000)];
        var before = result.ToArray();
        Assert.False(evidence.TryContractProjected(point, projection, result, token));
        Assert.Equal(before, result);
        projection[0] = Bound.Exact(double.PositiveInfinity);
        Assert.False(evidence.TryContractProjected(point, projection, result, token));
        Assert.Equal(before, result);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            evidence.TryContractProjected(point, projection, result, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal(before, result);
    }

    /// <summary>
    ///     A shared dyadic point offset cancels through a fixed projection before its occurrences are boxed
    ///     independently.
    /// </summary>
    /// <param name="sign">Either orientation of the exact opposite local coefficients.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ProjectedRemainderRetainsSharedPointCancellation(int sign)
    {
        const double epsilon = 1d / 1024;
        Bound[] point = [Bound.FromBounds(-epsilon, epsilon), Bound.Exact(0), Bound.Exact(0)];
        Bound[] defect =
        [
            Bound.Exact(sign), Bound.Exact(-sign), Bound.Exact(0),
            Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(0)
        ];
        var projection = LinearProjection(Matrix4x4.Identity with { M21 = 1 });
        var result = new Bound[3];

        Assert.True(SceneHierarchyPointComparison.TryEncloseProjectedRemainder(point, defect, projection, result,
            TestContext.Current.CancellationToken));

        // The first exact coordinate is x*sign+x*(-sign)=0. Boxing those two occurrences first gives
        // [-2*epsilon,2*epsilon]; only outward arithmetic slack should remain after the intersection.
        Assert.InRange(0d, result[0].Low, result[0].High);
        Assert.True(result[0].Magnitude() < epsilon / 1024);
        foreach (var x in new[] { -epsilon, 0, epsilon })
        {
            Assert.InRange(-sign * x, result[1].Low, result[1].High);
            Assert.InRange(0d, result[2].Low, result[2].High);
        }
    }

    /// <summary>All independent dyadic corners remain enclosed without assuming opposite matrix coefficients share a value.</summary>
    [Fact]
    public void ProjectedRemainderContainsIndependentDyadicCorners()
    {
        Bound[] point = [Bound.FromBounds(-.125, .125), Bound.FromBounds(-.25, .25), Bound.FromBounds(-.5, .5)];
        Bound[] defect =
        [
            Bound.FromBounds(.5, .75), Bound.FromBounds(-.75, -.5), Bound.Exact(.25),
            Bound.Exact(.5), Bound.Exact(.25), Bound.Exact(-.5), Bound.Exact(-.125), Bound.Exact(.5), Bound.Exact(.75)
        ];
        var projection = LinearProjection(Matrix4x4.Identity with { M12 = 1, M21 = 1, M32 = -.5f });
        var result = new Bound[3];

        Assert.True(SceneHierarchyPointComparison.TryEncloseProjectedRemainder(point, defect, projection, result,
            TestContext.Current.CancellationToken));

        for (var corner = 0; corner < 32; corner++)
        {
            var x = (corner & 1) == 0 ? -.125 : .125;
            var y = (corner & 2) == 0 ? -.25 : .25;
            var z = (corner & 4) == 0 ? -.5 : .5;
            var first = (corner & 8) == 0 ? .5 : .75;
            var second = (corner & 16) == 0 ? -.75 : -.5;
            // Expanded literal coefficients are exact binary64 dyadics, independent of production interval dots.
            double[] expected =
            [
                (first + second) * x + .75 * y + .375 * z,
                (first + second - .125) * x + y, .25 * x - .5 * y + .75 * z
            ];
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(expected[axis], result[axis].Low, result[axis].High);
            }
        }
    }

    /// <summary>Nonfinite later coefficients, invalid shapes and cancellation leave every projected output lane unchanged.</summary>
    [Fact]
    public void ProjectedRemainderFailureAndCancellationPreserveAllLanes()
    {
        Bound[] point = [Bound.FromBounds(-1, 1), Bound.Exact(0), Bound.Exact(0)];
        var defect = LinearProjection(Matrix4x4.Identity);
        var projection = LinearProjection(Matrix4x4.Identity);
        Bound[] result = [Bound.Exact(11), Bound.Exact(12), Bound.Exact(13)];
        var before = result.ToArray();
        defect[8] = Bound.Exact(double.PositiveInfinity);
        Assert.False(SceneHierarchyPointComparison.TryEncloseProjectedRemainder(point, defect, projection, result,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, result);
        Assert.Throws<ArgumentException>(() => SceneHierarchyPointComparison.TryEncloseProjectedRemainder(
            [], defect, projection, result, TestContext.Current.CancellationToken));
        Assert.Equal(before, result);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyPointComparison.TryEncloseProjectedRemainder(
                point, defect, projection, result, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal(before, result);
    }

    /// <summary>Overflow in the new coefficient association retains a finite original-association fallback unchanged.</summary>
    [Fact]
    public void ProjectedCoefficientOverflowRetainsFiniteOriginalFallback()
    {
        var large = Math.ScaleB(1d, 600);
        var tiny = Math.ScaleB(1d, -600);
        Bound[] point = [Bound.Exact(tiny), Bound.Exact(0), Bound.Exact(0)];
        var defect = LinearProjection(Matrix4x4.Identity);
        var projection = LinearProjection(Matrix4x4.Identity);
        defect[0] = projection[0] = Bound.Exact(large);
        // (tiny*large)*large is finite, while regrouping large*large overflows binary64.
        var original = point[0] * defect[0] * projection[0];
        Assert.True(double.IsFinite(original.Low) && double.IsFinite(original.High));
        Assert.InRange(large, original.Low, original.High);
        Bound[] result = [original, Bound.Exact(0), Bound.Exact(0)];
        var before = result.ToArray();

        Assert.False(SceneHierarchyPointComparison.TryEncloseProjectedRemainder(point, defect, projection, result,
            TestContext.Current.CancellationToken));

        Assert.Equal(before, result);
    }

    /// <summary>
    ///     The real centered hierarchy retains local translation and the full uncertain-parent remainder in both native
    ///     precisions.
    /// </summary>
    /// <param name="precision">The independently executed native source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void CenteredHierarchyRetainsTranslationAndUncertainProjection(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var sourceQ = QuaternionBox(4);
        var writtenQ = QuaternionBox(8);
        var pose = NativePose(sourceQ, precision, token);
        Bound[] translation =
            [Bound.Exact(Translation.X), Bound.Exact(Translation.Y + Mismatch), Bound.Exact(Translation.Z)];
        Bound[] scale = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        var plain = Local(writtenQ, translation, scale);
        var enriched = SceneTrsLocalImages.WithPointEvidence(plain, writtenQ, translation, scale);
        var projection = SceneAffineMatrixEnvelope.FromMatrix(Projection).Components.ToArray();
        projection[5] = Bound.FromBounds(.75, 1.25);
        var outputImage = new SceneAffineMatrixEnvelope(projection);
        var output = new SceneHierarchyOutputTransform(outputImage, outputImage, new double[16]);
        Bound[] point = [Bound.FromBounds(.75, 1.25), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var before = HierarchyBound(pose, plain, output, point, false, token);
        var after = HierarchyBound(pose, enriched, output, point, false, token);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis], 0, before[axis]);
        }

        var points = Samples(point[0]);
        var sourceValues = Samples(sourceQ[3]);
        var writtenValues = Samples(writtenQ[3]);
        float[] parentValues = [.75f, 1, 1.25f];
        for (var sample = 0; sample < 81; sample++)
        {
            AssertExecutedComparison(precision, points[sample % 3], sourceValues[sample / 3 % 3],
                writtenValues[sample / 9 % 3], after, token, Projection with { M22 = parentValues[sample / 27] });
        }
    }

    /// <summary>
    ///     Written local cancellation survives the uncertain-parent remainder rather than being boxed again as
    ///     independent matrix lanes.
    /// </summary>
    /// <param name="precision">The independently executed native source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void LocalWrittenCancellationTightensUncertainParentRemainder(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var sourceQ = QuaternionBox(4);
        var writtenQ = QuaternionBox(4096);
        var pose = NativePose(sourceQ, precision, token);
        Bound[] translation =
            [Bound.Exact(Translation.X), Bound.Exact(Translation.Y + Mismatch), Bound.Exact(Translation.Z)];
        Bound[] scale = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        var plain = Local(writtenQ, translation, scale);
        var enriched = SceneTrsLocalImages.WithPointEvidence(plain, writtenQ, translation, scale);
        var projection = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        projection[5] = Bound.FromBounds(.5, 1.5);
        var outputImage = new SceneAffineMatrixEnvelope(projection);
        var output = new SceneHierarchyOutputTransform(outputImage, outputImage, new double[16]);
        Bound[] point = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(1), Bound.Exact(1)];
        var before = HierarchyBound(pose, plain, output, point, false, token);
        var after = HierarchyBound(pose, enriched, output, point, false, token);

        // For p=(1,0,1) and q=(.5,.5,.5,w), the exact-real quaternion polynomial's Y dot is one.
        // Its opposite W terms cancel before parent uncertainty; actual matrix-store losses remain charged.
        var writtenWidth = writtenQ[3].High - writtenQ[3].Low;
        Assert.True(after[1] < .1 * writtenWidth,
            $"Local Y remainder {after[1]:R}; independent written W width {writtenWidth:R}.");
        Assert.True(after[1] < before[1]);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis], 0, before[axis]);
        }

        float[] parentValues = [.5f, 1, 1.5f];
        var samplePoint = new Vector3(1, 0, 1);
        foreach (var nativeW in Samples(sourceQ[3]))
        {
            foreach (var writtenW in Samples(writtenQ[3]))
            {
                foreach (var parentY in parentValues)
                {
                    var mapped = Matrix4x4.Identity with { M22 = parentY };
                    var native = Frame(new Quaternion(.5f, .5f, .5f, nativeW), precision)
                        .ComposeWorld(Matrix4x4.Identity, token);
                    var written = Matrix4x4.CreateFromQuaternion(new Quaternion(.5f, .5f, .5f, writtenW)) *
                                  Matrix4x4.CreateTranslation(Translation.X, Translation.Y + Mismatch, Translation.Z) *
                                  mapped;
                    var sourcePoint = Map(Apply(samplePoint, native), mapped);
                    var writtenPoint = Apply(samplePoint, written);
                    for (var axis = 0; axis < 3; axis++)
                    {
                        Assert.InRange(Math.Abs(writtenPoint[axis] - sourcePoint[axis]), 0, after[axis]);
                    }
                }
            }
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            HierarchyBound(pose, enriched, output, point, false, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal(HierarchyBound(pose, enriched, output, point, false, token), after);
    }

    /// <summary>
    ///     The complete hierarchy improves only with a qualified single written factor and retains independent native
    ///     choices.
    /// </summary>
    /// <param name="precision">Native source execution precision.</param>
    /// <param name="intervalPoint">Whether the common point also has independent uncertainty.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void SingleWrittenFactorImprovesCompleteNativeComparison(SceneGranny2Precision precision, bool intervalPoint)
    {
        var token = TestContext.Current.CancellationToken;
        var sourceQ = QuaternionBox(16);
        var pose = NativePose(sourceQ, precision, token);
        var writtenQ = QuaternionBox(32);
        Bound[] t = [Bound.Exact(Translation.X), Bound.Exact(Translation.Y + Mismatch), Bound.Exact(Translation.Z)];
        Bound[] s = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        var plain = Local(writtenQ, t, s);
        var enriched = SceneTrsLocalImages.WithPointEvidence(plain, writtenQ, t, s);
        var outputImage = SceneAffineMatrixEnvelope.FromMatrix(Projection);
        var output = new SceneHierarchyOutputTransform(outputImage, outputImage, new double[16]);
        Bound[] point =
        [
            intervalPoint ? Bound.FromBounds(.75, 1.25) : Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)
        ];
        var before = HierarchyBound(pose, plain, output, point, false, token);
        var after = HierarchyBound(pose, enriched, output, point, false, token);

        Assert.True(after[1] < before[1], $"Written refinement {after[1]:R}; plain coefficient bound {before[1]:R}.");
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis], 0, before[axis]);
        }

        Assert.Equal(HierarchyBound(pose, plain, output, point, true, token),
            HierarchyBound(pose, enriched, output, point, true, token));
        foreach (var x in Samples(point[0]))
        foreach (var nativeW in Samples(sourceQ[3]))
        foreach (var writtenW in Samples(writtenQ[3]))
        {
            AssertExecutedComparison(precision, x, nativeW, writtenW, after, token);
        }
    }

    /// <summary>
    ///     Two enriched child factors refine the actual parent-chain comparison without changing its executed world
    ///     products.
    /// </summary>
    /// <param name="precision">The independent native source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void TwoWrittenFactorsImproveActualParentChain(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var sourceQ = QuaternionBox(16);
        var writtenQ = QuaternionBox(64);
        var pose = ParentPose(sourceQ, precision, token);
        var childTranslation = Translation - HelperTranslation + new Vector3(0, Mismatch, 0);
        Bound[] childT =
            [Bound.Exact(childTranslation.X), Bound.Exact(childTranslation.Y), Bound.Exact(childTranslation.Z)];
        Bound[] helperT =
            [Bound.Exact(HelperTranslation.X), Bound.Exact(HelperTranslation.Y), Bound.Exact(HelperTranslation.Z)];
        Bound[] identityQ = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        Bound[] scale = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        var child = Local(writtenQ, childT, scale);
        var helper = Local(identityQ, helperT, scale);
        var outputImage = SceneAffineMatrixEnvelope.FromMatrix(Projection);
        var output = new SceneHierarchyOutputTransform(outputImage, outputImage, new double[16]);
        Bound[] point = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var before = ParentHierarchyBound(pose, child, helper, output, point, token);
        var after = ParentHierarchyBound(pose, SceneTrsLocalImages.WithPointEvidence(child, writtenQ, childT, scale),
            SceneTrsLocalImages.WithPointEvidence(helper, identityQ, helperT, scale), output, point, token);

        Assert.True(after[1] < before[1], $"Two-factor bound {after[1]:R}; original {before[1]:R}.");
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis], 0, before[axis]);
        }

        var parent = Matrix4x4.CreateTranslation(HelperTranslation);
        var second = Matrix4x4.CreateTranslation(HelperTranslation);
        foreach (var nativeW in Samples(sourceQ[3]))
        foreach (var writtenW in Samples(writtenQ[3]))
        {
            var native = Frame(new Quaternion(.5f, .5f, .5f, nativeW), precision).ComposeWorld(parent, token);
            var first = Matrix4x4.CreateFromQuaternion(new Quaternion(.5f, .5f, .5f, writtenW)) *
                        Matrix4x4.CreateTranslation(childTranslation);
            var written = first * second * parent * Projection;
            var sourcePoint = Map(Apply(Vector3.UnitX, native), Projection);
            var writtenPoint = Apply(Vector3.UnitX, written);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(Math.Abs(writtenPoint[axis] - sourcePoint[axis]), 0, after[axis]);
            }

            if (BitConverter.SingleToInt32Bits(nativeW) == BitConverter.SingleToInt32Bits(.5f) &&
                BitConverter.SingleToInt32Bits(writtenW) == BitConverter.SingleToInt32Bits(.5f))
            {
                Assert.Equal(Mismatch, Math.Abs(writtenPoint[1] - sourcePoint[1]));
            }
        }
    }

    /// <summary>Retains a real native parent while widening the leaf world cut to expose complete local-chain contraction.</summary>
    /// <param name="q">The child's native quaternion window.</param>
    /// <param name="precision">Native arithmetic precision.</param>
    /// <param name="token">The test cancellation token.</param>
    /// <returns>The admitted two-node native pose.</returns>
    private static SceneSourcePoseEnclosure ParentPose(Bound[] q, SceneGranny2Precision precision,
        CancellationToken token)
    {
        var parentFrame = new SceneGranny2Frame(
            new SceneGrannySrt(HelperTranslation, Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, precision);
        var parentBounds = SceneGranny2FrameBounds.FromFrame(parentFrame, token);
        var parentLocal = SceneGranny2TransformBounds.BuildLocalComposite(parentBounds, token);
        var parentWorld = SceneGranny2TransformBounds.ComposeWorld(parentBounds,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);
        var childFrame = Frame(new Quaternion(.5f, .5f, .5f, .5f), precision);
        var lanes = SceneGranny2FrameBounds.FromFrame(childFrame, token).Lanes.ToArray();
        for (var lane = 0; lane < q.Length; lane++)
        {
            lanes[3 + lane] = q[lane];
        }

        var childBounds = new SceneGranny2FrameBounds(lanes, childFrame.Components, precision);
        var childLocal = SceneGranny2TransformBounds.BuildLocalComposite(childBounds, token);
        var childWorld = SceneGranny2TransformBounds.ComposeWorld(childBounds, parentWorld, token).Components.ToArray();
        for (var lane = 0; lane < childWorld.Length; lane++)
        {
            if ((lane & 3) != 3)
            {
                childWorld[lane] = Bound.FromBounds(childWorld[lane].Low - 1, childWorld[lane].High + 1);
            }
        }

        var document = new ModelDocument("granny2", "two written factors", [new SceneDefinition("scene", [0])],
            [new SceneNode("parent", parentFrame, [1]), new SceneNode("child", childFrame)], []);
        return new SceneSourcePoseEnclosure(document, null, 0, 1, [parentLocal, childLocal],
            [parentWorld, new SceneAffineMatrixEnvelope(childWorld)], [], [parentBounds, childBounds], PairParents);
    }

    /// <summary>Runs the real two-node certificate with two executed factors before the existing written parent.</summary>
    /// <param name="pose">The matching original source pose.</param>
    /// <param name="first">Actual child factor.</param>
    /// <param name="second">Actual helper factor.</param>
    /// <param name="output">Shared output identity.</param>
    /// <param name="point">The queried point.</param>
    /// <param name="token">The test cancellation token.</param>
    /// <returns>The complete three-axis native comparison.</returns>
    private static double[] ParentHierarchyBound(SceneSourcePoseEnclosure pose, SceneAffineMatrixEnvelope first,
        SceneAffineMatrixEnvelope second, SceneHierarchyOutputTransform output, Bound[] point, CancellationToken token)
    {
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(pose.WorldMatrices,
        [
            new SceneHierarchyDestinationNode(null, [pose.LocalMatrices[0]]),
            new SceneHierarchyDestinationNode(0, [first, second])
        ], output, token);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[1].DestinationPointComparison);
        var errors = new double[3];
        Assert.True(comparison.TryEnclose(point, output, errors, token));
        Assert.True(comparison.TryContractNative(pose, 1, point, output, errors, [], [], token));
        return errors;
    }

    /// <summary>Checks one independently chosen native/written execution and retains the deliberate translation mismatch.</summary>
    /// <param name="precision">Native arithmetic precision.</param>
    /// <param name="x">Point coordinate.</param>
    /// <param name="nativeW">Independently selected native quaternion W.</param>
    /// <param name="writtenW">Written quaternion W.</param>
    /// <param name="errors">The complete hierarchy bound.</param>
    /// <param name="token">The test cancellation token.</param>
    /// <param name="projection">An independently selected parent realization, or the original fixed projection.</param>
    private static void AssertExecutedComparison(SceneGranny2Precision precision, float x, float nativeW,
        float writtenW,
        double[] errors, CancellationToken token, Matrix4x4? projection = null)
    {
        var mapped = projection ?? Projection;
        var point = new Vector3(x, 0, 0);
        var native = Frame(new Quaternion(.5f, .5f, .5f, nativeW), precision).ComposeWorld(Matrix4x4.Identity, token);
        var written = Matrix4x4.CreateFromQuaternion(new Quaternion(.5f, .5f, .5f, writtenW)) *
                      Matrix4x4.CreateTranslation(Translation.X, Translation.Y + Mismatch, Translation.Z) * mapped;
        var sourcePoint = Map(Apply(point, native), mapped);
        var writtenPoint = Apply(point, written);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(Math.Abs(writtenPoint[axis] - sourcePoint[axis]), 0, errors[axis]);
        }

        if (BitConverter.SingleToInt32Bits(nativeW) == BitConverter.SingleToInt32Bits(.5f) &&
            BitConverter.SingleToInt32Bits(writtenW) == BitConverter.SingleToInt32Bits(.5f))
        {
            Assert.Equal((double)Mismatch * mapped.M22, Math.Abs(writtenPoint[1] - sourcePoint[1]));
        }
    }

    /// <summary>Builds actual admitted TRS matrix bounds before attaching any optional evidence.</summary>
    /// <param name="q">Stored quaternion domain.</param>
    /// <param name="t">Translation domain.</param>
    /// <param name="s">Scale domain.</param>
    /// <returns>The original coefficient-only envelope.</returns>
    private static SceneAffineMatrixEnvelope Local(Bound[] q, Bound[] t, Bound[] s)
    {
        Assert.True(SceneTrsLocalImages.TryEnclose(q, t, s, out var matrix));
        return new SceneAffineMatrixEnvelope(matrix);
    }

    /// <summary>Varies the stored W lane around one half while retaining exact XYZ halves.</summary>
    /// <param name="steps">Adjacent Float32 encodings on each side.</param>
    /// <returns>Four actual component ranges.</returns>
    private static Bound[] QuaternionBox(int steps)
    {
        return
        [
            Bound.Exact(.5), Bound.Exact(.5), Bound.Exact(.5), Bound.FromBounds(
                BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) - steps),
                BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) + steps))
        ];
    }

    /// <summary>Copies a supplied output's three linear columns without its translation.</summary>
    /// <param name="matrix">The unchanged output matrix.</param>
    /// <returns>Nine row-major coefficients.</returns>
    private static Bound[] LinearProjection(Matrix4x4 matrix)
    {
        return
        [
            Bound.Exact(matrix.M11), Bound.Exact(matrix.M12), Bound.Exact(matrix.M13),
            Bound.Exact(matrix.M21), Bound.Exact(matrix.M22), Bound.Exact(matrix.M23),
            Bound.Exact(matrix.M31), Bound.Exact(matrix.M32), Bound.Exact(matrix.M33)
        ];
    }

    /// <summary>Completes the independent coefficient-box point image used as the mandatory baseline.</summary>
    /// <param name="local">The original local.</param>
    /// <param name="point">Three input lanes.</param>
    /// <param name="projection">The unchanged output matrix.</param>
    /// <returns>Three projected baseline intervals.</returns>
    private static Bound[] Project(SceneAffineMatrixEnvelope local, Bound[] point, Matrix4x4 projection)
    {
        Bound[] input = [point[0], point[1], point[2], Bound.Exact(1)];
        var intermediate = new Bound[4];
        var result = new Bound[4];
        Assert.True(SceneHierarchyPointComparison.TransformPoint(input, local, intermediate));
        Assert.True(SceneHierarchyPointComparison.TransformPoint(intermediate,
            SceneAffineMatrixEnvelope.FromMatrix(projection), result));
        return result[..3];
    }

    /// <summary>Supplies native frame execution without imposing unit length or written/source equality.</summary>
    /// <param name="q">Actual native quaternion.</param>
    /// <param name="precision">Native arithmetic precision.</param>
    /// <returns>The original translation-and-rotation frame.</returns>
    private static SceneGranny2Frame Frame(Quaternion q, SceneGranny2Precision precision)
    {
        return new SceneGranny2Frame(new SceneGrannySrt(Translation, q, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation, precision);
    }

    /// <summary>Retains valid native locals while widening only complete world cuts to expose the local contraction.</summary>
    /// <param name="q">Actual native quaternion ranges.</param>
    /// <param name="precision">Native arithmetic precision.</param>
    /// <param name="token">The test cancellation token.</param>
    /// <returns>One qualified source pose.</returns>
    private static SceneSourcePoseEnclosure NativePose(Bound[] q, SceneGranny2Precision precision,
        CancellationToken token)
    {
        var frame = Frame(new Quaternion(.5f, .5f, .5f, .5f), precision);
        var lanes = SceneGranny2FrameBounds.FromFrame(frame, token).Lanes.ToArray();
        for (var lane = 0; lane < q.Length; lane++)
        {
            lanes[3 + lane] = q[lane];
        }

        var bounds = new SceneGranny2FrameBounds(lanes, frame.Components, precision);
        var local = SceneGranny2TransformBounds.BuildLocalComposite(bounds, token);
        var world = SceneGranny2TransformBounds
            .ComposeWorld(bounds, SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token).Components.ToArray();
        for (var lane = 0; lane < world.Length; lane++)
        {
            if ((lane & 3) != 3)
            {
                world[lane] = Bound.FromBounds(world[lane].Low - 1, world[lane].High + 1);
            }
        }

        var document = new ModelDocument("granny2", "written point evidence", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", frame)], []);
        return new SceneSourcePoseEnclosure(document, null, 0, 1, [local], [new SceneAffineMatrixEnvelope(world)], [],
            [bounds], RootParent);
    }

    /// <summary>Runs complete original and optional hierarchy bounds, including the unchanged multi-factor fallback.</summary>
    /// <param name="pose">The exact native source owner.</param>
    /// <param name="local">Actual written local evidence.</param>
    /// <param name="output">The shared output owner.</param>
    /// <param name="point">The common point domain.</param>
    /// <param name="multiple">Whether a second executed identity factor excludes optional single-factor evidence.</param>
    /// <param name="token">The test cancellation token.</param>
    /// <returns>Complete three-axis comparison bounds.</returns>
    private static double[] HierarchyBound(SceneSourcePoseEnclosure pose, SceneAffineMatrixEnvelope local,
        SceneHierarchyOutputTransform output, Bound[] point, bool multiple, CancellationToken token)
    {
        SceneAffineMatrixEnvelope[] factors =
            multiple ? [local, SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)] : [local];
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(pose.WorldMatrices,
            [new SceneHierarchyDestinationNode(null, factors)], output, token);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[0].DestinationPointComparison);
        var errors = new double[3];
        Assert.True(comparison.TryEnclose(point, output, errors, token));
        Assert.True(comparison.TryContractNative(pose, 0, point, output, errors, [], [], token));
        return errors;
    }

    /// <summary>Returns independently chosen finite stored endpoints and a central sample.</summary>
    /// <param name="value">The sampled domain.</param>
    /// <returns>Three stored values.</returns>
    private static float[] Samples(Bound value)
    {
        return [(float)value.Low, (float)((value.Low + value.High) * .5), (float)value.High];
    }

    /// <summary>Applies the stored matrix using exact binary64 dots over this small dyadic fixture.</summary>
    /// <param name="point">The point sample.</param>
    /// <param name="matrix">The independently executed matrix.</param>
    /// <returns>Three point coordinates without an extra Float32 point store.</returns>
    private static double[] Apply(Vector3 point, Matrix4x4 matrix)
    {
        return Map([point.X, point.Y, point.Z], matrix);
    }

    /// <summary>Maps a complete point through the exact-real output comparison transform.</summary>
    /// <param name="point">Three point coordinates.</param>
    /// <param name="matrix">The output transform.</param>
    /// <returns>Three independently evaluated comparison coordinates.</returns>
    private static double[] Map(double[] point, Matrix4x4 matrix)
    {
        return
        [
            point[0] * matrix.M11 + point[1] * matrix.M21 + point[2] * matrix.M31 + matrix.M41,
            point[0] * matrix.M12 + point[1] * matrix.M22 + point[2] * matrix.M32 + matrix.M42,
            point[0] * matrix.M13 + point[1] * matrix.M23 + point[2] * matrix.M33 + matrix.M43
        ];
    }
}
