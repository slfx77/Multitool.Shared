using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Literal triangles that distinguish filled interiors, visible back-facing edges and edge depth occlusion.</summary>
internal static class SceneWireframeProbeInputs
{
    /// <summary>Creates green triangles on black; the depth case submits near green before coincident far red edges.</summary>
    /// <returns>Exact documents, rasterization mode and independent interior/edge visibility expectations.</returns>
    internal static IEnumerable<(string Id, SceneDocument Document, bool Wireframe, bool Interior, bool Edge)> Create()
    {
        yield return Case("wireframe-solid-front-control", false, false, true, true);
        yield return Case("wireframe-front", false, true, false, true);
        yield return Case("wireframe-back", true, true, false, true);
        yield return Case("wireframe-solid-back-control", true, false, false, false);
        yield return Case("wireframe-edge-depth", false, true, false, true, depthOverlap: true);
    }

    /// <summary>Packages explicitly wound geometry without deriving expected coverage from the renderer.</summary>
    /// <param name="id">Stable case identity.</param><param name="back">Reverses the source index winding.</param>
    /// <param name="wireframe">Requests material-bearing edges instead of filled triangles.</param>
    /// <param name="interior">Whether the independent center patch should be green.</param>
    /// <param name="edge">Whether the independent bottom-edge strip should contain green pixels.</param>
    /// <param name="depthOverlap">Adds a farther red triangle after the near green triangle.</param>
    /// <returns>The immutable input and independent visibility expectations.</returns>
    private static (string Id, SceneDocument Document, bool Wireframe, bool Interior, bool Edge) Case(
        string id, bool back, bool wireframe, bool interior, bool edge, bool depthOverlap = false)
    {
        var primitives = new List<ScenePrimitive> { Triangle(0, back, depthOverlap ? .25f : .5f) };
        if (depthOverlap) primitives.Add(Triangle(1, false, .75f));
        var document = new SceneDocument("native-wireframe-probe", id, [new SceneDefinition("scene", [0])],
            [new SceneNode("triangles", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("triangles", primitives)],
            [new SceneMaterial("green", new Vector4(0, 1, 0, 1), doubleSided: false, unlit: true),
             new SceneMaterial("red", new Vector4(1, 0, 0, 1), doubleSided: false, unlit: true)]);
        return (id, document, wireframe, interior, edge);
    }

    /// <summary>Creates one triangle whose bottom edge maps to y=112.875 on the fixed 257-by-129 target.</summary>
    /// <param name="material">Source material identity.</param><param name="back">Reverses only index winding.</param>
    /// <param name="depth">Literal zero-to-one clip depth.</param>
    /// <returns>Source geometry with a broad center interior and a horizontal bottom edge.</returns>
    private static ScenePrimitive Triangle(int material, bool back, float depth) => new("triangle",
        [new(new(-.75f, -.75f, depth), Vector3.UnitZ, Vector4.One, Vector2.Zero),
         new(new(.75f, -.75f, depth), Vector3.UnitZ, Vector4.One, Vector2.Zero),
         new(new(0, .75f, depth), Vector3.UnitZ, Vector4.One, Vector2.Zero)],
        back ? [2, 1, 0] : [0, 1, 2], material);
}
