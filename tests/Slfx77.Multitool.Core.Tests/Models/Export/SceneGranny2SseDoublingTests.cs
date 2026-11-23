// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks exact stored-product doubling through the original SSE world-composition dispatch.</summary>
public sealed class SceneGranny2SseDoublingTests
{
    /// <summary>Removing a redundant doubling charge retains input losses and the complete smooth rotation reference.</summary>
    /// <param name="precision">The retained source policy, which does not change the SSE operation schedule.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void WorldRetainsInputErrorAndAnalyticDerivativesWithinExactDoublingBudget(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var inputError = Math.ScaleB(1, -12);
        var parameter = new Node(Bound.FromBounds(.25, .5), Bound.Exact(1), Bound.Exact(0), inputError);
        var frame = Frame(parameter, Node.Constant(0));
        var originalFrame = frame.ToArray();
        var parent = IdentityParent();
        var world = new Node[16];
        var exactInputWorld = new Node[16];
        SceneGranny2TransformTaylor.ComposeWorld(frame, SceneGranny2TransformComponents.Rotation,
            precision, parent, world, token);
        SceneGranny2TransformTaylor.ComposeWorld(Frame(Node.Parameter(parameter.Value, 0), Node.Constant(0)),
            SceneGranny2TransformComponents.Rotation, precision, parent, exactInputWorld, token);

        for (var lane = 0; lane < world.Length; lane++)
        {
            AssertReferenceBits(exactInputWorld[lane], world[lane]);
        }

