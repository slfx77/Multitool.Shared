// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Resolves the probe scenes' one model key, "box": a lit two-unit cube centered on its origin.</summary>
/// <remarks>The same document is returned every time, so a composition must share it among its placements.</remarks>
internal sealed class WorldViewerProbeContent : IWorldSceneContentProvider
{
    /// <summary>The model key the probe scenes place.</summary>
    internal const string BoxKey = "box";

    private static readonly ModelDocument Box = CreateBox();
    private int _modelLoads;

    /// <summary>Gets the number of model loads requested.</summary>
    internal int ModelLoads => Volatile.Read(ref _modelLoads);

    /// <summary>Loads the cube for its key.</summary>
    /// <param name="modelKey">The key.</param>
    /// <param name="cancellationToken">Checked before loading.</param>
    /// <returns>The cube, or null for any other key.</returns>
    public ValueTask<ModelDocument?> LoadModelAsync(string modelKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _modelLoads);
        return ValueTask.FromResult(string.Equals(modelKey, BoxKey, StringComparison.Ordinal) ? Box : null);
    }

    /// <summary>Resolves no sprites; the probe scenes have no billboards.</summary>
    /// <param name="spriteKey">The key.</param>
    /// <param name="cancellationToken">Checked before loading.</param>
    /// <returns>Null.</returns>
    public ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<DecodedImage?>(null);
    }

    /// <summary>Builds the cube: six faces of two counterclockwise triangles with outward normals.</summary>
    /// <returns>The model.</returns>
    private static ModelDocument CreateBox()
    {
        (Vector3 Normal, Vector3 U, Vector3 V)[] faces =
        [
            (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ), (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
            (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX), (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
            (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), (-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX)
        ];
        var vertices = new List<SceneVertex>();
        var indices = new List<int>();
        var color = new Vector4(.85f, .62f, .32f, 1);
        foreach (var (normal, u, v) in faces)
        {
            var first = vertices.Count;
            vertices.Add(new SceneVertex(normal - u - v, normal, color, Vector2.Zero));
            vertices.Add(new SceneVertex(normal + u - v, normal, color, Vector2.UnitX));
            vertices.Add(new SceneVertex(normal + u + v, normal, color, Vector2.One));
            vertices.Add(new SceneVertex(normal - u + v, normal, color, Vector2.UnitY));
            indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        return new ModelDocument("world-viewer-probe", "box", [new SceneDefinition("box", [0])],
            [new SceneNode("box", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("box", [new ScenePrimitive("box", vertices, indices, materialIndex: 0)])],
            [new SceneMaterial("box", color, doubleSided: true, unlit: false)],
            sourceIdentity: "world-viewer-probe:box");
    }
}
