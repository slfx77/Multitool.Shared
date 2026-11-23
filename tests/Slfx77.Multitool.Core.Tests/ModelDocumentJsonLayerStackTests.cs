// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ModelDumpJsonTestHelper;
using static Slfx77.Multitool.Core.Tests.SceneMaterialLayerStackFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks that layer stacks, generated layers, vertex factors and sample clamps dump every declaration under
///     schemaVersion 1, and that documents using none of them dump exactly the member sequences they had before these
///     members existed.
/// </summary>
public sealed class ModelDocumentJsonLayerStackTests
{
    /// <summary>The member sequence of a material source before layer stacks existed.</summary>
    private static readonly string[] SourceProperties =
    [
        "baseColor", "unlit", "lightingModel", "layers", "ambientColor", "specularColor", "glossiness",
        "emissiveColor", "emissiveMultiplier", "indexOfRefraction", "metallicFactor", "roughnessFactor",
        "specularFactor", "normalScale", "occlusionStrength", "normalGreen", "requiredPreparation",
        "transmissionFactor", "clearcoatFactor", "clearcoatRoughnessFactor", "clearcoatNormalScale"
    ];

    /// <summary>
    ///     The member sequence of a texture layer before its generator, vertex factor and sample clamp existed.
    /// </summary>
    private static readonly string[] LayerProperties =
        ["role", "binding", "swizzle", "colorOp", "alphaOp", "resultScale", "constant", "clampResult"];

    /// <summary>The members this change adds to existing types; a document that uses none of them carries none.</summary>
    private static readonly string[] AddedMembers =
        ["layerStack", "coordinateGenerator", "vertexFactor", "clampSample"];

    /// <summary>
    ///     A source with an ordinary texture program dumps the pre-change member sequences for the source and each
    ///     layer, and no added member appears anywhere in the dump.
    /// </summary>
    [Fact]
    public void DocumentsWithoutAddedMembersKeepTheirSequences()
    {
        using var json = Dump(Document(Material(OrdinarySource())));
        Assert.Equal(1, json.RootElement.GetProperty("schemaVersion").GetInt32());
        var retained = RetainedSource(json, 0);
        Assert.Equal(SourceProperties, Names(retained));
        var layers = retained.GetProperty("layers");
        Assert.Equal(2, layers.GetArrayLength());
        foreach (var layer in layers.EnumerateArray())
        {
            Assert.Equal(LayerProperties, Names(layer));
        }

        Assert.Empty(Keys(json.RootElement).Intersect(AddedMembers));
    }

    /// <summary>
    ///     Copies made by WithLayers and by MapBindings with the identity dump byte for byte like the original, so the
    ///     rebuild sites that now use them change no stack-free dump.
    /// </summary>
    [Fact]
    public void CopiesOfStackFreeSourcesDumpByteIdentically()
    {
        var source = OrdinarySource();
        var original = Bytes(Document(Material(source)));
        Assert.Equal(original, Bytes(Document(Material(source.WithLayers(source.Layers)))));
        Assert.Equal(original,
            Bytes(Document(Material(source.MapBindings(binding => binding, TestContext.Current.CancellationToken)))));
    }

