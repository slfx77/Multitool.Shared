// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ModelDumpJsonTestHelper;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete retained image and native payloads independently of decoding and rendering.</summary>
public sealed class ModelDocumentJsonPayloadTests
{
    /// <summary>Original, re-containerized, derived and legacy image bytes are independent complete payloads.</summary>
    [Fact]
    public void WritesEveryImagePayloadAndDisplayRuleWithoutConversion()
    {
        byte[] original = [0, 255, 1, 254, 2, 253, 3];
        byte[] standard = [17, 42, 0, 65, 66];
        byte[] derived = [99, 88, 77, 66, 55, 44, 33, 22];
        byte[] legacy = [137, 80, 78, 71, 13, 10, 26, 10, 0, 32, 0, 255];
        byte[] mip = [137, 80, 78, 71, 13, 10, 26, 10, 0, 16, 0, 254];
        var descriptor = new SceneTextureDescriptor(2, 2, 1, 2, false,
            pixelFormatNamespace: " Native.Format ", pixelFormatCode: " RG_16 ", bitsPerPixel: 16,
            channels: SceneTextureChannels.Rg, colorSpace: SceneColorSpace.Linear,
            colorSpaceProvenance: SceneValueProvenance.Authored, colorSpaceEvidence: " reader flag ",
            layout: " tiled ");
        const string details = "{ \"recipe\": [2, 1, 2], \"loss\": 0.00 }";
        var source = new SceneImageSource(" native ", descriptor, new SceneImagePayload(" native ", original),
            new SceneSourceLocation("archive occurrence 3", "block 9", 9007199254740993, 7),
            new SceneStandardImagePayload(new SceneImagePayload("dds", standard), descriptor,
                " rewrap only ", " known lossless layout "),
            [new SceneNormalZReconstruction(true, false, SceneValueProvenance.Authored, " source normal flag ")],
            new SceneImageDerivation(" native.recover ", [1, 1], details, " retained repair ",
                new SceneImagePayload("png", derived), descriptor), SceneImageOrigin.SourceReference);
        var images = new[]
        {
            new SceneImage("same", source, "{ \"slot\": 0 }"),
            new SceneImage("same", legacy, mipLevels: [new SceneImageMipLevel(1, 1, mip)]),
            new SceneImage("missing", new SceneImageSource("unknown", new SceneTextureDescriptor(), null,
                missingReason: " exact missing reason "))
        };
        var triangle = ScenePoseTestScenes.Single();
        using var json = Dump(new ModelDocument("fixture", "same", triangle.Scenes, triangle.Nodes, triangle.Meshes,
            images: images));
        var written = json.RootElement.GetProperty("document").GetProperty("images");
        Assert.Equal(3, written.GetArrayLength());
        Assert.Empty(written[0].GetProperty("legacyContent").GetBytesFromBase64());
        Assert.Equal(0, written[0].GetProperty("byteLength").GetInt32());
        var actual = written[0].GetProperty("source");
        Payload(original, " native ", actual.GetProperty("original"));
        Payload(standard, "dds", actual.GetProperty("standardPayload").GetProperty("payload"));
        Payload(derived, "png", actual.GetProperty("derivation").GetProperty("payload"));
        Assert.Equal(" rewrap only ", actual.GetProperty("standardPayload").GetProperty("note").GetString());
        Assert.Equal(" known lossless layout ",
            actual.GetProperty("standardPayload").GetProperty("evidence").GetString());
        int[] expectedInputImageIndices = [1, 1];
        Assert.Equal(expectedInputImageIndices,
            Integers(actual.GetProperty("derivation").GetProperty("inputImageIndices")));
        Assert.Equal(details, actual.GetProperty("derivation").GetProperty("detailsJson").GetString());
        Assert.Equal(" native.recover ", actual.GetProperty("derivation").GetProperty("recipe").GetString());
        Assert.Equal(" retained repair ", actual.GetProperty("derivation").GetProperty("reason").GetString());
        Assert.Equal(9007199254740993, actual.GetProperty("location").GetProperty("byteOffset").GetInt64());
        Assert.Equal("archive occurrence 3", actual.GetProperty("location").GetProperty("sourceIdentity").GetString());
        Assert.Equal(" RG_16 ", actual.GetProperty("descriptor").GetProperty("pixelFormatCode").GetString());
        Assert.Equal(2, actual.GetProperty("descriptor").GetProperty("arrayLayers").GetInt32());
        Assert.Equal(" tiled ", actual.GetProperty("descriptor").GetProperty("layout").GetString());
        var transform = actual.GetProperty("displayTransforms")[0];
        Assert.Equal("normalZReconstruction", transform.GetProperty("kind").GetString());
        Assert.True(transform.GetProperty("inputSigned").GetBoolean());
        Assert.False(transform.GetProperty("positiveZ").GetBoolean());
        Assert.Equal("Authored", transform.GetProperty("provenance").GetString());
        Assert.Equal(" source normal flag ", transform.GetProperty("evidence").GetString());
        Assert.Equal(legacy, written[1].GetProperty("legacyContent").GetBytesFromBase64());
        Assert.Equal(legacy.Length, written[1].GetProperty("byteLength").GetInt32());
        Assert.Equal(JsonValueKind.Null, written[1].GetProperty("source").ValueKind);
        Assert.Equal(mip, written[1].GetProperty("mipLevels")[0].GetProperty("content").GetBytesFromBase64());
        Assert.Equal(1, written[1].GetProperty("mipLevels")[0].GetProperty("width").GetInt32());
        Assert.Equal(1, written[1].GetProperty("mipLevels")[0].GetProperty("height").GetInt32());
        Assert.Equal(JsonValueKind.Null, written[2].GetProperty("source").GetProperty("original").ValueKind);
        Assert.Equal(" exact missing reason ",
            written[2].GetProperty("source").GetProperty("missingReason").GetString());
    }

