// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks versioned capture ownership and exact independently timed animation samples without native resources.</summary>
public sealed class SceneCaptureLayerStateTests
{
    /// <summary>Legacy selection retains its original exact compact field order and numeric representation.</summary>
    [Fact]
    public void LegacyJsonBytesAndRoundTripRemainUnchanged()
    {
        const string expected =
            """{"version":1,"sceneIndex":0,"width":320,"height":200,"camera":{"position":[0,0,5],"forward":[0,0,-1],"right":[1,0,0],"up":[0,1,0]},"lens":{"kind":"orthographic","verticalExtent":2,"near":1,"far":10},"background":[0,0,0],"lightDirection":[0,1,0],"ambient":[1,1,1],"lightIntensity":1,"wireframe":false,"clipIndex":3,"clipTimeSeconds":0.25,"presentationTimeSeconds":5.5}""";
        var json = SceneCaptureStateJson.ToJson(Create(clipIndex: 3, clipTime: .25f));
        Assert.Equal(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(json));
        var restored = SceneCaptureStateJson.FromJson(json);
        Assert.Null(restored.AnimationLayers);
        Assert.Equal(3, restored.ClipIndex);
        Assert.Equal(.25f, restored.ClipTimeSeconds);
        Assert.Equal(expected, SceneCaptureStateJson.ToJson(restored));
        Assert.Equal(16 * 1024, SceneCaptureStateJson.MaximumUtf8Bytes);
    }

    /// <summary>Version two owns exact ordered times and weights, including repeated indices and zero-weight samples.</summary>
    [Fact]
    public void LayeredRoundTripSnapshotsIndependentSamplesAndEffectClock()
    {
        SceneAnimationLayer[] input = [new(3, .125f, .25f), new(3, 1.75f, 0), new(9, float.MaxValue, float.MaxValue)];
        var expected = input.ToArray();
        var state = Create(input);
        Array.Fill(input, new SceneAnimationLayer(99, 99));
        Assert.Equal(expected, state.AnimationLayers);
        var json = SceneCaptureStateJson.ToJson(state);
        Assert.StartsWith("{\"version\":2,", json, StringComparison.Ordinal);
        var restored = SceneCaptureStateJson.FromJson(json);
        Assert.Null(restored.ClipIndex);
        Assert.Equal(0, restored.ClipTimeSeconds);
        Assert.Equal(5.5, restored.PresentationTimeSeconds);
        Assert.Equal(expected, restored.AnimationLayers);
        Assert.Equal(json, SceneCaptureStateJson.ToJson(restored));
        Assert.False(restored.AnimationLayers is SceneAnimationLayer[]);
    }

    /// <summary>An explicit empty layered selection remains distinct from a legacy authored-rest selection.</summary>
    [Fact]
    public void EmptyLayersRetainVersionTwoAndIndependentClock()
    {
        var json = SceneCaptureStateJson.ToJson(Create([]));
        var restored = SceneCaptureStateJson.FromJson(json);
        Assert.NotNull(restored.AnimationLayers);
        Assert.Empty(restored.AnimationLayers);
        Assert.Null(restored.ClipIndex);
        Assert.Equal(5.5, restored.PresentationTimeSeconds);
        Assert.Contains("\"animationLayers\":[]", json, StringComparison.Ordinal);
        Assert.Equal(json, SceneCaptureStateJson.ToJson(restored));
    }

