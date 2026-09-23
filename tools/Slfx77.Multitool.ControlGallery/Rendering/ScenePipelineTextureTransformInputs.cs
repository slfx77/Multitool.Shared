using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Authors independent final coordinates for seven map occurrences and two nonconstant normal mappings.</summary>
/// <remarks>Expected coordinates use literal texel centers or scalar double arithmetic. They never call
/// SceneTextureTransform.ToMatrix, Vector2.Transform or the production staging implementation.</remarks>
internal static class ScenePipelineTextureTransformInputs
{
    private static readonly Vector2 Original = new(0.125f, 0.25f);
    private static readonly Vector2 Alternate = new(0.5f, 0.125f);

    /// <summary>Creates ten bounded comparisons using one shared image with independently varying RGBA channels.</summary>
    /// <returns>Seven isolated map cases, all seven maps simultaneously, and authored/derivative normal-basis cases.</returns>
    internal static IReadOnlyList<ScenePipelineTextureTransformCase> Create()
    {
        var rgba = new byte[8 * 2 * 4];
        for (var row = 0; row < 2; row++)
        for (var column = 0; column < 8; column++)
        {
            var offset = (row * 8 + column) * 4;
            rgba[offset] = (byte)(30 + column * 28 + row * 10);
            rgba[offset + 1] = (byte)(240 - column * 24 - row * 20);
            rgba[offset + 2] = (byte)(140 + column * 12 + row * 8);
            rgba[offset + 3] = (byte)(24 + column * 30);
        }
        var image = new SceneImage("shared-transform-rgba", PngExporter.WritePngToMemory(8, 2, rgba));
        var result = new List<ScenePipelineTextureTransformCase>();
        var names = new[] { "base", "normal", "occlusion", "metallic-roughness", "specular", "specular-color", "emissive" };
        for (var role = 0; role < names.Length; role++)
            result.Add(ConstantCase("transform-" + names[role], image, role));
        result.Add(ConstantCase("transform-seven-independent-maps", image, -1, repeat: true));
        result.Add(NormalCase("transform-normal-authored-rotated-mirror", image, authored: true));
        result.Add(NormalCase("transform-normal-derivative-rotated-mirror", image, authored: false));
        return result;
    }

