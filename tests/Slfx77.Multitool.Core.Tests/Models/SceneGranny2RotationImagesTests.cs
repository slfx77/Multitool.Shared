// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded stored quaternion finalization against exhaustive independent native executions.</summary>
public sealed class SceneGranny2RotationImagesTests
{
    /// <summary>The recorded Reporter upper-arm box contracts while retaining every one of its 72 raw input tuples.</summary>
    [Fact]
    public void ReporterRawBoxRetainsEveryNativeTupleAndContractsRecordedFinalImage()
    {
        // quaternion-finalization-lattice/probe.json: Reporter node 23, Pc24/Keep, output
        // [3.2984344E-11, 3.3081357E-11]. These stored scalar ranges require no private model fixture.
        float[][] values =
        [
            [Float(0x3d5ea910), Float(0x3d5ea911), Float(0x3d5ea912)],
            [Float(0x3f259a91), Float(0x3f259a92)],
            [Float(0x3dec6907), Float(0x3dec6908), Float(0x3dec6909)],
            [Float(0x3f407825), Float(0x3f407826), Float(0x3f407827), Float(0x3f407828)]
        ];
        var source = Source(SceneGranny2Precision.Pc24,
            new SceneGrannyCurve(0, 4, [0], values.Select(lane => lane[0])),
            new Quaternion(-1.583604E-05f, -0.0007145199f, 0.01772033f, 0.9998427f));
        Assert.Equal(SceneGranny2QuaternionMode.Keep, source.QuaternionMode);
        Bound[] original =
        [
            Bound.FromBounds(0.054360438138246536, 0.05436047539114952),
            Bound.FromBounds(0.6468895673751831, 0.6468900442123413),
            Bound.FromBounds(0.1154346689581871, 0.11543475836515427),
            Bound.FromBounds(0.7518330812454224, 0.7518337368965149)
        ];
        var retained = original.ToArray();
        var raw = Raw(values);
        var rawBefore = raw.ToArray();
        var expected = NativeImage(values, source, out var count);
        Assert.Equal(72, count);

        SceneGranny2RotationImages.TryContract(raw, source, original, TestContext.Current.CancellationToken);

        Assert.Equal(rawBefore, raw);
        AssertImage(expected, original);
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.True(original[lane].High - original[lane].Low < .55 * (retained[lane].High - retained[lane].Low));
        }
    }

    /// <summary>Both supported precisions retain all contribution modes and the reciprocal-root finalizer.</summary>
    /// <param name="precision">The unchanged native operation precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ReciprocalFinalizationRetainsPrecisionModesAndSignedZero(SceneGranny2Precision precision)
    {
        float[][] values =
            [[.625f, MathF.BitIncrement(.625f)], [-0f, 0f], [-0f, 0f], [.625f, MathF.BitIncrement(.625f)]];
        foreach (var mode in new[]
                 {
                     SceneGranny2QuaternionMode.Keep, SceneGranny2QuaternionMode.Negate,
                     SceneGranny2QuaternionMode.RestRelative
                 })
        {
            var rest = mode == SceneGranny2QuaternionMode.Negate ? -Quaternion.Identity : Quaternion.Identity;
            var source = mode == SceneGranny2QuaternionMode.RestRelative
                ? Source(precision, new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 0, -1]), -Quaternion.Identity)
                : Source(precision, rest: rest);
            Assert.Equal(mode, source.QuaternionMode);
            var original = BroadImage();
            var expected = NativeImage(values, source, out var count);
            Assert.Equal(16, count);
            SceneGranny2RotationImages.TryContract(Raw(values), source, original,
                TestContext.Current.CancellationToken);
            AssertImage(expected, original);
            Assert.True(original[0].High - original[0].Low < .00001);
            Assert.True(mode == SceneGranny2QuaternionMode.Keep ? original[0].Low > 0 : original[0].High < 0);
        }
    }

    /// <summary>Adjacent stored scalar inputs on either side of each native branch threshold are all included.</summary>
    /// <param name="precision">The unchanged native operation precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void BothNormalizationThresholdsRetainTheirDiscreteBranches(SceneGranny2Precision precision)
    {
        var source = Source(precision);
        foreach (var threshold in new[] { .9f, 1.1f })
        {
            var center = MathF.Sqrt(threshold);
            float[] scalars = [MathF.BitDecrement(center), center, MathF.BitIncrement(center)];
            Assert.True((float)((double)scalars[0] * scalars[0]) < threshold);
            Assert.True((float)((double)scalars[^1] * scalars[^1]) > threshold);
            float[][] values = [[-0f, 0f], [-0f, 0f], [-0f, 0f], scalars];
            var original = BroadImage();
            var expected = NativeImage(values, source, out var count);
            Assert.Equal(24, count);
            SceneGranny2RotationImages.TryContract(Raw(values), source, original,
                TestContext.Current.CancellationToken);
            AssertImage(expected, original);
        }
    }

    /// <summary>An over-budget lattice or a range containing no stored Float32 value cannot publish a substitute image.</summary>
    [Fact]
    public void OversizedAndNonstoredDomainsRetainTheOriginalImage()
    {
        var source = Source(SceneGranny2Precision.Pc24);
        Bound[] boundary =
        [
            Bound.Exact(0), Bound.FromBounds(.25f, MathF.BitIncrement(.25f)),
            Bound.FromBounds(.375f, MathF.BitIncrement(.375f)), Bound.FromBounds(Float(0x3f600000), Float(0x3f60001f))
        ];
        var starts = new uint[4];
        var counts = new int[4];
        Assert.True(SceneStoredQuaternionDomain.TryCreate(boundary, starts, counts, out var tuples));
        Assert.Equal(256, tuples);
        int[] expectedCounts = [2, 2, 2, 32];
        Assert.Equal(expectedCounts, counts);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(SceneStoredQuaternionDomain.FromOrdered(starts[0])));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(SceneStoredQuaternionDomain.FromOrdered(starts[0] + 1)));
        boundary[3] = Bound.FromBounds(Float(0x3f600000), Float(0x3f600020));
        Assert.False(SceneStoredQuaternionDomain.TryCreate(boundary, starts, counts, out tuples));
        Assert.Equal(0, tuples);
        foreach (var first in new[]
                 {
                     Bound.FromBounds(Float(0x3e000000), Float(0x3e000100)),
                     Bound.Exact(.125 + Math.ScaleB(1, -30))
                 })
        {
            Bound[] raw = [first, Bound.Exact(.25), Bound.Exact(.375), Bound.Exact(.875)];
            var original = BroadImage();
            var retained = original.ToArray();
            SceneGranny2RotationImages.TryContract(raw, source, original, TestContext.Current.CancellationToken);
            AssertImage(retained, original);
        }
    }

    /// <summary>Extracting domain admission preserves the ordinary normalized quaternion matrix pipeline.</summary>
    [Fact]
    public void OrdinaryNormalizedMatrixImageStillMatchesTheEstablishedSingletonPipeline()
    {
        Bound[] raw = [Bound.Exact(.5), Bound.Exact(.5), Bound.Exact(.5), Bound.Exact(.5)];
        var normalized = SceneTrsRotationImages.NormalizeSource(raw);
        Assert.True(SceneTrsQuaternionImages.TryRuntimeImages(normalized, out var expected));
        Assert.True(SceneTrsNormalizedRotationMatrixImages.TryEnclose(raw, out var actual,
            TestContext.Current.CancellationToken));
        AssertImage(expected, actual);
    }

    /// <summary>A late disjoint lane or an invalid tuple discards earlier successful finalizations atomically.</summary>
    /// <param name="failedTuple">Includes zero after a successful nonzero quaternion instead of disjoint final evidence.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InconsistentEvidenceAndFailedTuplesCannotPublishPartialImages(bool failedTuple)
    {
        var source = Source(SceneGranny2Precision.Pc53);
        Bound[] raw =
        [
            Bound.Exact(0), Bound.Exact(0), Bound.Exact(0),
            failedTuple ? Bound.FromBounds(-float.Epsilon, 0) : Bound.Exact(1)
        ];
        var original = BroadImage();
        if (failedTuple)
        {
            var valid = SceneGranny2PoseMath.NormalizeAccumulatedRotation(new Quaternion(0, 0, 0, -float.Epsilon),
                source.SamplingPrecision, TestContext.Current.CancellationToken);
            Assert.True(float.IsFinite(valid.W));
            Assert.Throws<ArithmeticException>(() => SceneGranny2PoseMath.NormalizeAccumulatedRotation(default,
                source.SamplingPrecision, TestContext.Current.CancellationToken));
        }
        else
        {
            original[3] = Bound.FromBounds(4, 5);
        }

        var retained = original.ToArray();
        SceneGranny2RotationImages.TryContract(raw, source, original, TestContext.Current.CancellationToken);
        AssertImage(retained, original);
    }

    /// <summary>Cancellation is observable and leaves both admitted finalized evidence and raw input untouched.</summary>
    [Fact]
    public void CancellationRetainsEveryOriginalLane()
    {
        var source = Source(SceneGranny2Precision.Pc24);
        Bound[] raw = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var original = BroadImage();
        var retained = original.ToArray();
        var rawBefore = raw.ToArray();
        var token = new CancellationToken(true);
        Assert.Equal(token, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2RotationImages.TryContract(raw, source, original, token)).CancellationToken);
        AssertImage(retained, original);
        AssertImage(rawBefore, raw);
    }

    /// <summary>A stable source window uses the same native finalizer without changing curve controls or dispatch flags.</summary>
    [Fact]
    public void DefinedSrtIntegrationRetainsActualSamplesAndSourceOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(1, 4, [0, 1],
            [.125f, .25f, .375f, .875f, .125f, .25f, MathF.BitIncrement(.375f), .875f]);
        var source = Source(SceneGranny2Precision.Pc24, curve);
        var controls = curve.ControlPoints.ToArray();
        const float start = .5f;
        var stop = MathF.BitIncrement(start);
        var original = SceneGranny2SrtBounds.Enclose(source, start, stop, token);
        var completed = SceneGranny2SrtBounds.EncloseDefined(source, start, stop, token);
        Assert.Equal(SceneGranny2FrameBounds.KeepRotationSign, completed.RotationSigns);
        foreach (var time in new[] { start, stop })
        {
            var actual = source.SampleFrame(time, token).Transform.Rotation;
            AssertContains(actual, completed.Rotation);
        }

        for (var lane = 0; lane < 4; lane++)
        {
            Assert.True(completed.Rotation[lane].Low >= original.Rotation[lane].Low);
            Assert.True(completed.Rotation[lane].High <= original.Rotation[lane].High);
        }

        Assert.Same(curve, source.Rotation);
        Assert.Equal(controls, curve.ControlPoints);
        Assert.Equal(original.Components, completed.Components);
        Assert.Equal(original.Precision, completed.Precision);
    }

    /// <summary>Original interior refusal still precedes contraction, while ambiguous contribution signs remain separate.</summary>
    [Fact]
    public void DefinedSrtAdmissionAndSignAlternativesRemainAuthoritative()
    {
        var token = TestContext.Current.CancellationToken;
        var duration = MathF.ScaleB(1, 73);
        var unsafeCurve = new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
        var unsafeSource = Source(SceneGranny2Precision.Pc24, unsafeCurve);
        var refusal = Record.Exception(() => SceneGranny2SrtBounds.EncloseDefined(unsafeSource,
            0, MathF.ScaleB(1, -100), token));
        Assert.NotNull(refusal);
        Assert.True(refusal is NotSupportedException or ArithmeticException, refusal.ToString());
        var crossing = Source(SceneGranny2Precision.Pc53, new SceneGrannyCurve(1, 4, [0, 1, 2],
            [1, 0, 0, 1, 1, 0, 0, -1, -1, 0, 0, -1]));
        var original = SceneGranny2SrtBounds.Enclose(crossing, .49f, .51f, token);
        var completed = SceneGranny2SrtBounds.EncloseDefined(crossing, .49f, .51f, token);
        Assert.Equal(SceneGranny2FrameBounds.KeepRotationSign | SceneGranny2FrameBounds.NegateRotationSign,
            completed.RotationSigns);
        foreach (var sign in new[]
                     { SceneGranny2FrameBounds.KeepRotationSign, SceneGranny2FrameBounds.NegateRotationSign })
        {
            var expected = new Bound[4];
            var actual = new Bound[4];
            original.CopyRotationAlternative(sign, expected);
            completed.CopyRotationAlternative(sign, actual);
            AssertImage(expected, actual);
        }

        foreach (var time in new[] { .49f, .5f, .51f })
        {
            AssertContains(crossing.SampleFrame(time, token).Transform.Rotation, completed.Rotation);
        }
    }

    /// <summary>Creates a native track whose actual binding logic determines its contribution mode.</summary>
    /// <param name="precision">Sampling precision retained by the helper.</param>
    /// <param name="rotation">Optional original controls.</param>
    /// <param name="rest">Optional original rest rotation.</param>
    /// <returns>The qualified immutable source track.</returns>
    private static SceneGranny2SrtCurve Source(SceneGranny2Precision precision, SceneGrannyCurve? rotation = null,
        Quaternion? rest = null)
    {
        return new SceneGranny2SrtCurve(
            new SceneGrannySrt(Vector3.Zero, rest ?? Quaternion.Identity, Matrix4x4.Identity),
            null, rotation, null, SceneGranny2Precision.Pc53, precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Returns deliberately loose finalized evidence around both possible contribution hemispheres.</summary>
    /// <returns>Four independently owned finite bounds.</returns>
    private static Bound[] BroadImage()
    {
        return Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
    }

    /// <summary>Builds complete raw boxes from the explicitly listed small stored lattices used by each fixture.</summary>
    /// <param name="values">All admitted Float32 possibilities per component.</param>
    /// <returns>Their exact inclusive hulls.</returns>
    private static Bound[] Raw(float[][] values)
    {
        return values.Select(lane =>
            Bound.FromBounds(lane.Aggregate(float.PositiveInfinity, MathF.Min),
                lane.Aggregate(float.NegativeInfinity, MathF.Max))).ToArray();
    }

    /// <summary>Executes each explicitly enumerated tuple through the actual native contribution and finalization APIs.</summary>
    /// <param name="values">Complete finite test-domain values, independent of the production enumerator.</param>
    /// <param name="source">The exact rest, mode and precision.</param>
    /// <param name="count">Number of completed tuples.</param>
    /// <returns>The exact image of all successful native executions.</returns>
    private static Bound[] NativeImage(float[][] values, SceneGranny2SrtCurve source, out int count)
    {
        var low = Enumerable.Repeat(double.PositiveInfinity, 4).ToArray();
        var high = Enumerable.Repeat(double.NegativeInfinity, 4).ToArray();
        count = 0;
        foreach (var x in values[0])
        foreach (var y in values[1])
        foreach (var z in values[2])
        foreach (var w in values[3])
        {
            var accumulated = SceneGranny2PoseMath.AccumulateSingleRotation(new Quaternion(x, y, z, w),
                source.BindFrame.Rotation, source.QuaternionMode, source.SamplingPrecision,
                TestContext.Current.CancellationToken);
            var result = SceneGranny2PoseMath.NormalizeAccumulatedRotation(accumulated, source.SamplingPrecision,
                TestContext.Current.CancellationToken);
            float[] lanes = [result.X, result.Y, result.Z, result.W];
            for (var lane = 0; lane < 4; lane++)
            {
                low[lane] = Math.Min(low[lane], lanes[lane]);
                high[lane] = Math.Max(high[lane], lanes[lane]);
            }

            count++;
        }

        return Enumerable.Range(0, 4).Select(lane => Bound.FromBounds(low[lane], high[lane])).ToArray();
    }

    /// <summary>Checks the exact image endpoints, including the sign of zero in unchanged or enumerated bounds.</summary>
    /// <param name="expected">Independent complete expected image.</param>
    /// <param name="actual">Completed production image.</param>
    private static void AssertImage(Bound[] expected, Bound[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Low),
                BitConverter.DoubleToInt64Bits(actual[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].High),
                BitConverter.DoubleToInt64Bits(actual[lane].High));
        }
    }

    /// <summary>Checks every stored component of an actual source sample against its admitted finalized box.</summary>
    /// <param name="value">Completed native source rotation.</param>
    /// <param name="image">Its whole-window enclosure.</param>
    private static void AssertContains(Quaternion value, IReadOnlyList<Bound> image)
    {
        float[] lanes = [value.X, value.Y, value.Z, value.W];
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.InRange(lanes[lane], image[lane].Low, image[lane].High);
        }
    }

    /// <summary>Restores a diagnostic fixture's exact stored component without decimal rounding.</summary>
    /// <param name="bits">The captured finite Float32 encoding.</param>
    /// <returns>The corresponding stored value.</returns>
    private static float Float(uint bits)
    {
        return BitConverter.UInt32BitsToSingle(bits);
    }
}
