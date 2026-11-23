using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises portable reproducible camera state, exact numeric round trips and strict bounded JSON admission.</summary>
public sealed class SceneCaptureStateTests
{
    /// <summary>
    ///     Both projection families retain exact saved basis components, roll, dimensions, lighting and independent
    ///     times.
    /// </summary>
    /// <param name="perspective">Whether to exercise a perspective lens or a rolled orthographic view.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JsonRoundTripPreservesEverySavedComponentExactly(bool perspective)
    {
        var state = Create(perspective);
        var json = SceneCaptureStateJson.ToJson(state);
        var restored = SceneCaptureStateJson.FromJson(json);
        Assert.Equal(json, SceneCaptureStateJson.ToJson(restored));
        Assert.Equal(state.Camera.Position, restored.Camera.Position);
        Assert.Equal(state.Camera.Forward, restored.Camera.Forward);
        Assert.Equal(state.Camera.Right, restored.Camera.Right);
        Assert.Equal(state.Camera.Up, restored.Camera.Up);
        Assert.Equal(state.LightDirection, restored.LightDirection);
        Assert.Equal(state.Background, restored.Background);
        Assert.Equal(state.Ambient, restored.Ambient);
        Assert.Equal(state.LightIntensity, restored.LightIntensity);
        Assert.Equal(state.ClipIndex, restored.ClipIndex);
        Assert.Equal(state.ClipTimeSeconds, restored.ClipTimeSeconds);
        Assert.Equal(state.PresentationTimeSeconds, restored.PresentationTimeSeconds);
        var originalFrame = new CameraFrame(state.Camera, state.Lens, state.Width / (float)state.Height);
        var restoredFrame = new CameraFrame(restored.Camera, restored.Lens, restored.Width / (float)restored.Height);
        Assert.Equal(originalFrame.ViewProjection, restoredFrame.ViewProjection);
    }