    /// <summary>
    ///     A stack dumps after the pre-change source members, with every declaration in member order: layers, inputs,
    ///     samples, the tint and its selection, input and blend masks with their windows, saturation, rules and source
    ///     parameters, channel operators by name, coverage and untyped features.
    /// </summary>
    [Fact]
    public void LayerStackDumpsEveryDeclaration()
    {
        using var json = Dump(LayeredDocument());
        var retained = RetainedSource(json, 0);
        string[] stackedSource = [.. SourceProperties, "layerStack"];
        Assert.Equal(stackedSource, Names(retained));
        var stack = retained.GetProperty("layerStack");
        Assert.Equal(["layers", "blends", "evaluation", "opacity", "untypedFeatures"], Names(stack));
        Assert.Equal("test.engine/2LayerStandard", stack.GetProperty("evaluation").GetProperty("id").GetString());

        var layer = stack.GetProperty("layers")[0];
        Assert.Equal(["inputs", "tint", "normalScale", "label"], Names(layer));
        Assert.Equal(-2f, layer.GetProperty("normalScale").GetSingle());
        Assert.Equal("base", layer.GetProperty("label").GetString());
        var tint = layer.GetProperty("tint");
        Assert.Equal(["color", "operation", "vertexColor"], Names(tint));
        Assert.Equal("Lerp", tint.GetProperty("operation").GetString());
        Singles([1, 0.5f, 0.25f, 0.5f], tint.GetProperty("color"));
        var selection = tint.GetProperty("vertexColor");
        Assert.Equal(["attributeName", "firstComponent", "componentCount", "scale", "decodeSrgb"], Names(selection));
        Assert.Equal(ColorStream, selection.GetProperty("attributeName").GetString());
        Assert.Equal(4, selection.GetProperty("componentCount").GetInt32());
        Assert.True(selection.GetProperty("decodeSrgb").GetBoolean());

        var inputs = layer.GetProperty("inputs");
        Assert.Equal(["role", "sample", "normalEncoding", "sourceSlot", "mask"], Names(inputs[0]));
        Assert.Equal("Normal", inputs[1].GetProperty("role").GetString());
        Assert.Equal("SignedXyReconstructZ", inputs[1].GetProperty("normalEncoding").GetString());
        Assert.Equal(1, inputs[1].GetProperty("sourceSlot").GetInt32());
        var sample = inputs[1].GetProperty("sample");
        Assert.Equal(["binding", "swizzle", "value", "valueSpace"], Names(sample));
        Assert.Equal(1, sample.GetProperty("binding").GetProperty("imageIndex").GetInt32());
        Assert.Equal(1, sample.GetProperty("binding").GetProperty("textureCoordinateSet").GetInt32());
        Assert.Equal(JsonValueKind.Null, sample.GetProperty("value").ValueKind);
        var constant = inputs[2].GetProperty("sample");
        Assert.Equal(JsonValueKind.Null, constant.GetProperty("binding").ValueKind);
        Assert.Equal(JsonValueKind.Null, constant.GetProperty("swizzle").ValueKind);
        Assert.Equal("Srgb", constant.GetProperty("valueSpace").GetString());
        Singles([1, 0.5f, 0.25f, 1], constant.GetProperty("value"));

        var inputMask = inputs[2].GetProperty("mask");
        Assert.Equal([
            "texture", "vertex", "detail", "intensity", "remap", "vertexShift", "saturate", "rule",
            "sourceParameters"
        ], Names(inputMask));
        Assert.Equal(["low", "width"], Names(inputMask.GetProperty("remap")));
        Assert.Equal(-0.25f, inputMask.GetProperty("remap").GetProperty("low").GetSingle());
        Assert.Equal(1f, inputMask.GetProperty("remap").GetProperty("width").GetSingle());
        Assert.Equal(JsonValueKind.Null, inputMask.GetProperty("vertexShift").ValueKind);
        Assert.False(inputMask.GetProperty("saturate").GetBoolean());
        var rule = inputMask.GetProperty("rule");
        Assert.Equal(["id", "provenance", "evidence"], Names(rule));
        Assert.Equal("test.engine.blender/ColorEmissiveMask", rule.GetProperty("id").GetString());
        Assert.Equal("ReverseEngineered", rule.GetProperty("provenance").GetString());
        var parameter = inputMask.GetProperty("sourceParameters")[0];
        Assert.Equal(["name", "value", "provenance"], Names(parameter));
        Assert.Equal("intensity", parameter.GetProperty("name").GetString());
        Assert.Equal(0.75, parameter.GetProperty("value").GetDouble());
        Assert.Equal("Authored", parameter.GetProperty("provenance").GetString());

        var blend = stack.GetProperty("blends")[0];
        Assert.Equal(["layerIndex", "mask", "channels", "rule", "sourceParameters"], Names(blend));
        Assert.Equal(1, blend.GetProperty("layerIndex").GetInt32());
        var mask = blend.GetProperty("mask");
        Assert.Equal(1.5f, mask.GetProperty("intensity").GetSingle());
        Assert.Equal(3, mask.GetProperty("vertex").GetProperty("firstComponent").GetInt32());
        Assert.Equal(0.125f, mask.GetProperty("vertexShift").GetProperty("low").GetSingle());
        Assert.Equal(0.75f, mask.GetProperty("vertexShift").GetProperty("width").GetSingle());
        Assert.True(mask.GetProperty("saturate").GetBoolean());
        Assert.Equal(JsonValueKind.Null, mask.GetProperty("rule").ValueKind);
        Assert.Empty(mask.GetProperty("sourceParameters").EnumerateArray());
        var channels = blend.GetProperty("channels");
        Assert.Equal(["channel", "operation", "scale", "clampResult"], Names(channels[0]));
        Assert.Equal(["Multiply", "NormalReoriented", "SplitBurnDodge"],
            channels.EnumerateArray().Select(channel => channel.GetProperty("operation").GetString()!));
        Assert.Equal(2f, channels[0].GetProperty("scale").GetSingle());
        Assert.True(channels[0].GetProperty("clampResult").GetBoolean());

        var opacity = stack.GetProperty("opacity");
        Assert.Equal(["sourceLayer", "vertex", "remap", "vertexShift", "rule", "sourceParameters"], Names(opacity));
        Assert.Equal(1, opacity.GetProperty("sourceLayer").GetInt32());
        Assert.Equal(JsonValueKind.Null, opacity.GetProperty("vertex").GetProperty("attributeName").ValueKind);
        Assert.Equal(0.25f, opacity.GetProperty("vertexShift").GetProperty("low").GetSingle());
        var feature = stack.GetProperty("untypedFeatures")[0];
        Assert.Equal(["feature", "description"], Names(feature));
        Assert.Equal("decal", feature.GetProperty("feature").GetString());
    }

