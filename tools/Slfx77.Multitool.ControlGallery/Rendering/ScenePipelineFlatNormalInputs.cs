using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Authors simple surfaces with known face normals instead of using renderer-derived expected images.</summary>
/// <remarks>All lighting is white Lambert with zero ambient. A horizontal face encodes to 255.
/// The plane z=0.5+x has normal (-1,0,1)/sqrt(2), whose +Z response encodes to 219.
/// The bent quad's second face has normal (3,-3,8)/sqrt(82), encoding to 241.
/// A gray128 normal map over the square gives (1,1,1)/sqrt(3), encoding to 200 under +X light.
/// These bytes are independent of production normal evaluation, shader source and captured output.</remarks>
internal static class ScenePipelineFlatNormalInputs
{
    /// <summary>Creates nine small documents covering face boundaries, deformation, orientation and degenerate inputs.</summary>
    /// <returns>Nine immutable sources producing thirteen native captures; only two sources contain animation.</returns>
    internal static IReadOnlyList<ScenePipelineFlatNormalCase> Create()
    {
        var image = new SceneImage("flat-normal-gray128", PngExporter.WritePngToMemory(1, 1, [128, 128, 128, 255]));
        return
        [
            Case("zero-normal", Pixels(255), zeroNormals: true),
            Case("bent-shared-vertices", [new(80, 40, [241]), new(88, 48, [241]),
                new(176, 88, [255]), new(168, 80, [255])], bent: true),
            Case("position-only-morph", Pixels(255, 219, 255), morph: true),
            Case("unequal-skin", Pixels(255, 219, 255), skin: true),
            Case("reflected-node", Pixels(255), reflected: true),
            Case("back-face", Pixels(255), back: true),
            Case("normal-map-ignores-tangents", Pixels(200), image: image, light: Vector3.UnitX),
            Case("degenerate-uv", Pixels(255), image: image, degenerateUv: true),
            Case("zero-area-triangle", Pixels(255), zeroArea: true)
        ];
    }

    /// <summary>Chooses separated interior pixels that remain covered by the narrow animated quad at both endpoints.</summary>
    /// <param name="expected">Analytic sRGB bytes for every absolute sample.</param>
    /// <returns>Five locations sharing an immutable expectation sequence.</returns>
    private static IReadOnlyList<ScenePipelineFlatNormalPixel> Pixels(params int[] expected) =>
        [new(127, 64, expected), new(129, 64, expected), new(108, 44, expected),
            new(148, 84, expected), new(128, 94, expected)];

    /// <summary>Authors one face-normal source while preserving a four-vertex domain shared by both triangles.</summary>
    /// <param name="name">Stable case suffix.</param><param name="pixels">Independent framebuffer expectations.</param>
    /// <param name="zeroNormals">Supplies the zero values used when a source has no normal accessor.</param>
    /// <param name="bent">Lifts only the upper-left corner to create two distinct planes.</param>
    /// <param name="morph">Changes positions alone from a horizontal plane to z=0.5+x.</param>
    /// <param name="skin">Uses unequal weights and opposing joint translations to produce the same sloped plane.</param>
    /// <param name="reflected">Applies negative X scale without changing source indices.</param>
    /// <param name="back">Reverses triangle winding while retaining double-sided visibility.</param>
    /// <param name="image">Optional gray128 normal map; tangents deliberately disagree with its UV axes.</param>
    /// <param name="light">Optional unit lighting direction, defaulting to +Z.</param>
    /// <param name="degenerateUv">Collapses the mapped UV domain to exercise geometric-normal fallback.</param>
    /// <param name="zeroArea">Prepends a retained zero-area triangle before both visible triangles.</param>
    /// <returns>The complete immutable source with its explicit flat-normal contract.</returns>
    private static ScenePipelineFlatNormalCase Case(string name, IReadOnlyList<ScenePipelineFlatNormalPixel> pixels,
        bool zeroNormals = false, bool bent = false, bool morph = false, bool skin = false,
        bool reflected = false, bool back = false, SceneImage? image = null, Vector3? light = null,
        bool degenerateUv = false, bool zeroArea = false)
    {
        var id = "material-flat-normal-" + name;
        var halfWidth = morph || skin ? 0.4f : 0.8f;
        var depth = bent ? 0.3f : 0.5f;
        Vector3[] positions = [new(-halfWidth, -0.8f, depth), new(halfWidth, -0.8f, depth),
            new(halfWidth, 0.8f, depth), new(-halfWidth, 0.8f, bent ? 0.9f : depth)];
        Vector2[] coordinates = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        var target = new SceneMorphTarget("slope", positions.Select(position => new Vector3(0, 0, position.X)));
        var influences = skin ? new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1, 0, 1],
            [0.75f, 0.25f, 0.25f, 0.75f, 0.25f, 0.75f, 0.75f, 0.25f]) : null;
        var primitive = new ScenePrimitive(id,
            positions.Select((position, index) => new SceneVertex(position, zeroNormals ? Vector3.Zero : Vector3.UnitX,
                Vector4.One, degenerateUv ? Vector2.Zero : coordinates[index])),
            zeroArea ? [0, 0, 1, 0, 1, 2, 0, 2, 3] : back ? [2, 1, 0, 3, 2, 0] : [0, 1, 2, 0, 2, 3], 0,
            morphTargets: morph ? [target] : [], skinInfluences: influences,
            tangents: image is null ? null : new SceneTangents(Enumerable.Repeat(new Vector4(0, -1, 0, 1), 4)),
            normalMode: SceneNormalMode.Flat);
        var material = new SceneMaterial(id, Vector4.One, doubleSided: true, unlit: false)
        {
            NormalTexture = image is null ? null : new SceneTextureBinding(0, 0)
        };
        var nodes = new List<SceneNode>
        {
            new("surface", reflected ? Matrix4x4.CreateScale(-1, 1, 1) : Matrix4x4.Identity,
                children: skin ? [1, 2] : [], meshIndex: 0, skinIndex: skin ? 0 : null)
        };
        if (skin)
        {
            nodes.Add(new SceneNode("left", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)));
            nodes.Add(new SceneNode("right", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)));
        }
        SceneAnimation[] animations = morph ? [new SceneAnimation("slope", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])],
            durationSeconds: 1)] : skin ? [new SceneAnimation("slope", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 0, 0, -0.8f]),
                new SceneTransformTrack(2, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 0, 0, 0.8f])],
            durationSeconds: 1)] : [];
        var document = new ModelDocument("native-flat-normal-probe", id,
            [new SceneDefinition("all", [0])], nodes, [new SceneMesh("shared-vertices", [primitive])],
            [material], image is null ? [] : [image], image is null ? [] :
            [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)], animations,
            skins: skin ? [new SceneSkin("unequal", [1, 2], [Matrix4x4.Identity, Matrix4x4.Identity])] : [], sourceIdentity: id);
        return new ScenePipelineFlatNormalCase(id, document, light ?? Vector3.UnitZ, pixels);
    }
}
