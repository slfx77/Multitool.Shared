// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks that exact diagnostic output preserves clip and track policies independently of playback
///     interpretation.
/// </summary>
public sealed class ModelDocumentJsonAnimationSourcePolicyTests
{
    /// <summary>Dumping retains an exact or unresolved root, signed clip weight and all three channel priorities.</summary>
    /// <param name="resolved">Whether the source declares an exact node binding in addition to its original name.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DumpRetainsSourcePoliciesWithoutNameBinding(bool resolved)
    {
        var original = SceneAnimationTimingTestModel.Create();
        var root = new SceneAnimationAccumulationRoot(resolved ? 1 : null, " components\r\n ",
            SceneValueProvenance.Authored, "root evidence");
        var clip = new SceneAnimation("policy",
            [new SceneMorphTrack(0, 1, [0], [1], sourcePolicy: new SceneAnimationTrackSourcePolicy(3))],
            transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [1, 2, 3],
                    sourcePolicy: new SceneAnimationTrackSourcePolicy(-7, SceneValueProvenance.Authored, " channel "))
            ],
            matrixTracks:
            [
                new SceneMatrixTrack(2, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey,
                    sourcePolicy: new SceneAnimationTrackSourcePolicy(int.MaxValue))
            ],
            sourcePolicy: new SceneAnimationSourcePolicy(-1.25f, root, SceneValueProvenance.Authored, "A\uD800B"));
        var source = new ModelDocument(original.SourceFormat, original.Name, original.Scenes, original.Nodes,
            original.Meshes, animations: [clip]);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        using var dumped = ModelDumpJsonTestHelper.Dump(source);
        var animation = dumped.RootElement.GetProperty("document").GetProperty("animations")[0];
        var policy = animation.GetProperty("sourcePolicy");
        Assert.Equal(-1.25f, policy.GetProperty("weight").GetSingle());
        Assert.Equal("Authored", policy.GetProperty("provenance").GetString());
        Assert.Equal(new byte[] { 0x41, 0, 0, 0xD8, 0x42, 0 },
            policy.GetProperty("evidence").GetProperty("codeUnits").GetBytesFromBase64());
        var actualRoot = policy.GetProperty("accumulationRoot");
        Assert.Equal(" components\r\n ", actualRoot.GetProperty("sourceName").GetString());
        if (resolved)
        {
            Assert.Equal(1, actualRoot.GetProperty("nodeIndex").GetInt32());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, actualRoot.GetProperty("nodeIndex").ValueKind);
        }

        Assert.Equal("root evidence", actualRoot.GetProperty("evidence").GetString());
        Assert.Equal(3,
            animation.GetProperty("morphTracks")[0].GetProperty("sourcePolicy").GetProperty("priority").GetInt32());
        var transform = animation.GetProperty("transformTracks")[0].GetProperty("sourcePolicy");
        Assert.Equal(-7, transform.GetProperty("priority").GetInt32());
        Assert.Equal("Authored", transform.GetProperty("provenance").GetString());
        Assert.Equal(" channel ", transform.GetProperty("evidence").GetString());
        Assert.Equal(int.MaxValue,
            animation.GetProperty("matrixTracks")[0].GetProperty("sourcePolicy").GetProperty("priority").GetInt32());
    }

    /// <summary>Legacy source clips retain absent policy rather than acquiring implicit weights, priorities or roots.</summary>
    [Fact]
    public void LegacyDumpDoesNotInventSourcePolicies()
    {
        using var dumped = ModelDumpJsonTestHelper.Dump(SceneAnimationTimingTestModel.Create());
        var animation = dumped.RootElement.GetProperty("document").GetProperty("animations")[0];
        Assert.Equal(JsonValueKind.Null, animation.GetProperty("sourcePolicy").ValueKind);
        Assert.Equal(JsonValueKind.Null, animation.GetProperty("morphTracks")[0].GetProperty("sourcePolicy").ValueKind);
        Assert.Equal(JsonValueKind.Null,
            animation.GetProperty("transformTracks")[0].GetProperty("sourcePolicy").ValueKind);
        Assert.Equal(JsonValueKind.Null,
            animation.GetProperty("matrixTracks")[0].GetProperty("sourcePolicy").ValueKind);
    }
}
