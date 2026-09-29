using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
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
