// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the original single-track Granny 2 SRT pipeline and its explicit frame policies.</summary>
public sealed class SceneGranny2SrtCurveTests
{
    /// <summary>A raw singleton retains the native finalizer's residual amplitude and the binding's complete sign choice.</summary>
    /// <param name="precision">The explicit binding and sampling precision.</param>
    /// <param name="restW">The original rest quaternion's scalar sign.</param>
    /// <param name="expectedZero">The expected signed-zero encoding of each vector lane.</param>
    /// <param name="expectedW">The independently recorded final scalar encoding, with the selected sign.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1, 0, 1065352874)]
    [InlineData(SceneGranny2Precision.Pc53, 1, 0, 1065352874)]
    [InlineData(SceneGranny2Precision.Pc24, -1, int.MinValue, -1082130774)]
    [InlineData(SceneGranny2Precision.Pc53, -1, int.MinValue, -1082130774)]
    public void SingletonPreservesNativeFinalizationAndBindingSign(SceneGranny2Precision precision, float restW,
        int expectedZero, int expectedW)
    {
        // LcpNativePoseNormalization01: stored (0,0,0,.95f) finalizes to W bits1065352874 in both modes.
        // The retained binding/sign instructions negate all four lanes for negative rest alignment.
        var bind = new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, 0, restW), Matrix4x4.Identity);
        var curve = new SceneGranny2SrtCurve(bind, null, ConstantRotation(.95f), null, precision, precision,
            TestContext.Current.CancellationToken);
        var frame = curve.SampleFrame(100, TestContext.Current.CancellationToken);
        AssertRotationBits(expectedZero, expectedZero, expectedZero, expectedW, frame.Transform.Rotation);
        Assert.Equal(restW < 0 ? SceneGranny2QuaternionMode.Negate : SceneGranny2QuaternionMode.Keep,
            curve.QuaternionMode);
        Assert.Equal(SceneGranny2TransformComponents.Rotation, frame.Components);
        Assert.NotEqual(1f, MathF.Abs(frame.Transform.Rotation.W));
    }

    /// <summary>The half-turn midpoint passes through native curve interpolation and then the independent pose finalizer.</summary>
    /// <param name="precision">The captured operation precision.</param>
    /// <param name="expectedLane">The independently recorded final z and w lane bits.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1060439284)]
    [InlineData(SceneGranny2Precision.Pc53, 1060439283)]
    public void InterpolationAndFinalizationRetainSeparateNativeStages(SceneGranny2Precision precision,
        int expectedLane)
    {
        // LcpNativeRotation02 records the raw midpoint (.625,.625); LcpNativePoseNormalization01 records its final bits.
        var rotation = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 6.123032e-17f]);
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, rotation, null, precision, precision,
            TestContext.Current.CancellationToken);
        var frame = curve.SampleFrame(.5, TestContext.Current.CancellationToken);
        AssertRotationBits(0, 0, expectedLane, expectedLane, frame.Transform.Rotation);
        Assert.Equal(precision, frame.Precision);
    }

    /// <summary>Binding precision selects a persistent mode independently of the precision used to sample and finalize.</summary>
    /// <param name="bindingPrecision">The precision used only while selecting the endpoint/rest mode.</param>
    /// <param name="samplingPrecision">The deliberately opposite later sampling precision.</param>
    /// <param name="expectedMode">The independently derived endpoint decision.</param>
    /// <param name="expectedLane">The exact expected lane after contribution and finalization.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, SceneGranny2QuaternionMode.RestRelative, .5f)]
    [InlineData(SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, SceneGranny2QuaternionMode.Keep, -.5f)]
    public void BindingAndSamplingPrecisionsRemainIndependent(SceneGranny2Precision bindingPrecision,
        SceneGranny2Precision samplingPrecision, SceneGranny2QuaternionMode expectedMode, float expectedLane)
    {
        // Ordered endpoint dot ((1+2^-25)-1)-2^-26 is negative in PC24 and positive in PC53.
        // At time zero the four raw ones receive the curve correction -.5; only RestRelative flips them back.
        var first = new Quaternion(1, 1, 1, 1);
        var bind = new SceneGrannySrt(Vector3.Zero, first, Matrix4x4.Identity);
        var rotation = new SceneGrannyCurve(1, 4, [0, 1],
            [1, 1, 1, 1, -MathF.ScaleB(1, -26), MathF.ScaleB(1, -25), 1, -1]);
        var curve = new SceneGranny2SrtCurve(bind, null, rotation, null, bindingPrecision, samplingPrecision,
            TestContext.Current.CancellationToken);
        var frame = curve.SampleFrame(0, TestContext.Current.CancellationToken);
        Assert.Equal(bindingPrecision, curve.BindingPrecision);
        Assert.Equal(samplingPrecision, curve.SamplingPrecision);
        Assert.Equal(samplingPrecision, frame.Precision);
        Assert.Equal(expectedMode, curve.QuaternionMode);
        Assert.Equal(new Quaternion(expectedLane, expectedLane, expectedLane, expectedLane), frame.Transform.Rotation);
    }

    /// <summary>Authored identity channels still retain their source presence flags, unlike absent channels.</summary>
    /// <param name="components">The explicitly supplied channels.</param>
    [Theory]
    [InlineData(SceneGranny2TransformComponents.None)]
    [InlineData(SceneGranny2TransformComponents.Translation)]
    [InlineData(SceneGranny2TransformComponents.Rotation)]
    [InlineData(SceneGranny2TransformComponents.ScaleShear)]
    [InlineData((SceneGranny2TransformComponents)7)]
    public void IdentityValuesDoNotEraseAuthoredChannelPresence(SceneGranny2TransformComponents components)
    {
        var translation = (components & SceneGranny2TransformComponents.Translation) != 0 ? ConstantRow(0, 0, 0) : null;
        var rotation = (components & SceneGranny2TransformComponents.Rotation) != 0 ? ConstantRotation(1) : null;
        SceneGrannyCurve[]? rows = (components & SceneGranny2TransformComponents.ScaleShear) != 0
            ? [ConstantRow(1, 0, 0), ConstantRow(0, 1, 0), ConstantRow(0, 0, 1)]
            : null;
        var curve = Create(translation, rotation, rows);
        var frame = curve.SampleFrame(23, TestContext.Current.CancellationToken);
        Assert.Equal(components, curve.Components);
        Assert.Equal(components, frame.Components);
        Assert.Equal(SceneGrannySrt.Identity, frame.Transform);
    }

    /// <summary>A present empty track supplies identities instead of falling back to the nonidentity bind frame.</summary>
    /// <param name="emptyRows">Whether the absent scale channel uses an empty sequence instead of null.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PresentEmptyTrackUsesIdentityComponents(bool emptyRows)
    {
        var bind = new SceneGrannySrt(new Vector3(8, 9, 10), Quaternion.Identity, Matrix4x4.CreateScale(2, 3, 4));
        var curve = new SceneGranny2SrtCurve(bind, null, null, emptyRows ? [] : null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var frame = curve.SampleFrame(-100, TestContext.Current.CancellationToken);
        Assert.Equal(bind, curve.BindFrame);
        Assert.Null(curve.Translation);
        Assert.Null(curve.Rotation);
        Assert.Empty(curve.ScaleRows);
        Assert.Equal(SceneGranny2TransformComponents.None, frame.Components);
        Assert.Equal(SceneGrannySrt.Identity, frame.Transform);
        Assert.Equal(Matrix4x4.Identity, curve.Sample(0, TestContext.Current.CancellationToken));
    }

    /// <summary>The controller owns its row sequence and retains all nonsymmetric scene scale/shear components.</summary>
    [Fact]
    public void CompleteScaleRowsRetainTheirLayoutAndOwnership()
    {
        var rows = new[] { ConstantRow(1, 2, 3), ConstantRow(4, -5, 6), ConstantRow(7, 8, -10) };
        var curve = Create(scaleRows: rows);
        rows[0] = ConstantRow(99, 99, 99);
        var expected = new Matrix4x4(1, 2, 3, 0, 4, -5, 6, 0, 7, 8, -10, 0, 0, 0, 0, 1);
        var frame = curve.SampleFrame(2, TestContext.Current.CancellationToken);
        Assert.Equal(3, curve.ScaleRows.Count);
        Assert.Equal(SceneGranny2TransformComponents.ScaleShear, frame.Components);
        Assert.Equal(expected, frame.Transform.ScaleShear);
        Assert.Equal(expected, curve.Sample(2, TestContext.Current.CancellationToken));
    }

    /// <summary>Original exact-knot ownership survives the typed controller without resampling or generic policy substitution.</summary>
    /// <param name="seconds">The exact original source time.</param>
    /// <param name="x">The native expected translation x.</param>
    /// <param name="y">The native expected translation y.</param>
    /// <param name="z">The native expected translation z.</param>
    [Theory]
    [InlineData(0d, 4, -5, 6)]
    [InlineData(1d, 4, -5, 6)]
    [InlineData(1.0000001192092896d, -7, 8, 9)]
    [InlineData(2d, -7, 8, 9)]
    public void TranslationUsesOriginalInclusiveKnotOwnership(double seconds, float x, float y, float z)
    {
        // LcpNativeNumeric01 degree0-inclusive-boundaries: minimum index one and inclusive exact ties.
        var translation = new SceneGrannyCurve(0, 3, [0, 1, 2], [1, 2, 3, 4, -5, 6, -7, 8, 9]);
        var curve = Create(translation);
        Assert.Equal(new Vector3(x, y, z),
            curve.SampleFrame(seconds, TestContext.Current.CancellationToken).Transform.Translation);
    }

    /// <summary>Unqualified source times fail instead of clamping, cycling or narrowing a nonfinite value.</summary>
    /// <param name="seconds">An invalid double clock value or an out-of-domain finite time.</param>
    [Theory]
    [InlineData(-1d)]
    [InlineData(3d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidTimeCannotPublishAFrame(double seconds)
    {
        var curve = Create(new SceneGrannyCurve(1, 3, [0, 2], [1, 2, 3, 4, 5, 6]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            curve.SampleFrame(seconds, TestContext.Current.CancellationToken));
    }

    /// <summary>A finite caller time that cannot survive the native Float32 store is refused before publication.</summary>
    [Fact]
    public void UnrepresentableStoredTimeCannotPublishAFrame()
    {
        var curve = Create();
        Assert.Throws<ArithmeticException>(() =>
            curve.SampleFrame(double.MaxValue, TestContext.Current.CancellationToken));
    }

    /// <summary>Scale rows require exactly three complete compatible source domains, including bitwise knot identity.</summary>
    [Fact]
    public void IncompleteOrMisalignedScaleRowsAreRejected()
    {
        var first = new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 4, 5, 6]);
        var differentTime = new SceneGrannyCurve(1, 3, [0, 2], [1, 2, 3, 4, 5, 6]);
        var negativeZeroTime = new SceneGrannyCurve(1, 3,
            [BitConverter.Int32BitsToSingle(int.MinValue), 1], [1, 2, 3, 4, 5, 6]);
        var differentDegree = new SceneGrannyCurve(0, 3, [0, 1], [1, 2, 3, 4, 5, 6]);
        var differentCount = new SceneGrannyCurve(1, 3, [0, 1, 2], [1, 2, 3, 4, 5, 6, 7, 8, 9]);
        var wrongWidth = new SceneGrannyCurve(1, 2, [0, 1], [1, 2, 3, 4]);
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, first, first, first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, null!, first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, wrongWidth, first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, differentDegree, first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, differentCount, first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, differentTime, first]));
        Assert.Throws<ArgumentException>(() => Create(scaleRows: [first, negativeZeroTime, first]));
    }

    /// <summary>Construction rejects invalid bind frames, channel widths and either unknown precision identity.</summary>
    [Fact]
    public void InvalidSourceContractsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => new SceneGranny2SrtCurve(default, null, null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentException>(() => Create(ConstantRotation(1)));
        Assert.Throws<ArgumentException>(() => Create(rotation: ConstantRow(0, 0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
            null,
            (SceneGranny2Precision)(-1), SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
            null,
            SceneGranny2Precision.Pc53, (SceneGranny2Precision)(-1), token));
    }

    /// <summary>The typed frame retains raw quaternion components and dispatches its own precision to each matrix operation.</summary>
    /// <param name="precision">The frame's x87 matrix precision.</param>
    /// <param name="expectedLocalM11">The independently captured public composite diagonal bits.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1033954936)]
    [InlineData(SceneGranny2Precision.Pc53, 1033954934)]
    public void FrameRetainsMatrixPolicyWithoutRenormalizing(SceneGranny2Precision precision, int expectedLocalM11)
    {
        // LcpNativeLocalMatrix01 input0 in each matrix precision; the SSE world diagonal is identical in both modes.
        var rotation = new Quaternion(0, 0, BitConverter.Int32BitsToSingle(-1087519913),
            BitConverter.Int32BitsToSingle(1060896490));
        var transform = new SceneGrannySrt(Vector3.Zero, rotation, Matrix4x4.Identity);
        var frame = new SceneGranny2Frame(transform, SceneGranny2TransformComponents.Rotation, precision);
        Assert.Equal(rotation, frame.Transform.Rotation);
        Assert.Equal(precision, frame.Precision);
        Assert.Equal(expectedLocalM11,
            BitConverter.SingleToInt32Bits(frame.ToLocalMatrix(TestContext.Current.CancellationToken).M11));
        Assert.Equal(1033954936, BitConverter.SingleToInt32Bits(frame.ComposeWorld(Matrix4x4.Identity,
            TestContext.Current.CancellationToken).M11));
    }

    /// <summary>Even default frames and no-component shortcuts require valid transform, component and precision contracts.</summary>
    [Fact]
    public void InvalidFramesCannotBuildMatrices()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => new SceneGranny2Frame(default, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc53));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGranny2Frame(SceneGrannySrt.Identity,
            (SceneGranny2TransformComponents)8, SceneGranny2Precision.Pc53));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, (SceneGranny2Precision)(-1)));
        Assert.Throws<ArgumentException>(() => default(SceneGranny2Frame).ToLocalMatrix(token));
        Assert.Throws<ArgumentException>(() => default(SceneGranny2Frame).ComposeWorld(Matrix4x4.Identity, token));
    }

    /// <summary>Cancellation prevents source construction, frame sampling and either typed matrix operation from publishing.</summary>
    [Fact]
    public void CancellationPreventsPublicationAtEachStage()
    {
        var token = new CancellationToken(true);
        var curve = Create();
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc53);
        Assert.Throws<OperationCanceledException>(() => new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
            null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, token));
        Assert.Throws<OperationCanceledException>(() => curve.SampleFrame(0, token));
        Assert.Throws<OperationCanceledException>(() => curve.Sample(0, token));
        Assert.Throws<OperationCanceledException>(() => frame.ToLocalMatrix(token));
        Assert.Throws<OperationCanceledException>(() => frame.ComposeWorld(Matrix4x4.Identity, token));
    }

    /// <summary>Creates an explicitly PC53 test track with identity rest and supplied optional channels.</summary>
    /// <param name="translation">An optional original width-three position curve.</param>
    /// <param name="rotation">An optional original width-four quaternion curve.</param>
    /// <param name="scaleRows">Optional original scene scale/shear row curves.</param>
    /// <returns>The immutable source controller used by the test.</returns>
    private static SceneGranny2SrtCurve Create(SceneGrannyCurve? translation = null, SceneGrannyCurve? rotation = null,
        IEnumerable<SceneGrannyCurve>? scaleRows = null)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, scaleRows,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates one unchanged width-three singleton control for an explicit test row.</summary>
    /// <param name="x">The first scalar.</param>
    /// <param name="y">The second scalar.</param>
    /// <param name="z">The third scalar.</param>
    /// <returns>The owned original row curve.</returns>
    private static SceneGrannyCurve ConstantRow(float x, float y, float z)
    {
        return new SceneGrannyCurve(0, 3, [0], [x, y, z]);
    }

    /// <summary>Creates a raw scalar-axis quaternion singleton without normalizing its magnitude.</summary>
    /// <param name="w">The original scalar component.</param>
    /// <returns>The owned original quaternion curve.</returns>
    private static SceneGrannyCurve ConstantRotation(float w)
    {
        return new SceneGrannyCurve(0, 4, [0], [0, 0, 0, w]);
    }

    /// <summary>Compares all quaternion bits, retaining the independently expected zero signs and amplitude.</summary>
    /// <param name="x">Expected x bits.</param>
    /// <param name="y">Expected y bits.</param>
    /// <param name="z">Expected z bits.</param>
    /// <param name="w">Expected w bits.</param>
    /// <param name="actual">The completed sampled quaternion.</param>
    private static void AssertRotationBits(int x, int y, int z, int w, Quaternion actual)
    {
        Assert.Equal(new[] { x, y, z, w }, new[]
        {
            BitConverter.SingleToInt32Bits(actual.X), BitConverter.SingleToInt32Bits(actual.Y),
            BitConverter.SingleToInt32Bits(actual.Z), BitConverter.SingleToInt32Bits(actual.W)
        });
    }
}
