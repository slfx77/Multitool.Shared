// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks exact nonexecuting Granny 2 action metadata independently of native playback admission.</summary>
public sealed class BlendGranny2MetadataTests
{
    private static readonly float NegativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
    private static readonly float[] PointTime = [0];
    private static readonly float[] RotationTimes = [NegativeZero, 1];
    private static readonly float[] ScaleTimes = [NegativeZero, .5f, 1];

    private static readonly string[] Granny1Properties =
    [
        "version", "policy", "matrixConvention", "scalarEncoding", "bindFrameBits", "translation", "rotation",
        "scaleRows"
    ];

    /// <summary>Every raw source bit and independent precision/sign policy survives beside exact nested clock declarations.</summary>
    /// <param name="binding">The original binding arithmetic precision.</param>
    /// <param name="sampling">The independent sampling and pose-finalization precision.</param>
    /// <param name="mode">The expected sign policy selected from unchanged nonunit endpoint controls.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, SceneGranny2QuaternionMode.Keep)]
    [InlineData(SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, SceneGranny2QuaternionMode.Negate)]
    [InlineData(SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, SceneGranny2QuaternionMode.RestRelative)]
    [InlineData(SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, SceneGranny2QuaternionMode.Keep)]
    public void RawControlsPoliciesAndNestedClocksRetainExactBits(SceneGranny2Precision binding,
        SceneGranny2Precision sampling, SceneGranny2QuaternionMode mode)
    {
        var token = TestContext.Current.CancellationToken;
        var source = RichSource(binding, sampling, mode, token);
        var controls = source.Rotation!.ControlPoints.Select(BitConverter.SingleToInt32Bits).ToArray();
        var originalBind = FrameBits(source.BindFrame);
        var outer = new SceneAnimationClock(NegativeZero, MathF.BitIncrement(.25f), NegativeZero, 1,
            SceneAnimationCycle.Reverse);
        var inner = new SceneAnimationClock(-1, NegativeZero, -2, 0, SceneAnimationCycle.Loop);
        var track = new SceneMatrixTrack(3, source, inner,
            new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored, "raw evidence\r\nΩ"));
        var ordinary = new SceneMatrixTrack(1, PointTime, [Matrix4x4.Identity], SceneMatrixInterpolation.LinearClamped,
            NegativeZero);
        var clip = new SceneAnimation("same name", [], matrixTracks: [ordinary, track], durationSeconds: NegativeZero,
            clock: outer,
            sourcePolicy: new SceneAnimationSourcePolicy(NegativeZero, provenance: SceneValueProvenance.Authored),
            events: [new SceneAnimationEvent(NegativeZero, "original event\r\nΩ")]);