    /// <summary>Layered selection cannot silently override legacy clip state or a nonzero legacy clip clock.</summary>
    [Fact]
    public void LayeredAndLegacySelectionRemainMutuallyExclusive()
    {
        Assert.Throws<ArgumentException>(() => Create([], 0));
        Assert.Throws<ArgumentException>(() => Create([new SceneAnimationLayer(1, .5f)], 3, .25f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create([], clipTime: .25f));
    }

    /// <summary>Nonfinite and negative layer domains are rejected before an immutable capture is published.</summary>
    /// <param name="index">Original source animation index.</param>
    /// <param name="time">Exact local sample time.</param>
    /// <param name="weight">Normal animation contribution.</param>
    [Theory]
    [InlineData(-1, 0f, 1f)]
    [InlineData(0, -1f, 1f)]
    [InlineData(0, float.NaN, 1f)]
    [InlineData(0, float.PositiveInfinity, 1f)]
    [InlineData(0, float.NegativeInfinity, 1f)]
    [InlineData(0, 0f, -1f)]
    [InlineData(0, 0f, float.NaN)]
    [InlineData(0, 0f, float.PositiveInfinity)]
    [InlineData(0, 0f, float.NegativeInfinity)]
    public void InvalidLayerDomainsReject(int index, float time, float weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create([new SceneAnimationLayer(index, time, weight)]));
    }