    /// <summary>Unretained raw native content remains different from retained zero-byte content and full raw blocks.</summary>
    [Fact]
    public void WritesExactNativeStateAndDistinguishesAbsentRawBytes()
    {
        byte[] bytes = [0, 1, 2, 127, 128, 254, 255];
        const string payload = "{ \"duplicate\":1e+2, \"duplicate\":-0, \"raw\":\"\\u0061\" }";
        var target = new SceneElementRef(SceneElementKind.Primitive, 0, 0);
        var states = new[]
        {
            new SceneNativeState(target, "fixture.block", 7, payload),
            new SceneNativeState(target, "fixture.block", 7, payload, rawBytes: ReadOnlyMemory<byte>.Empty),
            new SceneNativeState(target, "fixture.block", 7, payload,
                new SceneSourceLocation("exact/source", "record 42", 9007199254740993, bytes.Length), bytes)
        };
        var triangle = ScenePoseTestScenes.Single();
        using var json = Dump(new ModelDocument("fixture", "same", triangle.Scenes, triangle.Nodes, triangle.Meshes,
            nativeStates: states));
        var actual = json.RootElement.GetProperty("document").GetProperty("nativeStates");
        Assert.Equal(3, actual.GetArrayLength());
        Assert.False(actual[0].GetProperty("hasRawContent").GetBoolean());
        Assert.Equal(JsonValueKind.Null, actual[0].GetProperty("rawContent").ValueKind);
        Assert.True(actual[1].GetProperty("hasRawContent").GetBoolean());
        Assert.Equal("", actual[1].GetProperty("rawContent").GetString());
        Assert.True(actual[2].GetProperty("hasRawContent").GetBoolean());
        Assert.Equal(bytes, actual[2].GetProperty("rawContent").GetBytesFromBase64());
        Assert.Equal(bytes.Length, actual[2].GetProperty("rawByteLength").GetInt32());
        foreach (var state in actual.EnumerateArray())
        {
            Assert.Equal(payload, state.GetProperty("payloadJson").GetString());
            Assert.Equal("fixture.block", state.GetProperty("kind").GetString());
            Assert.Equal(7, state.GetProperty("version").GetInt32());
            Assert.Equal("Primitive", state.GetProperty("target").GetProperty("kind").GetString());
            Assert.Equal(0, state.GetProperty("target").GetProperty("index").GetInt32());
            Assert.Equal(0, state.GetProperty("target").GetProperty("primitiveIndex").GetInt32());
            Assert.Equal(JsonValueKind.Null, state.GetProperty("target").GetProperty("morphTargetIndex").ValueKind);
        }

        Assert.Equal(9007199254740993, actual[2].GetProperty("sourceLocation").GetProperty("byteOffset").GetInt64());
    }

    /// <summary>Checks a dumped image payload against its expected bytes, byte count, container and payload digest.</summary>
    /// <param name="expected">The exact bytes expected after base64 decoding.</param>
    /// <param name="container">The expected container label, also used to construct the digest comparison payload.</param>
    /// <param name="payload">The serialized payload object to inspect.</param>
    private static void Payload(byte[] expected, string container, JsonElement payload)
    {
        Assert.Equal(expected, payload.GetProperty("content").GetBytesFromBase64());
        Assert.Equal(expected.Length, payload.GetProperty("byteLength").GetInt32());
        Assert.Equal(container, payload.GetProperty("container").GetString());
        Assert.Equal(new SceneImagePayload(container, expected).Sha256, payload.GetProperty("sha256").GetString());
    }
}