        // With q=(0,0,t,0) and an identity parent, M11=1-2t^2, M11'=-4t and M11''=-4.
        Assert.InRange(.5, world[0].Value.Low, world[0].Value.High);
        Assert.InRange(.875, world[0].Value.Low, world[0].Value.High);
        Assert.InRange(-2d, world[0].First.Low, world[0].First.High);
        Assert.InRange(-1d, world[0].First.Low, world[0].First.High);
        Assert.InRange(-4d, world[0].Second.Low, world[0].Second.High);
        Assert.InRange(world[0].Second.High - world[0].Second.Low, 0, 1e-12);
        Assert.InRange(world[0].Error, 2 * inputError, DiagonalErrorCeiling(inputError));
        Assert.True(world[0].Error > exactInputWorld[0].Error);
        foreach (var seconds in new[] { .25f, .375f, .5f })
        foreach (var displacement in new[] { -(float)inputError, 0, (float)inputError })
        {
            var source = new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, seconds + displacement, 0),
                Matrix4x4.Identity);
            AssertMatrix(world, SceneGranny2TransformMath.ComposeWorld(source, Matrix4x4.Identity,
                SceneGranny2TransformComponents.Rotation, precision, token));
        }

        Assert.Equal(originalFrame, frame);
        Assert.Equal(IdentityParent(), parent);
    }

    /// <summary>Positive and negative doubled products retain gradual underflow and the native finite stored result.</summary>
    /// <param name="precision">Either retained source precision around the common SSE world branch.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NormalAndSubnormalCrossProductsRetainSourceValues(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var tiny = MathF.ScaleB(1, -74);
        foreach (var (z, w) in new[]
                 {
                     (.25f, .5f), (-.25f, .5f), (float.Epsilon, 1f), (-float.Epsilon, 1f),
                     (tiny, tiny), (-tiny, tiny)
                 })
        {
            var frame = Frame(Node.Constant(z), Node.Constant(w));
            var world = new Node[16];
            SceneGranny2TransformTaylor.ComposeWorld(frame, SceneGranny2TransformComponents.Rotation,
                precision, IdentityParent(), world, token);
            var source = new SceneGrannySrt(Vector3.Zero, new Quaternion(-0f, 0, z, w), Matrix4x4.Identity);
            var actual = SceneGranny2TransformMath.ComposeWorld(source, Matrix4x4.Identity,
                SceneGranny2TransformComponents.Rotation, precision, token);
            var storedProduct = SceneGrannyCurveArithmetic.Store((double)z * w);
            var doubled = SceneGrannyCurveArithmetic.Store(2d * storedProduct);

            AssertMatrix(world, actual);
            Assert.Equal(BitConverter.SingleToInt32Bits(doubled), BitConverter.SingleToInt32Bits(actual.M12));
            Assert.InRange(doubled, world[1].LowInclusive, world[1].HighInclusive);
            if (Math.Abs(z) < float.Epsilon * 2 || Math.Abs(w) < .5f)
            {
                Assert.True(float.IsSubnormal(actual.M12));
                Assert.NotEqual(0, BitConverter.SingleToInt32Bits(actual.M12) & int.MaxValue);
            }
        }
    }

    /// <summary>
    ///     A finite stored product whose doubling overflows remains rejected, and cancellation cannot publish partial
    ///     output.
    /// </summary>
    [Fact]
    public void OverflowAndCancellationRetainAtomicAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var z = 3 * MathF.ScaleB(1, 62);
        Assert.True(float.IsFinite((float)((double)z * z)));
        var source = new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, z, 0), Matrix4x4.Identity);
        Assert.Throws<ArithmeticException>(() => SceneGranny2TransformMath.ComposeWorld(source, Matrix4x4.Identity,
            SceneGranny2TransformComponents.Rotation, SceneGranny2Precision.Pc24, token));
        var frame = Frame(Node.Constant(z), Node.Constant(0));
        var result = Enumerable.Range(101, 17).Select(value => Node.Constant(value)).ToArray();
        var original = result.ToArray();
        Assert.Throws<NotSupportedException>(() => SceneGranny2TransformTaylor.ComposeWorld(frame,
            SceneGranny2TransformComponents.Rotation, SceneGranny2Precision.Pc24, IdentityParent(), result, token));
        Assert.Equal(original, result);
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => SceneGranny2TransformTaylor.ComposeWorld(
            Frame(Node.Constant(.25), Node.Constant(.5)), SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc53, IdentityParent(), result, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Equal(original, result);
    }

    /// <summary>Bounds the independent diagonal's carried error and its remaining six Float32 rounding stages.</summary>
    /// <param name="inputError">The admitted error on t in the interval [.25,.5].</param>
    /// <returns>A conservative ceiling excluding a rounding charge for exact doubling of the stored product.</returns>
    private static double DiagonalErrorCeiling(double inputError)
    {
        const double unit = 1d / 16777216;
        // t*t carries 2*max(|t|)*e+e^2. Its first store has reference magnitude at most .25.
        var carried = inputError + inputError * inputError;
        var product = carried + unit * (.25 + carried);
        var error = 2 * product;
        // Adding the other doubled square has magnitude .5; subtraction, identity multiplication and two sums have .875.
        error += unit * (.5 + error);
        for (var operation = 0; operation < 4; operation++)
        {
            error += unit * (.875 + error);
        }

        // Covers outward binary64 arithmetic and zero-product underflow allowances, far below the removed Float32 charge.
        return error + 1e-12;
    }

    /// <summary>Creates exact translation and scale inputs with caller-supplied quaternion z and w certificates.</summary>
    /// <param name="z">The retained third quaternion lane.</param>
    /// <param name="w">The retained scalar quaternion lane.</param>
    /// <returns>Sixteen complete native frame lanes without normalization.</returns>
    private static Node[] Frame(Node z, Node w)
    {
        var frame = Enumerable.Repeat(Node.Constant(0), 16).ToArray();
        frame[3] = Node.Constant(-0d);
        frame[5] = z;
        frame[6] = w;
        frame[7] = frame[11] = frame[15] = Node.Constant(1);
        return frame;
    }

    /// <summary>Copies the actual identity-parent input as sixteen exact matrix certificates.</summary>
    /// <returns>A complete affine parent graph.</returns>
    private static Node[] IdentityParent()
    {
        return Enumerable.Range(0, 16)
            .Select(lane => Node.Constant(Matrix4x4.Identity[lane / 4, lane % 4])).ToArray();
    }

    /// <summary>Checks every stored source matrix value against the retained finite execution enclosure.</summary>
    /// <param name="certificate">The completed world graph.</param>
    /// <param name="actual">The actual source world matrix.</param>
    private static void AssertMatrix(Node[] certificate, Matrix4x4 actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.True(certificate[lane].IsFinite);
            Assert.InRange(actual[lane / 4, lane % 4], certificate[lane].LowInclusive, certificate[lane].HighInclusive);
        }
    }

    /// <summary>Requires the same reference and derivatives regardless of carried input uncertainty.</summary>
    /// <param name="expected">The ideal graph with exact stored inputs.</param>
    /// <param name="actual">The graph retaining input error.</param>
    private static void AssertReferenceBits(Node expected, Node actual)
    {
        foreach (var (before, after) in new[]
                 {
                     (expected.Value, actual.Value), (expected.First, actual.First), (expected.Second, actual.Second)
                 })
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(before.Low), BitConverter.DoubleToInt64Bits(after.Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(before.High), BitConverter.DoubleToInt64Bits(after.High));
        }
    }
}