    /// <summary>
    ///     Lazy layer admission stops at the first excess row and disposes the producer without publishing a partial
    ///     state.
    /// </summary>
    [Fact]
    public void BoundsLazyLayerEnumerationAndDisposesIt()
    {
        var observed = 0;
        var disposed = false;
        Assert.Equal(4096, SceneCaptureState.MaximumAnimationLayers);
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(ObserveLayers(
            SceneCaptureState.MaximumAnimationLayers + 2, () => observed++, () => disposed = true)));
        Assert.Equal(SceneCaptureState.MaximumAnimationLayers + 1, observed);
        Assert.True(disposed);
    }

    /// <summary>Every admissible layer can serialize at extreme numeric widths within the version-two budget.</summary>
    [Fact]
    public void MaximumLayerCountRoundTripsWithinLayeredPayloadBudget()
    {
        var row = new SceneAnimationLayer(int.MaxValue, float.MaxValue, float.MaxValue);
        var state = Create(Enumerable.Repeat(row, SceneCaptureState.MaximumAnimationLayers));
        var json = SceneCaptureStateJson.ToJson(state);
        Assert.True(Encoding.UTF8.GetByteCount(json) > SceneCaptureStateJson.MaximumUtf8Bytes);
        Assert.True(Encoding.UTF8.GetByteCount(json) <= SceneCaptureStateJson.MaximumLayeredUtf8Bytes);
        var restored = SceneCaptureStateJson.FromJson(json);
        Assert.Equal(SceneCaptureState.MaximumAnimationLayers, restored.AnimationLayers!.Count);
        Assert.All(restored.AnimationLayers, layer => Assert.Equal(row, layer));
        var node = JsonNode.Parse(json)!;
        node["animationLayers"]!.AsArray()
            .Add(new JsonObject { ["clipIndex"] = 0, ["timeSeconds"] = 0, ["weight"] = 1 });
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(node.ToJsonString()));
    }

    /// <summary>Only explicit version two admits the enlarged UTF-8 budget, and whitespace still counts toward both limits.</summary>
    [Fact]
    public void VersionedBudgetsRemainStrictIncludingWhitespaceAndUtf8()
    {
        var legacy = SceneCaptureStateJson.ToJson(Create());
        var exactLegacy = legacy.PadRight(SceneCaptureStateJson.MaximumUtf8Bytes, ' ');
        Assert.Null(SceneCaptureStateJson.FromJson(exactLegacy).AnimationLayers);
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(exactLegacy + " "));
        var layered = SceneCaptureStateJson.ToJson(Create([]));
        var exactLayered = layered.PadRight(SceneCaptureStateJson.MaximumLayeredUtf8Bytes, ' ');
        Assert.Empty(SceneCaptureStateJson.FromJson(exactLayered).AnimationLayers!);
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(exactLayered + " "));
        var multibyte = "{\"version\":2,\"unknown\":\"" + new string('\u20ac', 180000) + "\"}";
        Assert.True(multibyte.Length < SceneCaptureStateJson.MaximumLayeredUtf8Bytes);
        var failure = Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(multibyte));
        Assert.Contains("512 KiB", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Version two requires the exact layer schema and cannot be reinterpreted by changing only its version number.</summary>
    [Fact]
    public void LayeredSchemaRejectsMissingUnknownDuplicateAndMismatchedVersionFields()
    {
        var json = SceneCaptureStateJson.ToJson(Create([new SceneAnimationLayer(0, .5f, .25f)]));
        var missing = JsonNode.Parse(json)!;
        missing.AsObject().Remove("animationLayers");
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(missing.ToJsonString()));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"version\":2", "\"version\":1", StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"version\":2", "\"version\":3", StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"version\":2", "\"version\":2,\"version\":2",
                StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(json.Replace("\"version\":2",
            "\"version\":2,\"sourcePath\":\"ignored\"", StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"weight\":0.25", "\"weight\":0.25,\"weight\":1",
                StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"weight\":0.25", "\"weight\":0.25,\"loop\":true",
                StringComparison.Ordinal)));
        var missingWeight = JsonNode.Parse(json)!;
        missingWeight["animationLayers"]![0]!.AsObject().Remove("weight");
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(missingWeight.ToJsonString()));
    }

    /// <summary>Invalid layer JSON values become portable format errors rather than partially restored captures.</summary>
    /// <param name="replacement">Raw JSON replacing the required layer array.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[null]")]
    [InlineData("[{\"clipIndex\":-1,\"timeSeconds\":0,\"weight\":1}]")]
    [InlineData("[{\"clipIndex\":2147483648,\"timeSeconds\":0,\"weight\":1}]")]
    [InlineData("[{\"clipIndex\":0,\"timeSeconds\":-1,\"weight\":1}]")]
    [InlineData("[{\"clipIndex\":0,\"timeSeconds\":1e400,\"weight\":1}]")]
    [InlineData("[{\"clipIndex\":0,\"timeSeconds\":0,\"weight\":-1}]")]
    [InlineData("[{\"clipIndex\":0,\"timeSeconds\":0,\"weight\":1e400}]")]
    [InlineData("[{\"clipIndex\":0,\"timeSeconds\":0,\"weight\":\"NaN\"}]")]
    public void InvalidLayerJsonRejects(string replacement)
    {
        var root = JsonNode.Parse(SceneCaptureStateJson.ToJson(Create([])))!;
        root["animationLayers"] = JsonNode.Parse(replacement);
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(root.ToJsonString()));
    }

    /// <summary>Creates an exact axis-aligned camera capture with a distinct effect clock and optional layer selection.</summary>
    /// <param name="layers">Optional explicit sample sequence.</param>
    /// <param name="clipIndex">Optional legacy clip index, mutually exclusive with layers.</param>
    /// <param name="clipTime">Legacy clip-local time, zero when no legacy clip is selected.</param>
    /// <returns>A bounded capture specification using exactly representable numeric components.</returns>
    private static SceneCaptureState Create(IEnumerable<SceneAnimationLayer>? layers = null, int? clipIndex = null,
        float clipTime = 0)
    {
        return new SceneCaptureState(0, 320, 200,
            CameraPose.FromBasis(new Vector3(0, 0, 5), new Vector3(0, 0, -1), Vector3.UnitX, Vector3.UnitY),
            CameraLens.Orthographic(2, 1, 10), Vector3.Zero, Vector3.UnitY, Vector3.One, 1, false,
            clipIndex, clipTime, 5.5, layers);
    }

    /// <summary>Observes requested rows and disposal from bounded capture admission.</summary>
    /// <param name="count">Maximum rows available to the consumer.</param>
    /// <param name="onRow">Callback before each yield.</param>
    /// <param name="onDispose">Callback when enumeration exits.</param>
    /// <returns>Repeated valid layer samples; repeated indices remain meaningful.</returns>
    private static IEnumerable<SceneAnimationLayer> ObserveLayers(int count, Action onRow, Action onDispose)
    {
        try
        {
            for (var index = 0; index < count; index++)
            {
                onRow();
                yield return new SceneAnimationLayer(0, .5f);
            }
        }
        finally
        {
            onDispose();
        }
    }
}
