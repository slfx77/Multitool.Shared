using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks authored glTF sampler values through real binary import and export.</summary>
public sealed class SceneSamplerRoundTripTests
{
    /// <summary>All valid minification modes retain their exact glTF number with each legal magnification policy.</summary>
    /// <param name="filter">The normalized minification policy expected from the authored number.</param>
    /// <param name="encoded">The glTF number, or zero to omit the optional property.</param>
    [Theory]
    [InlineData(SceneTextureFilter.Automatic, 0)]
    [InlineData(SceneTextureFilter.Nearest, 9728)]
    [InlineData(SceneTextureFilter.Linear, 9729)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest, 9984)]
    [InlineData(SceneTextureFilter.LinearMipmapNearest, 9985)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear, 9986)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, 9987)]
    public void AuthoredFilterNumbersRoundTripExactly(SceneTextureFilter filter, int encoded)
    {
        (SceneTextureFilter Filter, int Encoded)[] magnifications =
        [
            (SceneTextureFilter.Automatic, 0),
            (SceneTextureFilter.Nearest, 9728),
            (SceneTextureFilter.Linear, 9729)
        ];
        foreach (var magnification in magnifications)
        {
            var expected = new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge,
                filter, magnification.Filter);
            var input = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(new SceneSampler(
                SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge, SceneTextureFilter.Nearest,
                SceneTextureFilter.Nearest))), root =>
            {
                var sampler = root["samplers"]![0]!.AsObject();
                SetFilter(sampler, "minFilter", encoded);
                SetFilter(sampler, "magFilter", magnification.Encoded);
            });
            var imported = Read(input);
            Assert.Equal(expected, MaterialSampler(imported, 0));

            var output = GlbImportFixture.Encode(imported);
            var json = ReadJson(output);
            var samplerJson = MaterialSamplerJson(json, 0);
            Assert.Equal(encoded, samplerJson?["minFilter"]?.GetValue<int>() ?? 0);
            Assert.Equal(magnification.Encoded, samplerJson?["magFilter"]?.GetValue<int>() ?? 0);
            Assert.Equal(expected, MaterialSampler(Read(output), 0));
        }
    }

    /// <summary>A missing sampler remains repeat/automatic without inventing explicit mip filtering on export.</summary>
    [Fact]
    public void AbsentSamplerPreservesConsumerDefaults()
    {
        var input = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(new SceneSampler(
            SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge, SceneTextureFilter.Linear,
            SceneTextureFilter.Linear))), root =>
        {
            root.Remove("samplers");
            foreach (var texture in root["textures"]!.AsArray())
            {
                texture!.AsObject().Remove("sampler");
            }
        });
        var imported = Read(input);
        var expected = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
        Assert.Equal(expected, MaterialSampler(imported, 0));
        Assert.False(MaterialSampler(imported, 0).UsesMipmaps);
        var output = GlbImportFixture.Encode(imported);
        var sampler = MaterialSamplerJson(ReadJson(output), 0);
        Assert.Null(sampler?["minFilter"]);
        Assert.Null(sampler?["magFilter"]);
        Assert.Equal(expected, MaterialSampler(Read(output), 0));
    }

    /// <summary>One image used with four mip policies keeps four distinct texture/sampler bindings.</summary>
    [Fact]
    public void MipPolicyParticipatesInSamplerIdentity()
    {
        SceneSampler[] samplers =
        [
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.NearestMipmapNearest),
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.LinearMipmapNearest),
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.NearestMipmapLinear),
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.LinearMipmapLinear)
        ];
        var output = GlbImportFixture.Encode(Document(samplers));
        var imported = Read(output);
        Assert.Single(imported.Images);
        Assert.Equal(4, ReadJson(output)["textures"]!.AsArray().Count);
        var samplerIndices = new HashSet<int>();
        for (var index = 0; index < samplers.Length; index++)
        {
            var binding = Assert.IsType<SceneTextureBinding>(imported.Materials[index].Texture);
            Assert.Equal(0, binding.ImageIndex);
            Assert.True(samplerIndices.Add(binding.SamplerIndex));
            Assert.Equal(samplers[index], imported.Samplers[binding.SamplerIndex]);
        }
    }

    /// <summary>Mip filters and other malformed values remain invalid magnification rather than a renderer fallback.</summary>
    /// <param name="encoded">A number not permitted by glTF magnification.</param>
    [Theory]
    [InlineData(9984)]
    [InlineData(9985)]
    [InlineData(9986)]
    [InlineData(9987)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(9999)]
    public void MalformedMagnificationIsInvalidData(int encoded)
    {
        var input = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(new SceneSampler(
            SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Linear,
            SceneTextureFilter.Linear))), root => root["samplers"]![0]!["magFilter"] = encoded);
        Assert.Throws<InvalidDataException>(() => Read(input));
    }

    /// <summary>Only the six defined glTF minification numbers or an absent property are valid.</summary>
    /// <param name="encoded">An unsupported numeric declaration.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(9988)]
    public void UnknownMinificationIsInvalidData(int encoded)
    {
        var input = GlbImportFixture.Edit(GlbImportFixture.Encode(Document(new SceneSampler(
                SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Linear))),
            root => root["samplers"]![0]!["minFilter"] = encoded);
        Assert.Throws<InvalidDataException>(() => Read(input));
    }

    /// <summary>Owns a textured indexed triangle for each sampler while sharing a single encoded image.</summary>
    private static ModelDocument Document(params SceneSampler[] samplers)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var primitives = samplers.Select((_, index) => new ScenePrimitive("surface", vertices, [0, 1, 2], index));
        var materials = samplers.Select((_, index) =>
            new SceneMaterial("surface", Vector4.One, new SceneTextureBinding(0, index)));
        var image = new SceneImage("pixel", PngExporter.WritePngToMemory(1, 1, [255, 255, 255, 255]));
        return new ModelDocument("fixture", "samplers", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", primitives)],
            materials, [image], samplers);
    }

    /// <summary>Imports the encoded fixture with the current test cancellation scope.</summary>
    private static ModelDocument Read(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "samplers", cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Resolves a material's exact indexed sampler rather than assuming import retained its numeric index.</summary>
    private static SceneSampler MaterialSampler(ModelDocument document, int materialIndex)
    {
        return document.Samplers[
            Assert.IsType<SceneTextureBinding>(document.Materials[materialIndex].Texture).SamplerIndex];
    }

    /// <summary>Reads JSON from actual GLB framing without changing its binary storage.</summary>
    private static JsonObject ReadJson(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, false);
        return JsonNode.Parse(ReadContext.ReadJson(stream))!.AsObject();
    }

    /// <summary>Follows output texture references, allowing glTF's implicit default sampler.</summary>
    private static JsonObject? MaterialSamplerJson(JsonObject root, int materialIndex)
    {
        var textureIndex = root["materials"]![materialIndex]!["pbrMetallicRoughness"]!["baseColorTexture"]!["index"]!
            .GetValue<int>();
        var samplerIndex = root["textures"]![textureIndex]!["sampler"]?.GetValue<int>();
        return samplerIndex is { } index ? root["samplers"]![index]!.AsObject() : null;
    }

    /// <summary>Distinguishes an absent filtering property from an explicitly invalid numeric zero.</summary>
    private static void SetFilter(JsonObject sampler, string property, int encoded)
    {
        if (encoded == 0)
        {
            sampler.Remove(property);
        }
        else
        {
            sampler[property] = encoded;
        }
    }
}