        using var json = JsonDocument.Parse(BlendAnimationMetadata.Create(clip, token));
        var root = json.RootElement;
        Assert.Equal("same name", root.GetProperty("sourceName").GetString());
        Assert.Equal(int.MinValue, root.GetProperty("authoredDurationBits").GetInt32());
        Assert.Equal(0f, root.GetProperty("authoredDurationSeconds").GetSingle());
        AssertClock(outer, root.GetProperty("clock"));
        Assert.Equal(int.MinValue, root.GetProperty("sourcePolicy").GetProperty("weightBits").GetInt32());
        var item = Assert.Single(root.GetProperty("events").EnumerateArray());
        Assert.Equal(int.MinValue, item.GetProperty("timeBits").GetInt32());
        Assert.Equal(clip.Events[0].Text, item.GetProperty("text").GetString());
        var channels = root.GetProperty("channels");
        Assert.Equal(2, channels.GetArrayLength());
        Assert.False(channels[0].TryGetProperty("granny2Srt", out _));
        Assert.Equal(int.MinValue, channels[0].GetProperty("curveDurationBits").GetInt32());
        var channel = channels[1];
        Assert.Equal("matrix-tracks", channel.GetProperty("sourceDomain").GetString());
        Assert.Equal(1, channel.GetProperty("sourceTrack").GetInt32());
        Assert.Equal(3, channel.GetProperty("node").GetInt32());
        Assert.Equal("Granny2Srt", channel.GetProperty("interpolation").GetString());
        AssertClock(inner, channel.GetProperty("clock"));
        Assert.Equal(7, channel.GetProperty("sourcePolicy").GetProperty("priority").GetInt32());
        Assert.Equal(track.SourcePolicy!.Evidence,
            channel.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
        var encoded = channel.GetProperty("granny2Srt");
        Assert.Equal(1, encoded.GetProperty("version").GetInt32());
        Assert.Equal("GRANNY2_2_4_0_10_NONCYCLING_UNIT_WEIGHT", encoded.GetProperty("policy").GetString());
        Assert.Equal("sourceMetadataOnly", encoded.GetProperty("execution").GetString());
        Assert.Equal("RowVector", encoded.GetProperty("matrixConvention").GetString());
        Assert.Equal("Float32Int32Bits", encoded.GetProperty("scalarEncoding").GetString());
        Assert.Equal((int)source.Components, encoded.GetProperty("components").GetInt32());
        Assert.Equal(binding.ToString(), encoded.GetProperty("bindingPrecision").GetString());
        Assert.Equal(sampling.ToString(), encoded.GetProperty("samplingPrecision").GetString());
        Assert.Equal(mode, source.QuaternionMode);
        Assert.Equal(mode.ToString(), encoded.GetProperty("quaternionMode").GetString());
        Assert.Equal("NativeNearUnitPolynomialOrReciprocalSquareRoot",
            encoded.GetProperty("quaternionNormalization").GetString());
        Assert.Equal(originalBind,
            encoded.GetProperty("bindFrameBits").EnumerateArray().Select(static value => value.GetInt32()));
        AssertNumeric(source.Translation, encoded.GetProperty("translation"));
        AssertNumeric(source.Rotation, encoded.GetProperty("rotation"));
        var rows = encoded.GetProperty("scaleRows");
        Assert.Equal(3, rows.GetArrayLength());
        for (var row = 0; row < 3; row++)
        {
            AssertNumeric(source.ScaleRows[row], rows[row]);
        }

        Assert.Same(source, clip.MatrixTracks[1].Granny2Srt);
        Assert.Same(track, clip.MatrixTracks[1]);
        Assert.Same(inner, track.Clock);
        Assert.Same(outer, clip.Clock);
        Assert.Equal(originalBind, FrameBits(source.BindFrame));
        Assert.Equal(controls, source.Rotation.ControlPoints.Select(BitConverter.SingleToInt32Bits));
        Assert.Empty(track.Times);
        Assert.Empty(track.Matrices);
    }

    /// <summary>Present identity components remain distinct from missing components and absent clocks/duration stay absent.</summary>
    /// <param name="components">No native component, an identity translation, or an identity rotation.</param>
    [Theory]
    [InlineData(SceneGranny2TransformComponents.None)]
    [InlineData(SceneGranny2TransformComponents.Translation)]
    [InlineData(SceneGranny2TransformComponents.Rotation)]
    public void AbsentAndPresentIdentityComponentsRemainDistinct(SceneGranny2TransformComponents components)
    {
        var token = TestContext.Current.CancellationToken;
        var translation = components == SceneGranny2TransformComponents.Translation
            ? new SceneGrannyCurve(0, 3, [NegativeZero], [NegativeZero, 0, 0], NegativeZero)
            : null;
        var rotation = components == SceneGranny2TransformComponents.Rotation
            ? new SceneGrannyCurve(0, 4, [NegativeZero], [NegativeZero, 0, 0, 1], NegativeZero)
            : null;
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var clip = Clip(source);
        using var json = JsonDocument.Parse(BlendAnimationMetadata.Create(clip, token));
        var root = json.RootElement;
        Assert.False(root.TryGetProperty("authoredDurationSeconds", out _));
        Assert.False(root.TryGetProperty("authoredDurationBits", out _));
        Assert.False(root.TryGetProperty("clock", out _));
        var channel = Assert.Single(root.GetProperty("channels").EnumerateArray());
        Assert.False(channel.TryGetProperty("clock", out _));
        var encoded = channel.GetProperty("granny2Srt");
        Assert.Equal((int)components, encoded.GetProperty("components").GetInt32());
        AssertNumeric(translation, encoded.GetProperty("translation"));
        AssertNumeric(rotation, encoded.GetProperty("rotation"));
        Assert.Empty(encoded.GetProperty("scaleRows").EnumerateArray());
    }

