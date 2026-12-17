// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact source-channel state and curve buffers through generated dump serialization.</summary>
public sealed class ModelDocumentJsonAnimationSourceCurveTests
{
    /// <summary>
    ///     Generated dump metadata preserves Int16 controls and quantization scalars rather than substituting derived
    ///     Float32 values.
    /// </summary>
    [Fact]
    public void ExactDumpPreservesBothSplineStorageFormsAndSignedIntervals()
    {
        var source = SceneAnimationSourceCurveTestModel.CreateWithSplines();
        using var dumped = ModelDumpJsonTestHelper.Dump(source);
        var tracks = dumped.RootElement.GetProperty("document").GetProperty("animations")[0]
            .GetProperty("transformTracks");
        for (var index = 3; index < 5; index++)
        {
            var original = source.Animations[0].TransformTracks[index];
            var curve = original.Spline!;
            var track = tracks[index];
            var serialized = track.GetProperty("spline");
            Assert.Equal("BSpline", track.GetProperty("interpolation").GetString());
            Assert.Equal("Keyed", track.GetProperty("state").GetString());
            Assert.Equal(0, track.GetProperty("times").GetArrayLength());
            Assert.Equal(0, track.GetProperty("values").GetArrayLength());
            Assert.Equal(curve.Degree, serialized.GetProperty("degree").GetInt32());
            Assert.Equal(curve.ComponentCount, serialized.GetProperty("componentCount").GetInt32());
            Assert.Equal(curve.ControlPointCount, serialized.GetProperty("controlPointCount").GetInt32());
            Assert.Equal(curve.StartSeconds, serialized.GetProperty("startSeconds").GetSingle());
            Assert.Equal(curve.StopSeconds, serialized.GetProperty("stopSeconds").GetSingle());
            Assert.Equal(curve.IsQuantized, serialized.GetProperty("isQuantized").GetBoolean());
            Assert.Equal(curve.QuantizedControlPoints,
                serialized.GetProperty("quantizedControlPoints").EnumerateArray().Select(value => value.GetInt16()));
            ModelDumpJsonTestHelper.Singles(curve.ControlPoints.ToArray(), serialized.GetProperty("controlPoints"));
            ModelDumpJsonTestHelper.Singles(original.StaticValue!.ToArray(), track.GetProperty("staticValue"));
            QuantizationScalar(curve.Bias, serialized.GetProperty("bias"));
            QuantizationScalar(curve.Multiplier, serialized.GetProperty("multiplier"));
        }
    }

    /// <summary>Dump output distinguishes absence from constants and retains a keyed fallback without replacing authored keys.</summary>
    [Fact]
    public void ExactDumpDistinguishesChannelStatesAndIndependentFallbacks()
    {
        var source = SceneAnimationSourceCurveTestModel.Create();
        using var dumped = ModelDumpJsonTestHelper.Dump(source);
        var tracks = dumped.RootElement.GetProperty("document").GetProperty("animations")[0]
            .GetProperty("transformTracks");
        Assert.Equal(3, tracks.GetArrayLength());
        Assert.Equal("NotDriven", tracks[0].GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, tracks[0].GetProperty("staticValue").ValueKind);
        Assert.Equal(0, tracks[0].GetProperty("times").GetArrayLength());
        Assert.Equal("Constant", tracks[1].GetProperty("state").GetString());
        Assert.Equal(0, tracks[1].GetProperty("values").GetArrayLength());
        ModelDumpJsonTestHelper.Singles(source.Animations[0].TransformTracks[1].StaticValue!.ToArray(),
            tracks[1].GetProperty("staticValue"));
        Assert.Equal("Keyed", tracks[2].GetProperty("state").GetString());
        ModelDumpJsonTestHelper.Singles(source.Animations[0].TransformTracks[2].StaticValue!.ToArray(),
            tracks[2].GetProperty("staticValue"));
        ModelDumpJsonTestHelper.Singles(source.Animations[0].TransformTracks[2].Values.ToArray(),
            tracks[2].GetProperty("values"));
        foreach (var track in tracks.EnumerateArray())
        {
            Assert.Equal(JsonValueKind.Null, track.GetProperty("spline").ValueKind);
        }
    }

    /// <summary>Checks absence independently from every Float32 bit of a retained quantization scalar.</summary>
    /// <param name="expected">The original scalar, absent for unquantized controls.</param>
    /// <param name="actual">The generated JSON property.</param>
    private static void QuantizationScalar(float? expected, JsonElement actual)
    {
        if (expected is { } value)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits(actual.GetSingle()));
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, actual.ValueKind);
        }
    }
}
