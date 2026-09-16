using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Defines authored mip colors that cannot be reproduced by averaging the constant base image.</summary>
internal static class ScenePipelineProbeAuthoredMipInputs
{
    /// <summary>Creates selected-level, interpretation, base-only and non-square native upload cases.</summary>
    /// <param name="source">The retained frozen triangle with its original clip-space positions.</param>
    /// <returns>Seven small captures with independent hardcoded pixel expectations.</returns>
    internal static IReadOnlyList<ScenePipelineMipCase> Create(ScenePrimitive source)
    {
        var image = new SceneImage("authored-square", Solid(8, 8, 240, 16, 32), mipLevels:
        [
            new SceneImageMipLevel(4, 4, Solid(4, 4, 16, 208, 48)),
            new SceneImageMipLevel(2, 2, Solid(2, 2, 24, 64, 224)),
            new SceneImageMipLevel(1, 1, Solid(1, 1, 128, 80, 192))
        ]);
        var terminal = Primitive(source, 4096);
        // Clip-space Y spans two units over 129 rows; a derivative of 129/8 makes an
        // eight-texel source advance exactly two texels per pixel, selecting authored LOD1.
        var intermediate = Primitive(source, 129f / 8);
        var mipped = Sampler(SceneTextureFilter.NearestMipmapNearest);
        var color = new SceneMaterial("authored-color", Vector4.One, new SceneTextureBinding(0, 0));
        var ambient = Parameters(1);
        var cases = new List<ScenePipelineMipCase>
        {
            new("authored-mip-square-level-one", image, color, [mipped], Parameters(), intermediate,
                new Vector3(16, 208, 48)),
            new("authored-mip-square-terminal", image, color, [mipped], Parameters(), terminal,
                new Vector3(128, 80, 192)),
            new("authored-mip-data-terminal", image,
                new SceneMaterial("authored-occlusion", Vector4.One, unlit: false)
                { OcclusionTexture = new SceneTextureBinding(0, 0) },
                [mipped], ambient, terminal, new Vector3(188)),
            // The same encoded terminal is sampled as sRGB base and UNORM occlusion.
            // Applying red128/255 AO to sRGB(128,80,192) gives encoded RGB(93,57,141).
            new("authored-mip-shared-color-data", image,
                new SceneMaterial("authored-shared", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
                {
                    LightingModel = SceneLightingModel.MetallicRoughness,
                    SpecularFactor = 0,
                    OcclusionTexture = new SceneTextureBinding(0, 0)
                }, [mipped], ambient, terminal, new Vector3(93, 57, 141)),
            new("authored-mip-level-zero", image,
                new SceneMaterial("authored-base-control", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
                {
                    EmissiveTexture = new SceneTextureBinding(0, 1),
                    EmissiveFactor = Vector3.Zero
                }, [Sampler(SceneTextureFilter.Nearest), mipped], ambient, terminal, new Vector3(240, 16, 32))
        };
        var odd = new SceneImage("authored-five-by-three", Solid(5, 3, 240, 16, 32), mipLevels:
        [
            new SceneImageMipLevel(2, 1, Solid(2, 1, 16, 208, 48)),
            new SceneImageMipLevel(1, 1, Solid(1, 1, 224, 96, 40))
        ]);
        cases.Add(new ScenePipelineMipCase("authored-mip-five-by-three", odd, color, [mipped], Parameters(), terminal,
            new Vector3(224, 96, 40), PixelBytes: 72, Levels: 3));
        var thin = new SceneImage("authored-one-by-eight", Solid(1, 8, 240, 16, 32), mipLevels:
        [
            new SceneImageMipLevel(1, 4, Solid(1, 4, 16, 208, 48)),
            new SceneImageMipLevel(1, 2, Solid(1, 2, 24, 64, 224)),
            new SceneImageMipLevel(1, 1, Solid(1, 1, 40, 176, 224))
        ]);
        cases.Add(new ScenePipelineMipCase("authored-mip-one-by-eight", thin, color, [mipped], Parameters(), terminal,
            new Vector3(40, 176, 224), PixelBytes: 60));
        return cases;
    }

    /// <summary>Creates the exact normalized document used for admission and consumer fixture export.</summary>
    /// <param name="definition">One authored-mip case.</param>
    /// <returns>A scene retaining all authored levels, samplers and source identity.</returns>
    internal static SceneDocument Document(ScenePipelineMipCase definition) =>
        new("native-authored-mip-probe", definition.Id,
            [new SceneDefinition("one", [0])], [new SceneNode("one", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("one", [definition.Primitive])], [definition.Material], [definition.Image], definition.Samplers,
            sourceIdentity: "synthetic-authored-mip-v1");

    /// <summary>Changes only UV derivatives, retaining the frozen geometry and authored tangent basis.</summary>
    /// <param name="source">The unchanged triangle.</param><param name="scale">Vertical coordinate change per clip-space unit.</param>
    /// <returns>A single-coordinate-set primitive with out-of-range clamp samples.</returns>
    private static ScenePrimitive Primitive(ScenePrimitive source, float scale)
    {
        var tangent = new Vector4(0, 1, 0, 1);
        return new ScenePrimitive("authored-mip-coordinates",
            source.Vertices.Select(vertex => vertex with { TexCoord = new Vector2(2, 10000 + vertex.Position.Y * scale) }),
            [0, 1, 2], 0, tangents: new SceneTangents([tangent, tangent, tangent]));
    }

    /// <summary>Encodes an opaque constant image without any downsampling implementation.</summary>
    /// <param name="width">Authored level width.</param><param name="height">Authored level height.</param>
    /// <param name="red">Red byte.</param><param name="green">Green byte.</param><param name="blue">Blue byte.</param>
    /// <returns>Owned PNG bytes from the existing portable encoder.</returns>
    private static byte[] Solid(int width, int height, byte red, byte green, byte blue)
    {
        var rgba = new byte[width * height * 4];
        for (var offset = 0; offset < rgba.Length; offset += 4)
        {
            rgba[offset] = red;
            rgba[offset + 1] = green;
            rgba[offset + 2] = blue;
            rgba[offset + 3] = 255;
        }
        return PngExporter.WritePngToMemory(width, height, rgba);
    }

    /// <summary>Retains derivatives while clamping every authored constant image.</summary>
    /// <param name="minification">Mip selection policy.</param><returns>The explicit sampler.</returns>
    private static SceneSampler Sampler(SceneTextureFilter minification) =>
        new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge, minification, SceneTextureFilter.Nearest);

    /// <summary>Uses the existing orthographic oracle with optional ambient-only shading.</summary>
    /// <param name="ambient">Unit ambient strength for AO cases.</param><returns>The production render parameters.</returns>
    private static SceneRenderParameters Parameters(float ambient = 0) =>
        new(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ, Vector3.Zero, Vector3.UnitZ, 0,
            new Vector3(ambient), perspective: false);
}
