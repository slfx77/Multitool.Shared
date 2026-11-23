// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks completed destination map inputs independently of the original source-relative position evidence.</summary>
public sealed class SceneSkinDestinationRuntimeMapTests
{
    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly Bound[] UnitX = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
    private static readonly Bound[] UnitZ = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];

    /// <summary>Changing authoritative source boxes cannot change a fixed destination's completed normal-map inputs.</summary>
    [Fact]
    public void SourceWidthDoesNotBecomeDestinationMapError()
    {
        var token = TestContext.Current.CancellationToken;
        var target = Matrix4x4.Identity with { M12 = .25f, M21 = .5f };
        var targetEnvelope = SceneAffineMatrixEnvelope.FromMatrix(target);
        var joints = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([Identity],
            [new SceneHierarchyDestinationNode(null, [targetEnvelope])], false, null, token);
        var broadComponents = targetEnvelope.Components.ToArray();
        broadComponents[1] = Bound.FromBounds(-2, 2);
        var firstPalette = SceneSkinPositionCertificate.PrepareSourcePalettes(joints, [Matrix4x4.Identity],
            [targetEnvelope], cancellationToken: token);
        var broadPalette = SceneSkinPositionCertificate.PrepareSourcePalettes(joints, [Matrix4x4.Identity],
            [new SceneAffineMatrixEnvelope(broadComponents)], cancellationToken: token);
        var first = SceneSkinPositionCertificate.PrepareInfluences(firstPalette, [0], [1], [1], token);
        var broad = SceneSkinPositionCertificate.PrepareInfluences(broadPalette, [0], [1], [1], token);
        var runtime = Assert.IsType<SceneAffineMatrixEnvelope>(first.DestinationRuntimeLinearMap);
        var other = Assert.IsType<SceneAffineMatrixEnvelope>(broad.DestinationRuntimeLinearMap);

        Assert.Equal(runtime.Components, other.Components);
        Assert.NotEqual(first.LinearMap.Reference.Components[1], broad.LinearMap.Reference.Components[1]);
        Assert.True(broad.LinearMap.DestinationErrors[1] > first.LinearMap.DestinationErrors[1] + 1);
        AssertContained(runtime, target);
        var aligned = SceneDirectionTransportCertificate.EncloseStoredNormalRange(UnitZ, runtime, new double[16],
            Vector3.UnitZ,
            cancellationToken: token);
        Assert.InRange(aligned.MaximumErrorDegrees, 0, .01);
        var changed = SceneDirectionTransportCertificate.EncloseStoredNormalRange(UnitX, runtime, new double[16],
            Vector3.UnitX,
            cancellationToken: token);
        // Solving [[1,.25],[.5,1]] * n = [1,0] gives a direction proportional to [1,-.5].
        var exactAngle = Math.Atan(.5) * 180 / Math.PI;
        Assert.InRange(exactAngle, 0, changed.MaximumErrorDegrees);
        Assert.InRange(changed.MaximumErrorDegrees, 25, 60);

        var position = SceneSkinPositionCertificate.Enclose(first, new Vector3(2, 3, 4), token);
        var matrixBefore = first.Matrix.ToArray();
        var refinementBefore = first.RefinementMatrix.ToArray();
        Assert.Same(runtime, first.DestinationRuntimeLinearMap);
        var again = SceneSkinPositionCertificate.Enclose(first, new Vector3(2, 3, 4), token);
        Assert.Equal(position.Position.ReferencePosition, again.Position.ReferencePosition);
        Assert.Equal(position.Position.SourceArithmeticErrors, again.Position.SourceArithmeticErrors);
        Assert.Equal(position.Position.DestinationErrors, again.Position.DestinationErrors);
        Assert.Equal(position.MaximumEuclideanDisplacement, again.MaximumEuclideanDisplacement);
        Assert.Equal(matrixBefore, first.Matrix.ToArray());
        Assert.Equal(refinementBefore, first.RefinementMatrix.ToArray());
    }

    /// <summary>
    ///     Signed, duplicate and zero slots retain actual written weights under separate and fused destination
    ///     reductions.
    /// </summary>
    [Fact]
    public void WrittenSlotArithmeticIsContainedWithoutRenormalization()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] targets =
        [
            Matrix4x4.CreateScale(2, 3, 4) with { M12 = .125f },
            Matrix4x4.CreateScale(1, 2, 3) with { M21 = .25f }
        ];
        var palette = Palette(targets, null, token);
        int[] indices = [0, 1, 0, 1];
        float[] sourceWeights = [.5f, .25f, .25f, 0];
        float[] writtenWeights = [.75f, -.125f, .5f, -0f];
        var owner = SceneSkinPositionCertificate.PrepareInfluences(palette, indices, sourceWeights, writtenWeights,
            token);
        var runtime = Assert.IsType<SceneAffineMatrixEnvelope>(owner.DestinationRuntimeLinearMap);
        for (var order = 0; order < 2; order++)
        {
            AssertContained(runtime, Blend(targets, indices, writtenWeights, order != 0, false));
            AssertContained(runtime, Blend(targets, indices, writtenWeights, order != 0, true));
        }

        Assert.InRange(2.375, runtime.Components[0].Low, runtime.Components[0].High);
        Assert.InRange(3.5, runtime.Components[5].Low, runtime.Components[5].High);
        Assert.InRange(4.625, runtime.Components[10].Low, runtime.Components[10].High);
        Assert.True(runtime.Components[0].Low > 2.3);
        var snapshot = runtime.Components.ToArray();
        Array.Fill(indices, int.MaxValue);
        Array.Fill(sourceWeights, float.NaN);
        Array.Fill(writtenWeights, float.PositiveInfinity);
        Assert.Equal(snapshot, owner.DestinationRuntimeLinearMap.Components);
        Assert.Throws<NotSupportedException>(() => ((IList<Bound>)runtime.Components)[0] = Bound.Exact(99));
    }

    /// <summary>
    ///     Bind and reflected output products are retained once in the destination hull and source conversion remains
    ///     separate.
    /// </summary>
    [Fact]
    public void OutputAndInverseBindAreAppliedExactlyOnce()
    {
        var token = TestContext.Current.CancellationToken;
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 4));
        var output = new SceneHierarchyOutputTransform(root, root, new double[16]);
        var world = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 1, 1));
        var joints = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([Identity],
            [new SceneHierarchyDestinationNode(null, [world])], false, output, token);
        var palette = SceneSkinPositionCertificate.PrepareSourcePalettes(joints, [Matrix4x4.CreateScale(.5f, 1, 1)],
            [Identity], output, token);
        var owner = SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [1], token);
        var runtime = Assert.IsType<SceneAffineMatrixEnvelope>(owner.DestinationRuntimeLinearMap);
        AssertContained(runtime, Matrix4x4.CreateScale(-2, 3, 4));
        Assert.InRange(runtime.Components[0].Low, -2.001, -1.999);
        Assert.InRange(runtime.Components[5].High, 2.999, 3.001);
        Assert.InRange(runtime.Components[10].High, 3.999, 4.001);
        Bound[] source = [Bound.Exact(1), Bound.Exact(2), Bound.Exact(3)];
        var normal = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, runtime, new double[16],
            new Vector3(1, 2, 3), output, cancellationToken: token);
        Assert.Equal(-1, normal.DestinationDeterminantSign);
        Assert.InRange(normal.MaximumErrorDegrees, 0, .01);
        Assert.InRange(Math.Sqrt(14), normal.SourceDocumentLength.Low, normal.SourceDocumentLength.High);
    }

    /// <summary>Subnormal palette lanes retain both gradual and flushed outcomes rather than declaring a copied lane exact.</summary>
    [Fact]
    public void CompletedInputsIncludeDenormalFlushing()
    {
        var token = TestContext.Current.CancellationToken;
        var target = Matrix4x4.Identity with { M12 = 8 * float.Epsilon };
        var palette = Palette([target], null, token);
        var owner = SceneSkinPositionCertificate.PrepareInfluences(palette, [0, 0], [1, 0], [1, 0], token);
        var runtime = Assert.IsType<SceneAffineMatrixEnvelope>(owner.DestinationRuntimeLinearMap);
        Assert.InRange(0d, runtime.Components[1].Low, runtime.Components[1].High);
        Assert.InRange(target.M12, runtime.Components[1].Low, runtime.Components[1].High);
        Assert.Equal(2, owner.InfluenceCount);
        Assert.Equal(Bound.Exact(0), runtime.Components[12]);
        Assert.Equal(Bound.Exact(1), runtime.Components[15]);
    }

    /// <summary>Optional destination preparation does not swallow original invalid-slot, overflow or cancellation failures.</summary>
    [Fact]
    public void OriginalAdmissionAndCancellationRemainRequired()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Palette([Matrix4x4.CreateScale(2)], null, token);
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.PrepareInfluences(palette,
            [0, 1], [1, 0], [1, 0], token));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.PrepareInfluences(palette,
            [0], [float.MaxValue], [float.MaxValue], token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [1], canceled)).CancellationToken);
        var owner = SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [1], token);
        Assert.NotNull(owner.DestinationRuntimeLinearMap);
        Assert.Same(owner.LinearMap, SceneSkinPositionCertificate.Enclose(owner, Vector3.Zero, token).LinearMap);
    }

    /// <summary>Creates destination root images and unrelated identity source references for each exact phase.</summary>
    /// <param name="targets">Actual stored destination roots.</param>
    /// <param name="output">Optional output-root context.</param>
    /// <param name="token">Cancellation for preparation.</param>
    /// <returns>The unchanged source/destination palette owner.</returns>
    private static SceneSkinPositionPalette Palette(Matrix4x4[] targets, SceneHierarchyOutputTransform? output,
        CancellationToken token)
    {
        var worlds = new SceneAffineMatrixEnvelope[targets.Length];
        var nodes = new SceneHierarchyDestinationNode[targets.Length];
        var binds = new Matrix4x4[targets.Length];
        for (var index = 0; index < targets.Length; index++)
        {
            worlds[index] = Identity;
            nodes[index] =
                new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(targets[index])]);
            binds[index] = Matrix4x4.Identity;
        }

        var joints = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, false, output, token);
        return SceneSkinPositionCertificate.PrepareSourcePalettes(joints, binds, worlds, output, token);
    }

    /// <summary>Executes an independent ordered or reversed Float32 weighted matrix with optional fused multiply-adds.</summary>
    /// <param name="palette">Concrete stored destination matrices.</param>
    /// <param name="indices">All ordered slots.</param>
    /// <param name="weights">Actual stored written weights.</param>
    /// <param name="reverse">Reverses reduction order.</param>
    /// <param name="fused">Selects fused arithmetic instead of separately rounded products and sums.</param>
    /// <returns>A completed linear map without weight normalization or another output transform.</returns>
    private static Matrix4x4 Blend(Matrix4x4[] palette, int[] indices, float[] weights, bool reverse, bool fused)
    {
        var result = Matrix4x4.Identity;
        for (var row = 0; row < 3; row++)
        {
            for (var axis = 0; axis < 3; axis++)
            {
                var sum = 0f;
                for (var ordinal = 0; ordinal < indices.Length; ordinal++)
                {
                    var slot = reverse ? indices.Length - 1 - ordinal : ordinal;
                    var value = palette[indices[slot]][row, axis];
                    sum = fused ? MathF.FusedMultiplyAdd(weights[slot], value, sum) : sum + weights[slot] * value;
                }

                result[row, axis] = sum;
            }
        }

        return result;
    }

    /// <summary>Checks a concrete destination matrix against every published linear lane and structural affine constant.</summary>
    /// <param name="runtime">The completed destination input domain.</param>
    /// <param name="actual">An independently evaluated matrix.</param>
    private static void AssertContained(SceneAffineMatrixEnvelope runtime, Matrix4x4 actual)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var axis = 0; axis < 3; axis++)
            {
                var value = runtime.Components[row * 4 + axis];
                Assert.InRange(actual[row, axis], value.Low, value.High);
            }

            Assert.Equal(Bound.Exact(0), runtime.Components[row * 4 + 3]);
        }

        Assert.Equal(Bound.Exact(0), runtime.Components[12]);
        Assert.Equal(Bound.Exact(0), runtime.Components[13]);
        Assert.Equal(Bound.Exact(0), runtime.Components[14]);
        Assert.Equal(Bound.Exact(1), runtime.Components[15]);
    }
}
