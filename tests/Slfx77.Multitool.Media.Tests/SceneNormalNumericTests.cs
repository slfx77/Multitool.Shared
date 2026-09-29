using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Media.Tests.SceneNormalTestScenes;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Independent analytic normal cases discriminate row conventions, reflection sign, complete blending and valid
///     singular animation.
/// </summary>
public sealed class SceneNormalNumericTests
{
    /// <summary>
    ///     A nonuniform scale transforms a covector inversely and preserves its perpendicular relation to a posed
    ///     tangent.
    /// </summary>
    [Fact]
    public void NonuniformRigidScaleUsesInverseTranspose()
    {
        var result = Evaluate(Rigid(Matrix4x4.CreateScale(2, 3, 4), Vector3.Normalize(new Vector3(1, 2, 3))));
        var actual = result.Normals.GetWorldNormals(0).Span[0];
        Near(Vector3.Normalize(new Vector3(6, 8, 9)), actual);
        Assert.InRange(Math.Abs(Vector3.Dot(actual, new Vector3(4, -3, 0))), 0, .000002f);
        Assert.Equal(new Vector3(2, 0, 0), result.Pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>A reflected shear requires the determinant sign; perpendicularity alone would also admit the opposite normal.</summary>
    [Fact]
    public void ReflectedShearKeepsTheSignedInverseTransposeDirection()
    {
        var matrix = new Matrix4x4(-2, 1, 0, 0, 0, 3, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var result = Evaluate(Rigid(matrix, Vector3.UnitY));
        var actual = result.Normals.GetWorldNormals(0).Span[0];
        Near(Vector3.Normalize(new Vector3(1, 2, 0)), actual);
        Assert.True(actual.X > 0 && actual.Y > 0);
        Assert.InRange(Math.Abs(Vector3.Dot(actual, new Vector3(-2, 1, 0))), 0, .000002f);
    }

    /// <summary>Inverting after complete weight blending intentionally differs from blending each joint's inverse transpose.</summary>
    [Fact]
    public void CompleteMapIsBlendedBeforeInversion()
    {
        var result = Evaluate(Skinned([Matrix4x4.CreateScale(2, 1, 1), Matrix4x4.CreateScale(1, 3, 1)],
            [0, 1], [.5f, .5f], Vector3.Normalize(new Vector3(1, 1, 0))));
        var actual = result.Normals.GetWorldNormals(0).Span[0];
        Near(new Vector3(.8f, .6f, 0), actual);
        Assert.True(Vector3.Distance(Vector3.Normalize(new Vector3(9, 8, 0)), actual) > .05f);
        Assert.Equal(new Vector3(1.5f, 0, 0), result.Pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Individually singular joint maps can sum to a defined normal map and must not be inverted separately.</summary>
    [Fact]
    public void SingularJointsCanProduceAWellDefinedBlend()
    {
        var result = Evaluate(Skinned([Matrix4x4.CreateScale(0, 3, 2), Matrix4x4.CreateScale(4, 0, 2)],
            [0, 1], [.25f, .75f], Vector3.Normalize(new Vector3(1, 2, 3))));
        Assert.Equal(SceneNormalStatus.Defined, result.Normals.GetStatus(0));
        Near(Vector3.Normalize(new Vector3(2, 16, 9)), result.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(new Vector3(3, 0, 0), result.Pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Two invertible joints can cancel an axis while position sampling remains valid and finite.</summary>
    [Fact]
    public void SingularBlendIsADrawDiagnosticWithFinitePosePositions()
    {
        var result = Evaluate(Skinned([Matrix4x4.Identity, Matrix4x4.CreateScale(-1, 1, 1)],
            [0, 1], [.5f, .5f], Vector3.UnitZ));
        Assert.Equal(SceneNormalStatus.SingularMap, result.Normals.GetStatus(0));
        Assert.Equal(3, result.Normals.GetDiagnostic(0).SingularVertexCount);
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Assert.Equal(Vector3.Zero, value));
        Assert.Equal(Vector3.Zero, result.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(1, result.Pose.Version);
    }

    /// <summary>The tenth distinct nonzero slot and repeated zero slots survive the complete map sum without pruning.</summary>
    [Fact]
    public void TenDistinctInfluencesAndRepeatedZeroSlotsRemainComplete()
    {
        var matrices = Enumerable.Repeat(Matrix4x4.Identity, 10).ToArray();
        matrices[9] = Matrix4x4.CreateScale(9, 1, 1);
        int[] slots = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 9, 0];
        float[] weights =
        [
            1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f,
            1 / 16f, 1 / 16f, 1 / 16f, 7 / 16f, 0, 0
        ];
        var result = Evaluate(Skinned(matrices, slots, weights, Vector3.Normalize(new Vector3(1, 1, 0))));
        Near(Vector3.Normalize(new Vector3(2, 9, 0)), result.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(new Vector3(4.5f, 0, 0), result.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(12, result.Pose.Document.Meshes[0].Primitives[0].SkinInfluences!.InfluencesPerVertex);
    }

    /// <summary>
    ///     Core rejects repeated nonzero joint weights before a normal workspace can exist; the normal policy does not
    ///     weaken that contract.
    /// </summary>
    [Fact]
    public void RepeatedNonzeroJointSlotsRemainInvalidSource()
    {
        var source = Skinned([Matrix4x4.Identity], [0, 0], [.5f, .5f], Vector3.UnitZ);
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(source, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Authored inverse binds multiply before joint worlds, and the mesh instance transform is not applied a second
    ///     time.
    /// </summary>
    [Fact]
    public void AuthoredInverseBindAndJointWorldUsePoseMultiplicationOrder()
    {
        var bind = new Matrix4x4(1, 2, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var result = Evaluate(Skinned([Matrix4x4.CreateScale(2, 3, 1)], [0], [1], Vector3.UnitY, [bind]));
        Near(Vector3.Normalize(new Vector3(-3, 1, 0)), result.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(new Vector3(2, 6, 0), result.Pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>
    ///     Reciprocal condition, including exact threshold equality, is an explicit normal policy independent of valid
    ///     finite positions.
    /// </summary>
    /// <param name="exponent">The power of two used for the small Z scale.</param>
    /// <param name="expected">The explicit default-policy result for this exact power of two.</param>
    [Theory]
    [InlineData(-39, SceneNormalStatus.Defined)]
    [InlineData(-40, SceneNormalStatus.IllConditionedMap)]
    [InlineData(-41, SceneNormalStatus.IllConditionedMap)]
    public void ConditionThresholdIsExplicitAndInclusive(int exponent, SceneNormalStatus expected)
    {
        var source = Rigid(Matrix4x4.CreateScale(1, 1, MathF.ScaleB(1, exponent)), Vector3.UnitZ);
        var result = Evaluate(source);
        Assert.Equal(expected, result.Normals.GetStatus(0));
        Assert.Equal(1, result.Pose.Version);
        var permitted = Evaluate(source, 0);
        Near(Vector3.UnitZ, permitted.Normals.GetWorldNormals(0).Span[0]);
    }

    /// <summary>
    ///     Uniform extreme finite scales do not become ill-conditioned merely because their absolute magnitudes are large
    ///     or small.
    /// </summary>
    /// <param name="scale">A finite uniform source scale.</param>
    [Theory]
    [InlineData(1e-30f)]
    [InlineData(1e30f)]
    [InlineData(-1e-30f)]
    public void ScaledArithmeticPreservesUniformExtremeDirections(float scale)
    {
        var result = Evaluate(Rigid(Matrix4x4.CreateScale(scale), Vector3.UnitZ));
        Near(scale < 0 ? -Vector3.UnitZ : Vector3.UnitZ, result.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(SceneNormalStatus.Defined, result.Normals.GetStatus(0));
    }
}