    /// <summary>Chooses independent offsets, anisotropic scales, rotations and effective coordinate overrides by material role.</summary>
    /// <param name="role">Base, normal, AO, metallic/roughness, specular strength, specular color or emission ordinal.</param>
    /// <returns>The occurrence mapping; its analytic result is column role+1 in alternating image rows.</returns>
    private static SceneTextureTransform Transform(int role) => role switch
    {
        0 => new(new Vector2(0.0625f, 0.5f), Vector2.One),
        1 => new(new Vector2(0.5625f, 0), new Vector2(-2, 1)),
        2 => new(new Vector2(0.5625f, 0.5f), new Vector2(2, 0.5f), MathF.PI / 2),
        3 => new(new Vector2(0.1875f, 0.125f), new Vector2(3, 0.5f)),
        4 => new(new Vector2(0.1875f, 0.8125f), new Vector2(0.5f, 2), -MathF.PI / 2),
        5 => new(new Vector2(0.5625f, 0), new Vector2(0.5f, 2)) { TextureCoordinateOverride = 1 },
        6 => new(new Vector2(0.4375f, 0.5f), new Vector2(-1, -2), MathF.PI) { TextureCoordinateOverride = 1 },
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    /// <summary>Builds a constant-coordinate source and literal final-texel control without evaluating the transform.</summary>
    /// <param name="id">Invariant case prefix.</param><param name="image">One shared encoded RGBA image.</param>
    /// <param name="role">The tested map ordinal, or -1 to activate all seven independently.</param>
    /// <param name="repeat">Whether the native renderer is resubmitted after intervening controls.</param>
    /// <returns>A source/control/negative trio with identical native geometry, factors and image identity.</returns>
    private static ScenePipelineTextureTransformCase ConstantCase(string id, SceneImage image, int role, bool repeat = false)
    {
        var sets = new List<SceneTextureCoordinates> { new(Enumerable.Repeat(Alternate, 4)) };
        for (var index = 0; index < 7; index++)
            sets.Add(new SceneTextureCoordinates(Enumerable.Repeat(new Vector2((index + 1.5f) / 8,
                index % 2 == 0 ? 0.75f : 0.25f), 4)));
        var primitive = Primitive(id, Enumerable.Repeat(Original, 4).ToArray(), sets, authored: true);
        var sourceBindings = Enumerable.Range(0, 7).Select(index => new SceneTextureBinding(0, 0)
            { Transform = Transform(index) }).ToArray();
        var bakedBindings = Enumerable.Range(0, 7).Select(index => new SceneTextureBinding(0, 0)
            { TextureCoordinateSet = index + 2 }).ToArray();
        var unchangedBindings = sourceBindings.Select(binding => new SceneTextureBinding(0, 0)
            { TextureCoordinateSet = binding.Transform!.Value.TextureCoordinateOverride ?? 0 }).ToArray();
        var direct = role is 2 or 6 ? 0 : 1;
        var ambient = role == 2 ? 1 : role == -1 ? 0.3f : 0;
        var light = role is 1 or -1 ? Vector3.Normalize(new Vector3(0.3f, 0.6f, 0.8f)) : Vector3.UnitZ;
        var parameters = Parameters(light, direct, ambient);
        return new ScenePipelineTextureTransformCase(id,
            Document(id, primitive, Material(role, sourceBindings), image),
            Document(id + "-baked", primitive, Material(role, bakedBindings), image),
            Document(id + "-unchanged", primitive, Material(role, unchangedBindings), image), parameters, repeat);
    }

    /// <summary>Preserves the chosen basis while independently baking a reflected, rotated and anisotropic normal-map domain.</summary>
    /// <param name="id">Invariant case prefix.</param><param name="image">The same patterned image used by other map roles.</param>
    /// <param name="authored">Whether to retain the existing +X tangent basis or derive one from final normal UVs.</param>
    /// <returns>Three otherwise identical surfaces that distinguish sampled mapping and tangent-basis conventions.</returns>
    private static ScenePipelineTextureTransformCase NormalCase(string id, SceneImage image, bool authored)
    {
        Vector2[] selected = [new(0.12f, 0.18f), new(0.72f, 0.18f), new(0.72f, 0.68f), new(0.12f, 0.68f)];
        var transform = new SceneTextureTransform(new Vector2(0.7f, 0.15f), new Vector2(-0.6f, 1.2f), 0.61f)
            { TextureCoordinateOverride = 1 };
        // Independently expand offset + rotation(scale * uv) in double arithmetic, with no production helper.
        var cosine = Math.Cos(0.61f);
        var sine = Math.Sin(0.61f);
        var baked = selected.Select(uv => new Vector2(
            (float)(0.7f + cosine * (-0.6f * (double)uv.X) - sine * (1.2f * (double)uv.Y)),
            (float)(0.15f + sine * (-0.6f * (double)uv.X) + cosine * (1.2f * (double)uv.Y)))).ToArray();
        var primitive = Primitive(id, Enumerable.Repeat(Original, 4).ToArray(),
            [new SceneTextureCoordinates(selected), new SceneTextureCoordinates(baked)], authored);
        SceneTextureBinding[] bindings = [new(0, 0), new(0, 0) { Transform = transform }];
        var source = Material(1, bindings);
        bindings[1] = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 2 };
        var expected = Material(1, bindings);
        bindings[1] = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 };
        var unchanged = Material(1, bindings);
        return new ScenePipelineTextureTransformCase(id, Document(id, primitive, source, image),
            Document(id + "-baked", primitive, expected, image), Document(id + "-unchanged", primitive, unchanged, image),
            Parameters(Vector3.Normalize(new Vector3(-0.4f, 0.8f, 0.6f)), 1, 0));
    }

    /// <summary>Authors one isolated material channel or a simultaneous seven-map PBR surface.</summary>
    /// <param name="role">The map ordinal, or -1 for all seven.</param><param name="bindings">Per-occurrence mappings copied by the material.</param>
    /// <returns>A material that keeps all inactive channels absent and preserves authored tangent interpretation.</returns>
    private static SceneMaterial Material(int role, IReadOnlyList<SceneTextureBinding> bindings) => role switch
    {
        0 => new("base", Vector4.One, bindings[0]),
        1 => new("normal", Vector4.One, unlit: false) { NormalTexture = bindings[1] },
        2 => new("occlusion", Vector4.One, unlit: false) { OcclusionTexture = bindings[2] },
        3 => new("metallic-roughness", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, MetallicFactor = 1, RoughnessFactor = 1,
            MetallicRoughnessTexture = bindings[3]
        },
        4 => new("specular", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, RoughnessFactor = 0.4f, SpecularTexture = bindings[4]
        },
        5 => new("specular-color", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, RoughnessFactor = 0.4f,
            SpecularColorTexture = bindings[5], SpecularColorFactor = new Vector3(3)
        },
        6 => new("emissive", new Vector4(0, 0, 0, 1), unlit: false)
        {
            EmissiveTexture = bindings[6], EmissiveFactor = Vector3.One
        },
        -1 => new("seven-independent-occurrences", new Vector4(0.6f, 0.6f, 0.6f, 1), bindings[0], unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, NormalTexture = bindings[1], NormalScale = 0.65f,
            OcclusionTexture = bindings[2], OcclusionStrength = 0.7f, MetallicRoughnessTexture = bindings[3],
            MetallicFactor = 0.4f, RoughnessFactor = 0.7f, SpecularTexture = bindings[4], SpecularFactor = 0.8f,
            SpecularColorTexture = bindings[5], EmissiveTexture = bindings[6], EmissiveFactor = new Vector3(0.25f)
        },
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    /// <summary>Creates a fixed clip-space quad while retaining independently selected coordinate arrays and optional authored tangents.</summary>
    /// <param name="id">Stable geometry identity.</param><param name="primary">Unmodified UV0 values.</param>
    /// <param name="additional">Consecutive independent UV sets.</param><param name="authored">Whether to author T=+X, B=+Y.</param>
    /// <returns>The same four positions, normals and triangle identities for source and control scenes.</returns>
    private static ScenePrimitive Primitive(string id, IReadOnlyList<Vector2> primary,
        IEnumerable<SceneTextureCoordinates> additional, bool authored)
    {
        Vector3[] positions = [new(-0.9f, -0.9f, 0.5f), new(0.9f, -0.9f, 0.5f),
            new(0.9f, 0.9f, 0.5f), new(-0.9f, 0.9f, 0.5f)];
        return new ScenePrimitive(id, positions.Select((position, index) =>
                new SceneVertex(position, Vector3.UnitZ, Vector4.One, primary[index])), [0, 1, 2, 0, 2, 3], 0,
            tangents: authored ? new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4)) : null,
            additionalTextureCoordinates: additional);
    }

    /// <summary>Builds one complete immutable source with a shared nearest/clamp image and explicit identity.</summary>
    /// <param name="id">Stable document and source identity.</param><param name="primitive">Retained exact geometry.</param>
    /// <param name="material">The case's authored map occurrences.</param><param name="image">The single reused source image.</param>
    /// <returns>A portable scene requiring no filesystem, external assets or renderer extensions.</returns>
    private static SceneDocument Document(string id, ScenePrimitive primitive, SceneMaterial material, SceneImage image) =>
        new("native-texture-transform-probe", id, [new SceneDefinition("one", [0])],
            [new SceneNode("surface", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("quad", [primitive])],
            [material], [image], [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)], sourceIdentity: id);

    /// <summary>Fixes orthographic geometry and explicit direct/ambient light for each source/control trio.</summary>
    /// <param name="light">Unit surface-to-light direction.</param><param name="direct">Direct intensity.</param>
    /// <param name="ambient">Uniform linear ambient intensity.</param><returns>The production renderer's unchanged parameters.</returns>
    private static SceneRenderParameters Parameters(Vector3 light, float direct, float ambient) =>
        new(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ, new Vector3(0.05f, 0.01f, 0.1f),
            light, direct, new Vector3(ambient), perspective: false);
}
