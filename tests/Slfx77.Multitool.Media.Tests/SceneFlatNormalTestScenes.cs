using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Creates exact attributed geometry whose morphed, per-vertex skinning cannot use an authored inverse-normal
///     map.
/// </summary>
internal static class SceneFlatNormalTestScenes
{
    /// <summary>
    ///     Creates a lit triangle, a duplicate reversed triangle and one unused vertex with source attributes and
    ///     animation.
    /// </summary>
    /// <param name="mode">Whether the source carries authored vertex normals or explicitly requests flat surface shading.</param>
    /// <param name="unlit">Whether to exercise a flat primitive carrying an explicitly unlit material.</param>
    /// <returns>A complete skinned document with a singular first joint and a translating second joint.</returns>
    internal static ModelDocument Create(SceneNormalMode mode = SceneNormalMode.Flat, bool unlit = false)
    {
        var primitive = new ScenePrimitive("surface",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, new Vector4(1, 0, 0, 1), Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, new Vector4(0, 1, 0, 1), Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, new Vector4(0, 0, 1, 1), Vector2.UnitY),
                new SceneVertex(new Vector3(7, 8, 9), Vector3.UnitZ, Vector4.One, Vector2.One)
            ],
            [2, 0, 1, 2, 1, 0], 0, SceneColorEncoding.UnsignedByteNormalized,
            [
                new SceneMorphTarget("raise", [Vector3.Zero, Vector3.Zero, new Vector3(0, 0, 3), Vector3.One],
                    tangentDeltas: Enumerable.Repeat(Vector3.UnitX, 4))
            ], "{\"placementSource\":37}",
            new SceneSkinInfluences(4,
                [0, 1, 0, 1, 1, 0, 1, 0, 0, 1, 0, 1, 1, 0, 1, 0],
                [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]),
            new SceneTangents(Enumerable.Repeat(new Vector4(0, 1, 0, -1), 4)),
            [
                new SceneTextureCoordinates([
                    new Vector2(.1f, .2f), new Vector2(.3f, .4f), new Vector2(.5f, .6f), new Vector2(.7f, .8f)
                ])
            ],
            mode);
        return new ModelDocument("fixture", "flat-deformation", [new SceneDefinition("scene", [0, 3])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 2]),
                new SceneNode("singular", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(0, 1, 1))),
                new SceneNode("offset", Matrix4x4.CreateTranslation(0, 0, 2)),
                new SceneNode("placement", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive], morphWeights: [0])],
            [new SceneMaterial("surface", Vector4.One, unlit: unlit)],
            animations: [new SceneAnimation("raise", [new SceneMorphTrack(3, 1, [0, 1], [0, 1])], durationSeconds: 2)],
            skins: [new SceneSkin("palette", [1, 2], [Matrix4x4.Identity, Matrix4x4.Identity])]);
    }
}