    /// <summary>
    ///     Even controls with an undefined native quaternion remain preservable because metadata never evaluates
    ///     playback.
    /// </summary>
    [Fact]
    public void UnsampleableQuaternionIsRetainedWithoutNormalizationOrSampling()
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = new SceneGrannyCurve(0, 4, [NegativeZero], [NegativeZero, 0, 0, 0]);
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, rotation, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        Assert.Throws<ArithmeticException>(() => source.SampleFrame(0, token));
        using var json = JsonDocument.Parse(BlendAnimationMetadata.Create(Clip(source), token));
        AssertNumeric(rotation,
            json.RootElement.GetProperty("channels")[0].GetProperty("granny2Srt").GetProperty("rotation"));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(source.Rotation!.ControlPoints[0]));
    }

    /// <summary>
    ///     The established Granny 1 object retains its exact fields and encoding beside a separately named Granny 2
    ///     object.
    /// </summary>
    [Fact]
    public void Granny1SerializationRemainsSeparateAndUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var first = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [NegativeZero], [NegativeZero, 2, 3]), null, cancellationToken: token);
        var second = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        var clip = new SceneAnimation("mixed sources", [], matrixTracks:
            [new SceneMatrixTrack(0, first), new SceneMatrixTrack(1, second)], durationSeconds: 0);
        using var json = JsonDocument.Parse(BlendAnimationMetadata.Create(clip, token));
        var channels = json.RootElement.GetProperty("channels");
        var original = channels[0].GetProperty("grannySrt");
        Assert.Equal(Granny1Properties, original.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(1, original.GetProperty("version").GetInt32());
        Assert.Equal("GRANNY1_1_2B_PC53_DEFAULT", original.GetProperty("policy").GetString());
        Assert.Equal(FrameBits(first.BindFrame),
            original.GetProperty("bindFrameBits").EnumerateArray().Select(static value => value.GetInt32()));
        AssertNumeric(first.Translation, original.GetProperty("translation"));
        Assert.Equal(JsonValueKind.Null, original.GetProperty("rotation").ValueKind);
        Assert.Empty(original.GetProperty("scaleRows").EnumerateArray());
        Assert.False(channels[0].TryGetProperty("granny2Srt", out _));
        Assert.False(channels[1].TryGetProperty("grannySrt", out _));
        Assert.True(channels[1].TryGetProperty("granny2Srt", out _));
    }

    /// <summary>Cancellation, invalid Unicode and the existing numeric metadata ceiling cannot return a partial payload.</summary>
    [Fact]
    public void CancellationTextAndNumericBudgetFailuresDoNotPublishMetadata()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        var small = Clip(source);
        var expected = BlendAnimationMetadata.Create(small, token);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            BlendAnimationMetadata.Create(small, canceled.Token)).CancellationToken);
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            BlendAnimationMetadata.Create(new SceneAnimation("empty", []), canceled.Token)).CancellationToken);
        var malformed = new SceneAnimation("\ud800", [], matrixTracks: [new SceneMatrixTrack(0, source)]);
        Assert.Throws<NotSupportedException>(() => BlendAnimationMetadata.Create(malformed, token));
        var tooMuchText =
            new SceneAnimation(new string('x', 700_000), [], matrixTracks: [new SceneMatrixTrack(0, source)]);
        Assert.Throws<NotSupportedException>(() => BlendAnimationMetadata.Create(tooMuchText, token));

        const int count = 160_000;
        var large = new SceneGrannyCurve(0, 3, Enumerable.Repeat(NegativeZero, count),
            Enumerable.Repeat(NegativeZero, count * 3));
        var largeSource = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, large, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        string? incomplete = null;
        Assert.Throws<NotSupportedException>(() =>
            incomplete = BlendAnimationMetadata.Create(Clip(largeSource), token));
        Assert.Null(incomplete);
        Assert.Equal(count, largeSource.Translation!.ControlPointCount);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(largeSource.Translation.ControlPoints[^1]));
        Assert.Equal(expected, BlendAnimationMetadata.Create(small, token));
    }

    /// <summary>
    ///     Builds distinct degree, selector, signed-zero, nonunit quaternion and shear declarations without sampling
    ///     them.
    /// </summary>
    private static SceneGranny2SrtCurve RichSource(SceneGranny2Precision binding, SceneGranny2Precision sampling,
        SceneGranny2QuaternionMode mode, CancellationToken token)
    {
        var quaternion = new Quaternion(.25f, -.5f, .75f, 1.25f);
        var first = mode == SceneGranny2QuaternionMode.Negate ? -quaternion : quaternion;
        var last = mode == SceneGranny2QuaternionMode.RestRelative ? -first : first;
        var bind = new SceneGrannySrt(new Vector3(NegativeZero, 2, -3), quaternion,
            new Matrix4x4(2, NegativeZero, .25f, 0, .5f, 3, 0, 0, 0, -.25f, 4, 0, 0, 0, 0, 1));
        var translation = new SceneGrannyCurve(0, 3, [-1, NegativeZero, 0, 2],
            [NegativeZero, 2, 3, 1, NegativeZero, -2, 2, 4, NegativeZero, 5, 6, 7], NegativeZero,
            SceneGrannyKnotSelection.FirstAtOrAfter);
        var rotation = new SceneGrannyCurve(1, 4, RotationTimes,
            [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W]);
        SceneGrannyCurve[] rows =
        [
            new(2, 3, ScaleTimes, [2, NegativeZero, .25f, 3, .5f, 0, 4, 0, 0], 2),
            new(2, 3, ScaleTimes, [.5f, 3, 0, NegativeZero, 2, .25f, 0, 1, 0], 2),
            new(2, 3, ScaleTimes, [0, -.25f, 4, 0, NegativeZero, 3, 0, 0, 2], 2)
        ];
        return new SceneGranny2SrtCurve(bind, translation, rotation, rows, binding, sampling, token);
    }

    /// <summary>Creates a metadata-only caller around a raw source, without authoring clocks or a clip duration.</summary>
    private static SceneAnimation Clip(SceneGranny2SrtCurve source)
    {
        return new SceneAnimation("raw", [], matrixTracks: [new SceneMatrixTrack(0, source)]);
    }

    /// <summary>Checks each source operand against both its readable declaration and explicit Float32 bit field.</summary>
    private static void AssertClock(SceneAnimationClock source, JsonElement encoded)
    {
        Assert.Equal(source.Frequency, encoded.GetProperty("frequency").GetSingle());
        Assert.Equal(source.PhaseSeconds, encoded.GetProperty("phaseSeconds").GetSingle());
        Assert.Equal(source.StartSeconds, encoded.GetProperty("startSeconds").GetSingle());
        Assert.Equal(source.StopSeconds, encoded.GetProperty("stopSeconds").GetSingle());
        Assert.Equal(BitConverter.SingleToInt32Bits(source.Frequency), encoded.GetProperty("frequencyBits").GetInt32());
        Assert.Equal(BitConverter.SingleToInt32Bits(source.PhaseSeconds),
            encoded.GetProperty("phaseSecondsBits").GetInt32());
        Assert.Equal(BitConverter.SingleToInt32Bits(source.StartSeconds),
            encoded.GetProperty("startSecondsBits").GetInt32());
        Assert.Equal(BitConverter.SingleToInt32Bits(source.StopSeconds),
            encoded.GetProperty("stopSecondsBits").GetInt32());
        Assert.Equal(source.Cycle.ToString(), encoded.GetProperty("cycle").GetString());
    }

    /// <summary>Checks complete curve identity, inactive terminal metadata, and every original knot and control bit.</summary>
    private static void AssertNumeric(SceneGrannyCurve? source, JsonElement encoded)
    {
        if (source is null)
        {
            Assert.Equal(JsonValueKind.Null, encoded.ValueKind);
            return;
        }

        Assert.Equal(source.Degree, encoded.GetProperty("degree").GetInt32());
        Assert.Equal(source.ComponentCount, encoded.GetProperty("componentCount").GetInt32());
        Assert.Equal(source.KnotSelection.ToString(), encoded.GetProperty("knotSelection").GetString());
        Assert.Equal(BitConverter.SingleToInt32Bits(source.CurveDurationSeconds),
            encoded.GetProperty("curveDurationBits").GetInt32());
        Assert.Equal(source.Times.Select(BitConverter.SingleToInt32Bits),
            encoded.GetProperty("timeBits").EnumerateArray().Select(static value => value.GetInt32()));
        Assert.Equal(source.ControlPoints.Select(BitConverter.SingleToInt32Bits),
            encoded.GetProperty("controlBits").EnumerateArray().Select(static value => value.GetInt32()));
    }

    /// <summary>Copies the original sixteen SRT fields in the existing metadata's scene-row convention.</summary>
    private static int[] FrameBits(SceneGrannySrt frame)
    {
        var p = frame.Translation;
        var q = frame.Rotation;
        var s = frame.ScaleShear;
        float[] values =
        [
            p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
            s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33
        ];
        return values.Select(BitConverter.SingleToInt32Bits).ToArray();
    }
}
