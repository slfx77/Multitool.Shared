// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact dump contracts for source clock domains, timing provenance and ordered opaque events.</summary>
public sealed class ModelDocumentJsonAnimationTimingTests
{
    /// <summary>
    ///     Generated dump metadata retains every timing field and each event, including duplicate signed times and
    ///     malformed text.
    /// </summary>
    [Fact]
    public void ExactDumpPreservesTimingDomainsAndOrderedEvents()
    {
        var source = SceneAnimationTimingTestModel.Create();
        var clip = source.Animations[0];
        using var dumped = ModelDumpJsonTestHelper.Dump(source);
        var animation = dumped.RootElement.GetProperty("document").GetProperty("animations")[0];
        Clock(clip.Clock!, animation.GetProperty("clock"));
        Clock(clip.MorphTracks[0].Clock!, animation.GetProperty("morphTracks")[0].GetProperty("clock"));
        Clock(clip.TransformTracks[0].Clock!, animation.GetProperty("transformTracks")[0].GetProperty("clock"));
        Clock(clip.MatrixTracks[0].Clock!, animation.GetProperty("matrixTracks")[0].GetProperty("clock"));
        var timing = animation.GetProperty("timing");
        Assert.Equal(BitConverter.DoubleToInt64Bits(clip.Timing!.FramesPerSecond!.Value),
            BitConverter.DoubleToInt64Bits(timing.GetProperty("framesPerSecond").GetDouble()));
        Assert.Equal(BitConverter.DoubleToInt64Bits(clip.Timing.RawRate!.Value),
            BitConverter.DoubleToInt64Bits(timing.GetProperty("rawRate").GetDouble()));
        Assert.Equal("milliseconds/frame", timing.GetProperty("rawRateUnit").GetString());
        Assert.Equal("ReverseEngineered", timing.GetProperty("provenance").GetString());
        Assert.Equal(" source rate retained\r\nwithout resampling ", timing.GetProperty("evidence").GetString());
        var events = animation.GetProperty("events");
        Assert.Equal(5, events.GetArrayLength());
        for (var index = 0; index < clip.Events.Count; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(clip.Events[index].TimeSeconds),
                BitConverter.SingleToInt32Bits(events[index].GetProperty("timeSeconds").GetSingle()));
        }

        Assert.Equal("step\r\n", events[0].GetProperty("text").GetString());
        Assert.Equal("start", events[1].GetProperty("text").GetString());
        Assert.Equal("step\r\n", events[2].GetProperty("text").GetString());
        Assert.Equal("", events[3].GetProperty("text").GetString());
        var malformed = events[4].GetProperty("text");
        Assert.Equal("utf16le", malformed.GetProperty("encoding").GetString());
        Assert.Equal(new byte[] { 0x41, 0, 0, 0xD8, 0x42, 0 }, malformed.GetProperty("codeUnits").GetBytesFromBase64());
    }

    /// <summary>A legacy clip remains explicitly unclocked, with absent timing evidence and no invented events.</summary>
    [Fact]
    public void LegacyDumpDoesNotInventTimingMetadata()
    {
        var source = SceneAnimationTimingTestModel.Create();
        var oldClip = new SceneAnimation("legacy", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [0, 0, 0])]);
        var legacy = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            animations: [oldClip]);
        using var dumped = ModelDumpJsonTestHelper.Dump(legacy);
        var animation = dumped.RootElement.GetProperty("document").GetProperty("animations")[0];
        Assert.Equal(JsonValueKind.Null, animation.GetProperty("clock").ValueKind);
        Assert.Equal(JsonValueKind.Null, animation.GetProperty("timing").ValueKind);
        Assert.Equal(0, animation.GetProperty("events").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, animation.GetProperty("transformTracks")[0].GetProperty("clock").ValueKind);
    }

    /// <summary>Checks the exact scalar representation and declared cycle rather than deriving a sampled animation result.</summary>
    /// <param name="expected">The immutable source clock whose complete metadata must survive.</param>
    /// <param name="actual">The serialized generated-metadata clock object.</param>
    private static void Clock(SceneAnimationClock expected, JsonElement actual)
    {
        Assert.Equal(expected.Frequency, actual.GetProperty("frequency").GetSingle());
        Assert.Equal(expected.PhaseSeconds, actual.GetProperty("phaseSeconds").GetSingle());
        Assert.Equal(expected.StartSeconds, actual.GetProperty("startSeconds").GetSingle());
        Assert.Equal(expected.StopSeconds, actual.GetProperty("stopSeconds").GetSingle());
        Assert.Equal(expected.Cycle.ToString(), actual.GetProperty("cycle").GetString());
    }
}
