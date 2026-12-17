using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Literal layered triangles whose center colors independently distinguish additive and subtractive blend, order and depth policies.</summary>
internal static class SceneAdditiveProbeInputs
{
    /// <summary>Creates eight small scenes on a linear quarter-gray background with independently specified sRGB expectations.</summary>
    /// <returns>Owned documents and expected gray bytes for source-alpha weighting, black/zero contribution, overlap, occlusion,
    /// pass order and subtractive clamping.</returns>
    /// <remarks>Quarter, half, three-quarter, three-eighths and one-eighth linear gray encode to 137, 188, 225, 165 and 99.
    /// The sloping overlap is nearer at the center but has a farther bounds center, exposing accidental depth writes.
    /// Subtractive takes source times alpha from the quarter-gray background, so a full white source clamps it to black.</remarks>
    internal static IEnumerable<(string Id, ModelDocument Document, int Expected)> Create()
    {
        yield return Case("additive-source-alpha", [Material(.5f, .5f)], [Triangle(0, .5f, .5f, .5f)], 188);
        yield return Case("additive-zero-alpha", [Material(.8f, 0)], [Triangle(0, .5f, .5f, .5f)], 137);
        yield return Case("additive-black", [Material(0, 1)], [Triangle(0, .5f, .5f, .5f)], 137);
        yield return Case("additive-overlap-no-depth-write", [Material(.25f, 1)],
            [Triangle(0, .1f, .9f, .1f), Triangle(0, .4f, .4f, .4f)], 225);
        yield return Case("additive-world-occlusion", [Material(.25f, 1, SceneAlphaMode.Opaque), Material(1, 1)],
            [Triangle(1, .7f, .7f, .7f), Triangle(0, .3f, .3f, .3f)], 137);
        yield return Case("additive-after-transparency", [Material(.25f, 1), Material(0, .5f, SceneAlphaMode.Blend)],
            [Triangle(0, .8f, .8f, .8f), Triangle(1, .2f, .2f, .2f)], 165);
        yield return Case("subtractive-source-alpha", [Material(.25f, .5f, SceneAlphaMode.Subtractive)],
            [Triangle(0, .5f, .5f, .5f)], 99);
        yield return Case("subtractive-clamps-at-zero", [Material(1, 1, SceneAlphaMode.Subtractive)],
            [Triangle(0, .5f, .5f, .5f)], 0);
    }

    /// <summary>Retains explicit unlit source color and alpha without textures or gamma conversion.</summary>
    /// <param name="color">Linear gray RGB factor.</param><param name="alpha">Independent source coverage factor.</param>
    /// <param name="mode">The declared native compositing mode.</param><returns>The immutable source material.</returns>
    private static SceneMaterial Material(float color, float alpha, SceneAlphaMode mode = SceneAlphaMode.Additive) =>
        new("layer", new Vector4(color, color, color, alpha), alphaMode: mode, doubleSided: true, unlit: true);

    /// <summary>Creates one center-covering triangle with literal independent corner depths.</summary>
    /// <param name="material">Original material index.</param><param name="a">Left corner depth.</param>
    /// <param name="b">Right corner depth.</param><param name="c">Upper corner depth.</param>
    /// <returns>The exact indexed source geometry; all vertex colors and alpha equal one.</returns>
    private static ScenePrimitive Triangle(int material, float a, float b, float c) => new("triangle",
        [new(new(-.9f, -.9f, a), Vector3.UnitZ, Vector4.One, Vector2.Zero),
         new(new(.9f, -.9f, b), Vector3.UnitZ, Vector4.One, Vector2.Zero),
         new(new(0, .9f, c), Vector3.UnitZ, Vector4.One, Vector2.Zero)], [0, 1, 2], material);

    /// <summary>Packages literal layers without computing their expected composited pixels.</summary>
    /// <param name="id">Stable case identity.</param><param name="materials">Exact material order.</param>
    /// <param name="primitives">Source draw order, intentionally different from presentation order in some cases.</param>
    /// <param name="expected">Independently calculated center gray byte.</param><returns>The complete case.</returns>
    private static (string Id, ModelDocument Document, int Expected) Case(string id, SceneMaterial[] materials,
        ScenePrimitive[] primitives, int expected) => (id,
        new ModelDocument("native-additive-probe", id, [new SceneDefinition("scene", [0])],
            [new SceneNode("layers", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("layers", primitives)], materials), expected);
}
