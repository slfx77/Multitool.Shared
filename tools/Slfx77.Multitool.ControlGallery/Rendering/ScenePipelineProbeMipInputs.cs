using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Defines tiny analytic mip inputs without consulting generated levels or shader results.</summary>
internal static class ScenePipelineProbeMipInputs
{
    /// <summary>Creates filter, color/data interpretation, shared-image, level-zero and odd-size upload cases.</summary>
    /// <param name="source">The existing frozen triangle; its clip-space geometry remains unchanged.</param>
    /// <returns>Eighteen independent rendered cases using one source image each.</returns>
    internal static IReadOnlyList<ScenePipelineMipCase> Create(ScenePrimitive source)
    {
        var checker = Image("black-white-checker", 8, 8, (x, y) => (x + y) % 2 == 0 ? (byte)0 : (byte)255);
        var stripe = Image("six-black-two-white-columns", 8, 8, (x, _) => x < 6 ? (byte)0 : (byte)255);
        var minified = Primitive(source, vertex => (new Vector2(vertex.Position.X, vertex.Position.Y) + new Vector2(2)) * 4096);
        var magnified = Primitive(source, _ => new Vector2(0.75f, 0.0625f));
        // At 129 rows, clip-space Y spans two units. Multiplying dV/dY by texture height eight
        // gives exactly 2^1.25 texels per pixel; U=0.7 is constant. The stripe's level1 is
        // [black, black, black, white], level2 [black, sRGB(0.5)]. Thus the four filters yield
        // linear radiance 0, 0.3, 0.125 and 0.3375, independently encoded below.
        var lodScale = MathF.Pow(2, 1.25f) * 129 / 16;
        var fractional = Primitive(source, vertex => new Vector2(0.7f, 100 + vertex.Position.Y * lodScale));
        var cases = new List<ScenePipelineMipCase>();
        (SceneTextureFilter Filter, int Expected)[] filters =
        [
            (SceneTextureFilter.NearestMipmapNearest, 0), (SceneTextureFilter.LinearMipmapNearest, 149),
            (SceneTextureFilter.NearestMipmapLinear, 99), (SceneTextureFilter.LinearMipmapLinear, 157)
        ];
        foreach (var (filter, expected) in filters)
        foreach (var magnification in new[] { SceneTextureFilter.Nearest, SceneTextureFilter.Linear })
            cases.Add(new ScenePipelineMipCase($"mip-filter-{filter}-{magnification}", stripe,
                new SceneMaterial("stripe", Vector4.One, new SceneTextureBinding(0, 0)),
                [Sampler(filter, magnification)], Parameters(), fractional, new Vector3(expected)));

        foreach (var magnification in new[] { SceneTextureFilter.Nearest, SceneTextureFilter.Linear })
            cases.Add(new ScenePipelineMipCase("mip-magnification-" + magnification, stripe,
                new SceneMaterial("magnified-stripe", Vector4.One, new SceneTextureBinding(0, 0)),
                [Sampler(SceneTextureFilter.LinearMipmapLinear, magnification)], Parameters(), magnified,
                new Vector3(magnification == SceneTextureFilter.Nearest ? 255 : 188)));

        var mipSampler = Sampler(SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear);
        foreach (var filter in new[] { SceneTextureFilter.Automatic, SceneTextureFilter.Nearest, SceneTextureFilter.Linear })
        {
            // The zero-factor emissive binding still requests the same source image's complete color chain.
            // Consequently these black controls exercise sampler MaxLOD0 against a genuinely mipped resource.
            var material = new SceneMaterial("level-zero-control", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
            {
                EmissiveTexture = new SceneTextureBinding(0, 1), EmissiveFactor = Vector3.Zero
            };
            cases.Add(new ScenePipelineMipCase("mip-level-zero-" + filter, checker, material,
                [Sampler(filter, SceneTextureFilter.Linear), mipSampler], Parameters(ambient: 1), minified, Vector3.Zero));
        }

        cases.Add(new ScenePipelineMipCase("mip-color-terminal", checker,
            new SceneMaterial("color", Vector4.One, new SceneTextureBinding(0, 0)),
            [mipSampler], Parameters(), minified, new Vector3(188)));
        cases.Add(new ScenePipelineMipCase("mip-emission-terminal", checker,
            new SceneMaterial("emission", new Vector4(0, 0, 0, 1), unlit: false)
            {
                EmissiveTexture = new SceneTextureBinding(0, 0), EmissiveFactor = Vector3.One
            }, [mipSampler], Parameters(), minified, new Vector3(188)));
        cases.Add(new ScenePipelineMipCase("mip-data-terminal", checker,
            new SceneMaterial("occlusion", Vector4.One, unlit: false) { OcclusionTexture = new SceneTextureBinding(0, 0) },
            [mipSampler], Parameters(ambient: 1), minified, new Vector3(188)));
        cases.Add(new ScenePipelineMipCase("mip-shared-color-data-terminal", checker,
            new SceneMaterial("shared-color-occlusion", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
            {
                LightingModel = SceneLightingModel.MetallicRoughness, SpecularFactor = 0,
                OcclusionTexture = new SceneTextureBinding(0, 0)
            }, [mipSampler], Parameters(ambient: 1), minified, new Vector3(137), PixelBytes: 424, Variants: 2));
        var odd = new SceneImage("odd-five-by-three", PngExporter.WritePngToMemory(5, 3,
            Enumerable.Range(0, 15).SelectMany(_ => new byte[] { 64, 128, 192, 255 }).ToArray()));
        cases.Add(new ScenePipelineMipCase("mip-odd-five-by-three", odd,
            new SceneMaterial("odd", Vector4.One, new SceneTextureBinding(0, 0)),
            [mipSampler], Parameters(), minified, new Vector3(64, 128, 192), PixelBytes: 72, Levels: 3));
        return cases;
    }

    /// <summary>Builds the same scene used for bounded preparation or a self-contained application fixture.</summary>
    /// <param name="definition">One explicit case; no textures or factors are inferred.</param>
    /// <returns>An immutable single-primitive document retaining the sampler's authored minification policy.</returns>
    internal static SceneDocument Document(ScenePipelineMipCase definition)
    {
        var primitive = definition.Primitive;
        return new SceneDocument("native-material-probe", definition.Id,
            [new SceneDefinition("one", [0])], [new SceneNode("one", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("one", [primitive])], [definition.Material], [definition.Image], definition.Samplers,
            sourceIdentity: "synthetic-mip-v1");
    }

    /// <summary>Retains frozen geometry and its authored basis while supplying explicit UV derivatives.</summary>
    /// <param name="source">The unchanged source triangle.</param><param name="coordinate">The deterministic coordinate recipe.</param>
    /// <returns>A rigid triangle with no additional coordinate sets or animation.</returns>
    private static ScenePrimitive Primitive(ScenePrimitive source, Func<SceneVertex, Vector2> coordinate)
    {
        var tangent = new Vector4(0, 1, 0, 1);
        return new ScenePrimitive("analytic-mip-coordinates", source.Vertices.Select(vertex => vertex with { TexCoord = coordinate(vertex) }),
            [0, 1, 2], 0, tangents: new SceneTangents([tangent, tangent, tangent]));
    }

    /// <summary>Encodes explicit gray texels with opaque alpha using the existing shared PNG exporter.</summary>
    /// <param name="name">The case label.</param><param name="width">The small source width.</param>
    /// <param name="height">The small source height.</param><param name="sample">The authored source gray value.</param>
    /// <returns>Owned encoded pixels; no mip algorithm is implemented by this fixture.</returns>
    private static SceneImage Image(string name, int width, int height, Func<int, int, byte> sample)
    {
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var offset = (y * width + x) * 4;
            rgba[offset] = rgba[offset + 1] = rgba[offset + 2] = sample(x, y);
            rgba[offset + 3] = 255;
        }
        return new SceneImage(name, PngExporter.WritePngToMemory(width, height, rgba));
    }

    /// <summary>Specifies clamp behavior so out-of-range coordinates retain derivatives without repeating source texels.</summary>
    /// <param name="minification">The explicit minification policy under test.</param>
    /// <param name="magnification">The independent magnification policy.</param><returns>The authored source sampler.</returns>
    private static SceneSampler Sampler(SceneTextureFilter minification, SceneTextureFilter magnification) =>
        new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge, minification, magnification);

    /// <summary>Uses constant orthographic shading, with no direct light and optional unit ambient irradiance.</summary>
    /// <param name="ambient">Ambient strength for the linear AO cases.</param><returns>The explicit production parameters.</returns>
    private static SceneRenderParameters Parameters(float ambient = 0) =>
        new(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ, Vector3.Zero, Vector3.UnitZ, 0, new Vector3(ambient), perspective: false);
}
