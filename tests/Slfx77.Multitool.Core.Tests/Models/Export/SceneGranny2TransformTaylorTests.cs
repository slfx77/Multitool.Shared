// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks native transform dispatch, retained source captures and independently derived matrix derivatives.</summary>
public sealed class SceneGranny2TransformTaylorTests
{
    /// <summary>
    ///     All native flag combinations enclose actual local, parent-composed and inverse-bind results in both
    ///     precisions.
    /// </summary>
    /// <param name="flags">The complete native component mask.</param>
    /// <param name="precision">The x87 operation policy.</param>
    [Theory]
    [InlineData(0, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(3, SceneGranny2Precision.Pc24)]
    [InlineData(4, SceneGranny2Precision.Pc24)]
    [InlineData(5, SceneGranny2Precision.Pc24)]
    [InlineData(6, SceneGranny2Precision.Pc24)]
    [InlineData(7, SceneGranny2Precision.Pc24)]
    [InlineData(0, SceneGranny2Precision.Pc53)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    [InlineData(3, SceneGranny2Precision.Pc53)]
    [InlineData(4, SceneGranny2Precision.Pc53)]
    [InlineData(5, SceneGranny2Precision.Pc53)]
    [InlineData(6, SceneGranny2Precision.Pc53)]
    [InlineData(7, SceneGranny2Precision.Pc53)]
    public void EveryDispatchEnclosesOriginalNativeExecution(int flags, SceneGranny2Precision precision)
    {
        var components = (SceneGranny2TransformComponents)flags;
        var token = TestContext.Current.CancellationToken;
        var parameter = Node.Parameter(Bound.FromBounds(.125, .375), 0);
        var frame = VariableFrame(parameter);
        var parent = MatrixNodes(Parent(0));
        parent[12] = parameter;
        var originalFrame = frame.ToArray();
        var originalParent = parent.ToArray();
        var inverse = new Matrix4x4(1, .125f, 0, 0, -.5f, 1, 0, 0, 0, .25f, -1, 0, 2, -3, .5f, 1);
        var composite = Sentinels();
        var world = Sentinels();
        var skin = Sentinels();
        SceneGranny2TransformTaylor.BuildLocalComposite(frame, components, precision, composite, token);
        SceneGranny2TransformTaylor.ComposeWorld(frame, components, precision, parent, world, token);
        SceneGranny2TransformTaylor.ComposeSkinMatrix(inverse, world, components, precision, skin, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            var time = .125f + sample / 64f;
            var local = Frame(time);
            var actualWorld = SceneGranny2TransformMath.ComposeWorld(local, Parent(time), components, precision, token);
            AssertMatrix(composite, SceneGranny2TransformMath.BuildLocalComposite(local, components, precision, token));
            AssertMatrix(world, actualWorld);
            AssertMatrix(skin,
                SceneGranny2TransformMath.ComposeSkinMatrix(inverse, actualWorld, components, precision, token));
        }

        Assert.Equal(Node.Constant(117), composite[16]);
        Assert.Equal(Node.Constant(117), world[16]);
        Assert.Equal(Node.Constant(117), skin[16]);
        Assert.Equal(originalFrame, frame);
        Assert.Equal(originalParent, parent);
        if (flags == 0)
        {
            Assert.Equal(parent, world[..16]);
        }
    }

    /// <summary>Literal row-vector shear and quadratic translation give independent local, world and skin derivatives.</summary>
    /// <param name="precision">The source arithmetic policy surrounding the exact reference.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ShearAndTranslationDerivativesMatchIndependentPolynomials(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var parent = MatrixNodes(new Matrix4x4(1, 0, 0, 0, 2, 1, 0, 0, 0, 0, 1, 0, 5, 6, 7, 1));
        var inverse = Matrix4x4.CreateTranslation(2, 3, 4);
        var result = new Node[16];
        var local = new Node[16];
        var skin = new Node[16];
        for (var sample = 1; sample <= 7; sample++)
        {
            var time = sample / 8d;
            var t = Node.Parameter(Bound.Exact(time), 0);
            var frame = FrameNodes(SceneGrannySrt.Identity);
            frame[0] = t.Multiply(t).StoreFloat32();
            frame[1] = t.Multiply(Node.Constant(2)).StoreFloat32();
            frame[2] = Node.Constant(3);
            frame[8] = t;
            SceneGranny2TransformTaylor.BuildLocalComposite(frame, SceneGranny2TransformComponents.ScaleShear,
                precision, local, token);
            SceneGranny2TransformTaylor.ComposeWorld(frame, SceneGranny2TransformComponents.ScaleShear,
                precision, parent, result, token);
            SceneGranny2TransformTaylor.ComposeSkinMatrix(inverse, result, SceneGranny2TransformComponents.ScaleShear,
                precision, skin, token);
            AssertReference(local[1], time, 1, 0);
            AssertReference(local[12], time * time, 2 * time, 2);
            // L = shear(M12=t), P = shear(M21=2), so (L*P).M11=1+2t and M12=t.
            AssertReference(result[0], 1 + 2 * time, 2, 0);
            AssertReference(result[1], time, 1, 0);
            AssertReference(result[12], time * time + 4 * time + 5, 2 * time + 4, 2);
            AssertReference(result[13], 2 * time + 6, 2, 0);
            AssertReference(result[14], 10, 0, 0);
            // The original bind translation adds 2*worldRow0 + 3*worldRow1 + 4*worldRow2.
            AssertReference(skin[12], time * time + 8 * time + 13, 2 * time + 8, 2);
            AssertReference(skin[13], 4 * time + 9, 4, 0);
            AssertReference(skin[14], 14, 0, 0);
        }
    }

    /// <summary>Translation-only dispatch copies the parent basis while differentiating its ordered translation products.</summary>
    /// <param name="precision">The retained x87 precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void TranslationOnlyRetainsParentAndAnalyticDerivatives(SceneGranny2Precision precision)
    {
        var t = Node.Parameter(Bound.Exact(.25), 0);
        var frame = FrameNodes(Frame(.25f));
        frame[0] = t;
        frame[1] = t.Multiply(Node.Constant(2));
        frame[2] = t.Multiply(Node.Constant(-1));
        var matrix = new Matrix4x4(2, 0, 1, 0, 3, 1, 0, 0, 0, 4, -1, 0, 5, 6, 7, 1);
        var parent = MatrixNodes(matrix);
        var result = new Node[16];
        SceneGranny2TransformTaylor.ComposeWorld(frame, SceneGranny2TransformComponents.Translation,
            precision, parent, result, TestContext.Current.CancellationToken);
        for (var lane = 0; lane < 12; lane++)
        {
            Assert.Equal(parent[lane], result[lane]);
        }

        AssertReference(result[12], 7, 8, 0);
        AssertReference(result[13], 5.5, -2, 0);
        AssertReference(result[14], 7.5, 2, 0);
        Assert.Equal(parent[15], result[15]);
    }

    /// <summary>Recorded source quaternion outputs remain enclosed without replacing nonunit amplitude or partial stores.</summary>
    /// <param name="precision">The independently captured source matrix precision.</param>
    /// <param name="m11">The captured local diagonal lane, distinct between PC24 and PC53.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1033954936)]
    [InlineData(SceneGranny2Precision.Pc53, 1033954934)]
    public void RetainedNativeMatrixCaptureIsEnclosed(SceneGranny2Precision precision, int m11)
    {
        // LcpNativeLocalMatrix01 input 0, as independently retained by SceneGranny2TransformMathTests.
        var local = new SceneGrannySrt(new Vector3(BitConverter.Int32BitsToSingle(1015482784),
                BitConverter.Int32BitsToSingle(1093404366), BitConverter.Int32BitsToSingle(1110456983)),
            new Quaternion(0, 0, BitConverter.Int32BitsToSingle(-1087519913),
                BitConverter.Int32BitsToSingle(1060896490)),
            Matrix4x4.Identity);
        int[] compositeBits =
        [
            m11, -1082182290, int.MinValue, 0, 1065301358, m11, 0, 0,
            0, int.MinValue, 1065353216, 0, 1015482784, 1093404366, 1110456983, 1065353216
        ];
        var result = new Node[16];
        var frame = FrameNodes(local);
        var token = TestContext.Current.CancellationToken;
        const SceneGranny2TransformComponents flags = SceneGranny2TransformComponents.Translation |
                                                      SceneGranny2TransformComponents.Rotation;
        SceneGranny2TransformTaylor.BuildLocalComposite(frame, flags, precision, result, token);
        for (var lane = 0; lane < 16; lane++)
        {
            AssertRuntime(result[lane], BitConverter.Int32BitsToSingle(compositeBits[lane]));
        }

        SceneGranny2TransformTaylor.ComposeWorld(frame, flags, precision, MatrixNodes(Matrix4x4.Identity), result,
            token);
        AssertRuntime(result[0], BitConverter.Int32BitsToSingle(1033954936));
        AssertRuntime(result[5], BitConverter.Int32BitsToSingle(1033954936));
    }

    /// <summary>
    ///     Malformed dimensions, policy values, inverse binds, nonfinite proofs and cancellation cannot publish partial
    ///     matrices.
    /// </summary>
    [Fact]
    public void InvalidInputsAndCancellationPreserveDestination()
    {
        var frame = FrameNodes(SceneGrannySrt.Identity);
        var parent = MatrixNodes(Matrix4x4.Identity);
        var result = Sentinels();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformTaylor.BuildLocalComposite(frame.AsSpan(0, 15),
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformTaylor.ComposeWorld(frame,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24, parent.AsSpan(0, 15), result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformTaylor.ComposeSkinMatrix(Matrix4x4.Identity,
            parent, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24, result.AsSpan(0, 15), token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformTaylor.ComposeWorld(frame,
            (SceneGranny2TransformComponents)8, SceneGranny2Precision.Pc24, parent, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformTaylor.BuildLocalComposite(frame,
            SceneGranny2TransformComponents.None, (SceneGranny2Precision)(-1), result, token));
        var projective = Matrix4x4.Identity;
        projective.M14 = 1;
        Assert.Throws<ArgumentException>(() => SceneGranny2TransformTaylor.ComposeSkinMatrix(projective,
            parent, SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24, result, token));
        var invalid = frame.ToArray();
        invalid[15] = Node.Constant(double.NaN);
        Assert.Throws<NotSupportedException>(() => SceneGranny2TransformTaylor.ComposeWorld(invalid,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24, parent, result, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => SceneGranny2TransformTaylor.ComposeWorld(
                frame,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24, parent, result, canceled))
            .CancellationToken);
        Assert.Equal(Sentinels(), result);
    }

    /// <summary>Creates a finite varying frame without normalizing its quaternion or reconstructing its scale/shear.</summary>
    /// <param name="time">The exact stored parameter value.</param>
    /// <returns>The original literal fixture frame.</returns>
    private static SceneGrannySrt Frame(float time)
    {
        return new SceneGrannySrt(new Vector3(time, -time, 2), new Quaternion(.125f, time, .375f, 1),
            new Matrix4x4(1, time, 0, 0, -.25f, 1.5f, 0, 0, .5f, 0, -2, 0, 0, 0, 0, 1));
    }

    /// <summary>Creates the matching nonidentity parent, with one exact stored parameter lane.</summary>
    /// <param name="time">The stored parameter value.</param>
    /// <returns>A finite affine fixture parent.</returns>
    private static Matrix4x4 Parent(float time)
    {
        return new Matrix4x4(.875f, .125f, -.25f, 0, -.5f, 1.25f, .375f, 0, .25f, -.125f, 1.5f, 0, time, 2, -1, 1);
    }

    /// <summary>Substitutes the same exact stored parameter into every varying source-frame component.</summary>
    /// <param name="parameter">The shared source-time Taylor parameter.</param>
    /// <returns>Sixteen frame certificates.</returns>
    private static Node[] VariableFrame(Node parameter)
    {
        var result = FrameNodes(Frame(0));
        result[0] = result[4] = result[8] = parameter;
        result[1] = Node.Constant(0).Subtract(parameter);
        return result;
    }

    /// <summary>Copies a literal frame into exact translation, XYZW and row-major scale/shear certificates.</summary>
    /// <param name="frame">The finite fixture frame.</param>
    /// <returns>Sixteen exact constant nodes.</returns>
    private static Node[] FrameNodes(SceneGrannySrt frame)
    {
        var result = new Node[16];
        result[0] = Node.Constant(frame.Translation.X);
        result[1] = Node.Constant(frame.Translation.Y);
        result[2] = Node.Constant(frame.Translation.Z);
        result[3] = Node.Constant(frame.Rotation.X);
        result[4] = Node.Constant(frame.Rotation.Y);
        result[5] = Node.Constant(frame.Rotation.Z);
        result[6] = Node.Constant(frame.Rotation.W);
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            result[7 + row * 3 + column] = Node.Constant(frame.ScaleShear[row, column]);
        }

        return result;
    }

    /// <summary>Copies a literal matrix without generic multiplication or reconstruction.</summary>
    /// <param name="matrix">The finite row-vector fixture matrix.</param>
    /// <returns>Sixteen exact constant nodes.</returns>
    private static Node[] MatrixNodes(Matrix4x4 matrix)
    {
        var result = new Node[16];
        for (var lane = 0; lane < 16; lane++)
        {
            result[lane] = Node.Constant(matrix[lane / 4, lane % 4]);
        }

        return result;
    }

    /// <summary>Checks every stored native matrix lane, including the complete affine border.</summary>
    /// <param name="certificate">At least sixteen completed certificates.</param>
    /// <param name="actual">The original native result.</param>
    private static void AssertMatrix(Node[] certificate, Matrix4x4 actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            AssertRuntime(certificate[lane], actual[lane / 4, lane % 4]);
        }
    }

    /// <summary>Requires the independently evaluated native value to lie in the finite runtime enclosure.</summary>
    /// <param name="certificate">One completed matrix lane.</param>
    /// <param name="actual">The native stored result.</param>
    private static void AssertRuntime(Node certificate, float actual)
    {
        Assert.True(certificate.IsFinite);
        Assert.InRange(actual, certificate.LowInclusive, certificate.HighInclusive);
    }

    /// <summary>Checks independently expanded reference values and narrow first- and second-derivative intervals.</summary>
    /// <param name="node">One singleton-parameter certificate.</param>
    /// <param name="value">The literal analytic value.</param>
    /// <param name="first">The analytic first derivative.</param>
    /// <param name="second">The analytic second derivative.</param>
    private static void AssertReference(Node node, double value, double first, double second)
    {
        Assert.InRange(value, node.Value.Low, node.Value.High);
        Assert.InRange(first, node.First.Low, node.First.High);
        Assert.InRange(second, node.Second.Low, node.Second.High);
        Assert.InRange(node.First.High - node.First.Low, 0, 1e-9);
        Assert.InRange(node.Second.High - node.Second.Low, 0, 1e-9);
    }

    /// <summary>Creates distinct output sentinels, including a trailing lane that must never be written.</summary>
    /// <returns>Seventeen exact constants.</returns>
    private static Node[] Sentinels()
    {
        return Enumerable.Range(101, 17).Select(static value => Node.Constant(value)).ToArray();
    }
}
