// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact cubic source payloads through generated bounded JSON serialization without evaluating a curve.</summary>
public sealed class ModelDocumentJsonAnimationSourceCubicTests
{
    /// <summary>
    ///     Hermite keeps original normalized-segment tangent triples and distinct absent TBC metadata on both track
    ///     types.
    /// </summary>
    [Fact]
    public void HermiteDumpRetainsEveryTransformAndMorphTangentScalar()
    {
        var source = SceneAnimationSourceCubicTestModel.Create();
        using var dumped = ModelDumpJsonTestHelper.Dump(source);
        var clip = dumped.RootElement.GetProperty("document").GetProperty("animations")[0];
        var transform = clip.GetProperty("transformTracks")[0];
        var morph = clip.GetProperty("morphTracks")[0];
        Assert.Equal("Hermite", transform.GetProperty("interpolation").GetString());
        Assert.Equal("Hermite", morph.GetProperty("interpolation").GetString());
        ModelDumpJsonTestHelper.Singles(source.Animations[0].TransformTracks[0].Times.ToArray(),
            transform.GetProperty("times"));
        ModelDumpJsonTestHelper.Singles(source.Animations[0].TransformTracks[0].Values.ToArray(),
            transform.GetProperty("values"));
        ModelDumpJsonTestHelper.Singles(source.Animations[0].MorphTracks[0].Weights.ToArray(),
            morph.GetProperty("weights"));
        Assert.Equal(JsonValueKind.Null, transform.GetProperty("tbcParameters").ValueKind);
        Assert.Equal(JsonValueKind.Null, transform.GetProperty("tbcEndpoints").ValueKind);
        Assert.Equal(JsonValueKind.Null, morph.GetProperty("tbcParameters").ValueKind);
        Assert.Equal(JsonValueKind.Null, morph.GetProperty("tbcEndpoints").ValueKind);
    }

    /// <summary>TBC emits named tension/continuity/bias values in source order and the exact supplied boundary tangents.</summary>
    [Fact]
    public void TbcDumpRetainsNamedParametersAndExplicitEndpointVectors()
    {
        var source = SceneAnimationSourceCubicTestModel.Create();
        using var dumped = ModelDumpJsonTestHelper.Dump(source);
        var clip = dumped.RootElement.GetProperty("document").GetProperty("animations")[1];
        var transform = clip.GetProperty("transformTracks")[0];
        var morph = clip.GetProperty("morphTracks")[0];
        Assert.Equal("Tbc", transform.GetProperty("interpolation").GetString());
        Assert.Equal("Tbc", morph.GetProperty("interpolation").GetString());
        Parameters(source.Animations[1].TransformTracks[0].TbcParameters!, transform.GetProperty("tbcParameters"));
        Parameters(source.Animations[1].MorphTracks[0].TbcParameters!, morph.GetProperty("tbcParameters"));
        Endpoints(source.Animations[1].TransformTracks[0].TbcEndpoints!, transform.GetProperty("tbcEndpoints"));
        Endpoints(source.Animations[1].MorphTracks[0].TbcEndpoints!, morph.GetProperty("tbcEndpoints"));
        ModelDumpJsonTestHelper.Singles(source.Animations[1].TransformTracks[0].Values.ToArray(),
            transform.GetProperty("values"));
        ModelDumpJsonTestHelper.Singles(source.Animations[1].MorphTracks[0].Weights.ToArray(),
            morph.GetProperty("weights"));
    }

    /// <summary>A one-key source retains its parameter without inventing endpoint tangents or a second key in the exact dump.</summary>
    [Fact]
    public void SingleKeyTbcDumpKeepsAbsentEndpointsDistinctFromZeroTangents()
    {
        var source = SceneAnimationSourceCubicTestModel.Create();
        using var dumped = ModelDumpJsonTestHelper.Dump(source);
        var clip = dumped.RootElement.GetProperty("document").GetProperty("animations")[2];
        var transform = clip.GetProperty("transformTracks")[0];
        var morph = clip.GetProperty("morphTracks")[0];
        Assert.Equal(1, transform.GetProperty("times").GetArrayLength());
        Assert.Equal(1, morph.GetProperty("times").GetArrayLength());
        Parameters(source.Animations[2].TransformTracks[0].TbcParameters!, transform.GetProperty("tbcParameters"));
        Parameters(source.Animations[2].MorphTracks[0].TbcParameters!, morph.GetProperty("tbcParameters"));
        Assert.Equal(JsonValueKind.Null, transform.GetProperty("tbcEndpoints").ValueKind);
        Assert.Equal(JsonValueKind.Null, morph.GetProperty("tbcEndpoints").ValueKind);
    }

    /// <summary>Compares each named source scalar bitwise, including negative zero, without relying on a serialization oracle.</summary>
    /// <param name="expected">Original immutable per-key parameters.</param>
    /// <param name="actual">The ordered generated-metadata JSON list.</param>
    private static void Parameters(IReadOnlyList<SceneTbcParameters> expected, JsonElement actual)
    {
        Assert.Equal(expected.Count, actual.GetArrayLength());
        for (var index = 0; index < expected.Count; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[index].Tension),
                BitConverter.SingleToInt32Bits(actual[index].GetProperty("tension").GetSingle()));
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[index].Continuity),
                BitConverter.SingleToInt32Bits(actual[index].GetProperty("continuity").GetSingle()));
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[index].Bias),
                BitConverter.SingleToInt32Bits(actual[index].GetProperty("bias").GetSingle()));
        }
    }

    /// <summary>Compares complete supplied start/outgoing and end/incoming vectors without deriving boundary policy.</summary>
    /// <param name="expected">The original explicit normalized-segment tangents.</param>
    /// <param name="actual">The generated-metadata endpoint object.</param>
    private static void Endpoints(SceneTbcEndpointTangents expected, JsonElement actual)
    {
        ModelDumpJsonTestHelper.Singles(expected.StartOutgoing.ToArray(), actual.GetProperty("startOutgoing"));
        ModelDumpJsonTestHelper.Singles(expected.EndIncoming.ToArray(), actual.GetProperty("endIncoming"));
    }
}