    /// <summary>Display culture never changes serialized field identifiers or decimal notation.</summary>
    [Fact]
    public void SerializationIsInvariantUnderCommaDecimalCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            var expected = SceneCaptureStateJson.ToJson(Create());
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var actual = SceneCaptureStateJson.ToJson(Create());
            Assert.Equal(expected, actual);
            Assert.Equal(.125f, SceneCaptureStateJson.FromJson(actual).ClipTimeSeconds);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>
    ///     JSON requires every versioned field and rejects unknown fields instead of ignoring possibly meaningful
    ///     options.
    /// </summary>
    [Fact]
    public void MissingUnknownAndDuplicateFieldsRejectAtEveryObjectLevel()
    {
        var json = SceneCaptureStateJson.ToJson(Create());
        var missing = JsonNode.Parse(json)!.AsObject();
        missing.Remove("clipIndex");
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(missing.ToJsonString()));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"version\":1", "\"version\":1,\"version\":1",
                StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"camera\":{", "\"camera\":{\"position\":[0,0,0],",
                StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() =>
            SceneCaptureStateJson.FromJson(json.Replace("\"lens\":{", "\"lens\":{\"kind\":\"perspective\",",
                StringComparison.Ordinal)));
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(json.Replace("\"version\":1",
            "\"version\":1,\"sourcePath\":\"ignored\"", StringComparison.Ordinal)));
    }

    /// <summary>Numeric shape and domain failures are consistently exposed as format errors to portable callers.</summary>
    /// <param name="field">A top-level required field to replace.</param>
    /// <param name="replacement">Raw JSON supplying an invalid value.</param>
    [Theory]
    [InlineData("version", "2")]
    [InlineData("version", "\"1\"")]
    [InlineData("width", "0")]
    [InlineData("height", "16385")]
    [InlineData("sceneIndex", "-1")]
    [InlineData("sceneIndex", "2147483648")]
    [InlineData("wireframe", "\"true\"")]
    [InlineData("clipIndex", "-1")]
    [InlineData("clipTimeSeconds", "-0.5")]
    [InlineData("clipTimeSeconds", "1e400")]
    [InlineData("presentationTimeSeconds", "-1")]
    [InlineData("presentationTimeSeconds", "1e100")]
    [InlineData("lightIntensity", "-1")]
    [InlineData("lightIntensity", "\"NaN\"")]
    [InlineData("lightDirection", "[0,0,0]")]
    [InlineData("background", "[0,0,2]")]
    [InlineData("ambient", "[-1,0,0]")]
    [InlineData("ambient", "[0,0]")]
    public void InvalidFieldsProduceFormatErrors(string field, string replacement)
    {
        var node = JsonNode.Parse(SceneCaptureStateJson.ToJson(Create()))!.AsObject();
        node[field] = JsonNode.Parse(replacement);
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(node.ToJsonString()));
    }

    /// <summary>Invalid projection parameters and a reflected camera basis never replace valid saved geometry.</summary>
    [Fact]
    public void InvalidCameraAndLensRejectWithoutRepair()
    {
        var lens = JsonNode.Parse(SceneCaptureStateJson.ToJson(Create()))!;
        lens["lens"]!["kind"] = "isometric";
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(lens.ToJsonString()));
        lens["lens"]!["kind"] = "perspective";
        lens["lens"]!["far"] = 0;
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(lens.ToJsonString()));
        var camera = JsonNode.Parse(SceneCaptureStateJson.ToJson(Create()))!;
        camera["camera"]!["right"] = new JsonArray(0, 0, 0);
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(camera.ToJsonString()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraPose.FromBasis(Vector3.Zero, -Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraPose.FromBasis(Vector3.Zero, -Vector3.UnitZ * 2, Vector3.UnitX, Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraPose.FromBasis(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitX, Vector3.UnitX));
    }

    /// <summary>Parsing includes whitespace in its UTF-8 budget and checks encoded bytes before inspecting unknown fields.</summary>
    [Fact]
    public void InputBudgetBoundsWhitespaceAndMultibyteUtf8()
    {
        var json = SceneCaptureStateJson.ToJson(Create());
        var exact = json.PadRight(SceneCaptureStateJson.MaximumUtf8Bytes, ' ');
        Assert.Equal(640, SceneCaptureStateJson.FromJson(exact).Width);
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(exact + " "));
        var multibyte = "{\"unknown\":\"" + new string('\u20ac', 6000) + "\"}";
        var failure = Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(multibyte));
        Assert.Contains("16 KiB", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Malformed syntax, comments, trailing values and explicit rest with nonzero clip time are rejected.</summary>
    [Fact]
    public void MalformedAndContradictoryRestStateReject()
    {
        var json = SceneCaptureStateJson.ToJson(Create());
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson("[]"));
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson("{"));
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(json + "{}"));
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson("/* state */" + json));
        var rest = JsonNode.Parse(json)!;
        rest["clipIndex"] = null;
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(rest.ToJsonString()));
        rest["clipTimeSeconds"] = 0;
        var restored = SceneCaptureStateJson.FromJson(rest.ToJsonString());
        Assert.Null(restored.ClipIndex);
        Assert.Equal(123456.125, restored.PresentationTimeSeconds);
    }

    /// <summary>Logical image payload admission is bounded before native allocation alignment is considered.</summary>
    [Fact]
    public void PixelPayloadUsesCheckedBoundedDimensions()
    {
        var state = Create();
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneCaptureState(0, 16384, 16384, state.Camera,
            state.Lens,
            state.Background, state.LightDirection, state.Ambient, 1, false, null, 0, 0));
        var exact = new SceneCaptureState(0, 8192, 8192, state.Camera, state.Lens,
            state.Background, state.LightDirection, state.Ambient, 1, false, null, 0, 0);
        Assert.Equal(SceneCaptureState.MaximumPixelBytes, (long)exact.Width * exact.Height * 4);
    }

    /// <summary>Source framing round-trips every lens family and preserves legacy versus explicit layer selection.</summary>
    /// <param name="lensKind">Free perspective, free orthographic, authored perspective or authored orthographic.</param>
    /// <param name="layerMode">Null legacy selection, empty rest selection or explicit ordered samples.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    [InlineData(3, 1)]
    [InlineData(3, 2)]
    public void SourceAspectRoundTripKeepsLensAndLayerModes(int lensKind, int layerMode)
    {
        var lens = lensKind switch
        {
            0 => CameraLens.Perspective(1, .1f, 100),
            1 => CameraLens.Orthographic(7, .1f, 100),
            2 => CameraLens.AuthoredPerspective(1.123456789, .125, null, 1.7),
            _ => CameraLens.AuthoredOrthographic(-4.125, 3.25, .5, 200)
        };
        SceneAnimationLayer[]? layers = layerMode switch
        {
            0 => null,
            1 => [],
            _ => [new SceneAnimationLayer(2, .125f, .75f), new SceneAnimationLayer(2, 1.5f, .25f)]
        };
        var original = Create();
        var state = new SceneCaptureState(3, 101, 60, original.Camera, lens, original.Background,
            original.LightDirection, original.Ambient, .75f, true, layerMode == 0 ? 5 : null,
            layerMode == 0 ? .125f : 0, 123.125, layers, 4d / 3);
        var json = SceneCaptureStateJson.ToJson(state);
        var restored = SceneCaptureStateJson.FromJson(json);

        Assert.Contains("\"version\":4", json, StringComparison.Ordinal);
        Assert.Equal(json, SceneCaptureStateJson.ToJson(restored));
        Assert.Equal(4d / 3, restored.PreferredAspectRatio);
        Assert.Equal(state.Camera.Position, restored.Camera.Position);
        Assert.Equal(state.Lens.IsAuthored, restored.Lens.IsAuthored);
        Assert.Equal(state.ClipIndex, restored.ClipIndex);
        Assert.Equal(state.ClipTimeSeconds, restored.ClipTimeSeconds);
        Assert.Equal(state.PresentationTimeSeconds, restored.PresentationTimeSeconds);
        if (layers is null)
        {
            Assert.Null(restored.AnimationLayers);
        }
        else
        {
            Assert.Equal(layers, restored.AnimationLayers);
        }

        Assert.Equal(new CameraFrame(state.Camera, state.Lens, 80f / 60).ViewProjection,
            new CameraFrame(restored.Camera, restored.Lens, 80f / 60).ViewProjection);
    }

    /// <summary>Null source framing leaves each historical serialization version byte-for-byte unchanged.</summary>
    /// <param name="version">The existing legacy, layered or authored-lens schema.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NullAspectKeepsFrozenLegacyJson(int version)
    {
        var state = new SceneCaptureState(0, 8, 4,
            CameraPose.FromBasis(Vector3.Zero, new Vector3(0, 0, -1), Vector3.UnitX, Vector3.UnitY),
            version == 3 ? CameraLens.AuthoredPerspective(1, 1, 10, 2) : CameraLens.Perspective(1, 1, 10),
            Vector3.Zero, Vector3.UnitZ, Vector3.Zero, 1, false, null, 0, 0,
            version == 2 ? [] : null);
        const string legacy =
            """{"version":1,"sceneIndex":0,"width":8,"height":4,"camera":{"position":[0,0,0],"forward":[0,0,-1],"right":[1,0,0],"up":[0,1,0]},"lens":{"kind":"perspective","verticalExtent":1,"near":1,"far":10},"background":[0,0,0],"lightDirection":[0,0,1],"ambient":[0,0,0],"lightIntensity":1,"wireframe":false,"clipIndex":null,"clipTimeSeconds":0,"presentationTimeSeconds":0}""";
        var expected = version switch
        {
            2 => legacy.Replace("\"version\":1", "\"version\":2", StringComparison.Ordinal)[..^1] +
                 ",\"animationLayers\":[]}",
            3 => legacy.Replace("\"version\":1", "\"version\":3", StringComparison.Ordinal)
                .Replace("\"verticalExtent\":1", "\"fieldOfViewRadians\":1,\"aspectRatio\":2",
                    StringComparison.Ordinal)[..^1] + ",\"animationLayers\":null}",
            _ => legacy
        };
        Assert.Equal(expected, SceneCaptureStateJson.ToJson(state));
        Assert.Null(SceneCaptureStateJson.FromJson(expected).PreferredAspectRatio);
    }

    /// <summary>Nonpositive or nonfinite source aspect is refused before any capture resources exist.</summary>
    /// <param name="aspect">The invalid preferred ratio.</param>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidSourceAspectIsRejected(double aspect)
    {
        var original = Create();
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneCaptureState(0, 8, 4,
            original.Camera, original.Lens, Vector3.Zero, Vector3.UnitZ, Vector3.Zero, 1, false, null, 0, 0,
            preferredAspectRatio: aspect));
    }

    /// <summary>Version four requires an explicit numeric aspect and retains exact field-set validation.</summary>
    /// <param name="replacement">An absent, null, nonnumeric or invalid aspect declaration.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("\"1.5\"")]
    [InlineData("0")]
    public void FramedJsonRejectsInvalidAspect(string replacement)
    {
        var node = JsonNode.Parse(SceneCaptureStateJson.ToJson(Create()))!.AsObject();
        node["version"] = 4;
        node["animationLayers"] = null;
        if (replacement != "missing")
        {
            node["preferredAspectRatio"] = JsonNode.Parse(replacement);
        }

        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(node.ToJsonString()));
    }

    /// <summary>Builds a rolled, non-axis-aligned camera whose rounded basis exposes accidental renormalization.</summary>
    /// <param name="perspective">The lens family to exercise.</param>
    /// <returns>A complete capture with distinct clip-local and absolute scene times.</returns>
    private static SceneCaptureState Create(bool perspective = true)
    {
        return new SceneCaptureState(3, 640, 480,
            new CameraPose(new Vector3(1.2345f, -6.7f, 89.123f), new Vector3(.31234f, -.73456f, .91357f),
                new Vector3(.7123f, .6123f, -.1123f)),
            perspective
                ? CameraLens.Perspective(1.1234f, .03125f, 5432.1f)
                : CameraLens.Orthographic(17.125f, .03125f, 5432.1f),
            new Vector3(.0123f, .2345f, .3456f), Vector3.Normalize(new Vector3(.123f, .456f, .789f)),
            new Vector3(.1f, .2f, .3f), .75f, true, 5, .125f, 123456.125);
    }
}
