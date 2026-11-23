// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Embeds independently authored compressed DDS bytes in a real GLB with an intentionally different PNG fallback.</summary>
internal static class GlbCompressedDdsFixture
{
    /// <summary>Produces two or three distinct BC7 levels, including hidden color under zero alpha in the final level.</summary>
    /// <param name="levels">One, two or three authored levels of a five-by-three base image.</param>
    /// <param name="format">Typed BC7 UNORM or sRGB, or a deliberately unsupported test identity.</param>
    /// <returns>The exact DDS header and declared block payload without container padding.</returns>
    internal static byte[] Bc7(int levels = 3, uint format = 99)
    {
        var payload = Bc7TestInputs.First + Bc7TestInputs.Second;
        if (levels >= 2)
        {
            payload += Bc7TestInputs.Third;
        }

        if (levels >= 3)
        {
            payload += "40080404020201000000000000000000";
        }

        return [.. Bc7TestInputs.Header(5, 3, (uint)levels, format), .. Convert.FromHexString(payload)];
    }

    /// <summary>Produces a red BC1 base and independently authored transparent one-pixel lower level.</summary>
    /// <param name="format">The typed BC1 UNORM or sRGB DXGI identity.</param>
    /// <returns>Two complete stored blocks for three-by-two and one-by-one levels.</returns>
    internal static byte[] Bc1(uint format)
    {
        return [.. Bc7TestInputs.Header(3, 2, 2, format), .. Convert.FromHexString("00F80000000000000000000003000000")];
    }

    /// <summary>
    ///     Builds actual indexed GLB geometry, then attaches explicit image identities and independent texture
    ///     occurrences.
    /// </summary>
    /// <param name="dds">Caller-authored DDS bytes, including malformed variants used to test admission.</param>
    /// <param name="width">The matching fallback width.</param>
    /// <param name="height">The matching fallback height.</param>
    /// <returns>A complete self-contained GLB; no file or network dependency is created.</returns>
    internal static byte[] Encode(byte[] dds, int width = 5, int height = 3)
    {
        var pixels = new byte[width * height * 4];
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            pixels[pixel * 4] = 251;
            pixels[pixel * 4 + 1] = 3;
            pixels[pixel * 4 + 2] = 239;
            pixels[pixel * 4 + 3] = 255;
        }

        var png = PngExporter.Encode(new DecodedImage(width, height, pixels), TestContext.Current.CancellationToken);
        return GlbImportFixture.Edit(GlbImportFixture.Encode(GlbImportFixture.Scene()), root =>
        {
            root["extensionsUsed"] = new JsonArray("MSFT_texture_dds");
            root["images"] = new JsonArray(
                new JsonObject
                {
                    ["name"] = "same", ["uri"] = "data:image/png;base64," + Convert.ToBase64String(png),
                    ["extras"] = new JsonObject { ["sourceRole"] = "fallback" }
                },
                new JsonObject
                {
                    ["name"] = "same", ["uri"] = "data:image/vnd-ms.dds;base64," + Convert.ToBase64String(dds),
                    ["extras"] = new JsonObject { ["sourceRole"] = "authored-dds" }
                });
            root["samplers"] = new JsonArray(
                new JsonObject { ["wrapS"] = 33071, ["wrapT"] = 33648, ["minFilter"] = 9987, ["magFilter"] = 9728 },
                new JsonObject { ["wrapS"] = 10497, ["wrapT"] = 33071, ["minFilter"] = 9984, ["magFilter"] = 9729 });
            root["textures"] = new JsonArray(Texture(0, true), Texture(0, false), Texture(1, true));
            root["materials"] = new JsonArray(new JsonObject
            {
                ["name"] = "roles", ["alphaMode"] = "BLEND",
                ["pbrMetallicRoughness"] = new JsonObject
                {
                    ["baseColorTexture"] = new JsonObject { ["index"] = 0 },
                    ["metallicFactor"] = 0, ["roughnessFactor"] = 1
                },
                ["normalTexture"] = new JsonObject { ["index"] = 2, ["scale"] = 0.75 },
                ["emissiveTexture"] = new JsonObject { ["index"] = 1 },
                ["emissiveFactor"] = new JsonArray(1, 1, 1)
            });
        });
    }

    /// <summary>Creates a texture occurrence whose ordinary image is always the PNG fallback.</summary>
    /// <param name="sampler">The independently selected sampler index.</param>
    /// <param name="dds">Whether an explicit DDS extension takes precedence over the PNG.</param>
    /// <returns>A fresh JSON object that can safely belong to one texture array.</returns>
    private static JsonObject Texture(int sampler, bool dds)
    {
        var texture = new JsonObject { ["source"] = 0, ["sampler"] = sampler };
        if (dds)
        {
            texture["extensions"] = new JsonObject { ["MSFT_texture_dds"] = new JsonObject { ["source"] = 1 } };
        }

        return texture;
    }
}
