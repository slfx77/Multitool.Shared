using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Immutable analytic sources for paired-sample publication and bounded cancellation observations.</summary>
internal static class SceneSampleTestScenes
{
    /// <summary>
    ///     Creates duplicate-named clips for signed unit scaling and finite authored scaling that overflows a two-unit
    ///     vertex.
    /// </summary>
    /// <returns>A lit triangle with independently known X positions and X normals.</returns>
    internal static ModelDocument Animated()
    {
        return new ModelDocument("fixture", "sample", [new SceneDefinition("same", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("same", [
                    new ScenePrimitive("same",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitX, Vector4.One, Vector2.Zero),
                        new SceneVertex(new Vector3(2, 0, 0), Vector3.UnitX, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitX, Vector4.One, Vector2.Zero)
                    ], [0, 1, 2], 0)
                ])
            ],
            [new SceneMaterial("same", Vector4.One, unlit: false)],
            animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1, 2], [1, 1, 1, 0, 1, 1, -1, 1, 1])],
                    durationSeconds: 9),
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, float.MaxValue, 1, 1])])
            ]);
    }

    /// <summary>
    ///     Creates a finite large referenced domain so a watcher can observe actual position publication before normal
    ///     completion.
    /// </summary>
    /// <returns>262143 authored vertices and original-order indices, without source callbacks or test hooks.</returns>
    internal static ModelDocument Large()
    {
        const int count = 262143;
        var vertices = Enumerable.Range(0, count).Select(index => new SceneVertex(
            new Vector3(index % 3, index / 3, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero));
        return new ModelDocument("fixture", "cancellation", [new SceneDefinition("same", [0])],
            [new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("same", [new ScenePrimitive("same", vertices, Enumerable.Range(0, count), 0)])],
            [new SceneMaterial("same", Vector4.One, unlit: false)]);
    }
}