    /// <summary>
    ///     Only the generated, factored, clamped layer dumps the three added layer members, after the pre-change
    ///     sequence; its generator dumps every constant, the vector space and the interpolation by name and the static
    ///     average with its rule, and the source without a stack carries no layerStack member. Control: the same layer
    ///     without its sample clamp omits clampSample, since false is the default.
    /// </summary>
    [Fact]
    public void GeneratedLayerDumpsItsGeneratorFactorAndClamp()
    {
        using var json = Dump(LayeredDocument());
        var retained = RetainedSource(json, 1);
        Assert.Equal(SourceProperties, Names(retained));
        var layers = retained.GetProperty("layers");
        Assert.Equal(LayerProperties, Names(layers[0]));
        string[] generatedLayer = [.. LayerProperties, "coordinateGenerator", "vertexFactor", "clampSample"];
        Assert.Equal(generatedLayer, Names(layers[1]));
        Assert.True(layers[1].GetProperty("clampSample").GetBoolean());

        var generator = layers[1].GetProperty("coordinateGenerator");
        Assert.Equal([
                "kind", "vectorAttribute", "vectorSpace", "origin", "vectorScale", "screenScale",
                "projectionScale", "texelSize", "interpolation", "staticAverageSample", "staticAverageRule", "rule"
            ],
            Names(generator));
        Assert.Equal("ViewSphereScreen", generator.GetProperty("kind").GetString());
        Assert.Equal(NormalStream, generator.GetProperty("vectorAttribute").GetString());
        Assert.Equal("NodeLocalNormal", generator.GetProperty("vectorSpace").GetString());
        Singles([192, 192], generator.GetProperty("origin"));
        Assert.Equal(0.375f, generator.GetProperty("vectorScale").GetSingle());
        Singles([0.07f, 0.07f], generator.GetProperty("screenScale"));
        Singles([1024, 477.8667f], generator.GetProperty("projectionScale"));
        Singles([128, 128], generator.GetProperty("texelSize"));
        Assert.Equal("PerspectiveCorrect", generator.GetProperty("interpolation").GetString());
        Singles([0.25f, 0.5f, 0.75f], generator.GetProperty("staticAverageSample"));
        Assert.Equal("test.static-average/uniform-sphere",
            generator.GetProperty("staticAverageRule").GetProperty("id").GetString());
        Assert.Equal("bmt.bos.world.env/ps2", generator.GetProperty("rule").GetProperty("id").GetString());
        Assert.Equal("ReverseEngineered", generator.GetProperty("rule").GetProperty("provenance").GetString());

        var factor = layers[1].GetProperty("vertexFactor");
        Assert.Equal(FactorStream, factor.GetProperty("attributeName").GetString());
        Assert.Equal(0, factor.GetProperty("firstComponent").GetInt32());
        Assert.Equal(3, factor.GetProperty("componentCount").GetInt32());
        Assert.Equal(1f / 128, factor.GetProperty("scale").GetSingle());
        Assert.False(factor.GetProperty("decodeSrgb").GetBoolean());

        var reflection = EnvironmentLayer(PopulatedGenerator(), Factor);
        var unclamped = new SceneTextureLayer(reflection.Role, reflection.Binding, reflection.Swizzle,
            reflection.ColorOp, reflection.AlphaOp, reflection.ResultScale, reflection.Constant,
            reflection.ClampResult, reflection.CoordinateGenerator, reflection.VertexFactor);
        using var control = Dump(Document(Material(new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.MetallicRoughness, [BaseLayer(new SceneTextureBinding(0, 0)), unclamped])),
            attributes: [FloatStreamOf(NormalStream, 3), FloatStreamOf(FactorStream, 3)]));
        string[] unclampedLayer = [.. LayerProperties, "coordinateGenerator", "vertexFactor"];
        Assert.Equal(unclampedLayer, Names(RetainedSource(control, 0).GetProperty("layers")[1]));
    }

    /// <summary>A stack-free source with an ordinary two-layer texture program and two declared factors.</summary>
    /// <returns>The source.</returns>
    private static SceneMaterialSource OrdinarySource()
    {
        return new SceneMaterialSource(new Vector4(0.5f, 0.25f, 0.75f, 1), false, SceneLightingModel.MetallicRoughness,
            [BaseLayer(new SceneTextureBinding(0, 0)), BaseLayer(new SceneTextureBinding(1, 0))],
            roughnessFactor: 0.5f, clearcoatFactor: 0.25f);
    }

    /// <summary>The retained source of one material in a dump.</summary>
    /// <param name="json">The dump.</param>
    /// <param name="material">The material index.</param>
    /// <returns>The source element.</returns>
    private static JsonElement RetainedSource(JsonDocument json, int material)
    {
        return json.RootElement.GetProperty("document").GetProperty("materials")[material].GetProperty("source");
    }

    /// <summary>The member names of an object, in written order.</summary>
    /// <param name="element">The object.</param>
    /// <returns>The names.</returns>
    private static string[] Names(JsonElement element)
    {
        return element.EnumerateObject().Select(property => property.Name).ToArray();
    }

    /// <summary>Every member name anywhere in a JSON value.</summary>
    /// <param name="element">The value.</param>
    /// <returns>The names, depth first.</returns>
    private static IEnumerable<string> Keys(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject()
                .SelectMany(property => Keys(property.Value).Prepend(property.Name)),
            JsonValueKind.Array => element.EnumerateArray().SelectMany(Keys),
            _ => Enumerable.Empty<string>()
        };
    }

    /// <summary>The exact bytes the production dump writes for a document.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The UTF-8 bytes.</returns>
    private static byte[] Bytes(ModelDocument document)
    {
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, document, TestContext.Current.CancellationToken);
        return output.ToArray();
    }
}
