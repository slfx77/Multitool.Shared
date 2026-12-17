using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Defines independently authored surfaces for production derivative-normal pixel checks.</summary>
/// <remarks>The normal texture contains linear RGB 128,128,128: isotropic bases yield a unit
/// direction with components 1/sqrt(3), whose positive-axis Lambert response encodes to sRGB 200.
/// The U-span-two cotangent case yields (1,0.5,1)/1.5 and an X response of 2/3, encoded to 213.
/// No expected value depends on shader text, rendered output or reconstructed source vertices.</remarks>
internal static class ScenePipelineDerivativeInputs
{
    /// <summary>Creates regular, mirrored, reflected, back-face, alternate-UV, degenerate, scaled and deformed cases.</summary>
    /// <returns>Ten bounded sources; nine have independently authored tangent controls.</returns>
    internal static IReadOnlyList<ScenePipelineDerivativeCase> Create()
    {
        var image = new SceneImage("normal-gray128", PngExporter.WritePngToMemory(1, 1, [128, 128, 128, 255]));
        return
        [
            Case("regular", image, Vector3.UnitX, [200]),
            Case("mirrored-u", image, Vector3.UnitX, [0], mirrorU: true),
            Case("mirrored-v", image, Vector3.UnitY, [0], mirrorV: true),
            Case("reflected-world", image, -Vector3.UnitX, [200], reflected: true),
            Case("back-face", image, -Vector3.UnitY, [0], back: true),
            Case("uv1-degenerate-uv0", image, Vector3.UnitX, [200], additionalUv: true),
            Case("degenerate-uv", image, Vector3.UnitZ, [255], degenerate: true),
            Case("normal-scale-zero", image, Vector3.UnitX, [0], normalScale: 0),
            Case("position-morph", image, Vector3.UnitX, [200, 0, 200], morph: true),
            Case("anisotropic-uv", image, Vector3.UnitX, [213], uSpan: 2)
        ];
    }

    /// <summary>Builds a source/control pair with fixed lighting expectations and exact source-domain identity.</summary>
    /// <param name="name">Case suffix.</param><param name="image">Immutable single-pixel normal map.</param>
    /// <param name="light">Unit surface-to-light direction.</param><param name="expected">Independent endpoint sRGB bytes.</param>
    /// <param name="mirrorU">Reverses increasing U.</param><param name="mirrorV">Reverses increasing V.</param>
    /// <param name="reflected">Applies a negative X world scale.</param><param name="back">Reverses index winding.</param>
    /// <param name="additionalUv">Selects UV1 while UV0 remains constant.</param>
    /// <param name="degenerate">Makes the selected UV constant and the reference normal scale zero.</param>
    /// <param name="normalScale">Material normal-map XY scale.</param>
    /// <param name="morph">Authors an absolute position quarter-turn with matching control tangent deltas.</param>
    /// <param name="uSpan">Extent of U across the square; two exposes preserved cotangent anisotropy.</param>
    /// <returns>One derivative case whose optional control differs only in its authored basis and degenerate fallback.</returns>
    private static ScenePipelineDerivativeCase Case(string name, SceneImage image, Vector3 light, int[] expected,
        bool mirrorU = false, bool mirrorV = false, bool reflected = false, bool back = false,
        bool additionalUv = false, bool degenerate = false, float normalScale = 1, bool morph = false, float uSpan = 1)
    {
        var id = "material-derivative-" + name;
        var source = Document(id, image, authored: false, mirrorU, mirrorV, reflected, back,
            additionalUv, degenerate, normalScale, morph, uSpan);
        var reference = uSpan == 1
            ? Document(id + "-authored", image, authored: true, mirrorU, mirrorV, reflected, back,
                additionalUv, degenerate, degenerate ? 0 : normalScale, morph, uSpan)
            : null;
        // Derivative bases retain both UV gradients on a back face; the established authored
        // basis path flips B with N. Preserve and explicitly distinguish those conventions.
        return new ScenePipelineDerivativeCase(id, source, reference, light, expected, back ? [200] : null);
    }

    /// <summary>Authors a complete quad and optional quarter-turn clip without deriving a basis from the renderer.</summary>
    /// <param name="id">Stable source identity.</param><param name="image">Immutable single-pixel data map.</param>
    /// <param name="authored">Whether to supply the analytically known constant basis.</param>
    /// <param name="mirrorU">Reverses U and authored tangent direction.</param>
    /// <param name="mirrorV">Reverses V and authored handedness.</param>
    /// <param name="reflected">Reflects the node in X.</param><param name="back">Reverses winding without changing normals.</param>
    /// <param name="additionalUv">Moves the selected mapping to UV1 and collapses UV0.</param>
    /// <param name="degenerate">Collapses the selected coordinate domain.</param>
    /// <param name="normalScale">Normal-map XY scale.</param><param name="morph">Authors the animated quarter-turn.</param>
    /// <param name="uSpan">Mapping width in U.</param><returns>The bounded immutable source document.</returns>
    private static ModelDocument Document(string id, SceneImage image, bool authored, bool mirrorU, bool mirrorV,
        bool reflected, bool back, bool additionalUv, bool degenerate, float normalScale, bool morph, float uSpan)
    {
        Vector3[] positions = [new(-0.9f, -0.9f, 0.5f), new(0.9f, -0.9f, 0.5f),
            new(0.9f, 0.9f, 0.5f), new(-0.9f, 0.9f, 0.5f)];
        Vector2[] coordinates = [new(0, 0), new(uSpan, 0), new(uSpan, 1), new(0, 1)];
        for (var index = 0; index < coordinates.Length; index++)
            coordinates[index] = degenerate ? Vector2.Zero : new Vector2(
                mirrorU ? uSpan - coordinates[index].X : coordinates[index].X,
                mirrorV ? 1 - coordinates[index].Y : coordinates[index].Y);
        var tangent = new Vector4(mirrorU ? -1 : 1, 0, 0, mirrorU == mirrorV ? 1 : -1);
        var target = new SceneMorphTarget("quarter-turn",
            positions.Select(position => new Vector3(-position.Y, position.X, position.Z) - position),
            tangentDeltas: authored ? Enumerable.Repeat(new Vector3(-1, 1, 0), 4) : null);
        var primitive = new ScenePrimitive(id,
            positions.Select((position, index) => new SceneVertex(position, Vector3.UnitZ, Vector4.One,
                additionalUv ? Vector2.Zero : coordinates[index])),
            back ? [2, 1, 0, 3, 2, 0] : [0, 1, 2, 0, 2, 3], 0,
            morphTargets: morph ? [target] : [],
            tangents: authored ? new SceneTangents(Enumerable.Repeat(tangent, 4)) : null,
            additionalTextureCoordinates: additionalUv ? [new SceneTextureCoordinates(coordinates)] : []);
        var material = new SceneMaterial(id, Vector4.One, doubleSided: true, unlit: false)
        {
            NormalTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = additionalUv ? 1 : 0 },
            NormalScale = normalScale
        };
        var animation = new SceneAnimation("quarter-turn", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])],
            durationSeconds: 1);
        return new ModelDocument("native-derivative-probe", id, [new SceneDefinition("one", [0])],
            [new SceneNode("surface", reflected ? Matrix4x4.CreateScale(-1, 1, 1) : Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("quad", [primitive])], [material], [image],
            [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)], morph ? [animation] : [], sourceIdentity: id);
    }
}
